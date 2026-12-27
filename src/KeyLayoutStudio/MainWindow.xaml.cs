using System.Runtime.InteropServices;
using KeyLayout.Windows;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace KeyLayoutStudio;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        Root.ActualThemeChanged += (_, _) => UpdateCaption();
        UpdateCaption();
        AppWindow.SetIcon("Assets/AppIcon.ico");
        var bounds = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        double scale = GetDpiForWindow(Win32Interop.GetWindowFromWindowId(AppWindow.Id)) / 96.0;
        int width = Math.Min((int)(1220 * scale), bounds.Width);
        int height = Math.Min((int)(840 * scale), bounds.Height);
        AppWindow.MoveAndResize(new RectInt32(bounds.X + (bounds.Width - width) / 2,
            bounds.Y + (bounds.Height - height) / 2, width, height));
        Studio.Connect(this, Root, ShowStatus);
        Closed += (_, _) => Studio.Dispose();
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated) Studio.EndCapture();
        };
    }

    private void UpdateCaption()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported()) return;
        var bar = AppWindow.TitleBar;
        bool contrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        bool dark = Root.ActualTheme == ElementTheme.Dark;
        var foreground = dark ? Colors.White : Colors.Black;
        var surface = dark ? Colors.Black : Colors.White;
        bar.ButtonForegroundColor = bar.ButtonInactiveForegroundColor = contrast ? null : foreground;
        bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = contrast ? null : surface;
        bar.ButtonHoverBackgroundColor = contrast ? null : foreground;
        bar.ButtonHoverForegroundColor = contrast ? null : surface;
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => Studio.StopAll();

    private void ShowStatus(RuntimeStatus status)
    {
        AppState.Text = status.Current == null ? "停止中"
            : status.IsTrial ? $"試用中　残り{status.SecondsLeft}秒"
            : status.Attached ? "適用中" : "待機中";
        Stop.Visibility = status.Current == null ? Visibility.Collapsed : Visibility.Visible;
    }

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);
}
