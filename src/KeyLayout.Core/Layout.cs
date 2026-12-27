using System.Collections.Frozen;
using System.Text;

namespace KeyLayout.Core;

public sealed class Layout
{
    public const int MaxWindow = 500;
    public const int MaxBindings = 4096;
    private readonly FrozenSet<Key> candidates;
    private readonly FrozenSet<Key> prefixes;
    private readonly FrozenSet<Gesture> continuations;

    public Layout(string name, Script script, int windowMs, IEnumerable<KeyValuePair<Gesture, string>> mappings)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        if (!CatalogText.ValidLabel(name, 48))
        {
            throw new ArgumentException("配列名を1～48文字で入力してください。", nameof(name));
        }
        if (!Enum.IsDefined(script) || windowMs is < 1 or > MaxWindow)
        {
            throw new ArgumentException("判定時間を1～500ミリ秒の整数で入力してください。", nameof(windowMs));
        }
        var map = new Dictionary<Gesture, string>();
        var required = new HashSet<Key>();
        var paired = new HashSet<Key>();
        var ordered = new HashSet<Key>();
        foreach (var (gesture, output) in mappings)
        {
            if (map.Count == MaxBindings)
            {
                throw new ArgumentException("割り当ては4,096件まで登録できます。", nameof(mappings));
            }
            if (gesture.First == Key.None || !Symbols.IsValid(script, gesture, output))
            {
                throw new ArgumentException("割り当てに使える文字を選んでください。", nameof(mappings));
            }
            if (!map.TryAdd(gesture, output))
            {
                throw new ArgumentException("同じキーの組み合わせが複数あります。", nameof(mappings));
            }
            required.Add(gesture.First);
            if (gesture.Second != Key.None) required.Add(gesture.Second);
            if (gesture.Third != Key.None) required.Add(gesture.Third);
            if (gesture.Kind == GestureKind.Sequence) ordered.Add(gesture.First);
            if (gesture.IsPair)
            {
                paired.Add(gesture.First);
                paired.Add(gesture.Second);
            }
        }
        if (map.Count == 0 || paired.Any(key => !map.ContainsKey(new(key))))
        {
            throw new ArgumentException("同時打鍵に使うキーの単打を設定してください。", nameof(mappings));
        }
        if (ordered.Any(key => map.ContainsKey(new(key))))
        {
            throw new ArgumentException("順押しの先頭には単打を割り当てていないキーを選んでください。", nameof(mappings));
        }
        if (!map.Keys.Any(g => g.Kind == GestureKind.Standard && !g.IsPair))
        {
            throw new ArgumentException("単打の割り当てを1つ以上残してください。", nameof(mappings));
        }
        continuations = map.Keys.Where(g => g.Third != Key.None)
            .Select(g => Gesture.Sequence(g.First, g.Second)).ToFrozenSet();
        if (continuations.Any(map.ContainsKey))
        {
            throw new ArgumentException("3打鍵の最初の2キーに別の出力が割り当てられています。", nameof(mappings));
        }
        prefixes = ordered.ToFrozenSet();
        HasShift = map.Keys.Any(g => g.Kind == GestureKind.Shift);
        Name = name.Trim();
        Script = script;
        WindowMs = windowMs;
        Bindings = map.ToFrozenDictionary();
        RequiredKeys = required.ToFrozenSet();
        candidates = paired.ToFrozenSet();
    }

    public string Name { get; }
    public Script Script { get; }
    public int WindowMs { get; }
    public FrozenDictionary<Gesture, string> Bindings { get; }
    public FrozenSet<Key> RequiredKeys { get; }
    public bool IsCandidate(Key key) => candidates.Contains(key);

    public bool IsPrefix(Key key) => prefixes.Contains(key);
    public bool HasSequences => prefixes.Count > 0;
    public bool HasShift { get; }
    public bool Continues(Gesture prefix) => continuations.Contains(prefix);

    public bool Supports(Board board)
    {
        bool Optional(Key key) => Script == Script.Text && key is Key.IntlBackslash or Key.Backquote
            && Bindings.Where(pair => pair.Key.Includes(key)).All(pair => pair.Key.Second == Key.None
                && !pair.Value.EnumerateRunes().Any(Rune.IsLetter));
        return RequiredKeys.Any(key => board.HasKey(key)) && RequiredKeys.All(key => board.HasKey(key) || Optional(key));
    }

    public Layout WithWindow(int value) => new(Name, Script, value, Bindings);
    public Layout Rename(string name) => new(name, Script, WindowMs, Bindings);

    public string? Output(Gesture gesture)
    {
        if (Bindings.TryGetValue(gesture, out var value)) return value;
        return gesture.Kind == GestureKind.Shift && Script != Script.Kana
            && Bindings.TryGetValue(new(gesture.First), out var single) ? Keyboard.Shift(single) : null;
    }

    public IEnumerable<Gesture> Find(string output) =>
        Search(output).OrderBy(g => g.First).ThenBy(g => g.Kind).ThenBy(g => g.Second).ThenBy(g => g.Third);

    private IEnumerable<Gesture> Search(string output)
    {
        foreach (var (gesture, value) in Bindings)
        {
            if (value == output) yield return gesture;
            if (Script == Script.Kana || gesture.Kind != GestureKind.Standard || gesture.IsPair || value == output) continue;
            var shift = Gesture.Shift(gesture.First);
            if (!Bindings.ContainsKey(shift) && Keyboard.Shift(value) == output) yield return shift;
        }
    }

    public override string ToString() => Name;
}
