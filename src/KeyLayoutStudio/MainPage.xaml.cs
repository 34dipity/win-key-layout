using KeyLayout.Core;
using KeyLayout.Windows;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KeyLayoutStudio;

public sealed partial class MainPage : Page, IDisposable
{
    private readonly DesktopRemapper runtime = new();
    private readonly Dictionary<Layout, Editor> drafts = [];
    private readonly DispatcherQueueTimer pulse;
    private readonly DispatcherQueueTimer inputTimer;
    private MainWindow window = null!;
    private FrameworkElement root = null!;
    private Action<RuntimeStatus> showStatus = null!;
    private Library library = new();
    private Editor editor = new(Presets.Practice);
    private PracticeSession session = new(Presets.Practice);
    private Layout Current => editor.Current;
    private PhysicalKeyboard keyboard = PhysicalCatalog.Default;
    private Board BoardType => keyboard.Board;
    private bool Editing => Modes.SelectedItem == EditMode;
    private bool Practicing => Modes.SelectedItem == PracticeMode;
    private bool ready;
    private bool updating;
    private bool storageBlocked;
    private bool closing;

    public MainPage()
    {
        InitializeComponent();
        pulse = DispatcherQueue.CreateTimer();
        pulse.Interval = TimeSpan.FromMilliseconds(200);
        pulse.Tick += (_, _) =>
        {
            runtime.Pulse();
            RenderStatus();
        };
        inputTimer = DispatcherQueue.CreateTimer();
        inputTimer.Interval = TimeSpan.FromMilliseconds(10);
        inputTimer.Tick += (_, _) =>
        {
            session.Advance(Time);
            if (!session.Waiting)
            {
                inputTimer.Stop();
                RenderPractice();
            }
        };
    }

    internal void Connect(MainWindow host, FrameworkElement surface, Action<RuntimeStatus> display)
    {
        window = host;
        root = surface;
        showStatus = display;
        library = ReadLibrary();
        keyboard = library.OpeningKeyboard;
        ready = true;
        SelectLayout(library.OpeningLayout);
        RenderStatus();
        pulse.Start();
        Loaded += (_, _) => PracticePad.Focus(FocusState.Programmatic);
    }

    public void Dispose()
    {
        if (closing) return;
        closing = true;
        session.Clear();
        pulse.Stop();
        inputTimer.Stop();
        runtime.Dispose();
        GC.SuppressFinalize(this);
    }

    private void ModeChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!ready) return;
        EndCapture();
        session.Clear();
        Lookup.Text = "";
        ClearSelection();
        Body.ChangeView(null, 0, null, true);
        RefreshPage();
        if (sender.SelectedItem == TrialMode) RefreshApps();
    }

    private void SelectLayout(Layout layout)
    {
        updating = true;
        if (!drafts.TryGetValue(layout, out var draft))
        {
            draft = new Editor(layout);
            drafts[layout] = draft;
        }
        editor = draft;
        layer = DiagramLayer.Base;
        Lookup.Text = "";
        ClearSelection();
        updating = false;
        ResetPractice();
        RefreshPage();
    }

    private void SelectKeyboard(PhysicalKeyboard value)
    {
        keyboard = value;
        ArrangeWorkspace(ActualWidth);
        ClearSelection();
        Lookup.Text = "";
        ResetPractice();
        RefreshPage();
    }

    private void ResetPractice()
    {
        EndCapture();
        session.Clear();
        session = new PracticeSession(Current);
    }

    private void RefreshPage()
    {
        updating = true;
        bool trial = !Editing && !Practicing;
        LayoutsTitle.Text = Current.Name;
        BoardsTitle.Text = keyboard.Name;
        AutomationProperties.SetName(Layouts, $"キー配列を選ぶ、{Current.Name}");
        AutomationProperties.SetName(Boards, $"物理配列を選ぶ、{keyboard.Name}");
        Work.Visibility = VisibleWhen(!trial);
        TrialArea.Visibility = VisibleWhen(trial);
        LookupField.Visibility = VisibleWhen(!trial);
        PracticeArea.Visibility = VisibleWhen(Practicing);
        Timing.Visibility = VisibleWhen(Practicing && HasChords);
        DirectHint.Visibility = VisibleWhen(Practicing && !HasChords);
        EditArea.Visibility = VisibleWhen(Editing);
        if (!trial)
        {
            if (Editing && selected == Key.None) selected = Key.A;
            Threshold.Value = Current.WindowMs == 60 ? 100 : Current.WindowMs;
            PopulateLayers();
            BuildKeyboard();
            FillChoices();
            RenderPractice();
            UpdateSelection();
            RenderEditor();
        }
        updating = false;
        RefreshEligibility();
    }

    private bool HasChords => Current.Bindings.Keys.Any(g => g.IsPair);

    private void Theme_Click(object sender, RoutedEventArgs e) =>
        root.RequestedTheme = root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;

    private void PageSizeChanged(object sender, SizeChangedEventArgs e) => ArrangeWorkspace(e.NewSize.Width);

    private void ArrangeWorkspace(double width)
    {
        if (Workspace == null || PickerArea == null || width <= 0) return;
        var compact = width < 760;
        var narrow = width < Math.Max(1060, keyboard.Width * 50 + 444);
        ArrangePicker(width);
        Workspace.Padding = compact ? new Thickness(14, 6, 14, 24) : new Thickness(30, 12, 30, 32);
        Top.Padding = compact ? new Thickness(10, 4, 10, 8) : new Thickness(24, 8, 24, 12);
        Top.RowSpacing = compact ? 8 : 0;
        Selectors.RowSpacing = compact ? 10 : 0;
        Work.RowSpacing = narrow ? 24 : 0;
        Grid.SetColumn(FileTools, compact ? 0 : 1);
        Grid.SetRow(FileTools, compact ? 1 : 0);
        Grid.SetColumnSpan(FileTools, compact ? 2 : 1);
        Grid.SetColumnSpan(LayoutField, compact ? 3 : 1);
        Grid.SetColumn(BoardField, compact ? 0 : 1);
        Grid.SetRow(BoardField, compact ? 1 : 0);
        Grid.SetColumnSpan(BoardField, compact ? 3 : 1);
        Grid.SetColumn(LookupField, compact ? 0 : 2);
        Grid.SetRow(LookupField, compact ? 2 : 0);
        Grid.SetColumnSpan(LookupField, compact ? 3 : 1);
        Grid.SetColumnSpan(MainColumn, narrow ? 2 : 1);
        Grid.SetColumn(Sidebar, narrow ? 0 : 1);
        Grid.SetRow(Sidebar, narrow ? 1 : 0);
        Grid.SetColumnSpan(Sidebar, narrow ? 2 : 1);
        Work.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(350);
        Grid.SetColumnSpan(TrialForm, compact ? 2 : 1);
        Grid.SetColumn(TrialInfo, compact ? 0 : 1);
        Grid.SetRow(TrialInfo, compact ? 1 : 0);
        Grid.SetColumnSpan(TrialInfo, compact ? 2 : 1);
    }

    private void Notify(string message, bool error = false)
    {
        if (Notice.IsOpen && Notice.Message != message) Notice.IsOpen = false;
        Notice.Message = message;
        Notice.Severity = error ? InfoBarSeverity.Error : InfoBarSeverity.Informational;
        Notice.IsOpen = true;
    }

    private static Visibility VisibleWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
}
