using KeyLayout.Windows;

namespace KeyLayout.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WindowsTests
{
    [TestMethod]
    [DataRow("ほ", "HO")]
    [DataRow("い", "I")]
    [DataRow("の", "NO")]
    [DataRow("ヴ", "VU")]
    [DataRow("ん", "NN")]
    [DataRow("を", "WO")]
    public void KanaUsesUncommittedImeKeystrokes(string kana, string letters)
    {
        var transport = new Transport();
        var packets = new KeySender(transport);
        Assert.IsTrue(packets.Send(new(true, kana), Script.Kana, 0));
        Assert.AreEqual(1, transport.Batches.Count);
        Assert.AreEqual(letters.Length * 2, transport.Batches[0].Length);
        for (int i = 0; i < letters.Length; i++)
        {
            Assert.AreEqual((ushort)letters[i], transport.Batches[0][2 * i].VirtualKey);
            Assert.AreEqual(0u, transport.Batches[0][2 * i].Flags);
            Assert.AreEqual(2u, transport.Batches[0][2 * i + 1].Flags);
        }
    }

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    [DataRow(2, 1)]
    [DataRow(3, 2)]
    public void PartialSendOnlyReleasesTheLastUnpairedKey(int count, int batches)
    {
        var transport = new Transport { Limit = count };
        Assert.IsFalse(new KeySender(transport).Send(new(true, "ほ"), Script.Kana, 0));
        Assert.HasCount(batches, transport.Batches);
        if (batches == 2)
        {
            Assert.HasCount(1, transport.Batches[1]);
            Assert.AreEqual(transport.Batches[0][count - 1].VirtualKey, transport.Batches[1][0].VirtualKey);
            Assert.AreEqual(2u, transport.Batches[1][0].Flags);
        }
    }

    [TestMethod]
    [DataRow(Script.Kana, "Space", 0x20)]
    [DataRow(Script.Latin, "Space", 0x20)]
    [DataRow(Script.Kana, " ", 0x20)]
    [DataRow(Script.Kana, "無変換", 0x1d)]
    [DataRow(Script.Kana, "変換", 0x1c)]
    public void NamedKeysUseTheNativeCodeWithoutCharacterTranslation(Script script, string value, int code)
    {
        var transport = new Transport();
        Assert.IsTrue(new KeySender(transport).Send(new(true, value), script, 0));
        Assert.IsEmpty(transport.Lookups);
        var keys = transport.Batches.Single();
        Assert.HasCount(2, keys);
        Assert.AreEqual(new Packet((ushort)code, 0, 0), keys[0]);
        Assert.AreEqual(new Packet((ushort)code, 0, 2), keys[1]);
    }

    [TestMethod]
    public void ThumbSinglesUseTheirWindowsVirtualKeys()
    {
        var transport = new Transport();
        var sender = new KeySender(transport);
        Assert.IsTrue(sender.Send(new(true, "無変換", "変換"), Script.Kana, 0));
        var batch = transport.Batches.Single();
        Assert.HasCount(4, batch);
        Assert.AreEqual((ushort)0x1d, batch[0].VirtualKey);
        Assert.AreEqual((ushort)0x1c, batch[2].VirtualKey);
        Assert.IsFalse(sender.Send(new(true, "{ENTER}"), Script.Kana, 0));
        Assert.HasCount(1, transport.Batches);
    }

    [TestMethod]
    [DataRow(Script.Text, "\U0001F642\U0001F600\U0001F642\U0001F600", "e\u0301abcdef", 32)]
    [DataRow(Script.Kana, "かきくけこさしす", "たちつてとなにぬ", 64)]
    [DataRow(Script.Kana, "変換", "──", 6)]
    [DataRow(Script.Latin, "a", "Z", 4)]
    public void EveryPartialBoundaryReleasesExactlyTheOutstandingKey(Script script, string first, string second, int length)
    {
        for (int count = 0; count <= length; count++)
        {
            var transport = new Transport { Limit = count };
            bool sent = new KeySender(transport).Send(new(true, first, second), script, 0);
            Assert.AreEqual(count == length, sent);
            var planned = transport.Batches[0];
            Assert.HasCount(length, planned);
            for (int i = 0; i < length; i += 2)
            {
                var down = planned[i];
                var up = planned[i + 1];
                Assert.AreEqual(1u, down.Type);
                Assert.AreEqual(1u, up.Type);
                Assert.AreEqual(down.VirtualKey, up.VirtualKey);
                Assert.AreEqual(down.Scan, up.Scan);
                Assert.AreEqual(down.Scan == 0 ? 0u : 4u, down.Flags);
                Assert.AreEqual(down.Flags + 2u, up.Flags);
            }
            if (count % 2 == 0) Assert.HasCount(1, transport.Batches);
            else
            {
                Assert.HasCount(2, transport.Batches);
                Assert.AreEqual(planned[count], transport.Batches[1].Single());
            }
        }
    }

    [TestMethod]
    public void AllCatalogTextOutputsPreserveTheirExactUtf16Sequence()
    {
        var layouts = Presets.All.Where(layout => layout.Script == Script.Text);
        foreach (var text in layouts.SelectMany(l => l.Bindings.Values).Distinct(StringComparer.Ordinal))
        {
            var transport = new Transport();
            Assert.IsTrue(new KeySender(transport).Send(new(true, text), Script.Text, 0));
            Assert.IsEmpty(transport.Lookups);
            var batch = transport.Batches.Single();
            Assert.HasCount(text.Length * 2, batch);
            for (int i = 0; i < text.Length; i++)
            {
                Assert.AreEqual(new Packet(0, text[i], 4), batch[i * 2]);
                Assert.AreEqual(new Packet(0, text[i], 6), batch[i * 2 + 1]);
            }
        }
    }

    [TestMethod]
    [DataRow(Script.Text, "a", "\udfff")]
    [DataRow(Script.Text, "a", "{tab}")]
    [DataRow(Script.Text, "a", "")]
    [DataRow(Script.Kana, "あ", "あああああああああ")]
    [DataRow(Script.Kana, "あ", "。")]
    [DataRow(Script.Latin, "x", "\n")]
    [DataRow(Script.Latin, "x", "aa")]
    [DataRow((Script)99, "a", "z")]
    public void AnUnencodableDecisionNeverSendsAPrefix(Script script, string first, string second)
    {
        var transport = new Transport();
        Assert.IsFalse(new KeySender(transport).Send(new(true, first, second), script, 0));
        Assert.IsEmpty(transport.Batches);
    }

    [TestMethod]
    [DataRow("!", 0x131, 0x31)]
    [DataRow("~", 0x1c0, 0xc0)]
    [DataRow(".", 0xbe, 0xbe)]
    [DataRow("?", 0x1bf, 0xbf)]
    [DataRow("?", 0xbf, 0)]
    [DataRow(";", 0x6ba, 0)]
    [DataRow("/", -1, 0)]
    public void SymbolLookupUsesTheTargetsLanguageAndRequiresMatchingModifiers(string symbol, int mapping, int expected)
    {
        var transport = new Transport { Mapping = (short)mapping };
        Assert.IsTrue(new KeySender(transport).Send(new(true, symbol), Script.Latin, 1234));
        Assert.AreEqual((symbol[0], (nint)1234), transport.Lookups.Single());
        var packet = transport.Batches.Single()[0];
        Assert.AreEqual((ushort)expected, packet.VirtualKey);
        Assert.AreEqual(expected == 0 ? (ushort)symbol[0] : (ushort)0, packet.Scan);
        Assert.AreEqual(expected == 0 ? 4u : 0u, packet.Flags);
    }

    [TestMethod]
    [DataRow(Script.Text, "\U0001F642a", "い", 8)]
    [DataRow(Script.Kana, "あ", "ほ", 6)]
    [DataRow(Script.Kana, "変換", "無変換", 4)]
    [DataRow(Script.Kana, "……", "。", 6)]
    [DataRow(Script.Latin, "?", "!", 4)]
    public void EncodingReportsNoBatchUnlessBothOutputsFit(Script script, string first, string second, int required)
    {
        var transport = new Transport { Mapping = 0xbe };
        var sender = new KeySender(transport);
        var decision = new Decision(true, first, second);
        var buffer = new Packet[required + 1];
        for (int size = 0; size <= buffer.Length; size++)
        {
            Array.Clear(buffer);
            int length = sender.Encode(decision, script, 0, buffer.AsSpan(0, size));
            Assert.AreEqual(size < required ? 0 : required, length);
            Assert.AreEqual(default, buffer[required]);
        }
        Assert.IsEmpty(transport.Batches);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(3)]
    public void AnImpossibleTransportCountCannotTriggerACleanupOutsideTheBatch(int count)
    {
        var transport = new Transport { Reported = count };
        Assert.IsFalse(new KeySender(transport).Send(new(true, "Q"), Script.Text, 0));
        Assert.HasCount(1, transport.Batches);
    }

    [TestMethod]
    public void ADecisionWithoutOutputDoesNotUseTheTransport()
    {
        var transport = new Transport();
        var sender = new KeySender(transport);
        Assert.IsFalse(sender.Send(default, Script.Text, 0));
        Assert.IsFalse(sender.Send(new(true, null, "Q"), Script.Text, 0));
        Assert.IsEmpty(transport.Batches);
        Assert.IsEmpty(transport.Lookups);
    }

    private sealed class Transport : ITransport
    {
        public int? Reported { get; init; }
        public int Limit { get; init; } = 100;
        public short Mapping { get; init; } = -1;
        public List<(char Symbol, nint Language)> Lookups { get; } = [];
        public short Translate(char symbol, nint language)
        {
            Lookups.Add((symbol, language));
            return Mapping;
        }

        public List<Packet[]> Batches { get; } = [];
        public int Send(ReadOnlySpan<Packet> keys)
        {
            Batches.Add(keys.ToArray());
            return Reported ?? Math.Min(keys.Length, Limit);
        }
    }
}
