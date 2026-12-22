using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public class ImageEditHistoryTests
{
    [Fact]
    public void PushUndoRedoAndDirtyState_WorkCorrectly()
    {
        var history = new ImageEditHistory(maxEntries: 5);
        var orig = RawImageBuffer.CreateSolid(2, 2, ImageColor.Black);
        var red = RawImageBuffer.CreateSolid(2, 2, new ImageColor(255, 0, 0, 255));
        var blue = RawImageBuffer.CreateSolid(2, 2, new ImageColor(0, 0, 255, 255));

        history.Initialize(orig);
        Assert.False(history.IsDirty);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);

        history.Push(red, "Red");
        Assert.True(history.IsDirty);
        Assert.True(history.CanUndo);
        Assert.Equal(new ImageColor(255, 0, 0, 255), history.Current.GetPixel(0, 0));

        history.Push(blue, "Blue");
        Assert.Equal(2, history.UndoCount);

        var undo1 = history.Undo();
        Assert.NotNull(undo1);
        Assert.Equal(new ImageColor(255, 0, 0, 255), undo1!.GetPixel(0, 0));
        Assert.True(history.CanRedo);

        var undo2 = history.Undo();
        Assert.NotNull(undo2);
        Assert.False(history.IsDirty); // back at saved revision!

        var redo1 = history.Redo();
        Assert.NotNull(redo1);
        Assert.True(history.IsDirty);

        // New push after undo truncates old redo branch
        var green = RawImageBuffer.CreateSolid(2, 2, new ImageColor(0, 255, 0, 255));
        history.Push(green, "Green");
        Assert.False(history.CanRedo);
        Assert.Equal(["Red", "Green"], history.AppliedOperations);

        history.MarkSaved();
        Assert.False(history.IsDirty);
    }

    [Fact]
    public void BoundedCapacity_EvictsOldestSnapshots()
    {
        var history = new ImageEditHistory(maxEntries: 3);
        history.Initialize(RawImageBuffer.CreateSolid(1, 1, ImageColor.Black));

        for (int i = 1; i <= 5; i++)
        {
            history.Push(RawImageBuffer.CreateSolid(1, 1, new ImageColor((byte)(i * 40), 0, 0, 255)), $"Step {i}");
        }

        Assert.Equal(2, history.UndoCount); // 3 snapshots total => 2 undo steps
        Assert.Equal(200, history.Current.GetPixel(0, 0).R);
    }
}
