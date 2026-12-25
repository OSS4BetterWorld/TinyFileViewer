using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Manages per-section tab collections, active tabs, focus, and cross-section moves
/// for Dual Section View. Completely independent of WPF for straightforward unit testing.
/// </summary>
public sealed class DualSectionTabStore<TTab> where TTab : class
{
    public List<TTab> PrimaryTabs { get; } = [];
    public List<TTab> SecondaryTabs { get; } = [];

    public TTab? PrimaryActiveTab { get; set; }
    public TTab? SecondaryActiveTab { get; set; }

    public bool IsDualMode { get; private set; }
    public SectionOrientation Orientation { get; set; } = SectionOrientation.Horizontal;
    public SectionId FocusedSection { get; set; } = SectionId.Primary;

    public List<TTab> GetTabs(SectionId section) =>
        section == SectionId.Primary ? PrimaryTabs : SecondaryTabs;

    public TTab? GetActiveTab(SectionId section) =>
        section == SectionId.Primary ? PrimaryActiveTab : SecondaryActiveTab;

    public void SetActiveTab(SectionId section, TTab? tab)
    {
        if (section == SectionId.Primary)
        {
            PrimaryActiveTab = tab;
        }
        else
        {
            SecondaryActiveTab = tab;
        }
    }

    public SectionId? FindSectionOf(TTab tab)
    {
        if (PrimaryTabs.Contains(tab)) return SectionId.Primary;
        if (SecondaryTabs.Contains(tab)) return SectionId.Secondary;
        return null;
    }

    public IEnumerable<TTab> AllTabs => PrimaryTabs.Concat(SecondaryTabs);

    public int TotalCount => PrimaryTabs.Count + SecondaryTabs.Count;

    public void AddTab(SectionId section, TTab tab, bool activate = true)
    {
        var list = GetTabs(section);
        if (!list.Contains(tab))
        {
            list.Add(tab);
        }

        if (activate)
        {
            SetActiveTab(section, tab);
            FocusedSection = section;
        }
    }

    public bool RemoveTab(TTab tab, out SectionId section, out TTab? nextActive)
    {
        nextActive = null;
        if (PrimaryTabs.Remove(tab))
        {
            section = SectionId.Primary;
            if (ReferenceEquals(PrimaryActiveTab, tab))
            {
                PrimaryActiveTab = PrimaryTabs.Count > 0 ? PrimaryTabs[^1] : null;
            }
            nextActive = PrimaryActiveTab;
            return true;
        }

        if (SecondaryTabs.Remove(tab))
        {
            section = SectionId.Secondary;
            if (ReferenceEquals(SecondaryActiveTab, tab))
            {
                SecondaryActiveTab = SecondaryTabs.Count > 0 ? SecondaryTabs[^1] : null;
            }
            nextActive = SecondaryActiveTab;
            return true;
        }

        section = SectionId.Primary;
        return false;
    }

    public bool MoveTab(TTab tab, SectionId targetSection)
    {
        var sourceSection = FindSectionOf(tab);
        if (sourceSection is null || sourceSection == targetSection)
        {
            return false;
        }

        var sourceList = GetTabs(sourceSection.Value);
        int idx = sourceList.IndexOf(tab);
        if (idx < 0) return false;

        sourceList.RemoveAt(idx);
        if (ReferenceEquals(GetActiveTab(sourceSection.Value), tab))
        {
            TTab? replacement = sourceList.Count > 0
                ? sourceList[Math.Min(idx, sourceList.Count - 1)]
                : null;
            SetActiveTab(sourceSection.Value, replacement);
        }

        var targetList = GetTabs(targetSection);
        targetList.Add(tab);
        SetActiveTab(targetSection, tab);
        FocusedSection = targetSection;
        return true;
    }

    public void EnableDualMode()
    {
        if (IsDualMode) return;
        IsDualMode = true;

        // If Primary has 2+ tabs and Secondary is empty, automatically move the last non-active tab
        // (or the active tab's neighbor) so the user immediately sees two panes populated.
        if (SecondaryTabs.Count == 0 && PrimaryTabs.Count >= 2)
        {
            TTab? tabToMove = PrimaryTabs.LastOrDefault(t => !ReferenceEquals(t, PrimaryActiveTab));
            if (tabToMove is not null)
            {
                MoveTab(tabToMove, SectionId.Secondary);
                FocusedSection = SectionId.Primary;
            }
        }
    }

    public void DisableDualMode()
    {
        if (!IsDualMode) return;
        IsDualMode = false;

        // Merge Secondary tabs back into Primary without closing any document.
        TTab? preferredActive = FocusedSection == SectionId.Secondary && SecondaryActiveTab is not null
            ? SecondaryActiveTab
            : PrimaryActiveTab ?? SecondaryActiveTab;

        foreach (var tab in SecondaryTabs.ToList())
        {
            if (!PrimaryTabs.Contains(tab))
            {
                PrimaryTabs.Add(tab);
            }
        }

        SecondaryTabs.Clear();
        SecondaryActiveTab = null;
        PrimaryActiveTab = preferredActive;
        FocusedSection = SectionId.Primary;
    }

    public SectionOrientation ToggleOrientation()
    {
        Orientation = Orientation == SectionOrientation.Horizontal
            ? SectionOrientation.Vertical
            : SectionOrientation.Horizontal;
        return Orientation;
    }

    public void ClearAll()
    {
        PrimaryTabs.Clear();
        SecondaryTabs.Clear();
        PrimaryActiveTab = null;
        SecondaryActiveTab = null;
        FocusedSection = SectionId.Primary;
    }
}
