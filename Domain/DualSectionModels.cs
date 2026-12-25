namespace TinyFileViewer.Domain;

/// <summary>
/// Split layout direction for Dual Section View.
/// </summary>
public enum SectionOrientation
{
    /// <summary>Left and Right panes separated by a vertical splitter.</summary>
    Horizontal = 0,

    /// <summary>Top and Bottom panes separated by a horizontal splitter.</summary>
    Vertical = 1
}

/// <summary>
/// Identifier for one of the two document sections.
/// </summary>
public enum SectionId
{
    Primary = 0,
    Secondary = 1
}

/// <summary>
/// Describes an active-tab filename match between Primary and Secondary sections.
/// </summary>
public readonly record struct SectionCompareMatch(
    string LeftPath,
    string RightPath,
    string FileName,
    bool IsSameFullPath);
