using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using RimuruMusicPlayer.Helpers;
using Windows.Media.Casting;
using Windows.Media.Playback;
using ZLogger;

namespace RimuruMusicPlayer.Playback;

public sealed partial class MusicPlayer
{
    private readonly DispatcherQueue _ui = DispatcherQueue.GetForCurrentThread();
    private CastSession? _cast;
    private bool _switchingOutput;
    public string? CastDeviceName => _cast?.DeviceName;

    internal async Task CastToAsync(OutputTarget target)
    {
        if (_switchingOutput || _cast is not null || State.CurrentSong is not { } song) return;
        if (string.IsNullOrWhiteSpace(song.Path)) throw new InvalidOperationException("No media source");
        _switchingOutput = true;
        var resume = State.PlayState == MediaPlaybackState.Playing;
        CastSession? candidate = null;
        try
        {
            var device = target.IsEndpoint ? null : await CastingDevice.FromIdAsync(target.Device.Id)
                .AsTask().WaitAsync(TimeSpan.FromSeconds(15));
            if ((!target.IsEndpoint && device is null) || State.CurrentSong != song)
                throw new InvalidOperationException("Device unavailable");
            candidate = new CastSession(State, target, device);
            await Pause();
            await candidate.LoadAsync(song, State.CurrentPlayingTime, true);
            if (State.CurrentSong != song) throw new OperationCanceledException();
            _cast = candidate;
            _cast.Ended += OnPlaybackEnded;
            _cast.Lost += CastLost;
            await _audioEngine.StopAsync();
            _switchingOutput = false;
            if (resume) await Play();
        }
        catch
        {
            _cast = null;
            candidate?.Dispose();
            _switchingOutput = false;
            if (resume && State.CurrentSong == song && State.PlayState == MediaPlaybackState.Paused) await Play();
            throw;
        }
        finally { _switchingOutput = false; }
    }

    private async void CastLost()
    {
        if (_cast is null || _switchingOutput) return;
        _logger.ZLogError($"{"Cast_Lost".GetLocalized()}");
        await DisconnectCastAsync(false);
    }

    public async Task DisconnectCastAsync(bool resume = true)
    {
        if (_cast is not { } cast || _switchingOutput) return;
        _switchingOutput = true;
        var song = State.CurrentSong;
        var wasPlaying = State.PlayState == MediaPlaybackState.Playing;
        var position = State.CurrentPlayingTime;
        try
        {
            cast.Lost -= CastLost;
            cast.Ended -= OnPlaybackEnded;
            _cast = null;
            await Pause();
            try { await cast.DisconnectAsync(); }
            catch (Exception ex) { _logger.ZLogInformation(ex, $"断开投放连接"); }
            if (song is null || song != State.CurrentSong || !await _audioEngine.LoadSongAsync()) return;
            await _audioEngine.SetPositionAsync(position.TotalSeconds);
            _switchingOutput = false;
            if (wasPlaying && resume) await Play();
        }
        catch (Exception ex) { _logger.ZLogError(ex, $"{"Cast_Lost".GetLocalized()}"); }
        finally { _switchingOutput = false; }
    }

    private Task SeekAsync(double seconds)
    {
        if (_cast is null) return _audioEngine.SetPositionAsync(seconds);
        _cast.Seek(TimeSpan.FromSeconds(seconds));
        State.CurrentPlayingTime = _cast.Position;
        return Task.CompletedTask;
    }
}
