using System.Text.Json;

namespace KeyLayout.Tests;

[TestClass]
public sealed class JapaneseCatalogTests
{
    private static Layout Find(string name) => CatalogSearch.Filter(LogicalCatalog.All, name).First().Layout;

    [TestMethod]
    public void JapaneseEntriesCoverShiftChordsAndOrderedStrokes()
    {
        Assert.IsTrue(LogicalCatalog.All.Count(e => e.Category == "日本語") >= 20);
        Assert.AreEqual("た", Find("JISかな").Bindings[new(Key.Q)]);
        Assert.AreEqual("ぃ", Find("JISかな").Bindings[Gesture.Shift(Key.E)]);
        Assert.AreEqual("ほ", Find("新JIS配列").Bindings[Gesture.Shift(Key.E)]);
        Assert.AreEqual("ほ", Find("月2-263").Bindings[Gesture.Sequence(Key.D, Key.E)]);
        Assert.AreEqual("ほ", Find("月2-263").Bindings[Gesture.Sequence(Key.K, Key.E)]);
        Assert.AreEqual("ひ", Find("花配列").Bindings[Gesture.Sequence(Key.K, Key.Q)]);
        Assert.AreEqual("ろ", Find("下駄配列").Bindings[new(Key.K, Key.A)]);
        Assert.AreEqual("あ", Find("NICOLA Space 変換").Bindings[new(Key.Space, Key.S)]);
        Assert.AreEqual("っ", Find("AZIK").Bindings[new(Key.Semicolon)]);
        Assert.AreEqual("かん", Find("AZIK").Bindings[Gesture.Sequence(Key.K, Key.Z)]);
        Assert.AreEqual("きゃ", Find("AZIK").Bindings[Gesture.Sequence(Key.K, Key.Y, Key.A)]);
        Assert.AreEqual("kann", Symbols.ImeKeys("かん"));
        Assert.IsNull(Symbols.ImeKeys("{BS}"));
    }

    [TestMethod]
    public void EveryJapaneseLayoutCoversBasicHiragana()
    {
        var entries = LogicalCatalog.All.Where(item => item.Category == "日本語").ToArray();
        Assert.IsTrue(entries.Length >= 52);
        foreach (var item in entries)
        {
            var values = item.Layout.Bindings.Values.ToHashSet();
            foreach (char kana in "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん")
            {
                Assert.Contains(kana.ToString(), values, item.Name);
            }
        }
    }

    [TestMethod]
    public void RegionalAndResearchLayoutsKeepTheirDistinctGestures()
    {
        Assert.AreEqual("を", Find("AZIK").Bindings[Gesture.Sequence(Key.W, Key.O)]);
        Assert.AreEqual("うぉ", Find("AZIK").Bindings[Gesture.Sequence(Key.W, Key.S, Key.O)]);
        Assert.AreEqual("ん", Find("SKY かな").Bindings[Gesture.Sequence(Key.A, Key.A)]);
        var sala = Find("さら配列");
        Assert.AreEqual(" ", sala.Bindings[new(Key.O)]);
        Assert.AreEqual("わ", sala.Bindings[new(Key.Space, Key.O)]);
        Assert.AreEqual("べ", sala.Bindings[new(Key.NonConvert, Key.O)]);
        Assert.AreEqual("ぼ", Find("Perky").Bindings[new(Key.A, Key.U)]);
        Assert.AreEqual("ぬ", Find("日和下駄").Bindings[new(Key.A, Key.Semicolon)]);
        Assert.AreEqual("じゅう", Find("黒塗り下駄").Bindings[new(Key.W, Key.I)]);
        Assert.AreEqual("か", Find("JLOD").Bindings[Gesture.Sequence(Key.I, Key.A)]);
        Assert.AreEqual("か", Find("チーズタイピング").Bindings[Gesture.Sequence(Key.K, Key.A)]);
        Assert.AreEqual("か", Find("きゅうり改").Bindings[Gesture.Sequence(Key.D, Key.H)]);
        Assert.AreEqual("わ", Find("phoenixかな").Bindings[Gesture.Sequence(Key.Q, Key.K)]);
        Assert.AreEqual("ほ", Find("新JIS ろ").Bindings[Gesture.Sequence(Key.Ro, Key.E)]);
    }

    [TestMethod]
    public void JapanesePositionsUseThePhysicalKeyCodes()
    {
        var dvorak = Find("DvorakJP");
        Assert.IsTrue(dvorak.Bindings.Count > 900);
        Assert.AreEqual("かん", dvorak.Bindings[Gesture.Sequence(Key.I, Key.Z)]);
        Assert.AreEqual("こう", dvorak.Bindings[Gesture.Sequence(Key.V, Key.W)]);
        Assert.AreEqual("ほ", Find("QWERTY ローマ字").Bindings[Gesture.Sequence(Key.H, Key.O)]);
        Assert.AreEqual("ほ", Find("SKY かな").Bindings[Gesture.Sequence(Key.T, Key.K)]);
        var asuka = Find("飛鳥 383");
        Assert.AreEqual("き", asuka.Bindings[new(Key.A)]);
        Assert.AreEqual("ひ", asuka.Bindings[new(Key.A, Key.NonConvert)]);
        Assert.AreEqual("わ", asuka.Bindings[new(Key.A, Key.Convert)]);
        Assert.AreEqual("ほ", Find("かえでレフティ").Bindings[new(Key.A, Key.NonConvert)]);
        Assert.AreEqual("だ", Find("かえでライティ").Bindings[new(Key.A, Key.NonConvert)]);
    }

    [TestMethod]
    public void ThreeStrokesRoundTripAndNeverOutputIntermediatePrefixes()
    {
        var source = Find("AZIK");
        var layout = LayoutFile.Read(LayoutFile.Write(source));
        var sequence = Gesture.Sequence(Key.K, Key.Y, Key.A);
        Assert.AreEqual("K → Y → A", sequence.Label(Board.Jis));
        Assert.IsTrue(sequence.Includes(Key.A));
        var session = new PracticeSession(layout);
        void Tap(Key key)
        {
            Assert.IsTrue(session.Down(key, 1));
            Assert.IsTrue(session.Up(key, 2));
        }
        Tap(Key.A);
        Tap(Key.K);
        Tap(Key.Y);
        Assert.AreEqual("あ", session.Text);
        Assert.AreEqual(Key.Y, session.Continuation);
        session.Backspace();
        Assert.AreEqual("あ", session.Text);
        Assert.IsTrue(session.IsIdle);
        Tap(Key.K);
        Tap(Key.Y);
        Tap(Key.A);
        Assert.AreEqual("あきゃ", session.Text);
        Assert.IsTrue(session.IsIdle);
        Tap(Key.K);
        Tap(Key.Y);
        session.Blur();
        Tap(Key.A);
        Assert.AreEqual("あきゃあ", session.Text);
        Assert.IsTrue(session.IsIdle);
    }

    [TestMethod]
    public void ASecondStrokeCannotBothCommitAndContinue()
    {
        var map = new Dictionary<Gesture, string>
        {
            [new(Key.Q)] = "q",
            [Gesture.Sequence(Key.K, Key.Y)] = "a",
            [Gesture.Sequence(Key.K, Key.Y, Key.A)] = "b"
        };
        Assert.ThrowsExactly<ArgumentException>(() => new Layout("Ambiguous", Script.Latin, 60, map));
        var json = LayoutFile.Write(Find("AZIK")).Replace("\"third\": \"A\"", "\"third\": \"None\"", StringComparison.Ordinal);
        Assert.ThrowsExactly<JsonException>(() => LayoutFile.Read(json));
    }
}
