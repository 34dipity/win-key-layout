using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class KeyboardEditorTests
{
    [TestMethod]
    public void APhysicalCopyPreservesTheSourceAndEditsAreReversible()
    {
        var source = new PhysicalKeyboard("Demo", Board.Us, [new(Key.Q, null, 0, 0), new(Key.W, null, 2, 0)]);
        var draft = new KeyboardEditor(source);
        int added = draft.Add();
        Assert.AreEqual(2, added);
        draft.ChangeBoard(Board.Jis);
        draft.Change(added, new(Key.NonConvert, "Thumb", 1, 2, 1.25, 1, 22));
        var copy = draft.Copy("My split");
        Assert.AreEqual("My split", copy.Name);
        Assert.AreEqual(Key.NonConvert, copy.Keys[added].Key);
        Assert.AreEqual(22, copy.Keys[added].Angle);
        Assert.AreEqual(2, source.Keys.Count);
        Assert.AreEqual(Board.Us, source.Board);
        Assert.AreEqual(KeyboardFile.Write(copy), KeyboardFile.Write(KeyboardFile.Read(KeyboardFile.Write(copy))));
        draft.Remove(added);
        Assert.AreEqual(2, draft.Current.Keys.Count);
        draft.Undo();
        Assert.AreEqual(3, draft.Current.Keys.Count);
        draft.ChangeBoard(Board.Us);
        Assert.AreEqual(Key.None, draft.Current.Keys[added].Key);
        Assert.AreEqual("Thumb", draft.Current.Keys[added].Legend);
        draft.Undo();
        Assert.AreEqual(Board.Jis, draft.Current.Board);
        Assert.AreEqual(Key.NonConvert, draft.Current.Keys[added].Key);
    }

    [TestMethod]
    public void InvalidGeometryDoesNotAdvanceHistory()
    {
        var source = new PhysicalKeyboard("Pair", Board.Us, [new(Key.A, null, 0, 0), new(Key.S, null, 1, 0)]);
        var draft = new KeyboardEditor(source);
        Assert.ThrowsExactly<ArgumentException>(() => draft.Change(1, new(Key.S, null, 0.25, 0.15, 1, 1, 35)));
        Assert.ThrowsExactly<ArgumentException>(() => draft.Change(1, new(Key.A, null, 1, 0)));
        Assert.IsFalse(draft.CanUndo);
        Assert.AreSame(source, draft.Current);
        draft.Remove(0);
        Assert.ThrowsExactly<ArgumentException>(() => draft.Remove(0));
        draft.Undo();
        Assert.AreSame(source, draft.Current);
        var invalid = KeyboardFile.Write(source).Replace("\"x\": 1", "\"x\": 0.2", StringComparison.Ordinal);
        Assert.ThrowsExactly<JsonException>(() => KeyboardFile.Read(invalid));
    }

    [TestMethod]
    public void EveryBuiltInKeyboardCanStartACustomDesign()
    {
        foreach (var device in PhysicalCatalog.All)
        {
            var draft = new KeyboardEditor(device);
            var index = draft.Add();
            Assert.AreEqual(device.Keys.Count, index, device.Name);
            draft.Undo();
            Assert.IsFalse(draft.CanUndo);
            Assert.AreSame(device, draft.Current);
        }
    }

    [TestMethod]
    public void RepeatedPhysicalEditsPreserveTheOriginalAndLimitHistory()
    {
        var board = new PhysicalKeyboard("Wide", Board.Us, [new(Key.Q, null, 0, 0), new(Key.W, null, 47, 0)]);
        var editor = new KeyboardEditor(board);
        editor.ChangeBoard(Board.Us);
        editor.Change(0, board.Keys[0]);
        Assert.IsFalse(editor.CanUndo);
        int added = editor.Add();
        Assert.AreEqual(1.25d, editor.Current.Keys[added].Y);
        for (int i = 0; i < 130; i++) editor.Change(added, editor.Current.Keys[added] with { Legend = $"Fn{i}" });
        for (int i = 0; i < 100; i++)
        {
            Assert.IsTrue(editor.CanUndo);
            editor.Undo();
        }
        Assert.IsFalse(editor.CanUndo);
        Assert.AreSame(board, editor.Current);
    }
}
