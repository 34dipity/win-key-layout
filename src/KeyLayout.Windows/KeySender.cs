using System.Runtime.InteropServices;
using KeyLayout.Core;

namespace KeyLayout.Windows;

[StructLayout(LayoutKind.Explicit, Size = 40)]
internal readonly struct Packet(ushort virtualKey, ushort scan, uint flags)
{
    [FieldOffset(0)] internal readonly uint Type = 1;
    [FieldOffset(8)] internal readonly ushort VirtualKey = virtualKey;
    [FieldOffset(10)] internal readonly ushort Scan = scan;
    [FieldOffset(12)] internal readonly uint Flags = flags;
}

internal interface ITransport
{
    short Translate(char symbol, nint language);
    int Send(ReadOnlySpan<Packet> keys);
}

internal sealed class KeySender(ITransport transport)
{
    public bool Send(Decision decision, Script script, nint language)
    {
        Span<Packet> packets = stackalloc Packet[64];
        int length = Encode(decision, script, language, packets);
        if (length == 0) return false;
        int sent = transport.Send(packets[..length]);
        if ((uint)sent > (uint)length) return false;
        if ((sent & 1) == 1) transport.Send(packets.Slice(sent, 1));
        return sent == length;
    }

    internal int Encode(Decision decision, Script script, nint language, Span<Packet> packets)
    {
        if (!Enum.IsDefined(script) || decision.First == null) return 0;
        int length = 0;
        if (!Append(decision.First, script, language, packets, ref length)) return 0;
        if (decision.Second != null && !Append(decision.Second, script, language, packets, ref length)) return 0;
        return length;
    }

    private bool Append(string value, Script script, nint language, Span<Packet> buffer, ref int length)
    {
        if (script == Script.Text || script == Script.Kana && Symbols.IsLiteralMark(value))
        {
            if (!Symbols.IsText(value)) return false;
            foreach (char unit in value)
            {
                if (!Pair(0, unit, buffer, ref length)) return false;
            }
            return true;
        }
        ushort original = value switch { "変換" => 0x1c, "無変換" => 0x1d, "Space" or " " => 0x20, _ => 0 };
        if (original != 0) return Pair(original, 0, buffer, ref length);
        string? sequence = script == Script.Kana ? Symbols.ImeKeys(value)
            : value.Length == 1 && value[0] is >= '!' and <= '~' ? value : null;
        if (sequence == null) return false;
        foreach (char c in sequence)
        {
            if (char.IsAsciiLetter(c))
            {
                if (!Pair(char.ToUpperInvariant(c), 0, buffer, ref length)) return false;
                continue;
            }
            int scan = transport.Translate(c, language);
            int shift = script == Script.Latin && "~!@#$%^&*()_+{}|:\"<>?".Contains(c, StringComparison.Ordinal) ? 0x100 : 0;
            if ((scan & 0xff00) == shift)
            {
                if (!Pair((ushort)(scan & 255), 0, buffer, ref length)) return false;
            }
            else if (script != Script.Latin || !Pair(0, c, buffer, ref length))
            {
                return false;
            }
        }
        return true;
    }

    private static bool Pair(ushort key, ushort unicode, Span<Packet> buffer, ref int length)
    {
        if (length + 2 > buffer.Length) return false;
        uint mode = unicode == 0 ? 0u : 4u;
        buffer[length++] = new Packet(key, unicode, mode);
        buffer[length++] = new Packet(key, unicode, mode | 2);
        return true;
    }
}
