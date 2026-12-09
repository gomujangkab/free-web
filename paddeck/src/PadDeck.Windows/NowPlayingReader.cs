using PadDeck.Core;
using Windows.Media.Control;

namespace PadDeck.WinApp;

/// <summary>Reads what the PC is playing from the Windows media overlay (Spotify, browsers, players…).</summary>
internal sealed class NowPlayingReader
{
    private readonly object _lock = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private NowPlaying? _last;
    private long _readAt = -10_000;

    public NowPlaying? Read()
    {
        lock (_lock)
        {
            // Several tablets may poll at once; one look per second is plenty.
            var now = Environment.TickCount64;
            if (now - _readAt < 900) return _last;
            _readAt = now;
            try
            {
                _manager ??= GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().GetAwaiter().GetResult();
                var session = _manager.GetCurrentSession();
                if (session == null) return _last = null;
                var props = session.TryGetMediaPropertiesAsync().AsTask().GetAwaiter().GetResult();
                var playing = session.GetPlaybackInfo()?.PlaybackStatus ==
                              GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                var title = props?.Title ?? "";
                return _last = title.Length == 0 && !playing ? null : new NowPlaying(title, props?.Artist ?? "", playing);
            }
            catch (Exception)
            {
                // Older Windows builds or a media app that misbehaves: show nothing rather than fail the pad.
                return _last = null;
            }
        }
    }
}
