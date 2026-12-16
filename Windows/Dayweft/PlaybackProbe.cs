using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Dayweft;

// Windows selects the current session. Never enumerate sessions, request
// media properties (title/artist/artwork), open an audio stream or send controls.
internal sealed class PlaybackProbe : IDisposable
{
    private static readonly SemaphoreSlim Slot = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();

    internal static ContextFact? Classify(string? id, Status? state)
    {
        if (id?.ToLowerInvariant() is not ("spotify.exe" or "spotifyab.spotifymusic_zpdnekdrzrea0!spotify"
            or "microsoft.zunemusic_8wekyb3d8bbwe!microsoft.zunemusic" or "vlc.exe" or "wmplayer.exe"))
            return null;
        return state switch
        {
            Status.Playing => new("Media player", "Playing"),
            Status.Paused => new("Media player", "Paused"),
            _ => null
        };
    }

    internal async Task<ContextFact?> ReadAsync()
    {
        if (!Slot.Wait(0)) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(1200);
        var token = timeout.Token;
        var pending = Task.Run(async () =>
        {
            try
            {
                if (token.IsCancellationRequested) return null;
                var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (token.IsCancellationRequested) return null;
                var session = manager.GetCurrentSession();
                if (session == null || token.IsCancellationRequested) return null;
                var id = session.SourceAppUserModelId;
                if (Classify(id, Status.Playing) == null || token.IsCancellationRequested) return null;
                var state = session.GetPlaybackInfo()?.PlaybackStatus;
                if (token.IsCancellationRequested || manager.GetCurrentSession()?.SourceAppUserModelId != id)
                    return null;
                return Classify(id, state);
            }
            catch (Exception) { return null; } // OS access denied or player disappeared
            finally { Slot.Release(); }
        });
        try { return await pending.WaitAsync(token); }
        catch (OperationCanceledException) { return null; }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
