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
        [".xlsx"] = FileKind.Xlsx,
        [".docx"] = FileKind.Docx,
        [".pdf"] = FileKind.Pdf,
        [".db"] = FileKind.Sqlite,
        [".sqlite"] = FileKind.Sqlite,
        [".sqlite3"] = FileKind.Sqlite,
        [".db3"] = FileKind.Sqlite,
        [".s3db"] = FileKind.Sqlite,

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

        [".json"] = FileKind.Code,
        [".xml"] = FileKind.Code,
        [".xaml"] = FileKind.Code,
        [".csproj"] = FileKind.Code,
        [".props"] = FileKind.Code,
        [".targets"] = FileKind.Code,
        [".config"] = FileKind.Code,
        [".cs"] = FileKind.Code,
        [".py"] = FileKind.Code,
        [".js"] = FileKind.Code,
        [".jsx"] = FileKind.Code,
        [".ts"] = FileKind.Code,
        [".tsx"] = FileKind.Code,
        [".css"] = FileKind.Code,
        [".scss"] = FileKind.Code,
        [".html"] = FileKind.Html,
        [".htm"] = FileKind.Html,
        [".xhtml"] = FileKind.Html,
        [".shtml"] = FileKind.Html,
        [".svg"] = FileKind.Html,
        [".yaml"] = FileKind.Code,
        [".yml"] = FileKind.Code,
        [".ini"] = FileKind.Code,
        [".cfg"] = FileKind.Code,
        [".toml"] = FileKind.Code,
        [".sql"] = FileKind.Code,
        [".ps1"] = FileKind.Code,
        [".sh"] = FileKind.Code,
        [".bash"] = FileKind.Code,
        [".go"] = FileKind.Code,
        [".rs"] = FileKind.Code,
        [".c"] = FileKind.Code,
        [".cpp"] = FileKind.Code,
        [".h"] = FileKind.Code,
        [".hpp"] = FileKind.Code,
        [".java"] = FileKind.Code,
        [".kt"] = FileKind.Code,
        [".rb"] = FileKind.Code,
        [".php"] = FileKind.Code,
        [".lua"] = FileKind.Code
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
