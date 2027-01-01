using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using VolFix.Resources;
using VolFix.ViewModels;
using Wpf.Ui.Appearance;
using Wpf.Ui.Tray.Controls;

namespace VolFix.Views;

// WPF UI needs an HWND to receive shell notifications. The host stays hidden.
public partial class TrayHost : Window
{
    private readonly TrayModel model;
    private readonly Dictionary<StatusTone, BitmapSource> icons = new();
    private readonly int taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private nint handle;

    internal TrayHost(TrayModel model)
    {
        this.model = model;
        InitializeComponent();
        DataContext = Tray.Menu!.DataContext = model;
        UpdateTooltip();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.StatusLine)) UpdateTooltip();
            if (e.PropertyName == nameof(model.Indicator)) UpdateIcon();
        };

        foreach (int delay in new[] { 0, 250, 500, 1000, 1500, 3000 })
        {
            var item = new MenuItem { Tag = delay, IsCheckable = true };
            item.Click += (_, _) => model.Save(model.Settings with { ResumeDelayMs = delay });
            DelayMenu.Items.Add(item);
        }
        foreach (string language in UiText.Languages.Prepend("system"))
        {
            var item = new MenuItem { Tag = language, IsCheckable = true, StaysOpenOnClick = true };
            item.Click += (_, _) =>
            {
                model.Save(model.Settings with { Language = language });
                RefreshMenuOptions();
            };
            LanguageMenu.Items.Add(item);
        }
        RefreshMenuOptions();
        Closed += (_, _) =>
        {
            Tray.Menu.IsOpen = false;
            Tray.Dispose();
        };
    }

    private void UpdateTooltip()
    {
        string text = model.StatusLine;
        Tray.TooltipText = "VolFix\n" + (text.Length > 110 ? text[..109] + "…" : text);
    }

    internal void Register()
    {
        SetTheme();
        // WPF-UI.Tray requires a connected presentation source.
        UpdateIcon();
        Show();
        handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(handle)?.AddHook(OnShellMessage);
        if (!Tray.IsRegistered) Tray.Register();
        Hide();
        if (!Tray.IsRegistered)
            throw new InvalidOperationException("Could not register the VolFix tray icon.");
    }

    private void UpdateIcon()
    {
        var tone = model.Indicator;
        if (!icons.TryGetValue(tone, out var icon))
        {
            int pixels = GetSystemMetricsForDpi(49, GetDpiForSystem()); // SM_CXSMICON
            icon = RenderTrayIcon(tone, pixels);
            icons.Add(tone, icon);
        }
        if (Tray.Icon != icon) Tray.Icon = icon;
    }

    private static BitmapSource RenderTrayIcon(StatusTone tone, int pixels)
    {
        var file = new Uri("pack://application:,,,/VolFix;component/Assets/VolFix.ico");
        var decoder = new IconBitmapDecoder(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames.OrderBy(f => Math.Abs(f.PixelWidth - pixels))
            .ThenByDescending(f => f.PixelWidth).First();
        var fill = (Brush)Application.Current.FindResource("Status" + tone);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(frame, new Rect(0, 0, pixels, pixels));
            // Align the dot and its outline to whole pixels, even on a 16 px taskbar.
            double radius = Math.Round(pixels * .36) / 2;
            double outer = radius + Math.Max(1, Math.Round(pixels * .06));
            var center = new Point(pixels - outer, pixels - outer);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(36, 26, 64)), null, center, outer, outer);
            context.DrawEllipse(fill, null, center, radius, radius);
        }
        var image = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return image;
    }

    private nint OnShellMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == 0x02E0) // WM_DPICHANGED
        {
            icons.Clear();
            UpdateIcon();
        }
        if (message == taskbarCreated && taskbarCreated != 0)
            Dispatcher.InvokeAsync(RegisterIcon);
        return 0;
    }

    private void RegisterIcon()
    {
        Show();
        Tray.Register();
        Hide();
    }

    private static void SetTheme()
    {
        bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;
        var theme = dark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        if (ApplicationThemeManager.GetAppTheme() != theme) ApplicationThemeManager.Apply(theme);
    }

    private void OpenMenu()
    {
        if (Tray.Menu!.IsOpen)
        {
            Tray.Menu.IsOpen = false;
            return;
        }
        SetForegroundWindow(handle);
        Tray.Menu.Placement = PlacementMode.MousePoint;
        Tray.Menu.IsOpen = true;
    }

    private void MenuOpened(object sender, RoutedEventArgs e)
    {
        SetTheme();
        model.RefreshCommand.Execute(null);
        RefreshMenuOptions();
    }

    private void RefreshMenuOptions()
    {
        foreach (MenuItem item in DelayMenu.Items)
        {
            int delay = (int)item.Tag;
            item.Header = model.Text.Delay(delay);
            item.IsChecked = delay == model.Settings.ResumeDelayMs;
        }
        foreach (MenuItem item in LanguageMenu.Items)
        {
            string language = (string)item.Tag;
            item.Header = model.Text.LanguageName(language);
            item.IsChecked = language == model.Text.Language;
        }
    }

    private void TrayClicked(NotifyIcon sender, RoutedEventArgs e) => OpenMenu();
    private void ExitClicked(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);
}
