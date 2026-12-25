namespace TinyFileViewer.Domain;

/// <summary>
/// Represents a synchronized cursor position across text tabs.
/// In View Mode, LineIndex is the 0-based document line index and ColumnIndex is 0.
/// In Edit Mode, LineIndex, ColumnIndex, and CaretIndex reflect the editor caret position.
/// </summary>
public readonly record struct TextCursorPosition(
    int LineIndex,
    int ColumnIndex,
    int CaretIndex,
    bool FromEditMode);
