namespace KeyLayout.Tests;

[TestClass]
public sealed class EditingPropertyTests
{
    private sealed record Snapshot(string Name, int Window, string A, string B, string? ShiftA, string? ShiftB, string Pair)
    {
        public Dictionary<Gesture, string> Bindings()
        {
            var map = new Dictionary<Gesture, string>
            {
                [new(Key.A)] = A,
                [new(Key.B)] = B,
                [new(Key.A, Key.B)] = Pair,
                [Gesture.Sequence(Key.C, Key.B, Key.A)] = "word"
            };
            if (ShiftA != null) map.Add(Gesture.Shift(Key.A), ShiftA);
            if (ShiftB != null) map.Add(Gesture.Shift(Key.B), ShiftB);
            return map;
        }
    }

    [TestMethod]
    public void GeneratedEditsAndHistoryBranchesMatchAnIndependentSnapshotStack()
    {
        var original = new Snapshot("Copy", 60, "a", "b", "!", null, "x");
        var initial = new Layout(original.Name, Script.Text, original.Window, original.Bindings());
        for (int seed = 0; seed < 24; seed++)
        {
            var random = new Random(seed);
            var editor = new Editor(initial);
            var past = new LinkedList<Snapshot>();
            var future = new Stack<Snapshot>();
            var current = original;
            void Push(Snapshot next)
            {
                future.Clear();
                past.AddLast(current);
                if (past.Count > 100) past.Remove(past.First!.Next!);
                current = next;
            }
            for (int step = 0; step < 320; step++)
            {
                string value = ((char)('a' + random.Next(26))).ToString();
                switch (random.Next(14))
                {
                    case 0:
                        editor.Undo();
                        if (past.Last != null)
                        {
                            future.Push(current);
                            current = past.Last.Value;
                            past.RemoveLast();
                        }
                        break;
                    case 1:
                        editor.Redo();
                        if (future.TryPop(out var next))
                        {
                            past.AddLast(current);
                            current = next;
                        }
                        break;
                    case 2:
                        editor.Swap(Key.A, Key.B);
                        Push(current with { A = current.B, B = current.A, ShiftA = current.ShiftB, ShiftB = current.ShiftA });
                        break;
                    case 3:
                        editor.Set(Gesture.Shift(Key.A), value);
                        Push(current with { ShiftA = value });
                        break;
                    case 4:
                        editor.Remove(Gesture.Shift(Key.B));
                        if (current.ShiftB != null) Push(current with { ShiftB = null });
                        break;
                    case 5:
                        editor.Set(new(Key.B, Key.A), value);
                        Push(current with { Pair = value });
                        break;
                    case 6:
                        editor.Rename("Copy " + value);
                        Push(current with { Name = "Copy " + value });
                        break;
                    case 7:
                        int window = random.Next(1, 501);
                        editor.ChangeWindow(window);
                        Push(current with { Window = window });
                        break;
                    case 8: Assert.Throws<ArgumentException>(() => editor.Remove(new(Key.A))); break;
                    case 9: Assert.Throws<ArgumentException>(() => editor.Set(new(Key.C), value)); break;
                    case 10: Assert.Throws<ArgumentException>(() => editor.ChangeWindow(501)); break;
                    case 11: Assert.Throws<ArgumentException>(() => editor.Swap(Key.A, Key.C)); break;
                    default:
                        editor.Set(new(Key.A), value);
                        Push(current with { A = value });
                        break;
                }
                string context = $"Seed {seed}, step {step}.";
                Assert.AreEqual(past.Count != 0, editor.CanUndo, context);
                Assert.AreEqual(future.Count != 0, editor.CanRedo, context);
                Assert.AreEqual(current != original, editor.Dirty, context);
                Assert.AreEqual(current.Name, editor.Current.Name, context);
                Assert.AreEqual(current.Window, editor.Current.WindowMs, context);
                CheckBindings(current, editor, context);
            }
            while (past.Count != 0)
            {
                editor.Undo();
                past.RemoveLast();
            }
            Assert.IsFalse(editor.CanUndo);
            Assert.AreSame(initial, editor.Current);
            Assert.IsFalse(editor.Dirty);
        }
    }

    private static void CheckBindings(Snapshot expected, Editor editor, string context)
    {
        var bindings = expected.Bindings();
        Assert.AreEqual(bindings.Count, editor.Current.Bindings.Count, context);
        foreach (var pair in bindings) Assert.AreEqual(pair.Value, editor.Current.Bindings[pair.Key], context);
        int count = 0;
        foreach (var key in editor.Original.Bindings.Keys.Union(bindings.Keys))
        {
            if (editor.Original.Bindings.GetValueOrDefault(key) != bindings.GetValueOrDefault(key)) count++;
        }
        var changes = editor.Changes;
        Assert.HasCount(count, changes, context);
        foreach (var change in changes)
        {
            Assert.AreNotEqual(change.Before, change.After, context);
            Assert.AreEqual(editor.Original.Bindings.GetValueOrDefault(change.Gesture), change.Before, context);
            Assert.AreEqual(bindings.GetValueOrDefault(change.Gesture), change.After, context);
        }
        Assert.AreEqual(expected.A != "a" || expected.B != "b" ? 1 : 0, editor.ImpactedPairs.Count, context);
    }

    [TestMethod]
    public void SwappingTwiceRestoresEveryBuiltInLayoutIncludingShiftOverrides()
    {
        foreach (var layout in Presets.All)
        {
            var keys = layout.Bindings.Keys.Where(g => g.Kind == GestureKind.Standard && !g.IsPair
                && g.First is not (Key.NonConvert or Key.Convert or Key.Space)).Select(g => g.First).Order().ToArray();
            if (keys.Length < 2) continue;
            var editor = new Editor(layout);
            var first = keys[0];
            var second = keys[^1];
            editor.Swap(first, second);
            Assert.AreEqual(layout.Output(new(second)), editor.Current.Output(new(first)), layout.Name);
            Assert.AreEqual(layout.Output(Gesture.Shift(second)), editor.Current.Output(Gesture.Shift(first)), layout.Name);
            editor.Swap(first, second);
            Assert.IsFalse(editor.Dirty, layout.Name);
            Assert.AreEqual(LayoutFile.Write(layout), LayoutFile.Write(editor.Current));
        }
    }
}
