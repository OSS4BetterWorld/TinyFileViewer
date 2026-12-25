using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using Xunit;

namespace TinyFileViewer.Tests;

public sealed class DualSectionTests
{
    private sealed class FakeTab(string name)
    {
        public string Name { get; } = name;
    }

    [Fact]
    public void HaveSameFileName_MatchesCaseInsensitivelyAcrossDirectories()
    {
        Assert.True(DualSectionAutoCompareService.HaveSameFileName(
            @"C:\v1\config.json",
            @"D:\v2\CONFIG.JSON"));
    }

    [Fact]
    public void HaveSameFileName_ReturnsFalseForDifferentNamesOrEmptyPaths()
    {
        Assert.False(DualSectionAutoCompareService.HaveSameFileName(
            @"C:\v1\a.txt",
            @"C:\v1\b.txt"));
        Assert.False(DualSectionAutoCompareService.HaveSameFileName(null, @"C:\v1\a.txt"));
        Assert.False(DualSectionAutoCompareService.HaveSameFileName(@"C:\v1\a.txt", "   "));
    }

    [Fact]
    public void EvaluateActiveTabMatch_DetectsSameNameDifferentPaths()
    {
        var match = DualSectionAutoCompareService.EvaluateActiveTabMatch(
            @"C:\dirA\app.cs", false,
            @"C:\dirB\APP.CS", false);

        Assert.NotNull(match);
        Assert.Equal("app.cs", match.Value.FileName);
        Assert.False(match.Value.IsSameFullPath);
    }

    [Fact]
    public void EvaluateActiveTabMatch_MarksSameFullPath()
    {
        var match = DualSectionAutoCompareService.EvaluateActiveTabMatch(
            @"C:\dirA\app.cs", false,
            @"C:\dirA\app.cs", false);

        Assert.NotNull(match);
        Assert.True(match.Value.IsSameFullPath);
    }

    [Fact]
    public void EvaluateActiveTabMatch_IgnoresCompareTabs()
    {
        var match = DualSectionAutoCompareService.EvaluateActiveTabMatch(
            @"C:\dirA\app.cs", true,
            @"C:\dirB\app.cs", false);

        Assert.Null(match);
    }

    [Fact]
    public void FormatTextDiffSummary_FormatsIdenticalAndChanges()
    {
        var match = new SectionCompareMatch(@"C:\a\f.txt", @"C:\b\f.txt", "f.txt", false);

        var identical = new TextDiffResult([], [], 0, 0, 0, 10);
        Assert.Contains("Identical", DualSectionAutoCompareService.FormatTextDiffSummary(match, identical));

        var hunk = new DiffHunk(0, 0, 2, 1, 1, 1);
        var changed = new TextDiffResult([], [hunk], 1, 1, 1, 5);
        string text = DualSectionAutoCompareService.FormatTextDiffSummary(match, changed);
        Assert.Contains("+1 added", text);
        Assert.Contains("-1 removed", text);
        Assert.Contains("~1 modified", text);
        Assert.Contains("1 hunk(s)", text);
    }

    [Fact]
    public void DualSectionTabStore_EnableDualMode_SplitsNeighborTabIntoSecondary()
    {
        var store = new DualSectionTabStore<FakeTab>();
        var t1 = new FakeTab("a.txt");
        var t2 = new FakeTab("b.txt");
        var t3 = new FakeTab("c.txt");

        store.AddTab(SectionId.Primary, t1, activate: true);
        store.AddTab(SectionId.Primary, t2, activate: true);
        store.AddTab(SectionId.Primary, t3, activate: false);

        store.EnableDualMode();

        Assert.True(store.IsDualMode);
        Assert.Equal(2, store.PrimaryTabs.Count);
        Assert.Single(store.SecondaryTabs);
        Assert.Same(t3, store.SecondaryActiveTab);
        Assert.Same(t2, store.PrimaryActiveTab);
        Assert.Equal(SectionId.Primary, store.FocusedSection);
    }

    [Fact]
    public void DualSectionTabStore_SupportsMultipleTabsPerSectionAndMove()
    {
        var store = new DualSectionTabStore<FakeTab>();
        store.EnableDualMode();

        var p1 = new FakeTab("p1.txt");
        var p2 = new FakeTab("p2.txt");
        var s1 = new FakeTab("s1.txt");
        var s2 = new FakeTab("s2.txt");

        store.AddTab(SectionId.Primary, p1);
        store.AddTab(SectionId.Primary, p2);
        store.AddTab(SectionId.Secondary, s1);
        store.AddTab(SectionId.Secondary, s2);

        Assert.Equal(2, store.PrimaryTabs.Count);
        Assert.Equal(2, store.SecondaryTabs.Count);

        bool moved = store.MoveTab(p2, SectionId.Secondary);
        Assert.True(moved);
        Assert.Single(store.PrimaryTabs);
        Assert.Equal(3, store.SecondaryTabs.Count);
        Assert.Same(p1, store.PrimaryActiveTab);
        Assert.Same(p2, store.SecondaryActiveTab);
        Assert.Equal(SectionId.Secondary, store.FocusedSection);
    }

    [Fact]
    public void DualSectionTabStore_DisableDualMode_MergesAllTabsWithoutDataLoss()
    {
        var store = new DualSectionTabStore<FakeTab>();
        store.EnableDualMode();

        var p1 = new FakeTab("p1.txt");
        var s1 = new FakeTab("s1.txt");
        store.AddTab(SectionId.Primary, p1);
        store.AddTab(SectionId.Secondary, s1);
        store.FocusedSection = SectionId.Secondary;

        store.DisableDualMode();

        Assert.False(store.IsDualMode);
        Assert.Equal(2, store.PrimaryTabs.Count);
        Assert.Empty(store.SecondaryTabs);
        Assert.Same(s1, store.PrimaryActiveTab);
    }

    [Fact]
    public void DualSectionTabStore_ToggleOrientation_SwitchesHorizontalAndVertical()
    {
        var store = new DualSectionTabStore<FakeTab>();
        Assert.Equal(SectionOrientation.Horizontal, store.Orientation);
        Assert.Equal(SectionOrientation.Vertical, store.ToggleOrientation());
        Assert.Equal(SectionOrientation.Horizontal, store.ToggleOrientation());
    }

    [Fact]
    public void DualSectionTabStore_RemoveTab_UpdatesActiveTabInCorrectSection()
    {
        var store = new DualSectionTabStore<FakeTab>();
        store.EnableDualMode();

        var s1 = new FakeTab("s1.txt");
        var s2 = new FakeTab("s2.txt");
        store.AddTab(SectionId.Secondary, s1);
        store.AddTab(SectionId.Secondary, s2);

        bool removed = store.RemoveTab(s2, out var section, out var nextActive);
        Assert.True(removed);
        Assert.Equal(SectionId.Secondary, section);
        Assert.Same(s1, nextActive);
        Assert.Same(s1, store.SecondaryActiveTab);
    }
}
