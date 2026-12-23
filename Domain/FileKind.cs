namespace TinyFileViewer.Domain;

/// <summary>
/// Supported file viewer categories.
/// </summary>
public enum FileKind
{
    Unknown = 0,
    Text = 1,
    Markdown = 2,
    Csv = 3,
    Image = 4,
    Code = 5,
    Xlsx = 6
}
