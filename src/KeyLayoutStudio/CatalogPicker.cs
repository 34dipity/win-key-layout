using KeyLayout.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private static readonly string[] SharedFilters = ["すべて", "お気に入り", "主な配列", "全キーを表示できる配列"];
    private static readonly string[] FeaturedLayouts =
    [
        "新下駄配列の練習", "NICOLA", "月2-263", "JISかな配列", "AZIK · かな", "QWERTY", "Dvorak",
        "Colemak", "Colemak-DH", "Workman", "Canary", "Graphite", "Gallium v2", "BÉPO"
    ];
    private static readonly string[] FeaturedBoards =
    [
        "JIS · 文字キー", "ANSI · 文字キー", "ISO · 文字キー", "JIS 109 · フルサイズ",
        "ANSI 87 · テンキーレス", "Corne", "Lily58", "Sofle", "Ferris", "TOTEM",
        "Planck · 4×12 2u", "Voyager", "Glove80", "縦ずれ · 親指シフト"
    ];

    private ICatalogItem[] catalog = [];
    private ICatalogItem[] filtered = [];
    private IReadOnlyList<DiagramLayer> previewLayers = [];
    private bool browsingBoards;
    private bool filtering;
    private string displayedQuery = "";
    private bool BrowsingCatalog => !filtering && shapeEditor == null && catalog.Length != 0;

    private ICatalogItem? HighlightedResult
    {
        get
        {
            int index = Results.SelectedIndex;
            return index >= 0 && index < filtered.Length ? filtered[index] : null;
        }
    }

    private void OpenCatalog_Click(object sender, RoutedEventArgs e) => OpenCatalog(ReferenceEquals(sender, Boards));

    private void OpenCatalog(bool physical)
    {
        EndCapture();
        browsingBoards = physical;
        filtering = true;
        var layouts = library.Saved.Select(layout => new LayoutEntry(layout, "保存済み", "Local", layout.Name, ""))
            .Concat(imported.Select(layout => new LayoutEntry(layout, "読み込み・下書き", "Draft", layout.Name, "")));
        var featured = browsingBoards ? FeaturedBoards : FeaturedLayouts;
        IEnumerable<ICatalogItem> source = browsingBoards
            ? library.SavedKeyboards.Concat(PhysicalCatalog.All)
            : layouts.Concat(LogicalCatalog.All);
        catalog = source.OrderBy(item =>
        {
            int priority = Array.IndexOf(featured, item.Name);
            return priority >= 0 ? priority : featured.Length;
        }).ToArray();
        ShowChanges.Visibility = VisibleWhen(!browsingBoards);
        ShowChanges.IsChecked = false;
        previewLayers = [];
        PickerTitle.Text = browsingBoards ? "物理配列を選ぶ" : "キー配列を選ぶ";
        Query.Text = "";
        Query.PlaceholderText = browsingBoards ? "機種名や形状で検索　例　Corne、縦ずれ、格子" : "配列名や上段の文字で検索　例　月、Colemak、qwfpg";
        Filter.ItemsSource = SharedFilters
            .Concat(catalog.Select(item => item.Category).Distinct()).ToArray();
        Filter.SelectedIndex = 0;
        EditShape.Visibility = ExportKeyboard.Visibility = VisibleWhen(browsingBoards);
        NewRows.Visibility = VisibleWhen(!browsingBoards);
        PickerArea.Visibility = Visibility.Visible;
        Top.Visibility = Body.Visibility = Visibility.Collapsed;
        filtering = false;
        RefreshCatalog(catalog.FirstOrDefault(item => ReferenceEquals(item, keyboard) || item is LayoutEntry entry && entry.Layout == editor.Original));
        Query.Focus(FocusState.Programmatic);
    }

    private void CloseCatalog()
    {
        filtering = true;
        PickerArea.Visibility = Visibility.Collapsed;
        Body.Visibility = Top.Visibility = Visibility.Visible;
        Results.ItemsSource = null;
        PreviewKeys.Children.Clear();
        filtered = catalog = [];
        filtering = false;
        (browsingBoards ? Boards : Layouts).Focus(FocusState.Programmatic);
    }

    private void RefreshCatalog(ICatalogItem? selectedItem = null)
    {
        filtering = true;
        var featured = browsingBoards ? FeaturedBoards : FeaturedLayouts;
        IEnumerable<ICatalogItem> pool = Filter.SelectedIndex switch
        {
            1 => catalog.Where(library.IsFavorite),
            2 => catalog.Where(item => featured.Contains(item.Name)),
            3 => catalog.Where(item => (item as PhysicalKeyboard ?? keyboard).Covers(PreviewLayout(item))),
            > 3 => catalog.Where(item => item.Category == Filter.SelectedItem as string),
            _ => catalog
        };
        displayedQuery = Query.Text;
        filtered = CatalogSearch.Filter(pool, displayedQuery).ToArray();
        Results.ItemsSource = filtered.Select(item =>
        {
            string mark = library.IsFavorite(item) ? "★  " : "";
            return $"{mark}{item.Name}　{item.Category}";
        }).ToArray();
        ResultCount.Text = $"{filtered.Length:N0} / {catalog.Length:N0}件";
        NoResults.Visibility = VisibleWhen(filtered.Length == 0);
        Results.SelectedIndex = filtered.Length == 0 ? -1 : Math.Max(0, Array.IndexOf(filtered, selectedItem));
        if (Results.SelectedItem != null) Results.ScrollIntoView(Results.SelectedItem);
        filtering = false;
        PreviewSelection();
    }

    private void SearchChanged(object sender, TextChangedEventArgs args)
    {
        if (BrowsingCatalog && Query.Text != displayedQuery) RefreshCatalog();
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs args)
    {
        if (BrowsingCatalog) RefreshCatalog();
    }

    private void ResultChanged(object sender, SelectionChangedEventArgs args)
    {
        if (BrowsingCatalog) PreviewSelection();
    }

    private Layout PreviewLayout(ICatalogItem item) =>
        item is LayoutEntry entry ? drafts.GetValueOrDefault(entry.Layout)?.Current ?? entry.Layout : Current;

    private void PreviewSelection()
    {
        var item = HighlightedResult;
        UseSelection.IsEnabled = EditShape.IsEnabled = ExportKeyboard.IsEnabled = item != null;
        PreviewPanel.Visibility = VisibleWhen(item != null);
        if (item == null) return;
        var device = item as PhysicalKeyboard ?? keyboard;
        var layout = PreviewLayout(item);
        string standard = Standard(device.Board);
        string input = layout.Script == Script.Kana ? "Microsoft IME・ローマ字入力" : "IMEオフ";
        PreviewName.Text = item.Name;
        PreviewSummary.Text = item is PhysicalKeyboard
            ? $"{device.Category}　{standard}　{device.Keys.Count}キー\n表示中の配列　{layout.Name}"
            : $"{item.Category}　{layout.Bindings.Count}件の割り当て　{input}\n物理配列　{device.Name}";
        PreviewNote.Text = Availability(device, layout);
        PreviewSource.Text = item switch
        {
            PhysicalKeyboard { Source: "Local" } => "保存した物理配列",
            PhysicalKeyboard physical => $"形状　{physical.Source}　刻印は標準的な割り当ての例です。",
            LayoutEntry { Source: "Local" } => "保存した配列",
            LayoutEntry { Source: "Draft" } => "未保存の下書き",
            LayoutEntry { Name: "さら配列 · かな", Source: "DvorakJ" } => "DvorakJの文字配列を基に、O単打を空白、SpaceとOを「わ」、無変換とOを「べ」に設定しています。",
            LayoutEntry { Name: "AZIK · かな", Source: "DvorakJ" } => "W → Oで「を」、W → S → Oで「うぉ」と入力します。DvorakJの文字配列を一部調整しています。",
            LayoutEntry { Name: "SKY · かな", Source: "DvorakJ" } => "DvorakJのローマ字配列を基に、かなを順押しで入力します。A → Aで「ん」と入力します。",
            LayoutEntry { Source: "shinespark" } => "DvorakJPの変換表を基に、3打鍵以内で確定するかなを収録しています。子音の繰り越しには対応していません。",
            LayoutEntry { Source: "DvorakJ" } => "DvorakJの文字配列を参照しています。編集命令と連続シフトには対応していません。",
            LayoutEntry { Source: "CLDR" } => "Unicode CLDRの通常とShiftの文字を表示します。AltGrやデッドキーの合成には対応していません。",
            LayoutEntry entry => $"出典　{entry.Source}",
            _ => ""
        };
        bool favorite = library.IsFavorite(item);
        Favorite.Visibility = VisibleWhen(item is not LayoutEntry { Source: "Draft" });
        FavoriteCaption.Text = favorite ? "お気に入りから外す" : "お気に入りに追加";
        FavoriteSymbol.Glyph = favorite ? "\uE735" : "\uE734";
        AutomationProperties.SetName(Favorite, FavoriteCaption.Text);
        filtering = true;
        int previous = PreviewLayer.SelectedIndex;
        var selectedLayer = previous >= 0 && previous < previewLayers.Count
            ? previewLayers[previous] : DiagramLayer.Base;
        previewLayers = DiagramLayer.Available(layout);
        PreviewLayer.ItemsSource = previewLayers.Select(l => l.Title(device.Board)).ToArray();
        int layerIndex = Math.Max(0, previewLayers.ToList().IndexOf(selectedLayer));
        PreviewLayer.SelectedIndex = layerIndex;
        PreviewLayer.Visibility = VisibleWhen(previewLayers.Count > 1);
        filtering = false;
        DrawPreview(device, layout, previewLayers[layerIndex]);
        PreviewPanel.ChangeView(null, 0, null, true);
    }

    private void PreviewLayerChanged(object sender, SelectionChangedEventArgs args) => RedrawPreview();

    private void Compare_Click(object sender, RoutedEventArgs args) => RedrawPreview();

    private void RedrawPreview()
    {
        int index = PreviewLayer.SelectedIndex;
        if (!BrowsingCatalog || index < 0 || index >= previewLayers.Count || HighlightedResult is not { } item) return;
        DrawPreview(item as PhysicalKeyboard ?? keyboard, PreviewLayout(item), previewLayers[index]);
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (HighlightedResult is { } item && Persist(library.ToggleFavorite(item))) RefreshCatalog(item);
    }

    private void AcceptResult()
    {
        if (shapeEditor != null)
        {
            SaveKeyboard();
            return;
        }
        if (HighlightedResult is not { } item) return;
        CloseCatalog();
        var updated = library.Remember(item);
        if (!ReferenceEquals(updated, library)) Persist(updated);
        if (item is PhysicalKeyboard board && !ReferenceEquals(board, keyboard)) SelectKeyboard(board);
        else if (item is LayoutEntry entry && entry.Layout != editor.Original) SelectLayout(entry.Layout);
    }

    private void DismissCatalog_Click(object sender, RoutedEventArgs e) => DismissPicker();

    private void DismissPicker()
    {
        if (shapeEditor == null) CloseCatalog();
        else LeaveShapeEditor();
    }

    private void UseSelection_Click(object sender, RoutedEventArgs e) => AcceptResult();

    private void ResultDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        for (var element = e.OriginalSource as DependencyObject; element != null && !ReferenceEquals(element, Results);
            element = VisualTreeHelper.GetParent(element))
        {
            if (element is not ListViewItem { IsSelected: true }) continue;
            AcceptResult();
            break;
        }
    }

    private void SearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Down || Results.SelectedItem == null) return;
        if (Results.ContainerFromIndex(Results.SelectedIndex) is ListViewItem row) row.Focus(FocusState.Keyboard);
        else Results.Focus(FocusState.Keyboard);
        e.Handled = true;
    }

    private void ResultKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            AcceptResult();
            e.Handled = true;
        }
    }

    private void PickerKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && !Filter.IsDropDownOpen && !PreviewLayer.IsDropDownOpen
            && !ShapeCode.IsDropDownOpen && !ShapeStandard.IsDropDownOpen && !PositionList.IsDropDownOpen)
        {
            DismissPicker();
            e.Handled = true;
        }
    }

    private void ArrangePicker(double width)
    {
        bool narrow = width < 820;
        bool compact = width < 560;
        PickerArea.Padding = width < 760 ? new Thickness(14, 8, 14, 14) : new Thickness(30, 16, 30, 24);
        PickerArea.RowSpacing = compact ? 8 : 16;
        PickerContent.ColumnSpacing = narrow ? 0 : 24;
        PickerContent.RowSpacing = narrow ? 12 : 0;
        PickerContent.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(340);
        PickerContent.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        PickerContent.RowDefinitions[1].Height = narrow ? new GridLength(1.35, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(PreviewPanel, narrow ? 1 : 0);
        Grid.SetColumn(PreviewPanel, narrow ? 0 : 1);
        SearchTools.RowSpacing = compact ? 8 : 0;
        SearchTools.ColumnSpacing = compact ? 0 : 16;
        SearchTools.ColumnDefinitions[1].Width = compact ? new GridLength(0) : new GridLength(220);
        Grid.SetColumn(Filter, compact ? 0 : 1);
        Grid.SetRow(Filter, compact ? 1 : 0);
        PickerActions.RowSpacing = compact ? 8 : 0;
        Grid.SetColumn(SelectionActions, compact ? 0 : 1);
        Grid.SetRow(SelectionActions, compact ? 1 : 0);
    }
}
