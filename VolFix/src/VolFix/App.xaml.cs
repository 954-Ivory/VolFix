using System.Diagnostics;
using System.Windows;
using VolFix.Storage;
using VolFix.ViewModels;
using VolFix.Views;

namespace VolFix;

public partial class App : Application
{
    // Keep the name compatible with the original build. Existence alone is
    // the single-instance guard; starting another copy must never open a menu.
    private EventWaitHandle? instance;
    private TrayModel? model;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VolFix-Activate", out bool first);
        if (!first)
        {
            Shutdown();
            return;
        }

        try
        {
            using var process = Process.GetCurrentProcess();
            var started = process.StartTime;
            var source = e.Args.Contains("--background") ? "sign-in mode" : "normal mode";
            ShellIdentity.Initialize();
            model = new TrayModel();
            LocalData.Log($"Starting VolFix · {source} · process created at {started:HH:mm:ss.fff}");
            var window = new TrayHost(model);
            MainWindow = window;
            window.Register();
            LocalData.Log($"Tray ready · elapsed {(DateTime.Now - started).TotalMilliseconds:F0} ms");
        }
        catch (Exception ex)
        {
            LocalData.Log(ex.ToString());
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        model?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
