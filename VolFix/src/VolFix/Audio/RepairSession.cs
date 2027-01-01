using System.Collections.Concurrent;
using NAudio.CoreAudioApi;
using VolFix.Core;
using VolFix.Storage;

namespace VolFix.Audio;

internal enum RepairState { Waiting, Paused, Monitoring, Ready, MediaPlaying, Recovering, Error }

internal sealed class RepairSession : IDisposable
{
    private readonly SilentPlayer player;
    private readonly MMDevice device;
    private readonly AudioEndpointVolume volume;
    private readonly Guid ownContext = Guid.NewGuid();
    private readonly RepairPolicy policy = new();
    private readonly ConcurrentQueue<Change> events = new();
    private readonly record struct Change(long Time, int Level, bool Muted, Guid Context);
    private int level;
    private bool muted;
    public string EndpointId { get; }
    public string DeviceName { get; }

    public RepairSession(MMDeviceEnumerator audio, AudioDevice target, string mediaSubtitle)
    {
        EndpointId = target.EndpointId;
        DeviceName = target.Name;
        device = audio.GetDevice(EndpointId);
        try
        {
            volume = device.AudioEndpointVolume;
            volume.NotificationGuid = ownContext;
            volume.OnVolumeNotification += OnVolume;
            level = Percent(volume.MasterVolumeLevelScalar);
            muted = volume.Mute;
            player = new SilentPlayer(target.Name, mediaSubtitle);
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    private static int Percent(float value) => (int)Math.Round(value * 100, MidpointRounding.AwayFromZero);

    private void OnVolume(AudioVolumeNotificationData data)
    {
        if (data.EventContext != ownContext)
            events.Enqueue(new Change(Environment.TickCount64, Percent(data.MasterVolume), data.Muted, data.EventContext));
    }

    public RepairState Update(MMDeviceEnumerator audio, int delay, string mediaSubtitle)
    {
        player.UpdateSubtitle(mediaSubtitle);
        while (events.TryDequeue(out var item))
        {
            if (level == item.Level && muted == item.Muted) continue;
            LocalData.Log($"Volume {level}% → {item.Level}% · muted {item.Muted} · {item.Context}");
            if (item.Muted || muted != item.Muted && level == item.Level) policy.Cancel();
            else policy.VolumeChanged(item.Time, level, item.Level, item.Muted, item.Context);
            level = item.Level;
            muted = item.Muted;
        }

        bool playing = player.HasCompetingPlayer();
        long now = Environment.TickCount64;
        bool visible = policy.UpdatePlayback(now, playing, delay);
        player.SetCard(visible);
        bool selected = player.IsSelected();
        if (playing) return RepairState.MediaPlaying;
        if (!visible) return RepairState.Recovering;

        if (policy.TakeWrite(now, level, muted, selected) is { } write
            && DeviceCatalog.DefaultId(audio) == EndpointId && !player.HasCompetingPlayer()
            && player.IsSelected() && !volume.Mute && Percent(volume.MasterVolumeLevelScalar) == level
            && events.IsEmpty)
        {
            volume.MasterVolumeLevelScalar = write.Target / 100f;
            LocalData.Log($"{write.Reason} · {level}% → {write.Target}%");
            level = Percent(volume.MasterVolumeLevelScalar);
        }
        return selected ? RepairState.Ready : RepairState.Monitoring;
    }

    public void Dispose()
    {
        volume.OnVolumeNotification -= OnVolume;
        try { player.Dispose(); }
        finally { device.Dispose(); }
    }
}
