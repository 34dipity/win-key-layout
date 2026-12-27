namespace KeyLayout.Core;

public static class Presets
{
    public static Layout Practice { get; } = MakePractice();
    public static Layout Nicola { get; } = MakeNicola();

    public static Layout Dvorak { get; } = new Builder()
        .Row(0, "1234567890[]")
        .Row(1, "',.pyfgcrl/=")
        .Row(2, @"aoeuidhtns-\")
        .Row(3, ";qjkxbmwvz")
        .Build("Dvorak", Script.Latin);

    public static Layout Qwerty { get; } = new Builder()
        .Row(0, "1234567890-=")
        .Row(1, "qwertyuiop[]")
        .Row(2, @"asdfghjkl;'\")
        .Row(3, "zxcvbnm,./")
        .Build("QWERTY", Script.Latin);

    internal static IReadOnlyList<Layout> Defaults { get; } = [Practice, Nicola, Dvorak, Qwerty];
    public static IReadOnlyList<Layout> All => LogicalCatalog.Layouts;

    private static Layout MakePractice() => new Builder()
        .Row(0, "１２３４５６７８９０ー")
        .Row(1, "ーには、ちぐばこがひげ「")
        .Row(2, "のとかんっくういしな_」")
        .Row(3, "すまきるつてたで。ぶ")
        .Row(0, "ぁぃぅぇぉ", Key.K)
        .Row(1, "ふぁ ご ふ ふぃ ふぇ", Key.K)
        .Row(2, "ほじれもゆ", Key.K)
        .Row(3, "づ ぞ ぼ む ふぉ", Key.K)
        .Row(0, "_____，「」", Key.D)
        .Row(1, "_ _ _ _ _ うぃ ぱ よ み うぇ うぉ", Key.D)
        .Row(2, "_____へあ__え", Key.D)
        .Row(3, "_____せねべぷヴ", Key.D)
        .Row(0, "ゃ みゃ みゅ みょ ゎ", Key.L)
        .Row(1, "ぢ め け てぃ でぃ", Key.L)
        .Row(2, "をさおりず", Key.L)
        .Row(3, "ぜざぎろぬ", Key.L)
        .Row(0, "_____．", Key.S)
        .Row(1, "_ _ _ _ _ しぇ ぺ ど や じぇ", Key.S)
        .Row(2, "_____びら__そ", Key.S)
        .Row(3, "_ _ _ _ _ わ だ ぴ ぽ ちぇ", Key.S)
        .Row(0, "ゅ びゃ びゅ びょ", Key.I)
        .Row(1, "ひゅ しゅ しょ きゅ ちゅ", Key.I)
        .Row(2, "ひょ _ _ きょ ちょ", Key.I)
        .Row(3, "ひゃ _ しゃ きゃ ちゃ", Key.I)
        .Row(0, "ょ ぴゃ ぴゅ ぴょ", Key.O)
        .Row(1, "りゅ じゅ じょ ぎゅ にゅ", Key.O)
        .Row(2, "りょ _ _ ぎょ にょ", Key.O)
        .Row(3, "りゃ _ じゃ ぎゃ にゃ", Key.O)
        .Row(2, "___・・", Key.R)
        .Build("新下駄配列の練習", Script.Kana);

    private static Layout MakeNicola() => new Builder()
        .Row(1, "。かたこさらちくつ，、")
        .Row(2, "うしてけせはときいん")
        .Row(3, "．ひすふへめそねほ・")
        .Row(4, "無変換 _ 変換")
        .Row(1, "ぁえりゃれぱぢぐづぴ", Key.NonConvert)
        .Row(2, "をあなゅもばどぎぽ", Key.NonConvert)
        .Row(3, "ぅーろやぃぷぞぺぼ゛", Key.NonConvert)
        .Row(1, "゜がだござよにるまぇ", Key.Convert)
        .Row(2, "ヴじでげぜみおのょっ", Key.Convert)
        .Row(3, "_びずぶべぬゆむわぉ", Key.Convert)
        .Build("NICOLA", Script.Kana);

    private sealed class Builder
    {
        private readonly Dictionary<Gesture, string> entries = [];

        internal Builder Row(int row, string values, Key other = Key.None)
        {
            var tokens = values.Contains(' ', StringComparison.Ordinal)
                ? values.Split(' ')
                : values.Select(c => c.ToString()).ToArray();
            for (int column = 0; column < tokens.Length; column++)
            {
                if (tokens[column] != "_") entries.Add(new(Keyboard.Rows[row][column], other), tokens[column]);
            }
            return this;
        }

        internal Layout Build(string name, Script script) => new(name, script, 60, entries);
    }
}
