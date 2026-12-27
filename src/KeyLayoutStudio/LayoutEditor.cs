using KeyLayout.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private Key[] choices = [];
    private bool picking;
    private GestureKind[] kinds = [];

    private Gesture? CurrentGesture()
    {
        if (selected == Key.None) return null;
        return inputKind switch
        {
            GestureKind.Shift when Current.Script != Script.Kana => Gesture.Shift(selected),
            GestureKind.Sequence when partner != Key.None => Gesture.Sequence(selected, partner, third),
            GestureKind.Standard when selected != partner => new Gesture(selected, partner),
            _ => null
        };
    }

    private void FillChoices()
    {
        choices = caps.Keys.Concat(Enum.GetValues<Key>().Where(key => BoardType.HasKey(key)))
            .Concat(Current.Bindings.Keys.SelectMany(g => new[] { g.First, g.Second, g.Third }))
            .Where(key => key != Key.None).Distinct().ToArray();
        kinds = Current.Script == Script.Kana
            ? [GestureKind.Standard, GestureKind.Sequence]
            : [GestureKind.Standard, GestureKind.Shift, GestureKind.Sequence];
        EditKind.ItemsSource = kinds.Select(k => k switch
        {
            GestureKind.Standard => "単打・同時打鍵",
            GestureKind.Shift => "Shift",
            _ => "順押し"
        }).ToArray();
        string[] names = choices.Select(key => caps.ContainsKey(key) ? key.Label(BoardType) : $"{key.Label(BoardType)}（図外）").ToArray();
        FirstChoice.ItemsSource = names;
        OtherChoice.ItemsSource = names.Prepend("なし").ToArray();
        ThirdChoice.ItemsSource = names.Prepend("なし").ToArray();
        SyncEditKeys();
    }

    private void SyncEditKeys()
    {
        FirstChoice.SelectedIndex = Array.IndexOf(choices, selected);
        EditKind.SelectedIndex = Array.IndexOf(kinds, inputKind);
        OtherChoice.SelectedIndex = 1 + Array.IndexOf(choices, partner);
        ThirdChoice.SelectedIndex = 1 + Array.IndexOf(choices, third);
        SecondField.Visibility = VisibleWhen(inputKind != GestureKind.Shift);
        ThirdChoice.Visibility = VisibleWhen(inputKind == GestureKind.Sequence);
        EditError.Visibility = Visibility.Collapsed;
        if (!Editing) return;
        Gesture? current = CurrentGesture();
        string? entry = current is Gesture gesture ? Current.Bindings.GetValueOrDefault(gesture) : null;
        Output.Text = entry ?? "";
        Output.PlaceholderText = current is { Kind: GestureKind.Shift } shifted && Current.Output(shifted) is { } fallback
            ? $"標準　{Caption(fallback)}" : "";
        AssignOutput.IsEnabled = current.HasValue;
        Swap.IsEnabled = current is { IsPair: true } && Current.Bindings.ContainsKey(new(selected)) && Current.Bindings.ContainsKey(new(partner));
        RemoveBinding.IsEnabled = entry != null;
        if (!current.HasValue && selected != Key.None)
        {
            ShowEditError(inputKind == GestureKind.Sequence ? "2つ目のキーを選んでください。" : "異なるキーを選んでください。");
        }
    }

    private void EditKeyChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!ready || updating || filling || FirstChoice.SelectedIndex < 0 || EditKind.SelectedIndex < 0) return;
        Key first = choices[FirstChoice.SelectedIndex];
        GestureKind kind = kinds[EditKind.SelectedIndex];
        Key second = kind == GestureKind.Shift || OtherChoice.SelectedIndex <= 0 ? Key.None : choices[OtherChoice.SelectedIndex - 1];
        Key last = kind == GestureKind.Sequence && ThirdChoice.SelectedIndex > 0 ? choices[ThirdChoice.SelectedIndex - 1] : Key.None;
        ChooseKey(first, second, kind, last);
    }

    private void RenderEditor()
    {
        var changes = editor.Changes;
        Undo.IsEnabled = editor.CanUndo;
        Redo.IsEnabled = editor.CanRedo;
        string summary = string.Join("\n", changes.Take(4)
            .Select(change => $"{Display(change.Gesture)}　{change.Before ?? "未設定"} → {change.After ?? "未設定"}"));
        if (Current.Script != editor.Original.Script) summary += "\n入力方法　文字を直接入力";
        if (changes.Count > 4) summary += $"\nほか{changes.Count - 4}件";
        if (Current.WindowMs != editor.Original.WindowMs) summary += $"\n判定時間　{editor.Original.WindowMs} → {Current.WindowMs} ms";
        EditSummary.Text = editor.Dirty ? $"変更内容\n{summary.Trim()}" : "変更はありません。";
        var pairs = editor.ImpactedPairs;
        Impact.Text = pairs.Count == 0 ? "" : $"関連する同時打鍵{pairs.Count}件は元の割り当てを保ちます。";
        Impact.Visibility = VisibleWhen(pairs.Count > 0);
    }

    private void ShowEditError(string message)
    {
        EditError.Text = message;
        EditError.Visibility = Visibility.Visible;
    }

    private void Change(Action operation)
    {
        try
        {
            operation();
            ResetPractice();
            Lookup.Text = "";
            RefreshPage();
        }
        catch (ArgumentException e)
        {
            ShowEditError(e.Message.Split('\n')[0].Split(" (", StringSplitOptions.None)[0]);
        }
    }

    private void SetBinding_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentGesture() is Gesture gesture)
        {
            var before = Current.Script;
            Change(() => editor.Set(gesture, Current.Script == Script.Text || Output.Text == " " ? Output.Text : Output.Text.Trim()));
            if (before == Script.Latin && Current.Script == Script.Text)
            {
                Notify("指定した文字を出すため、下書きを直接入力に切り替えました。取り消すと元に戻ります。");
            }
        }
    }

    private void Swap_Click(object sender, RoutedEventArgs e) => Change(() => editor.Swap(selected, partner));
    private void Undo_Click(object sender, RoutedEventArgs e) => Change(editor.Undo);
    private void Redo_Click(object sender, RoutedEventArgs e) => Change(editor.Redo);

    private async void RemoveBinding_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentGesture() is not Gesture gesture) return;
        if (await ConfirmAsync("割り当てを解除", $"{Display(gesture)}の「{Output.Text}」を下書きから外します。", "解除する"))
        {
            Change(() => editor.Remove(gesture));
        }
    }

    private void PickKey_Click(object sender, RoutedEventArgs e)
    {
        picking = true;
        EditHint.Text = "割り当てるキーを押してください。Escで取り消せます。";
        PickKey.Focus(FocusState.Programmatic);
    }

    private void PickKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!picking || e.Key == VirtualKey.Tab) return;
        e.Handled = true;
        var key = Position(e);
        if (BoardType.HasKey(key)) ChooseKey(key);
        else if (e.Key != VirtualKey.Escape) ShowEditError("配列図にあるキーを押してください。");
        FinishPicking();
    }

    private void PickKeyLostFocus(object sender, RoutedEventArgs e) => FinishPicking();

    private void FinishPicking()
    {
        picking = false;
        EditHint.Text = "配列図か一覧からキーを選びます。\n元の配列は保存後も残ります。";
    }
}
