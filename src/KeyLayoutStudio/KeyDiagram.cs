using KeyLayout.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private sealed record Cap(Button Button, KeyPosition Position, TextBlock Output, string Label);
    private readonly Dictionary<Key, Cap> caps = [];
    private readonly HashSet<Key> highlighted = [];
    private Gesture[] listed = [];
    private Key selected;
    private Key partner;
    private bool filling;
    private string displayedLookup = "";

    private Key third;
    private GestureKind inputKind;

    private void ClearSelection()
    {
        selected = partner = third = Key.None;
        inputKind = GestureKind.Standard;
    }

    private void SetTabStop(Key key)
    {
        if (!caps.ContainsKey(key)) key = caps.Keys.First();
        foreach (var (position, cap) in caps) cap.Button.IsTabStop = key == position;
    }

    private void NavigateKeys(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not Button { Tag: Key key }) return;
        Direction? direction = e.Key switch
        {
            VirtualKey.Up => Direction.Up,
            VirtualKey.Down => Direction.Down,
            VirtualKey.Left => Direction.Left,
            VirtualKey.Right => Direction.Right,
            VirtualKey.Home => Direction.Home,
            VirtualKey.End => Direction.End,
            _ => null
        };
        if (direction == null || !caps.TryGetValue(key, out var cap)) return;
        var next = cap.Position.Move(caps.Values.Select(item => item.Position), direction.Value);
        if (next != key)
        {
            SetTabStop(next);
            caps[next].Button.Focus(FocusState.Keyboard);
            caps[next].Button.StartBringIntoView();
        }
        e.Handled = true;
    }

    private void HighlightKeys()
    {
        foreach (var (key, cap) in caps)
        {
            bool marked = highlighted.Contains(key) || VisibleLayer.First == key || VisibleLayer.Second == key;
            string style = held.Contains(key) ? "HeldKey" : marked ? "SelectedKey" : "Keycap";
            cap.Button.Style = (Style)Application.Current.Resources[style];
        }
    }

    private string Display(Gesture gesture)
    {
        if (!gesture.IsPair) return gesture.Label(BoardType);
        Key leader = gesture.Second is Key.NonConvert or Key.Convert or Key.Space or Key.K or Key.L or Key.I or Key.O
            ? gesture.Second : gesture.First;
        Key other = leader == gesture.First ? gesture.Second : gesture.First;
        return $"{leader.Label(BoardType)} + {other.Label(BoardType)}";
    }

    private void ChooseGesture(Gesture gesture) => ChooseKey(gesture.First, gesture.Second, gesture.Kind, gesture.Third);

    private void ChooseKey(Key key, Key other = Key.None, GestureKind kind = GestureKind.Standard, Key last = Key.None)
    {
        filling = true;
        Lookup.Text = "";
        selected = key;
        partner = other;
        inputKind = kind;
        third = last;
        SetTabStop(key);
        SyncEditKeys();
        filling = false;
        UpdateSelection();
    }

    private void LookupChanged(object sender, TextChangedEventArgs args)
    {
        if (!ready || updating || filling || Lookup.Text == displayedLookup) return;
        ClearSelection();
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        highlighted.Clear();
        filling = true;
        displayedLookup = Lookup.Text;
        string search = displayedLookup is " " or "␣" ? " " : displayedLookup.Trim();
        if (search.Length != 0)
        {
            listed = Current.Find(search).ToArray();
            string labels = string.Join("、", listed.Take(3).Select(Display));
            LookupResult.Text = listed.Length == 0 ? "割り当てが見つかりません。" : $"「{Caption(search)}」　{labels}";
            DetailsTitle.Text = $"「{Caption(search)}」の割り当て";
            foreach (var g in listed)
            {
                highlighted.Add(g.First);
                if (g.Second != Key.None) highlighted.Add(g.Second);
                if (g.Third != Key.None) highlighted.Add(g.Third);
            }
            if (listed.Length > 0)
            {
                selected = listed[0].First;
                partner = listed[0].Second;
                third = listed[0].Third;
                inputKind = listed[0].Kind;
                SyncEditKeys();
            }
        }
        else if (selected != Key.None)
        {
            highlighted.Add(selected);
            if (partner != Key.None) highlighted.Add(partner);
            if (third != Key.None) highlighted.Add(third);
            listed = Current.Bindings.Keys.Where(g => g.Includes(selected))
                .OrderBy(g => g.Kind).ThenBy(g => g.IsPair).ThenBy(g => g.First).ThenBy(g => g.Second).ThenBy(g => g.Third).ToArray();
            LookupResult.Text = $"{selected.Label(BoardType)}　割り当て{listed.Length}件";
            DetailsTitle.Text = $"{selected.Label(BoardType)}の割り当て";
        }
        else
        {
            var sample = ExampleKeys();
            highlighted.Add(sample.First);
            if (sample.Second != Key.None) highlighted.Add(sample.Second);
            if (sample.Third != Key.None) highlighted.Add(sample.Third);
            listed = [];
            LookupResult.Text = "キーを選んで割り当てを確認";
        }
        if (selected == Key.None && Editing) SyncEditKeys();
        Details.Visibility = VisibleWhen(listed.Length > 0);
        Assignments.ItemsSource = listed.Select(g => $"{Display(g)}　→　{Caption(Current.Output(g)!)}").ToArray();
        int choice = Array.FindIndex(listed, g => g.Kind == inputKind && g.Third == third &&
            ((g.First == selected && g.Second == partner) || (g.IsPair && g.Second == selected && g.First == partner)));
        Assignments.SelectedIndex = listed.Length == 0 ? -1 : Math.Max(0, choice);
        filling = false;
        HighlightKeys();
    }

    private void AssignmentChosen(object sender, SelectionChangedEventArgs args)
    {
        int index = Assignments.SelectedIndex;
        if (filling || updating || index < 0 || index >= listed.Length) return;
        var g = listed[index];
        selected = g.First;
        partner = g.Second;
        third = g.Third;
        inputKind = g.Kind;
        highlighted.Clear();
        highlighted.Add(g.First);
        if (g.Second != Key.None) highlighted.Add(g.Second);
        if (g.Third != Key.None) highlighted.Add(g.Third);
        LookupResult.Text = $"{Display(g)}　→　{Caption(Current.Output(g)!)}";
        filling = true;
        SyncEditKeys();
        filling = false;
        HighlightKeys();
    }
}
