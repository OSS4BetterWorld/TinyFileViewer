using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public class TextSyncCoordinatorTests
{
    [Fact]
    public void TryBroadcast_WhenDisabled_DoesNotInvokeTargetsOrStorePosition()
    {
        var coordinator = new TextSyncCoordinator { IsEnabled = false };
        var pos = new TextCursorPosition(3, 5, 25, FromEditMode: true);
        var called = new List<string>();

        bool broadcasted = coordinator.TryBroadcast("tabA", pos, ["tabA", "tabB"], (target, _) => called.Add(target));

        Assert.False(broadcasted);
        Assert.Empty(called);
        Assert.Null(coordinator.LastPosition);
    }

    [Fact]
    public void TryBroadcast_WhenEnabled_UpdatesOtherTargetsAndSkipsSource()
    {
        var coordinator = new TextSyncCoordinator { IsEnabled = true };
        var pos = new TextCursorPosition(4, 2, 30, FromEditMode: true);
        var received = new List<(string Target, TextCursorPosition Position)>();

        bool broadcasted = coordinator.TryBroadcast(
            "tabA",
            pos,
            ["tabA", "tabB", "tabC"],
            (target, p) => received.Add((target, p)));

        Assert.True(broadcasted);
        Assert.Equal(pos, coordinator.LastPosition);
        Assert.Equal(2, received.Count);
        Assert.All(received, r => Assert.Equal(pos, r.Position));
        Assert.Equal(["tabB", "tabC"], received.Select(r => r.Target));
    }

    [Fact]
    public void TryBroadcast_IgnoresReentrantCalls()
    {
        var coordinator = new TextSyncCoordinator { IsEnabled = true };
        var initialPos = new TextCursorPosition(2, 0, 0, FromEditMode: false);
        var nestedPos = new TextCursorPosition(9, 4, 80, FromEditMode: true);
        bool nestedBroadcasted = true;
        int totalApplies = 0;

        bool outerBroadcasted = coordinator.TryBroadcast(
            "tabA",
            initialPos,
            ["tabA", "tabB"],
            (target, p) =>
            {
                totalApplies++;
                nestedBroadcasted = coordinator.TryBroadcast(target, nestedPos, ["tabA", "tabB"], (_, _) => totalApplies++);
            });

        Assert.True(outerBroadcasted);
        Assert.False(nestedBroadcasted);
        Assert.Equal(1, totalApplies);
        Assert.Equal(initialPos, coordinator.LastPosition);
    }

    [Theory]
    [InlineData(0, 5, -1)]
    [InlineData(10, -2, 0)]
    [InlineData(10, 4, 4)]
    [InlineData(10, 25, 9)]
    public void ComputeTargetLineIndex_ClampsToValidBounds(int targetLineCount, int sourceLineIndex, int expected)
    {
        Assert.Equal(expected, TextSyncCoordinator.ComputeTargetLineIndex(targetLineCount, sourceLineIndex));
    }

    [Fact]
    public void ComputeTargetCaretIndex_EmptyText_ReturnsZero()
    {
        Assert.Equal(0, TextSyncCoordinator.ComputeTargetCaretIndex(string.Empty, 3, 5));
    }

    [Fact]
    public void ComputeTargetCaretIndex_LfLines_MapsAndClampsLineAndColumn()
    {
        const string text = "abc\ndefgh\nij";

        // Line 0, col 2 -> 'c'
        Assert.Equal(2, TextSyncCoordinator.ComputeTargetCaretIndex(text, 0, 2));
        // Line 0, col 99 -> clamped to end of line 0 (index 3)
        Assert.Equal(3, TextSyncCoordinator.ComputeTargetCaretIndex(text, 0, 99));
        // Line 1, col 3 -> 'g' (start=4 + 3)
        Assert.Equal(7, TextSyncCoordinator.ComputeTargetCaretIndex(text, 1, 3));
        // Line 99, col 1 -> clamped to last line (start=10 + 1)
        Assert.Equal(11, TextSyncCoordinator.ComputeTargetCaretIndex(text, 99, 1));
    }

    [Fact]
    public void ComputeTargetCaretIndex_CrlfLines_ExcludesCarriageReturnFromLineLength()
    {
        const string text = "ab\r\ncdef\r\ng";

        // Line 0 end is index 2 (before \r)
        Assert.Equal(2, TextSyncCoordinator.ComputeTargetCaretIndex(text, 0, 10));
        // Line 1 starts at index 4, col 2 -> 'e' (index 6)
        Assert.Equal(6, TextSyncCoordinator.ComputeTargetCaretIndex(text, 1, 2));
        // Line 1 end is index 8 (before \r)
        Assert.Equal(8, TextSyncCoordinator.ComputeTargetCaretIndex(text, 1, 20));
        // Line 2 starts at index 10, col 5 -> clamped to index 11
        Assert.Equal(11, TextSyncCoordinator.ComputeTargetCaretIndex(text, 2, 5));
    }

    [Fact]
    public void OpenFileRequestEventArgs_DefaultsActivateTabToTrue()
    {
        var defaultArgs = new TinyFileViewer.Presentation.Controls.OpenFileRequestEventArgs("C:\\test.txt");
        var backgroundArgs = new TinyFileViewer.Presentation.Controls.OpenFileRequestEventArgs("C:\\test.txt", activateTab: false);

        Assert.Equal("C:\\test.txt", defaultArgs.FilePath);
        Assert.True(defaultArgs.ActivateTab);
        Assert.False(backgroundArgs.ActivateTab);
    }
}
