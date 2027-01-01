using System.Diagnostics;
using System.IO;
using System.Text;
using Windows.Media;
using Windows.Media.Control;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;
using VolFix.Storage;

namespace VolFix.Audio;

// Own the player and both backing streams together. A hidden transport card
// does not interrupt the underlying PCM stream or create a second session.
internal sealed class SilentPlayer : IDisposable
{
    private readonly IRandomAccessStream sound;
    private readonly RandomAccessStreamReference? artwork;
    private readonly MediaSource source;
    private readonly MediaPlayer player;
    private readonly MediaPlaybackItem item;
    private string subtitle;
    private readonly GlobalSystemMediaTransportControlsSessionManager sessions;
    private readonly Stopwatch age = Stopwatch.StartNew();
    private long lastPosition = -1;
    private long checkAt = 1200;
    private bool selected;
    private bool listed;

    public SilentPlayer(string name, string subtitle)
    {
        try
        {
            var request = GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask();
            sessions = request.WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            sound = CreateWave().AsRandomAccessStream();
            artwork = GetArtwork();

            source = MediaSource.CreateFromStream(sound, "audio/wav");
            item = new MediaPlaybackItem(source);
            var display = item.GetDisplayProperties();
            display.Type = MediaPlaybackType.Music;
            display.MusicProperties.Title = name;
            display.MusicProperties.Artist = subtitle;
            this.subtitle = subtitle;
            if (artwork != null) display.Thumbnail = artwork;
            item.ApplyDisplayProperties(display);

            player = new MediaPlayer();
            var buttons = player.CommandManager;
            buttons.IsEnabled = true;
            foreach (var behavior in new[] { buttons.PlayBehavior, buttons.PauseBehavior, buttons.NextBehavior,
                         buttons.PreviousBehavior, buttons.PositionBehavior, buttons.FastForwardBehavior,
                         buttons.RewindBehavior })
                behavior.EnablingRule = MediaCommandEnablingRule.Never;

            player.SystemMediaTransportControls.IsStopEnabled = false;
            player.IsLoopingEnabled = true;
            player.Source = item;
            player.Play();
            LocalData.Log($"Silent loop started · {name}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void UpdateSubtitle(string value)
    {
        if (subtitle == value) return;
        var display = item.GetDisplayProperties();
        display.MusicProperties.Artist = value;
        item.ApplyDisplayProperties(display);
        subtitle = value;
    }

    private static RandomAccessStreamReference? GetArtwork()
    {
        try
        {
            // A file-backed stream gives the shell a stable handle and image/png content type.
            var file = StorageFile.GetFileFromPathAsync(LocalData.GetCoverFile()).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            return RandomAccessStreamReference.CreateFromFile(file);
        }
        catch (Exception ex)
        {
            LocalData.Log("Artwork unavailable · " + ex.Message);
            return null;
        }
    }

    private static bool IsOurs(GlobalSystemMediaTransportControlsSession session) =>
        session.SourceAppUserModelId.Equals(ShellIdentity.Id, StringComparison.OrdinalIgnoreCase) ||
        session.SourceAppUserModelId.EndsWith("VolFix.exe", StringComparison.OrdinalIgnoreCase);

    public bool HasCompetingPlayer()
    {
        CheckProgress();
        bool found = false;
        bool competing = false;
        foreach (var session in sessions.GetSessions())
        {
            if (IsOurs(session)) found = true;
            else if (session.GetPlaybackInfo()?.PlaybackStatus is
                     GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing or
                     GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing)
                competing = true;
        }
        if (found != listed)
        {
            listed = found;
            LocalData.Log(found ? "Windows listed the VolFix media card" : "Windows removed the VolFix media card");
        }
        return competing;
    }

    public void SetCard(bool visible)
    {
        var controls = player.SystemMediaTransportControls;
        if (controls.IsStopEnabled == visible) return;
        controls.IsStopEnabled = visible;
        LocalData.Log(visible ? "Requested media card" : "Hid media card for another player");
    }

    public bool IsSelected()
    {
        var current = sessions.GetCurrentSession();
        bool active = current is not null && IsOurs(current)
            && current.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
            && player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;
        if (active != selected)
        {
            selected = active;
            LocalData.Log(active ? "VolFix is the current media session" : "Yielded media control");
        }
        return active;
    }

    private void CheckProgress()
    {
        if (age.ElapsedMilliseconds < checkAt) return;
        checkAt = age.ElapsedMilliseconds + 1500;
        var playback = player.PlaybackSession;
        var position = playback.Position.Ticks;
        if (playback.PlaybackState != MediaPlaybackState.Playing || position == lastPosition)
            throw new InvalidOperationException($"Silent loop interrupted · {playback.PlaybackState}");
        lastPosition = position;
    }

    private static MemoryStream CreateWave()
    {
        const int sampleRate = 16000;
        const int bytesPerFrame = 2;
        const int size = sampleRate * bytesPerFrame * 2;
        var stream = new MemoryStream(44 + size);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8);
        writer.Write(36 + size);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * bytesPerFrame);
        writer.Write((short)bytesPerFrame);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        stream.SetLength(size + 44);
        stream.Position = 0;
        return stream;
    }

    public void Dispose()
    {
        player?.Dispose();
        source?.Dispose();
        sound?.Dispose();
    }
}
