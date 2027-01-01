using NAudio.CoreAudioApi;
using VolFix.Core;
using VolFix.Storage;

namespace VolFix.Audio;

internal sealed record Snapshot(AudioDevice[] Devices, RepairState State);

/// <summary>One worker owns all endpoint and media objects. Callbacks only signal work.</summary>
internal sealed class AudioEngine : IDisposable
{
    private readonly Action<Snapshot> publish;
    private readonly Thread worker;
    private readonly AutoResetEvent wake = new(false);
    private sealed record Configuration(Preferences Settings, string MediaSubtitle);
    private volatile Configuration configuration;
    private volatile bool stopping;
    private int refresh = 1;
    private int restart;
    private Snapshot? last;

    public AudioEngine(Preferences initial, string mediaSubtitle, Action<Snapshot> publish)
    {
        this.publish = publish;
        configuration = new(initial, mediaSubtitle);
        worker = new Thread(Run) { Name = "VolFix Audio", IsBackground = true };
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }

    public void Configure(Preferences value, string mediaSubtitle)
    {
        configuration = new(value, mediaSubtitle);
        wake.Set();
    }

    public void Refresh()
    {
        Interlocked.Exchange(ref refresh, 1);
        if (!stopping) wake.Set();
    }

    public void Reconnect()
    {
        Interlocked.Exchange(ref restart, 1);
        Refresh();
    }

    private void Report(AudioDevice[] devices, RepairState state)
    {
        if (last?.State == state && last.Devices.SequenceEqual(devices)) return;
        last = new Snapshot(devices, state);
        publish(last);
    }

    private void Run()
    {
        while (!stopping)
        {
            try { MonitorDevices(); }
            catch (Exception ex)
            {
                LocalData.Log(ex.ToString());
                Report(last?.Devices ?? [], RepairState.Error);
                if (!stopping) wake.WaitOne(3000);
            }
        }
    }

    private void MonitorDevices()
    {
        using var audio = new MMDeviceEnumerator();
        using var notifications = audio.CreateNotificationClient(false);
        notifications.DefaultDeviceChanged += (_, _) => Refresh();
        notifications.DeviceStateChanged += (_, _) => Refresh();
        notifications.DeviceAdded += (_, _) => Refresh();
        notifications.DeviceRemoved += (_, _) => Refresh();

        AudioDevice[] devices = [];
        RepairSession? session = null;
        long scanAt = 0;
        try
        {
            while (!stopping)
            {
                var (settings, mediaSubtitle) = configuration;
                long now = Environment.TickCount64;
                if (Interlocked.Exchange(ref refresh, 0) != 0 || now >= scanAt)
                {
                    devices = DeviceCatalog.Read(audio);
                    scanAt = now + 15000;
                }
                var current = devices.FirstOrDefault(d => d.IsDefault);
                var target = settings.ShouldRepair(current) ? current : null;
                bool reconnect = Interlocked.Exchange(ref restart, 0) != 0;
                if (reconnect || session?.EndpointId != target?.EndpointId || session?.DeviceName != target?.Name)
                {
                    var previous = session;
                    session = null;
                    previous?.Dispose();
                    if (reconnect) Report(devices, RepairState.Waiting);
                }

                var state = settings.Enabled ? RepairState.Waiting : RepairState.Paused;
                if (target is not null)
                {
                    session ??= new RepairSession(audio, target, mediaSubtitle);
                    state = session.Update(audio, settings.ResumeDelayMs, mediaSubtitle);
                }
                Report(devices, state);
                wake.WaitOne(session is null ? 15000 : 125);
            }
        }
        finally { session?.Dispose(); }
    }

    public void Dispose()
    {
        stopping = true;
        wake.Set();
        if (worker.Join(3500)) wake.Dispose();
    }
}
