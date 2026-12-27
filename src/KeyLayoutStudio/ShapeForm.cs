using KeyLayout.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private KeyboardEditor? shapeEditor;
    private bool loadingPosition;
    private int activeIndex;
    private Key[] shapeCodes = [];

    private void EditShape_Click(object sender, RoutedEventArgs e)
    {
        if (HighlightedResult is not PhysicalKeyboard original) return;
        BeginShapeEditor(new KeyboardEditor(original));
    }

    private void BeginShapeEditor(KeyboardEditor draft)
    {
        shapeEditor = draft;
        activeIndex = 0;
        string candidate = draft.Current.Name;
        string stem = CatalogText.Shorten(candidate, 50);
        int number = 1;
        while (library.ContainsKeyboard(candidate)) candidate = $"{stem} のコピー {number++}";
        ShapeName.Text = candidate;
        SetShapeMode(true);
        LoadPosition();
        ShapeForm.ChangeView(null, 0, null, true);
        PreviewPanel.ChangeView(null, 0, null, true);
        ShapeName.Focus(FocusState.Programmatic);
    }

    private void SetShapeMode(bool editing)
    {
        PickerTitle.Text = editing ? "物理配列を編集" : "物理配列を選ぶ";
        ListArea.Visibility = SearchTools.Visibility = VisibleWhen(!editing);
        ShapeForm.Visibility = UndoPosition.Visibility = VisibleWhen(editing);
        EditShape.Visibility = ExportKeyboard.Visibility = Favorite.Visibility = VisibleWhen(!editing);
        UseCaption.Text = editing ? "複製して保存" : "選択する";
        AutomationProperties.SetName(UseSelection, UseCaption.Text);
    }

    private void LeaveShapeEditor()
    {
        shapeEditor = null;
        SetShapeMode(false);
        ShapeStatus.Visibility = Visibility.Collapsed;
        RefreshCatalog(HighlightedResult);
        EditShape.Focus(FocusState.Programmatic);
    }

    private void LoadPosition()
    {
        if (shapeEditor == null) return;
        loadingPosition = true;
        var device = shapeEditor.Current;
        activeIndex = Math.Clamp(activeIndex, 0, device.Keys.Count - 1);
        var cap = device.Keys[activeIndex];
        ShapeStandard.ItemsSource = Enum.GetValues<Board>().Select(Standard).ToArray();
        ShapeStandard.SelectedIndex = (int)device.Board;
        PositionList.ItemsSource = device.Keys.Select((item, index) => $"{index + 1}　{item.Label(device.Board)}").ToArray();
        PositionList.SelectedIndex = activeIndex;
        shapeCodes = [Key.None, .. Enum.GetValues<Key>().Where(key => device.Board.HasKey(key))];
        ShapeCode.ItemsSource = shapeCodes.Select(key => key == Key.None ? "図のみ" : key.Label(device.Board)).ToArray();
        ShapeCode.SelectedIndex = Array.IndexOf(shapeCodes, cap.Key);
        ShapeLegend.Text = cap.Legend ?? "";
        ShapeLegend.PlaceholderText = cap.Label(device.Board);
        ShapeX.Value = cap.X;
        ShapeY.Value = cap.Y;
        ShapeWidth.Value = cap.Width;
        ShapeHeight.Value = cap.Height;
        ShapeRotation.Value = cap.Angle;
        ShapeStatus.Visibility = ShapeError.Visibility = Visibility.Collapsed;
        ResultCount.Text = $"{device.Keys.Count}キー　入力キー{device.Keys.Count(item => item.Key != Key.None)}個";
        PreviewName.Text = $"キー{activeIndex + 1}　{cap.Label(device.Board)}";
        PreviewSummary.Text = "配列図か一覧でキーを選びます。文字キー1個の幅と高さを1として、左上の位置と中心まわりの回転角を入力します。";
        PreviewNote.Text = "入力キーはキーボードがWindowsに伝えるキーに合わせます。「図のみ」は表示専用です。規格を変えると使えないキーは表示専用になります。";
        PreviewSource.Text = device.HasInputs
            ? "保存してもファームウェアやWindowsの設定は変わりません。"
            : "保存するには、入力キーを1つ以上指定してください。";
        PreviewLayer.Visibility = Visibility.Collapsed;
        UndoPosition.IsEnabled = shapeEditor.CanUndo;
        AddPosition.IsEnabled = device.Keys.Count < 256;
        RemovePosition.IsEnabled = device.Keys.Count > 1;
        DrawPreview(device, Current, DiagramLayer.Base);
        loadingPosition = false;
    }

    private bool ChangeShape(Action<KeyboardEditor> change)
    {
        if (shapeEditor == null) return false;
        try
        {
            change(shapeEditor);
            return true;
        }
        catch (ArgumentException error)
        {
            ShapeError.Text = ShapeStatus.Text = error.Message.Split(" (", StringSplitOptions.None)[0];
            ShapeError.Visibility = ShapeStatus.Visibility = Visibility.Visible;
            loadingPosition = true;
            PositionList.SelectedIndex = activeIndex;
            ShapeStandard.SelectedIndex = (int)shapeEditor.Current.Board;
            loadingPosition = false;
            return false;
        }
    }

    private bool CommitPosition() => ChangeShape(draft =>
    {
        string label = ShapeLegend.Text.Trim();
        if (ShapeCode.SelectedIndex < 0) throw new ArgumentException("入力キーを選んでください。");
        var code = shapeCodes[ShapeCode.SelectedIndex];
        var cap = new Keycap(code, label.Length == 0 ? null : label, ShapeX.Value, ShapeY.Value,
            ShapeWidth.Value, ShapeHeight.Value, ShapeRotation.Value);
        draft.Change(activeIndex, cap);
    });

    private void ShapeStandardChanged(object sender, SelectionChangedEventArgs args)
    {
        if (loadingPosition || shapeEditor == null || ShapeStandard.SelectedIndex < 0) return;
        var board = (Board)ShapeStandard.SelectedIndex;
        if (CommitPosition() && ChangeShape(draft => draft.ChangeBoard(board))) LoadPosition();
    }

    private void ShapeCodeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (loadingPosition || shapeEditor == null || ShapeCode.SelectedIndex < 0) return;
        Key code = shapeCodes[ShapeCode.SelectedIndex];
        var device = shapeEditor.Current;
        ShapeLegend.Text = code == Key.None ? device.Keys[activeIndex].Label(device.Board) : "";
        ShapeLegend.PlaceholderText = code == Key.None ? "刻印" : code.Label(device.Board);
    }

    private void PositionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!loadingPosition && PositionList.SelectedIndex >= 0) SelectPosition(PositionList.SelectedIndex);
    }

    private void SelectPosition(int index)
    {
        if (shapeEditor == null || !CommitPosition()) return;
        activeIndex = index;
        LoadPosition();
    }

    private void ApplyPosition_Click(object sender, RoutedEventArgs e)
    {
        if (CommitPosition()) LoadPosition();
    }

    private void AddPosition_Click(object sender, RoutedEventArgs e)
    {
        if (CommitPosition() && ChangeShape(draft => activeIndex = draft.Add())) LoadPosition();
    }

    private void RemovePosition_Click(object sender, RoutedEventArgs e)
    {
        if (ChangeShape(draft => draft.Remove(activeIndex))) LoadPosition();
    }

    private void UndoPosition_Click(object sender, RoutedEventArgs e)
    {
        if (ChangeShape(draft => draft.Undo())) LoadPosition();
    }

    private void SaveKeyboard()
    {
        if (shapeEditor == null || !CommitPosition()) return;
        PhysicalKeyboard? copy = null;
        Library? changed = null;
        if (!ChangeShape(draft =>
        {
            copy = draft.Copy(ShapeName.Text);
            changed = library.AddKeyboard(copy);
        }) || copy == null || changed == null || !Persist(changed)) return;
        shapeEditor = null;
        ShapeStatus.Visibility = Visibility.Collapsed;
        SetShapeMode(false);
        CloseCatalog();
        SelectKeyboard(copy);
        Notify($"「{copy.Name}」を保存しました。");
    }
}
