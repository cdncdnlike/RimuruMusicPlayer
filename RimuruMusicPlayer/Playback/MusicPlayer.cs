using Microsoft.Extensions.Logging;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.LyricRenderer;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;
using RimuruMusicPlayer.Services;
using Windows.ApplicationModel.ExtendedExecution;
using Windows.Media;
using Windows.Media.Playback;
using ZLinq;

namespace RimuruMusicPlayer.Playback;

public sealed partial class MusicPlayer : IDisposable
{
    private readonly ILogger _logger = LoggingService.CreateLogger<MusicPlayer>();
    private readonly AudioEngine _audioEngine;
    private readonly PlayQueueManager _queueManager;
    private readonly SMTCManager _smtcManager;
    private readonly LyricManager _lyricManager;

    /// <summary>
    /// 扩展执行会话，用于防止后台暂停
    /// </summary>
    private ExtendedExecutionSession? _extendedExecutionSession;

    /// <summary>
    /// 线程计时器
    /// </summary>
    private Timer? _positionUpdateTimer;

    /// <summary>
    /// 是否启用状态更新
    /// </summary>
    private bool _updatable = true;

    /// <summary>
    /// 播放失败计数
    /// </summary>
    private byte _failedCount = 0;

    /// <summary>
    /// 播放器共享状态
    /// </summary>
    public SharedPlaybackState State { get; set; }

    private readonly TaskCompletionSource _loadTcs = new();

    /// <summary>
    /// 等待加载完成
    /// </summary>
    /// <returns></returns>
    public Task WhenLoadedAsync() => _loadTcs.Task;

    /// <summary>
    /// 通知底部播放栏按钮状态变更事件
    /// </summary>
    public event Action<bool>? BarViewAvailabilityChanged;

    public MusicPlayer()
    {
        State = Data.PlayState = new();
        _audioEngine = new(State);
        _queueManager = Data.PlayQueueManager = new(State);
        _smtcManager = new(State);
        _lyricManager = Data.LyricManager = new(State);

        // 设置事件处理
        _audioEngine.PlaybackEnded += OnPlaybackEnded;
        _audioEngine.PlaybackFailed += OnPlaybackFailed;
        _queueManager.OnPlayQueueEmpty += ClearPlayQueue;
        _queueManager.OnCurrentSongRemoved += OnCurrentSongRemoved;
        _smtcManager.ButtonPressed += OnSMTCButtonPressed;
        _smtcManager.PlaybackPositionChangeRequested += OnSMTCPlaybackPositionChangeRequested;

        LoadStateAsync();
    }

    /// <summary>
    /// 播放结束回调
    /// </summary>
    private async void OnPlaybackEnded()
    {
        if (_updatable)
        {
            if (State.RepeatMode == RepeatState.RepeatOne)
            {
                State.CurrentPlayingTime = TimeSpan.Zero;
                await SeekAsync(0);
                await Play();
                _lyricManager.UpdateCurrentLyric();
                return;
            }
            PlayNextSong();
        }
    }

    /// <summary>
    /// 播放失败回调
    /// </summary>
    private void OnPlaybackFailed()
    {
        HandleSongNotAvailable(new PlaybackFailure("Playback_Stall", "BASS_SYNC_STALL"));
    }

    /// <summary>
    /// 播放不可用歌曲处理
    /// </summary>
    private async void HandleSongNotAvailable(PlaybackFailure failure)
    {
        if (State.CurrentSong is not { } song) return;
        _logger.SongPlaybackError(song, State.IsExclusiveMode, failure);
        if (RepeatState.RepeatOne == State.RepeatMode || song.IsOnline)
        {
            await Stop();
            return;
        }
        State.CurrentBriefSong?.IsPlayAvailable = false;
        _failedCount++;
        if (_failedCount >= 3)
        {
            _failedCount = 0;
            await Stop();
            return;
        }
        PlayNextSong();
    }

    /// <summary>
    /// SMTC按钮按下回调
    /// </summary>
    /// <param name="button"></param>
    private void OnSMTCButtonPressed(SystemMediaTransportControlsButton button)
    {
        switch (button)
        {
            case SystemMediaTransportControlsButton.Play:
            case SystemMediaTransportControlsButton.Pause:
                PlayPauseUpdate();
                break;
            case SystemMediaTransportControlsButton.Previous:
                PlayPreviousSong();
                break;
            case SystemMediaTransportControlsButton.Next:
                PlayNextSong();
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// SMTC播放位置更改请求回调
    /// </summary>
    /// <param name="time"></param>
    private async void OnSMTCPlaybackPositionChangeRequested(TimeSpan time)
    {
        if (time > State.TotalPlayingTime)
        {
            time = State.TotalPlayingTime;
        }
        State.CurrentPlayingTime = time;
        await SeekAsync(time.TotalSeconds);
        _lyricManager.UpdateCurrentLyric();
    }

    /// <summary>
    /// 按歌曲信息播放歌曲
    /// </summary>
    /// <param name="info"></param>
    public void PlaySelection(IBriefSongInfoBase song, string name,
        Func<IReadOnlyList<IBriefSongInfoBase>> getList) =>
        PlaySongByInfo(_queueManager.PrepareSelection(song, name, getList));

    public void PlaySongByInfo(IBriefSongInfoBase info)
    {
        var index =
            _queueManager
                .CurrentQueue.AsValueEnumerable()
                .FirstOrDefault(song => song.Song == info)
                ?.Index
            ?? 0;
        PlaySongByIndex(index, false);
    }

    /// <summary>
    /// 按索引歌曲信息播放歌曲
    /// </summary>
    /// <param name="info"></param>
    public void PlaySongByIndexedInfo(IndexedPlayQueueSong info)
    {
        PlaySongByIndex(info.Index);
    }

    /// <summary>
    /// 按索引播放歌曲
    /// </summary>
    /// <param name="index"></param>
    /// <param name="shouldStop"></param>
    private async void PlaySongByIndex(int index, bool shouldStop = false)
    {
        if (_switchingOutput) return;
        await Stop();
        State.PlayState = MediaPlaybackState.Buffering;
        if (index < 0 || index >= _queueManager.CurrentQueue.Count)
        {
            State.PlayState = MediaPlaybackState.Paused;
            return;
        }
        var songToPlay = _queueManager.CurrentQueue[index];
        State.CurrentBriefSong = songToPlay.Song;
        var current = await IDetailedSongInfoBase.CreateDetailedSongInfoAsync(
            songToPlay.Song, resolveMedia: true
        );
        if (!ReferenceEquals(State.CurrentBriefSong, songToPlay.Song)) return;
        State.CurrentPlayingTime = TimeSpan.Zero;
        State.CurrentSong = current;
        State.PlayQueueIndex = index;
        if (!State.CurrentSong.IsPlayAvailable)
        {
            var failure = (State.CurrentSong as DetailedCloudOnlineSongInfo)?.Failure
                ?? new PlaybackFailure("Playback_Metadata", "Playback_ReadFailed".GetLocalized());
            HandleSongNotAvailable(failure);
            State.PlayState = MediaPlaybackState.Paused;
            return;
        }
        var couldPlay = await SetSource();
        _lyricManager.GetSongLyric();
        _smtcManager.SetButtonsEnabled(true, true, true, true);
        if (!shouldStop && couldPlay)
        {
            await Play();
        }
        else
        {
            State.PlayState = MediaPlaybackState.Paused;
        }
    }

    /// <summary>
    /// 设置播放源
    /// </summary>
    /// <returns></returns>
    private async Task<bool> SetSource()
    {
        BarViewAvailabilityChanged?.Invoke(true);
        if (_cast is { } cast && State.CurrentSong is { } song)
        {
            try { await cast.LoadAsync(song, TimeSpan.Zero, false); }
            catch { CastLost(); return false; }
            if (_cast != cast || State.CurrentSong != song) return false;
        }
        else if (!await _audioEngine.LoadSongAsync())
        {
            return false;
        }
        _smtcManager.UpdateMediaInfo();
        await _smtcManager.SetCoverImageAndUpdateAsync();
        return true;
    }

    /// <summary>
    /// 播放上一曲
    /// </summary>
    public void PlayPreviousSong()
    {
        var prevIndex = _queueManager.GetPreviousSongIndex();
        PlaySongByIndex(prevIndex, false);
    }

    /// <summary>
    /// 播放下一曲
    /// </summary>
    public void PlayNextSong()
    {
        var (nextIndex, isLast) = _queueManager.GetNextSongIndex();
        PlaySongByIndex(nextIndex, isLast);
    }

    /// <summary>
    /// 清空播放队列(回调)
    /// </summary>
    public async void ClearPlayQueue()
    {
        _cast?.Dispose();
        _cast = null;
        await Stop();
        State.CurrentPlayingTime = TimeSpan.Zero;
        State.TotalPlayingTime = TimeSpan.Zero;
        _queueManager.Reset();
        _lyricManager.Reset();
        _smtcManager.SetButtonsEnabled(false, false, false, false);
        BarViewAvailabilityChanged?.Invoke(false);
    }

    /// <summary>
    /// 移除当前歌曲回调
    /// </summary>
    private void OnCurrentSongRemoved()
    {
        var shouldStop = !(State.PlayState == MediaPlaybackState.Playing);
        PlaySongByIndex(State.PlayQueueIndex, shouldStop);
    }

    /// <summary>
    /// 切换播放/暂停状态
    /// </summary>
    public async void PlayPauseUpdate()
    {
        if (State.PlayState == MediaPlaybackState.Paused)
        {
            await Play();
        }
        else
        {
            await Pause();
        }
    }

    /// <summary>
    /// 切换静音状态
    /// </summary>
    public void MuteUnmuteUpdate() => State.IsMute = !State.IsMute;

    public Task ApplyEqualizerAsync() => _audioEngine.ApplyEqualizerAsync();

    /// <summary>
    /// 播放
    /// </summary>
    public async Task Play()
    {
        if (State.CurrentBriefSong is IBriefOnlineSongInfo &&
            (State.CurrentSong is not { IsPlayAvailable: true } || string.IsNullOrWhiteSpace(State.CurrentSong.Path)))
        {
            if (State.PlayQueueIndex >= 0 && State.PlayQueueIndex < _queueManager.CurrentQueue.Count)
                PlaySongByIndex(State.PlayQueueIndex);
            return;
        }
        if (_switchingOutput) return;
        if (_cast is not null || await _audioEngine.PlayAsync())
        {
            _cast?.Play();
            _positionUpdateTimer?.Dispose();
            RequestExtendedExecution();
            _positionUpdateTimer = new Timer(
                UpdateTimerHandler,
                null,
                TimeSpan.FromMilliseconds(0),
                TimeSpan.FromMilliseconds(250)
            );
            State.PlayState = MediaPlaybackState.Playing;
            _smtcManager.UpdatePlaybackStatus(MediaPlaybackStatus.Playing);
        }
        else
        {
            State.PlayState = MediaPlaybackState.Paused;
        }
    }

    /// <summary>
    /// 暂停
    /// </summary>
    public async Task Pause()
    {
        if (_cast is not null) _cast.Pause();
        else await _audioEngine.PauseAsync();
        ClearExtendedExecution();
        State.PlayState = MediaPlaybackState.Paused;

        _smtcManager.UpdatePlaybackStatus(MediaPlaybackStatus.Paused);
        _positionUpdateTimer?.Dispose();
        _positionUpdateTimer = null;
    }

    /// <summary>
    /// 停止
    /// </summary>
    public async Task Stop()
    {
        _cast?.Pause();
        await _audioEngine.StopAsync();
        ClearExtendedExecution();
        State.PlayState = MediaPlaybackState.Paused;

        _smtcManager.UpdatePlaybackStatus(MediaPlaybackStatus.Paused);
        _lyricManager.Reset();
        _positionUpdateTimer?.Dispose();
        _positionUpdateTimer = null;
    }

    /// <summary>
    /// 计时器更新回调
    /// </summary>
    private async void UpdateTimerHandler(object? _)
    {
        if (!_updatable || State.PlayState != MediaPlaybackState.Playing)
        {
            return;
        }
        if (_cast is not null)
        {
            _ui.TryEnqueue(() =>
            {
                if (_cast is not { } cast || State.PlayState != MediaPlaybackState.Playing) return;
                State.CurrentPlayingTime = cast.Position;
                _smtcManager.UpdateTimelinePosition();
            });
            return;
        }
        await _audioEngine.UpdatePositionAsync();
        _smtcManager.UpdateTimelinePosition();
    }

    /// <summary>
    /// 设置独占模式
    /// </summary>
    /// <param name="isExclusive"></param>
    public async void SetExclusiveMode(bool isExclusive)
    {
        if (State.IsExclusiveMode == isExclusive)
        {
            return;
        }
        _updatable = false;
        await _audioEngine.SetExclusiveModeAsync(
            isExclusive,
            State.PlayState == MediaPlaybackState.Playing
        );
        _updatable = true;
    }

    /// <summary>
    /// 快退10秒
    /// </summary>
    public async void SkipBack10s()
    {
        _updatable = false;
        if (_cast is not null) await SeekAsync(Math.Max(0, _cast.Position.TotalSeconds - 10));
        else await _audioEngine.SkipBack10sAsync();
        _lyricManager.UpdateCurrentLyric();
        _updatable = true;
    }

    /// <summary>
    /// 快进30秒
    /// </summary>
    public async void SkipForward30s()
    {
        _updatable = false;
        if (_cast is not null) await SeekAsync(Math.Min(State.TotalPlayingTime.TotalSeconds, _cast.Position.TotalSeconds + 30));
        else await _audioEngine.SkipForward30sAsync();
        _lyricManager.UpdateCurrentLyric();
        _updatable = true;
    }

    /// <summary>
    /// 鼠标或键盘拖动进度条时调用, 仅更新歌词
    /// </summary>
    /// <param name="time"></param>
    public void LyricUpdateByPercentage(double sliderValue, bool stopUpdate)
    {
        if (stopUpdate)
        {
            _updatable = false;
        }
        State.CurrentPlayingTime = TimeSpan.FromMilliseconds(
            sliderValue * State.TotalPlayingTime.TotalMilliseconds / 100
        );
        _lyricManager.UpdateCurrentLyric();
    }

    /// <summary>
    /// 鼠标或键盘拖动进度条完成后调用, 设置播放位置
    /// </summary>
    /// <param name="time"></param>
    public async void SetPositionByPercentage(double sliderValue)
    {
        State.CurrentPlayingTime = TimeSpan.FromMilliseconds(
            sliderValue * State.TotalPlayingTime.TotalMilliseconds / 100
        );
        await SeekAsync(State.CurrentPlayingTime.TotalSeconds);
        _lyricManager.UpdateCurrentLyric();
        _updatable = true;
    }

    /// <summary>
    /// 点击歌词时调用, 设置播放位置
    /// </summary>
    /// <param name="time"></param>
    public async void LyricPositionUpdate(double time)
    {
        _updatable = false;
        State.CurrentPlayingTime = TimeSpan.FromMilliseconds(time);
        await SeekAsync(time / 1000);
        _lyricManager.UpdateCurrentLyric();
        _updatable = true;
    }

    public async void LoadStateAsync()
    {
        await State.LoadStateAsync();
        if (Data.IsFileActivationLaunch)
        {
            BarViewAvailabilityChanged?.Invoke(true);
            _loadTcs.TrySetResult();
            return;
        }
        await _queueManager.LoadStateAsync();
        if (State.CurrentSong is not null)
        {
            // Restoring a queue must not request media or pass an empty URL to BASS.
            if (State.CurrentSong is not IDetailedOnlineSongInfo) await SetSource();
            _lyricManager.GetSongLyric();
            _smtcManager.SetButtonsEnabled(true, true, true, true);
        }
        BarViewAvailabilityChanged?.Invoke(
            State.CurrentSong is not null && State.PlayQueueCount > 0
        );
        _loadTcs.TrySetResult();
    }

    public async Task SaveStateAsync()
    {
        await State.SaveStateAsync();
        await _queueManager.SaveStateAsync();
    }

    public async void Dispose()
    {
        _cast?.Dispose();
        _cast = null;
        await Stop();
        _audioEngine.PlaybackEnded -= OnPlaybackEnded;
        _audioEngine.PlaybackFailed -= OnPlaybackFailed;
        _audioEngine.Dispose();
        _queueManager.OnPlayQueueEmpty -= ClearPlayQueue;
        _queueManager.OnCurrentSongRemoved -= OnCurrentSongRemoved;
        _smtcManager.ButtonPressed -= OnSMTCButtonPressed;
        _smtcManager.PlaybackPositionChangeRequested -= OnSMTCPlaybackPositionChangeRequested;
        _smtcManager.Dispose();
        ClearExtendedExecution();
        GC.SuppressFinalize(this);
    }

    private async void RequestExtendedExecution()
    {
        if (_extendedExecutionSession is not null)
        {
            return;
        }

        var newSession = new ExtendedExecutionSession
        {
            Reason = ExtendedExecutionReason.Unspecified,
            Description = "Playing Music",
        };

        newSession.Revoked += ExtendedExecutionSession_Revoked;

        var result = await newSession.RequestExtensionAsync();
        if (result == ExtendedExecutionResult.Allowed)
        {
            _extendedExecutionSession = newSession;
        }
        else
        {
            newSession.Dispose();
        }

        // 同时阻止系统进入睡眠（非显示器关闭后的睡眠）
        _ = ExternFunction.SetThreadExecutionState(
            (uint)(
                ExternFunction.EXECUTION_STATE.ES_SYSTEM_REQUIRED
                | ExternFunction.EXECUTION_STATE.ES_CONTINUOUS
            )
        );
    }

    private void ExtendedExecutionSession_Revoked(
        object sender,
        ExtendedExecutionRevokedEventArgs args
    )
    {
        ClearExtendedExecution();
    }

    private void ClearExtendedExecution()
    {
        if (_extendedExecutionSession is not null)
        {
            _extendedExecutionSession.Revoked -= ExtendedExecutionSession_Revoked;
            _extendedExecutionSession.Dispose();
            _extendedExecutionSession = null;
        }

        // 允许系统正常进入睡眠
        _ = ExternFunction.SetThreadExecutionState(
            (uint)ExternFunction.EXECUTION_STATE.ES_CONTINUOUS
        );
    }
}
