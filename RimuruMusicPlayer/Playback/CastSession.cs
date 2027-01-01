using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Windows.Devices.Enumeration;
using Windows.Media.Casting;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using RimuruMusicPlayer.Contracts.Models;

namespace RimuruMusicPlayer.Playback;

// Windows casting requires a MediaPlayer source; never run it alongside audible BASS output.
internal sealed class CastSession : IDisposable
{
    private readonly SharedPlaybackState _state;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly MediaPlayer _player = new() { AutoPlay = false };
    private readonly CastingConnection? _connection;
    private MediaSource? _source;
    private bool _disposed;
    public string DeviceName { get; }
    public event Action? Ended;
    public event Action? Lost;

    public CastSession(SharedPlaybackState state, OutputTarget target, CastingDevice? receiver)
    {
        _state = state;
        DeviceName = target.Device.Name;
        if (target.IsEndpoint) _player.AudioDevice = target.Device;
        else
        {
            _connection = receiver!.CreateCastingConnection();
            _connection.ErrorOccurred += OnError;
            _connection.StateChanged += OnConnectionChanged;
        }
        _player.CommandManager.IsEnabled = false;
        _player.MediaEnded += OnEnded;
        _player.MediaFailed += OnMediaFailed;
        _state.PropertyChanged += OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(SharedPlaybackState.Volume) or nameof(SharedPlaybackState.IsMute)
            or nameof(SharedPlaybackState.Speed)) UpdateSettings();
    }

    private void UpdateSettings()
    {
        _player.Volume = Math.Clamp(_state.Volume / 100, 0, 1);
        _player.IsMuted = _state.IsMute;
        if (_player.PlaybackSession.CanPause && _player.PlaybackSession.PlaybackRate != _state.Speed)
            _player.PlaybackSession.PlaybackRate = _state.Speed;
    }

    public async Task LoadAsync(IDetailedSongInfoBase song, TimeSpan position, bool connect)
    {
        var source = song.IsOnline
            ? MediaSource.CreateFromUri(new Uri(song.Path))
            : MediaSource.CreateFromStorageFile(await StorageFile.GetFileFromPathAsync(song.Path));
        if (_disposed || !ReferenceEquals(_state.CurrentSong, song)) { source.Dispose(); return; }
        var previous = _source;
        _source = source;
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Ready(MediaPlayer sender, object args) => opened.TrySetResult();
        void Failed(MediaPlayer sender, MediaPlayerFailedEventArgs args) => opened.TrySetException(new InvalidOperationException(args.Error.ToString()));
        _player.MediaOpened += Ready;
        _player.MediaFailed += Failed;
        try
        {
            _player.Source = source;
            previous?.Dispose();
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(25));
            if (_disposed || _source != source) return;
            UpdateSettings();
            if (position > TimeSpan.Zero) Seek(position);
            if (connect && _connection is not null)
            {
                var status = await _connection.RequestStartCastingAsync(_player.GetAsCastingSource())
                    .AsTask().WaitAsync(TimeSpan.FromSeconds(30));
                if (status != CastingConnectionErrorStatus.Succeeded)
                    throw new InvalidOperationException(status.ToString());
            }
            if (!_disposed && _source == source)
                _state.TotalPlayingTime = _player.PlaybackSession.NaturalDuration > TimeSpan.Zero
                    ? _player.PlaybackSession.NaturalDuration : song.Duration;
        }
        finally
        {
            if (!_disposed)
            {
                _player.MediaOpened -= Ready;
                _player.MediaFailed -= Failed;
            }
        }
    }

    public void Play() => _player.Play();
    public void Pause() => _player.Pause();
    public TimeSpan Position => _player.PlaybackSession.Position;
    public void Seek(TimeSpan position)
    {
        if (_player.PlaybackSession.CanSeek) _player.PlaybackSession.Position = position;
    }

    private void OnEnded(MediaPlayer sender, object args) =>
        _dispatcher.TryEnqueue(() => { if (!_disposed) Ended?.Invoke(); });
    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args) => SignalLost();
    private void OnError(CastingConnection sender, CastingConnectionErrorOccurredEventArgs args) => SignalLost();
    private void OnConnectionChanged(CastingConnection sender, object args)
    {
        if (!_disposed && sender.State == CastingConnectionState.Disconnected) SignalLost();
    }
    private void SignalLost() => _dispatcher.TryEnqueue(() => { if (!_disposed) Lost?.Invoke(); });

    public async Task DisconnectAsync()
    {
        try { if (_connection != null) await _connection.DisconnectAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _state.PropertyChanged -= OnSettingsChanged;
        if (_connection != null)
        {
            _connection.ErrorOccurred -= OnError;
            _connection.StateChanged -= OnConnectionChanged;
        }
        _player.MediaEnded -= OnEnded;
        _player.MediaFailed -= OnMediaFailed;
        _connection?.Dispose();
        _player.Dispose();
        _source?.Dispose();
    }
}
