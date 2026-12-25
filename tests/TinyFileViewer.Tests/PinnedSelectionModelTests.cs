using TinyFileViewer.Application.Services;

namespace TinyFileViewer.Tests;

public class PinnedSelectionModelTests
{
    private static readonly string[] SampleFiles =
    [
        @"C:\docs\a.txt",
        @"C:\docs\b.md",
        @"C:\docs\c.csv",
        @"C:\docs\d.json",
        @"C:\docs\e.html"
    ];

    [Fact]
    public void PlainClick_SelectsSingleItemAndSetsAnchor()
    {
        var model = new PinnedSelectionModel();

        model.SelectClick(SampleFiles, SampleFiles[1], isShiftHeld: false, isCtrlHeld: false);
        Assert.Equal([SampleFiles[1]], model.GetOrderedSelection(SampleFiles));
        Assert.Equal(SampleFiles[1], model.AnchorPath);

        model.SelectClick(SampleFiles, SampleFiles[3], isShiftHeld: false, isCtrlHeld: false);
        Assert.Equal([SampleFiles[3]], model.GetOrderedSelection(SampleFiles));
        Assert.Equal(SampleFiles[3], model.AnchorPath);
    }

    [Fact]
    public void CtrlClick_TogglesSelectionWithoutClearingOthers()
    {
        var model = new PinnedSelectionModel();

        model.SelectClick(SampleFiles, SampleFiles[0], isShiftHeld: false, isCtrlHeld: false);
        model.SelectClick(SampleFiles, SampleFiles[2], isShiftHeld: false, isCtrlHeld: true);

        Assert.Equal([SampleFiles[0], SampleFiles[2]], model.GetOrderedSelection(SampleFiles));
        Assert.Equal(SampleFiles[2], model.AnchorPath);

        // Toggle off item 0
        model.SelectClick(SampleFiles, SampleFiles[0], isShiftHeld: false, isCtrlHeld: true);
        Assert.Equal([SampleFiles[2]], model.GetOrderedSelection(SampleFiles));
    }

    [Fact]
    public void ShiftClick_SelectsContiguousRangeFromAnchorInEitherDirection()
    {
        var model = new PinnedSelectionModel();

        model.SelectClick(SampleFiles, SampleFiles[1], isShiftHeld: false, isCtrlHeld: false);
        model.SelectClick(SampleFiles, SampleFiles[4], isShiftHeld: true, isCtrlHeld: false);

        Assert.Equal(
            [SampleFiles[1], SampleFiles[2], SampleFiles[3], SampleFiles[4]],
            model.GetOrderedSelection(SampleFiles));
        Assert.Equal(SampleFiles[1], model.AnchorPath);

        // Shift+Click above anchor replaces range from same anchor
        model.SelectClick(SampleFiles, SampleFiles[0], isShiftHeld: true, isCtrlHeld: false);
        Assert.Equal([SampleFiles[0], SampleFiles[1]], model.GetOrderedSelection(SampleFiles));
        Assert.Equal(SampleFiles[1], model.AnchorPath);
    }

    [Fact]
    public void CtrlShiftClick_AddsRangeToExistingSelection()
    {
        var model = new PinnedSelectionModel();

        model.SelectClick(SampleFiles, SampleFiles[0], isShiftHeld: false, isCtrlHeld: false);
        model.SelectClick(SampleFiles, SampleFiles[2], isShiftHeld: false, isCtrlHeld: true);
        model.SelectClick(SampleFiles, SampleFiles[4], isShiftHeld: true, isCtrlHeld: true);

        Assert.Equal(
            [SampleFiles[0], SampleFiles[2], SampleFiles[3], SampleFiles[4]],
            model.GetOrderedSelection(SampleFiles));
    }

    [Fact]
    public void ApplyMarqueeSelection_SupportsReplaceShiftUnionAndCtrlToggle()
    {
        var model = new PinnedSelectionModel();
        model.SelectClick(SampleFiles, SampleFiles[0], isShiftHeld: false, isCtrlHeld: false);

        // Plain marquee replaces selection
        var baseline = model.SnapshotSelection();
        model.ApplyMarqueeSelection([SampleFiles[1], SampleFiles[2]], baseline, isCtrlHeld: false, isShiftHeld: false);
        Assert.Equal([SampleFiles[1], SampleFiles[2]], model.GetOrderedSelection(SampleFiles));

        // Shift+Marquee unions with baseline
        baseline = model.SnapshotSelection();
        model.ApplyMarqueeSelection([SampleFiles[3]], baseline, isCtrlHeld: false, isShiftHeld: true);
        Assert.Equal([SampleFiles[1], SampleFiles[2], SampleFiles[3]], model.GetOrderedSelection(SampleFiles));

        // Ctrl+Marquee toggles hits against baseline
        baseline = model.SnapshotSelection();
        model.ApplyMarqueeSelection([SampleFiles[2], SampleFiles[4]], baseline, isCtrlHeld: true, isShiftHeld: false);
        Assert.Equal([SampleFiles[1], SampleFiles[3], SampleFiles[4]], model.GetOrderedSelection(SampleFiles));
    }

    [Fact]
    public void PruneTo_RemovesMissingItemsAndResetsStaleAnchor()
    {
        var model = new PinnedSelectionModel();
        model.SelectClick(SampleFiles, SampleFiles[1], isShiftHeld: false, isCtrlHeld: false);
        model.SelectClick(SampleFiles, SampleFiles[2], isShiftHeld: false, isCtrlHeld: true);

        model.PruneTo([SampleFiles[0], SampleFiles[1]]);
        Assert.Equal([SampleFiles[1]], model.GetOrderedSelection(SampleFiles));
        Assert.Null(model.AnchorPath);
    }
}
