namespace TinyFileViewer.Domain;

public sealed record HighlightColorPreset(string Name, string Hex);

/// <summary>
/// Curated highlight color presets and hex validation/normalization helpers for pinned files.
/// </summary>
public static class PinnedFileHighlightPalette
{
    public static IReadOnlyList<HighlightColorPreset> Presets { get; } =
    [
        new("Amber", "#F59E0B"),
        new("Emerald", "#10B981"),
        new("Blue", "#3B82F6"),
        new("Rose", "#EF4444"),
        new("Violet", "#8B5CF6"),
        new("Cyan", "#06B6D4"),
        new("Pink", "#EC4899"),
        new("Orange", "#F97316"),
        new("Lime", "#84CC16"),
        new("Teal", "#14B8A6"),
        new("Indigo", "#6366F1"),
        new("Slate", "#64748B")
    ];

    /// <summary>
    /// Validates and normalizes a hex color string (#RGB or #RRGGBB, with or without leading '#')
    /// into canonical uppercase #RRGGBB format. Returns null if empty or invalid.
    /// </summary>
    public static string? NormalizeHex(string? rawHex)
    {
        if (string.IsNullOrWhiteSpace(rawHex)) return null;

        string value = rawHex.Trim();
        if (value.StartsWith('#'))
        {
            value = value[1..];
        }

        if (value.Length == 3 && value.All(Uri.IsHexDigit))
        {
            return $"#{value[0]}{value[0]}{value[1]}{value[1]}{value[2]}{value[2]}".ToUpperInvariant();
        }

        if (value.Length == 6 && value.All(Uri.IsHexDigit))
        {
            return $"#{value}".ToUpperInvariant();
        }

        return null;
    }

    public static string GetDisplayName(string? hex)
    {
        string? normalized = NormalizeHex(hex);
        if (normalized is null) return "None";
        return Presets.FirstOrDefault(p => string.Equals(p.Hex, normalized, StringComparison.OrdinalIgnoreCase))?.Name
            ?? normalized;
    }

    public static IReadOnlyList<HighlightColorPreset> ResolvePalette(
        IReadOnlyList<HighlightColorPreset>? groupPalette,
        IReadOnlyList<HighlightColorPreset>? workspacePalette)
    {
        if (groupPalette is { Count: > 0 })
        {
            return groupPalette;
        }

        if (workspacePalette is { Count: > 0 })
        {
            return workspacePalette;
        }

        return Presets;
    }

    public static List<HighlightColorPreset> NormalizePalette(IEnumerable<HighlightColorPreset>? rawPalette)
    {
        var result = new List<HighlightColorPreset>();
        if (rawPalette is null) return result;

        var seenHexes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in rawPalette)
        {
            string? normalizedHex = NormalizeHex(preset.Hex);
            if (normalizedHex is null || !seenHexes.Add(normalizedHex)) continue;

            string name = string.IsNullOrWhiteSpace(preset.Name) ? normalizedHex : preset.Name.Trim();
            result.Add(new HighlightColorPreset(name, normalizedHex));
        }

        return result;
    }
}
