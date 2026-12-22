using System.IO;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Table-driven file type detector mapping extensions to viewer strategies.
/// </summary>
public sealed class FileTypeDetector : IFileTypeDetector
{
    private static readonly Dictionary<string, FileKind> ExtensionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".md"] = FileKind.Markdown,
        [".markdown"] = FileKind.Markdown,
        [".mdown"] = FileKind.Markdown,

        [".csv"] = FileKind.Csv,
        [".tsv"] = FileKind.Csv,

        [".png"] = FileKind.Image,
        [".jpg"] = FileKind.Image,
        [".jpeg"] = FileKind.Image,
        [".bmp"] = FileKind.Image,
        [".gif"] = FileKind.Image,
        [".webp"] = FileKind.Image,
        [".tif"] = FileKind.Image,
        [".tiff"] = FileKind.Image,
        [".ico"] = FileKind.Image,

        [".txt"] = FileKind.Text,
        [".log"] = FileKind.Text,
        [".json"] = FileKind.Text,
        [".xml"] = FileKind.Text,
        [".xaml"] = FileKind.Text,
        [".cs"] = FileKind.Text,
        [".py"] = FileKind.Text,
        [".js"] = FileKind.Text,
        [".ts"] = FileKind.Text,
        [".css"] = FileKind.Text,
        [".html"] = FileKind.Text,
        [".htm"] = FileKind.Text,
        [".yaml"] = FileKind.Text,
        [".yml"] = FileKind.Text,
        [".ini"] = FileKind.Text,
        [".cfg"] = FileKind.Text,
        [".sql"] = FileKind.Text,
        [".ps1"] = FileKind.Text,
        [".sh"] = FileKind.Text
    };

    public FileKind Detect(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return FileKind.Unknown;
        }

        string ext = Path.GetExtension(filePath);
        if (ExtensionMap.TryGetValue(ext, out var kind))
        {
            return kind;
        }

        return FileKind.Text;
    }
}
