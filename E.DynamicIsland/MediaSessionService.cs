using Windows.Media.Control;
using Windows.Storage.Streams;

namespace E.DynamicIsland;

public sealed record MediaNow(string Title, string Artist, bool Playing, byte[]? Artwork);

public sealed class MediaSessionService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    private async Task<GlobalSystemMediaTransportControlsSession?> CurrentAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions = _manager.GetSessions();
            foreach (var session in sessions)
            {
                try { if (session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) return session; }
                catch { /* A player closed while Windows was listing its sessions. */ }
            }
            return _manager.GetCurrentSession() ?? sessions.FirstOrDefault();
        }
        catch { _manager = null; throw; }
    }

    public async Task<MediaNow?> ReadAsync()
    {
        var session = await CurrentAsync();
        if (session is null) return null;
        var properties = await session.TryGetMediaPropertiesAsync();
        if (properties is null || string.IsNullOrWhiteSpace(properties.Title)) return null;
        var playing = session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        byte[]? artwork = null;
        if (properties.Thumbnail is not null)
        {
            try
            {
                using var stream = await properties.Thumbnail.OpenReadAsync();
                var size = (uint)Math.Min(stream.Size, 2_000_000);
                if (size > 0)
                {
                    using var reader = new DataReader(stream.GetInputStreamAt(0));
                    var loaded = await reader.LoadAsync(size);
                    artwork = new byte[loaded];
                    reader.ReadBytes(artwork);
                }
            }
            catch { artwork = null; }
        }
        return new MediaNow(properties.Title.Trim(), properties.Artist?.Trim() ?? "", playing, artwork);
    }

    public async Task<bool> ControlAsync(string action)
    {
        var session = await CurrentAsync();
        if (session is null) return false;
        var controls = session.GetPlaybackInfo().Controls;
        return action switch
        {
            "previous" when controls.IsPreviousEnabled => await session.TrySkipPreviousAsync(),
            "next" when controls.IsNextEnabled => await session.TrySkipNextAsync(),
            "playpause" => await session.TryTogglePlayPauseAsync(),
            _ => false
        };
    }
}
