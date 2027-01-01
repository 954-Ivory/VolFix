using System.Diagnostics;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VolFix.Audio;
using VolFix.Core;
using VolFix.Resources;
using VolFix.Storage;

namespace VolFix.ViewModels;

internal enum StatusTone { Inactive, Running, Yielding }

internal sealed class DeviceRow(AudioDevice device, TrayModel owner) : ObservableObject
{
    public AudioDevice Device => device;
    public string Label => device.IsDefault ? owner.Text.Format("CurrentOutput", device.Name)
        : device.Connected ? owner.Text.Format("Connected", device.Name) : device.Name;
    public string ActionTip => owner.Text.Format(Enabled ? "DeactivateDevice" : "ActivateDevice", device.Name);

    internal void RefreshLabel()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(ActionTip));
    }

    public bool Enabled
    {
        get => owner.Settings.Includes(device.Key);
        set
        {
            owner.Save(owner.Settings.WithDevice(device.Key, value));
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActionTip));
        }
    }
}

internal sealed partial class TrayModel : ObservableObject, IDisposable
{
    private readonly AudioEngine engine;
    private Snapshot snapshot = new([], RepairState.Waiting);
    public Preferences Settings { get; private set; } = LocalData.Load();
    public IReadOnlyList<DeviceRow> Devices { get; private set; } = [];
    public UiText Text { get; private set; }
    public string PauseLabel => Text[Settings.Enabled ? "Pause" : "Resume"];
    public bool IsPaused => !Settings.Enabled;
    private AudioDevice? Current => snapshot.Devices.FirstOrDefault(d => d.IsDefault);
    public string StatusLine => Current is { } device ? Text.Format("StatusWithDevice", Status.Text, device.Name) : Status.Text;
    public StatusTone Indicator => Status.Tone;
    public string DeviceLabel => Text[Devices.Count == 0 ? "NoDevices" : "Devices"];
    public bool CanRepair => Settings.ShouldRepair(Current);
    public string ActionLabel => Text[CanRepair ? "Reactivate" : IsPaused ? "Resume" :
        Current != null ? "ActivateCurrent" : "Refresh"];

    private (string Text, StatusTone Tone) Status => snapshot.State switch
    {
        _ when IsPaused => (Text["Paused"], StatusTone.Inactive),
        RepairState.Error => (Text["Retrying"], StatusTone.Inactive),
        _ when Current is null => (Text["WaitingForOutput"], StatusTone.Inactive),
        _ when !CanRepair => (Text["Inactive"], StatusTone.Inactive),
        RepairState.Ready => (Text["Active"], StatusTone.Running),
        RepairState.MediaPlaying => (Text["MediaPlaying"], StatusTone.Yielding),
        RepairState.Monitoring => (Text["WaitingForControl"], StatusTone.Yielding),
        RepairState.Recovering => (Text["Recovering"], StatusTone.Yielding),
        _ => (Text["Starting"], StatusTone.Inactive)
    };

    public string DelayLabel => Text.Delay(Settings.ResumeDelayMs);

    public bool StartAtLogin
    {
        get => LocalData.StartAtLogin;
        set
        {
            try { LocalData.StartAtLogin = value; }
            catch (Exception ex) { ShowError(Text["LoginError"], ex); }
            OnPropertyChanged();
        }
    }

    public TrayModel()
    {
        var dispatcher = Application.Current.Dispatcher;
        Text = new UiText(Settings.Language, CultureInfo.CurrentUICulture);
        engine = new AudioEngine(Settings, Text["MediaSubtitle"], next => dispatcher.InvokeAsync(() => Update(next)));
    }

    private void Update(Snapshot next)
    {
        bool changed = !snapshot.Devices.SequenceEqual(next.Devices);
        snapshot = next;
        if (changed)
        {
            Devices = next.Devices.Select(d => new DeviceRow(d, this)).ToArray();
            OnPropertyChanged(nameof(Devices));
            OnPropertyChanged(nameof(DeviceLabel));
        }
        NotifyStatus();
    }

    private void NotifyStatus()
    {
        OnPropertyChanged(nameof(StatusLine));
        OnPropertyChanged(nameof(Indicator));
        OnPropertyChanged(nameof(CanRepair));
        OnPropertyChanged(nameof(ActionLabel));
        OnPropertyChanged(nameof(PauseLabel));
        OnPropertyChanged(nameof(IsPaused));
    }

    internal void Save(Preferences next)
    {
        if (Settings == next) return;
        try
        {
            LocalData.Save(next);
        }
        catch (Exception ex)
        {
            ShowError(Text["SaveError"], ex);
            return;
        }

        bool languageChanged = next.Language != Settings.Language;
        Settings = next;
        if (languageChanged)
        {
            Text = new UiText(next.Language, CultureInfo.CurrentUICulture);
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(DeviceLabel));
            foreach (var row in Devices) row.RefreshLabel();
        }
        engine.Configure(next, Text["MediaSubtitle"]);
        OnPropertyChanged(nameof(DelayLabel));
        NotifyStatus();
    }

    [RelayCommand]
    private void MainAction()
    {
        if (IsPaused) TogglePause();
        else if (CanRepair)
        {
            snapshot = snapshot with { State = RepairState.Waiting };
            NotifyStatus();
            engine.Reconnect();
        }
        else if (Devices.FirstOrDefault(row => row.Device.IsDefault) is { } row) row.Enabled = true;
        else Refresh();
    }

    [RelayCommand]
    private void TogglePause() => Save(Settings with { Enabled = !Settings.Enabled });

    [RelayCommand]
    private void Refresh() => engine.Refresh();

    [RelayCommand]
    private void OpenLog()
    {
        try { Process.Start(new ProcessStartInfo(LocalData.LogFile) { UseShellExecute = true }); }
        catch (Exception ex) { ShowError(Text.Format("LogError", LocalData.LogFile), ex); }
    }

    private static void ShowError(string message, Exception error)
    {
        LocalData.Log(error.ToString());
        MessageBox.Show(message, "VolFix", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public void Dispose() => engine.Dispose();
}
