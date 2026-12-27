using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using KeyLayout.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private readonly HashSet<Key> held = [];
    private bool capturing;
    private static long Time => (long)Stopwatch.GetElapsedTime(0).TotalMilliseconds;

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyW(uint code, uint kind);

    private Key Position(KeyRoutedEventArgs args)
    {
        var status = args.KeyStatus;
        uint code = status.ScanCode != 0 ? status.ScanCode : MapVirtualKeyW((uint)args.OriginalKey, 4);
        var key = Keyboard.Position(code, status.IsExtendedKey);
        return BoardType.HasKey(key) ? key : Key.None;
    }

    private static Modifiers ReadModifiers()
    {
        static bool IsDown(VirtualKey key) =>
            (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
        return (IsDown(VirtualKey.Control) ? Modifiers.Control : 0)
            | (IsDown(VirtualKey.Menu) ? Modifiers.Alt : 0)
            | (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows) ? Modifiers.Windows : 0)
            | (IsDown(VirtualKey.Shift) ? Modifiers.Shift : 0);
    }

    private void PracticeDown(object sender, KeyRoutedEventArgs e)
    {
        if (!Practicing || !ready || e.Key == VirtualKey.Tab) return;
        if (e.Key == VirtualKey.Back && ReadModifiers() == Modifiers.None)
        {
            session.Backspace();
            e.Handled = true;
        }
        else
        {
            Key key = Position(e);
            e.Handled = session.Down(key, Time, ReadModifiers());
            if (e.Handled) held.Add(key);
            if (session.Waiting) inputTimer.Start();
        }
        RenderPractice();
    }

    private void PracticeUp(object sender, KeyRoutedEventArgs e)
    {
        if (!Practicing || !ready) return;
        Key key = Position(e);
        e.Handled = session.Up(key, Time);
        held.Remove(key);
        RenderPractice();
    }

    private void PracticeFocused(object sender, RoutedEventArgs e)
    {
        capturing = true;
        CaptureState.Text = "入力中　Tabで終了";
    }

    private void PracticePad_Click(object sender, RoutedEventArgs e) => PracticePad.Focus(FocusState.Programmatic);
    private void PracticeBlurred(object sender, RoutedEventArgs e) => EndCapture();

    internal void EndCapture()
    {
        if (!ready) return;
        capturing = false;
        inputTimer.Stop();
        bool wasComposing = session.Prefix != Key.None;
        session.Blur();
        held.Clear();
        if (wasComposing) RenderPractice();
        PaintOutputs();
        HighlightKeys();
        CaptureState.Text = "クリックして開始";
    }

    private void ClearText_Click(object sender, RoutedEventArgs e)
    {
        session.Clear();
        RenderPractice();
        PracticePad.Focus(FocusState.Programmatic);
    }

    private Gesture ExampleKeys()
    {
        foreach (var example in new[] { new Gesture(Key.K, Key.A), new Gesture(Key.NonConvert, Key.A),
            new Gesture(Key.Space, Key.A), Gesture.Sequence(Key.D, Key.E), Gesture.Sequence(Key.K, Key.Y, Key.A) })
        {
            if (Current.Bindings.ContainsKey(example)) return example;
        }
        var candidates = Current.Bindings.Keys;
        if (HasChords) return candidates.First(g => g.IsPair);
        if (Current.HasSequences) return candidates.First(g => g.Kind == GestureKind.Sequence);
        if (Current.Bindings.ContainsKey(new(Key.C))) return new(Key.C);
        return candidates.First(g => g.Kind == GestureKind.Standard && !g.IsPair);
    }

    private static (Key First, Key Second) ChordOrder(Gesture gesture) =>
        gesture.Second is Key.NonConvert or Key.Convert or Key.Space or Key.K or Key.L or Key.I or Key.O
            ? (gesture.Second, gesture.First) : (gesture.First, gesture.Second);

    private void PlayExample_Click(object sender, RoutedEventArgs e)
    {
        session.Clear();
        var sample = ExampleKeys();
        if (sample.IsPair)
        {
            var (first, second) = ChordOrder(sample);
            session.Down(first, 0);
            session.Down(second, Math.Min(35, Current.WindowMs - 1));
            session.Up(first, 90);
            session.Up(second, 140);
        }
        else
        {
            long now = 0;
            foreach (var key in new[] { sample.First, sample.Second, sample.Third })
            {
                if (key == Key.None) break;
                session.Down(key, now);
                session.Up(key, now + 50);
                now += 90;
            }
        }
        RenderPractice();
        PracticePad.Focus(FocusState.Programmatic);
    }

    private void RenderPractice()
    {
        if (!Practicing) return;
        var sample = ExampleKeys();
        string keys = Display(sample);
        string goal = Caption(Current.Bindings[sample]);
        bool composing = session.Prefix != Key.None;
        PracticeText.Text = session.Text.Length == 0 && !composing ? $"{keys}　→　{goal}" : session.Text;
        PracticeText.FontSize = session.Text.Length > 20 ? 24 : 36;
        Tip.Text = composing ? $"{VisibleLayer.Title(BoardType)}に続けるキーを押してください。Backspaceで取り消せます。"
            : sample.IsPair ? $"{keys}を{Current.WindowMs}ミリ秒未満の差で重ねると「{goal}」が出ます。"
            : sample.Kind == GestureKind.Sequence ? $"{keys}の順に押すと「{goal}」が出ます。"
            : $"{keys}を押すと「{goal}」が出ます。";
        DirectHeading.Text = Current.HasSequences ? "順押しの入力" : "文字の入力";
        DirectExplanation.Text = Current.HasSequences
            ? "先頭のキーを離してから続けて入力できます。配列図の矢印は次のキーを待つ位置です。"
            : Current.Script == Script.Kana ? "文字キーは待ち時間なしで入力できます。"
            : "配列図の入力方法をShiftに変えると、Shiftを押したときの文字を確認できます。";
        CaptureState.Text = capturing ? "入力中　Tabで終了" : "クリックして開始";
        LiveReason.Text = composing ? $"順押し　{VisibleLayer.Title(BoardType)}" : session.Waiting ? "判定中" : session.LastReason switch
        {
            Resolution.Chord => "同時打鍵",
            Resolution.Sequence => "順押し",
            Resolution.Deadline => "判定時間に達したため単打",
            Resolution.Released => "キーを離したため単打",
            Resolution.Interrupted => "別のキーで単打を確定",
            Resolution.Direct or Resolution.Repeated => "単打",
            _ => "入力は練習欄だけに反映されます。"
        };
        PaintOutputs();
        HighlightKeys();
        if (HasChords) RenderComparison();
    }

    private void ThresholdChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (ready && !updating && HasChords) RenderComparison();
    }

    private static bool ValidTime(double value, int min, int max) =>
        double.IsFinite(value) && value == Math.Truncate(value) && value >= min && value <= max;

    private void RenderComparison()
    {
        var (first, second) = ChordOrder(ExampleKeys());
        var pair = session.LastPair ?? new PressPair(new(first, 0, 100), new(second, 80, 160), true);
        TimelineTitle.Text = session.LastPair == null ? "打鍵の見本" : "直前の打鍵";
        FirstKey.Text = pair.First.Key.Label(BoardType);
        SecondKey.Text = pair.Second.Key.Label(BoardType);
        FirstTime.Text = $"{pair.First.Length} ms";
        SecondTime.Text = $"{pair.Second.Length} ms";
        DrawBar(FirstTrack, pair.First, pair);
        DrawBar(SecondTrack, pair.Second, pair);
        Overlap.Text = $"押し始めの差 {pair.Gap} ms　重なり {pair.Overlap} ms";
        var before = pair.Replay(Current);
        BeforeMs.Text = $"現在　{Current.WindowMs} ms";
        PreviewBefore.Text = before.Text;
        bool valid = ValidTime(Threshold.Value, 1, Layout.MaxWindow);
        TimeError.Visibility = VisibleWhen(!valid);
        TimeError.Text = valid ? "" : "1～500の整数を入力してください。";
        ApplyWindow.IsEnabled = valid && Current.WindowMs != Threshold.Value;
        AfterMs.Text = valid ? $"調整後　{Threshold.Value} ms" : "調整後";
        var after = valid ? pair.Replay(Current.WithWindow((int)Threshold.Value)) : default;
        PreviewAfter.Text = valid ? after.Text : "—";
        Explanation.Text = !valid ? "" : !pair.HeldAtSecond ? "先のキーを離してから押したため、時間を延ばしても単打になります。"
            : !Current.Bindings.ContainsKey(new(pair.First.Key, pair.Second.Key)) ? "同時打鍵の割り当てがありません。"
            : before.Reason != after.Reason ? $"2打目は{pair.Gap}ミリ秒後です。\n{Math.Max(Current.WindowMs, Threshold.Value)}ミリ秒なら同時打鍵になります。"
            : before.Reason == Resolution.Chord ? "キーを押す時間が重なり、2打目が判定時間より前に届きました。"
            : "2打目が判定時間と同じか、判定時間を過ぎたため単打になりました。";
    }

    private static void DrawBar(Grid grid, Stroke stroke, PressPair pair)
    {
        double[] weights = [stroke.Start - pair.First.Start, Math.Max(1, stroke.Length), pair.Length + pair.First.Start - stroke.End];
        for (int i = 0; i < weights.Length; i++)
        {
            grid.ColumnDefinitions[i].Width = new GridLength(Math.Max(0, weights[i]), GridUnitType.Star);
        }
    }

    private void ApplyWindow_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Threshold.Text, CultureInfo.CurrentCulture, out int value) || !ValidTime(value, 1, Layout.MaxWindow))
        {
            TimeError.Visibility = Visibility.Visible;
            TimeError.Text = "1～500の整数を入力してください。";
            return;
        }
        editor.ChangeWindow(value);
        ResetPractice();
        RenderPractice();
        Notify($"判定時間を{value}ミリ秒に変更しました。配列を残すには複製して保存してください。");
    }
}
