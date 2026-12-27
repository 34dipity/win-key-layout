using KeyLayout.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private readonly List<(FrameworkElement Element, Keycap Key)> positions = [];
    private IReadOnlyList<DiagramLayer> layers = [];
    private DiagramLayer layer;
    private DiagramLayer? painted;

    private DiagramLayer VisibleLayer => Practicing && session.Prefix != Key.None
        ? new DiagramLayer(GestureKind.Sequence, session.Prefix, session.Continuation)
        : layer;

    private static string Standard(Board board) => board switch
    {
        Board.Jis => "JIS",
        Board.Iso => "ISO",
        Board.Abnt2 => "ABNT2",
        Board.Programmable => "プログラマブル",
        _ => "ANSI / US"
    };

    private static string Availability(PhysicalKeyboard shape, Layout layout)
    {
        var missing = shape.Missing(layout);
        if (missing.Count == 0) return "配列図に必要な文字キーがすべてあります。";
        string names = string.Join("、", missing.Take(6).Select(key => key.Label(shape.Board)));
        string more = missing.Count > 6 ? $" ほか{missing.Count - 6}キー" : "";
        string hint = !layout.Supports(shape.Board) ? "試用するには規格か割り当てを変更してください。"
            : missing.Any(k => !shape.Board.HasKey(k)) ? "規格にないキーの割り当ては使えません。"
            : "必要に応じてキーボード側のレイヤーで入力してください。";
        var match = PhysicalCatalog.Suggest(layout, shape.Board);
        string suggestion = match == null ? "" : $" 全キーを表示できる物理配列は「{match.Name}」です。";
        return $"図にないキー　{names}{more}。{hint}{suggestion}";
    }

    private void PopulateLayers()
    {
        layers = DiagramLayer.Available(Current);
        LayerChoice.ItemsSource = layers.Select(item => item.Title(BoardType)).ToArray();
        int index = layers.ToList().IndexOf(layer);
        if (index < 0) layer = DiagramLayer.Base;
        LayerChoice.SelectedIndex = Math.Max(0, index);
        LayerChoice.Visibility = VisibleWhen(layers.Count > 1);
    }

    private void LayerChanged(object sender, SelectionChangedEventArgs args)
    {
        if (updating || !ready || LayerChoice.SelectedIndex < 0 || LayerChoice.SelectedIndex >= layers.Count) return;
        layer = layers[LayerChoice.SelectedIndex];
        PaintOutputs();
        HighlightKeys();
    }

    private void BuildKeyboard()
    {
        painted = null;
        caps.Clear();
        positions.Clear();
        KeyRows.Children.Clear();
        foreach (var item in keyboard.Keys)
        {
            FrameworkElement element;
            if (item.Key == Key.None)
            {
                element = StaticKey(item.Label(BoardType), 14);
            }
            else
            {
                var cap = MakeCap(item);
                caps.Add(item.Key, cap);
                element = cap.Button;
            }
            positions.Add((element, item));
            KeyRows.Children.Add(element);
        }
        SizeDiagram(KeyScroll.ActualWidth);
        SetTabStop(selected != Key.None && caps.ContainsKey(selected) ? selected : ExampleKeys().First);
        BoardNote.Text = $"{Standard(BoardType)}　上はキーの位置、下は出力です。{Availability(keyboard, Current)}";
        PaintOutputs();
    }

    private static void Place(FrameworkElement element, Keycap item, double unit)
    {
        double gap = unit * Keycap.Gap;
        Canvas.SetLeft(element, item.X * unit + gap / 2);
        Canvas.SetTop(element, item.Y * unit + gap / 2);
        element.Width = item.Width * unit - gap;
        element.Height = item.Height * unit - gap;
        if (item.Angle == 0 || element.RenderTransform is RotateTransform) return;
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = new RotateTransform { Angle = item.Angle };
    }

    private void KeyScrollChanged(object sender, SizeChangedEventArgs e) => SizeDiagram(e.NewSize.Width);

    private void SizeDiagram(double width)
    {
        if (positions.Count == 0) return;
        double unit = Math.Clamp((width - 2) / keyboard.Width, 50, 76);
        KeyRows.Width = keyboard.Width * unit;
        KeyRows.Height = keyboard.Height * unit;
        foreach (var (element, key) in positions) Place(element, key, unit);
    }

    private static Viewbox Fit(UIElement content) => new()
    {
        Child = content,
        Stretch = Stretch.Uniform,
        StretchDirection = StretchDirection.DownOnly
    };

    private static TextBlock KeyLabel(string label, double fontSize)
    {
        var text = new TextBlock
        {
            Text = label,
            FontFamily = new FontFamily("Segoe UI, Yu Gothic UI"),
            FontSize = fontSize,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetAccessibilityView(text, AccessibilityView.Raw);
        return text;
    }

    private sealed partial class StaticKeyGroup : Grid
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new StaticKeyPeer(this);
    }

    private sealed partial class StaticKeyPeer(StaticKeyGroup key) : FrameworkElementAutomationPeer(key)
    {
        protected override string GetClassNameCore() => nameof(StaticKeyGroup);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override bool IsOffscreenCore()
        {
            var bounds = GetBoundingRectangleCore();
            return bounds.Width < 1 || bounds.Height < 1 || base.IsOffscreenCore();
        }
    }

    private static StaticKeyGroup StaticKey(string label, double fontSize, string? description = null)
    {
        var key = new StaticKeyGroup
        {
            Style = (Style)Application.Current.Resources["StaticCap"],
            Children = { Fit(KeyLabel(label, fontSize)) }
        };
        AutomationProperties.SetName(key, description ?? label);
        return key;
    }

    private void DrawPreview(PhysicalKeyboard device, Layout layout, DiagramLayer surface)
    {
        const double unit = 46;
        bool compare = !browsingBoards && ShowChanges.IsChecked == true;
        ChangeSummary.Visibility = VisibleWhen(compare);
        Dictionary<Key, DiagramChange> changes = [];
        if (compare)
        {
            changes = surface.Changes(device, Current, layout).ToDictionary(change => change.Key);
            int added = changes.Values.Count(change => change.Before == null);
            int removed = changes.Values.Count(change => change.After == null);
            int replaced = changes.Count - added - removed;
            ChangeSummary.Text = changes.Count == 0
                ? $"「{Current.Name}」と表示中のキーの出力は同じです。"
                : $"「{Current.Name}」と比較　変更{replaced}キー、追加{added}キー、解除{removed}キー。太枠は変更前 → 変更後、· は未設定、順は順押しの起点です。";
        }
        PreviewKeys.Children.Clear();
        PreviewKeys.Width = device.Width * unit;
        PreviewKeys.Height = device.Height * unit;
        for (int i = 0; i < device.Keys.Count; i++)
        {
            var item = device.Keys[i];
            if (shapeEditor != null)
            {
                var control = PositionButton(item, device.Board, i);
                Place(control, item, unit);
                PreviewKeys.Children.Add(control);
                continue;
            }
            string? output = item.Key == Key.None ? null : surface.Output(layout, item.Key);
            string caption = output switch
            {
                null => item.Label(device.Board),
                "→" when surface.IsPrefix(layout, item.Key) => item.Label(device.Board) + "→",
                _ => Caption(output)
            };
            string description = item.Label(device.Board) + (output == null ? "" : $"、{caption}");
            bool different = changes.TryGetValue(item.Key, out var change);
            if (different)
            {
                static string Value(string? text, bool prefix) => prefix ? "順" : text == null ? "·" : Caption(text);
                string before = Value(change.Before, change.WasPrefix);
                string after = Value(change.After, change.IsPrefix);
                caption = $"{item.Label(device.Board)}\n{before}→{after}";
                description = $"{item.Label(device.Board)}、{before} から {after}";
            }
            var key = StaticKey(caption, different ? 15 : output == null ? 14 : 22, description);
            if (different) key.BorderThickness = new Thickness(2, 2, 2, 4);
            ToolTipService.SetToolTip(key, description);
            Place(key, item, unit);
            PreviewKeys.Children.Add(key);
        }
    }

    private Button PositionButton(Keycap key, Board board, int index)
    {
        string name = key.Label(board);
        var button = new Button
        {
            Style = (Style)Application.Current.Resources[index == activeIndex ? "SelectedKey" : "Keycap"],
            Content = Fit(KeyLabel(name, 16)),
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(2),
            IsTabStop = false
        };
        AutomationProperties.SetAutomationId(button, $"Position_{index + 1}");
        AutomationProperties.SetName(button, $"キー{index + 1}、{name}");
        button.Click += (_, _) => SelectPosition(index);
        return button;
    }

    private static string Caption(string value) => value == " " ? "␣" : value;

    private Cap MakeCap(Keycap item)
    {
        Key key = item.Key;
        string label = item.Label(BoardType);
        var output = KeyLabel("", 20);
        var name = KeyLabel(label, 12);
        name.FontWeight = FontWeights.SemiBold;
        var content = new StackPanel { Spacing = 0, Children = { name, output } };
        var button = new Button
        {
            Content = Fit(content),
            Tag = key,
            IsTabStop = false,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(3, 1, 3, 2)
        };
        AutomationProperties.SetAutomationId(button, $"Key_{key}");
        button.Click += (_, _) =>
        {
            if (VisibleLayer.Binding(key) is Gesture g) ChooseGesture(g);
            else ChooseKey(key);
        };
        button.PreviewKeyDown += NavigateKeys;
        return new Cap(button, new KeyPosition(key, item.CenterY, item.CenterX), output, label);
    }

    private void PaintOutputs()
    {
        var surface = VisibleLayer;
        if (painted == surface) return;
        painted = surface;
        foreach (var (key, cap) in caps)
        {
            string? value = surface.Output(Current, key);
            string label = value == null ? "·" : Caption(value);
            cap.Output.Text = label;
            cap.Output.FontSize = label.Length > 2 ? 15 : 20;
            bool original = (value == null || cap.Label == value) && key is Key.Space or Key.NonConvert or Key.Convert;
            cap.Output.Visibility = VisibleWhen(!original);
            string name = $"{cap.Label}、{surface.Title(BoardType)}、" + (value == null ? "割り当てなし" : surface.IsPrefix(Current, key) ? "順押し" : label);
            AutomationProperties.SetName(cap.Button, name);
            ToolTipService.SetToolTip(cap.Button, name);
        }
    }
}
