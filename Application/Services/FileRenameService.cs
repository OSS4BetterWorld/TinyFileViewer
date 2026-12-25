using System.IO;

namespace TinyFileViewer.Application.Services;

public sealed record FileRenameResult(
    bool Success,
    string OldPath,
    string NewPath,
    string? ErrorMessage = null);

public sealed record BatchRenameOptions(
    string Prefix = "",
    string Suffix = "",
    string FindText = "",
    string ReplaceText = "",
    bool MatchCase = false);

public sealed record BatchRenamePreviewItem(
    string OldPath,
    string OldFileName,
    string NewFileName,
    string NewPath,
    bool WillChange,
    string? ValidationError);

public sealed class FileRenameService
{
    private static readonly HashSet<string> WindowsReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    public static string? ValidateNewFileName(string currentPath, string? candidateFileName)
    {
        if (string.IsNullOrWhiteSpace(currentPath))
        {
            return "Source file path is empty.";
        }

        if (string.IsNullOrWhiteSpace(candidateFileName))
        {
            return "File name cannot be empty.";
        }

        string trimmed = candidateFileName.Trim();
        if (trimmed is "." or "..")
        {
            return "Invalid file name.";
        }

        if (trimmed.EndsWith('.'))
        {
            return "File name cannot end with a dot.";
        }

        if (trimmed.IndexOfAny(InvalidFileNameChars) >= 0)
        {
            return "File name contains invalid characters (\\ / : * ? \" < > |).";
        }

        string stem = Path.GetFileNameWithoutExtension(trimmed);
        if (WindowsReservedNames.Contains(stem) || WindowsReservedNames.Contains(trimmed))
        {
            return $"'{stem}' is a reserved Windows device name.";
        }

        string? dir = Path.GetDirectoryName(Path.GetFullPath(currentPath));
        if (string.IsNullOrEmpty(dir))
        {
            return "Could not determine parent directory.";
        }

        string fullOld = Path.GetFullPath(currentPath);
        string fullNew = Path.GetFullPath(Path.Combine(dir, trimmed));

        bool isSamePathIgnoringCase = string.Equals(fullOld, fullNew, StringComparison.OrdinalIgnoreCase);
        if (!isSamePathIgnoringCase && File.Exists(fullNew))
        {
            return $"A file named '{trimmed}' already exists in this folder.";
        }

        if (!isSamePathIgnoringCase && Directory.Exists(fullNew))
        {
            return $"A folder named '{trimmed}' already exists in this folder.";
        }

        return null;
    }

    public static string ComputeBatchNewFileName(string filePath, BatchRenameOptions options)
    {
        string fileName = Path.GetFileName(filePath);
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);

        if (!string.IsNullOrEmpty(options.FindText))
        {
            var comparison = options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            stem = stem.Replace(options.FindText, options.ReplaceText ?? string.Empty, comparison);
        }

        stem = $"{options.Prefix ?? string.Empty}{stem}{options.Suffix ?? string.Empty}";
        return $"{stem}{ext}";
    }

    public static IReadOnlyList<BatchRenamePreviewItem> BuildBatchPreview(
        IReadOnlyList<string> filePaths,
        BatchRenameOptions options)
    {
        var items = new List<BatchRenamePreviewItem>(filePaths.Count);
        var proposedTargets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // First pass: compute candidate names and count collisions inside the batch.
        var drafts = new List<(string OldPath, string OldName, string NewName, string NewPath, bool WillChange, string? Error)>(filePaths.Count);
        foreach (string rawPath in filePaths)
        {
            string oldPath = Path.GetFullPath(rawPath);
            string oldName = Path.GetFileName(oldPath);
            string newName = ComputeBatchNewFileName(oldPath, options);
            string dir = Path.GetDirectoryName(oldPath) ?? string.Empty;
            string newPath = string.IsNullOrEmpty(dir) ? newName : Path.GetFullPath(Path.Combine(dir, newName));
            bool willChange = !string.Equals(oldName, newName, StringComparison.Ordinal);

            string? error = null;
            if (!File.Exists(oldPath))
            {
                error = "Source file not found.";
            }
            else if (willChange)
            {
                error = ValidateNewFileName(oldPath, newName);
            }

            if (willChange)
            {
                proposedTargets[newPath] = proposedTargets.TryGetValue(newPath, out int c) ? c + 1 : 1;
            }

            drafts.Add((oldPath, oldName, newName, newPath, willChange, error));
        }

        // Second pass: flag duplicates within the batch.
        foreach (var d in drafts)
        {
            string? error = d.Error;
            if (error is null && d.WillChange && proposedTargets.TryGetValue(d.NewPath, out int count) && count > 1)
            {
                error = $"Duplicate target name '{d.NewName}' in batch.";
            }

            items.Add(new BatchRenamePreviewItem(d.OldPath, d.OldName, d.NewName, d.NewPath, d.WillChange, error));
        }

        return items;
    }

    public static FileRenameResult RenameOnDisk(string oldPath, string newFileName)
    {
        if (string.IsNullOrWhiteSpace(oldPath))
        {
            return new FileRenameResult(false, oldPath, string.Empty, "Source file path is empty.");
        }

        string fullOld = Path.GetFullPath(oldPath);
        if (!File.Exists(fullOld))
        {
            return new FileRenameResult(false, fullOld, string.Empty, $"File not found: {fullOld}");
        }

        string? validationError = ValidateNewFileName(fullOld, newFileName);
        if (validationError is not null)
        {
            return new FileRenameResult(false, fullOld, string.Empty, validationError);
        }

        string trimmed = newFileName.Trim();
        string dir = Path.GetDirectoryName(fullOld)!;
        string fullNew = Path.GetFullPath(Path.Combine(dir, trimmed));

        if (string.Equals(fullOld, fullNew, StringComparison.Ordinal))
        {
            return new FileRenameResult(true, fullOld, fullNew);
        }

        try
        {
            // On Windows (case-insensitive filesystem), renaming only letter case requires a temp hop.
            if (string.Equals(fullOld, fullNew, StringComparison.OrdinalIgnoreCase))
            {
                string tempPath = Path.Combine(dir, $".tfv_rename_{Guid.NewGuid():N}{Path.GetExtension(fullNew)}");
                File.Move(fullOld, tempPath);
                try
                {
                    File.Move(tempPath, fullNew);
                }
                catch
                {
                    if (File.Exists(tempPath) && !File.Exists(fullOld))
                    {
                        File.Move(tempPath, fullOld);
                    }
                    throw;
                }
            }
            else
            {
                File.Move(fullOld, fullNew);
            }

            return new FileRenameResult(true, fullOld, fullNew);
        }
        catch (Exception ex)
        {
            return new FileRenameResult(false, fullOld, fullNew, ex.Message);
        }
    }
}
