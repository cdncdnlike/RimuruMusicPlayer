using System.ComponentModel;
using System.Diagnostics;
using Windows.Media.Playback;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Dispatching;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Playback;

namespace RimuruMusicPlayer.LyricRenderer;

public sealed partial class LyricManager
    : ObservableRecipient,
        IRecipient<FontSizeChangeMessage>,
        IRecipient<LyricOffsetChangeMessage>,
        IDisposable
{
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly SharedPlaybackState _state;
    private readonly DispatcherQueueTimer _highlightTimer;
    private long _positionStamp;

    [ObservableProperty]
    public partial double HighlightLength { get; set; } = LyricHighlight.Upcoming;

    /// <summary>
    /// 当前歌词切片在集合中的索引
    /// </summary>
    [ObservableProperty]
    public partial int CurrentLyricIndex { get; set; } = 0;

    /// <summary>
    /// 当前歌词内容
    /// </summary>
    [ObservableProperty]
    public partial string CurrentLyricContent { get; set; } = "";

    /// <summary>
    /// 全局歌词偏移毫秒数，正数表示歌词显示延后，负数表示歌词显示提前
    /// </summary>
    private double _globalLyricOffset = Settings.GlobalLyricOffset;

    /// <summary>
    /// 是否已手动调整（手动调整后将脱离全局偏移控制）
    /// </summary>
    private bool _isManuallyAdjusted = false;

    /// <summary>
    /// 手动调整的歌词偏移毫秒数
    /// </summary>
    private double _manualLyricOffset = 0;

    /// <summary>
    /// 总偏移毫秒数
    /// </summary>
    public double TotalLyricOffset => _isManuallyAdjusted ? _manualLyricOffset : _globalLyricOffset;

    /// <summary>
    /// 歌词偏移显示字符串
    /// </summary>
    [ObservableProperty]
    public partial string LyricAdjustDisplayStr { get; set; } = "0.0s";

    /// <summary>
    /// 当前歌词切片集合
    /// </summary>
    [ObservableProperty]
    public partial List<LyricSlice> CurrentLyricSlices { get; set; } = [];

    public LyricManager(SharedPlaybackState state)
        : base(StrongReferenceMessenger.Default)
    {
        Messenger.Register<FontSizeChangeMessage>(this);
        Messenger.Register<LyricOffsetChangeMessage>(this);
        _state = state;
        _highlightTimer = _dispatcher.CreateTimer();
        _highlightTimer.Interval = TimeSpan.FromMilliseconds(16);
        _highlightTimer.Tick += OnHighlightTick;
        _state.PropertyChanged += OnPlaybackChanged;
    }

    private void OnPlaybackChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(SharedPlaybackState.CurrentPlayingTime)
            or nameof(SharedPlaybackState.PlayState) or nameof(SharedPlaybackState.Speed))
        {
            _positionStamp = Stopwatch.GetTimestamp();
            UpdateCurrentLyric();
        }
    }

    private void OnHighlightTick(DispatcherQueueTimer sender, object args)
    {
        // Interpolate between audio position samples, but never advance indefinitely on a stall.
        var elapsed = Math.Min(250, Stopwatch.GetElapsedTime(_positionStamp).TotalMilliseconds);
        UpdateAt(_state.CurrentPlayingTime.TotalMilliseconds + elapsed * _state.Speed);
    }

    public void Receive(FontSizeChangeMessage message)
    {
        foreach (var slice in CurrentLyricSlices)
        {
            slice.UpdateStyle();
        }
    }

    public void Receive(LyricOffsetChangeMessage message)
    {
        _globalLyricOffset = message.OffsetMilliseconds;
        if (!_isManuallyAdjusted)
        {
            UpdateLyricAdjustDisplay();
        }
    }

    /// <summary>
    /// 获取当前歌曲歌词
    /// </summary>
    public async void GetSongLyric()
    {
        var song = _state.CurrentSong;
        if (song is null) return;
        var slices = await LyricParser.GetLyricSlices(song.Lyric, song.Duration);

        _dispatcher.TryEnqueue(() =>
        {
            if (!ReferenceEquals(song, _state.CurrentSong)) return;
            CurrentLyricSlices = slices;
            CurrentLyricIndex = 0;
            _isManuallyAdjusted = false;
            _manualLyricOffset = 0;
            HighlightLength = LyricHighlight.Upcoming;
            _positionStamp = Stopwatch.GetTimestamp();
            UpdateLyricAdjustDisplay();

            if (CurrentLyricSlices.Count == 0)
            {
                CurrentLyricContent =
                    $"{_state.CurrentSong!.Title}\n{"Lyric_NoLyric".GetLocalized()}";
            }
        });
    }

    /// <summary>
    /// 获取当前歌词切片索引
    /// </summary>
    /// <param name="currentTime"></param>
    /// <returns></returns>
    public int GetCurrentLyricIndex(double currentTime)
    {
        var low = 0;
        var high = CurrentLyricSlices.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (CurrentLyricSlices[mid].StartTime + TotalLyricOffset <= currentTime) low = mid + 1;
            else high = mid;
        }
        return Math.Max(0, low - 1);
    }

    public void UpdateCurrentLyric()
    {
        if (!_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueue(UpdateCurrentLyric);
            return;
        }
        if (_state.PlayState == MediaPlaybackState.Playing && CurrentLyricSlices.Count > 0)
        {
            if (!_highlightTimer.IsRunning) _highlightTimer.Start();
        }
        else _highlightTimer.Stop();
        UpdateAt(_state.CurrentPlayingTime.TotalMilliseconds);
    }

    private void UpdateAt(double time)
    {
        var slices = CurrentLyricSlices;
        if (slices.Count == 0) return;
        var next = GetCurrentLyricIndex(time);
        var current = slices[next];
        if (next != CurrentLyricIndex || !current.IsCurrent)
        {
            // Only touch the crossed range when skipping forward or seeking backwards.
            for (var i = Math.Min(next, CurrentLyricIndex); i <= Math.Max(next, CurrentLyricIndex); i++)
            {
                if (i == next) continue;
                if (slices[i].IsCurrent) slices[i].IsCurrent = false;
                slices[i].HighlightLength = i < next ? LyricHighlight.Completed : LyricHighlight.Upcoming;
            }
            current.IsCurrent = true;
            CurrentLyricContent = current.DisplayContent;
            CurrentLyricIndex = next;
        }
        HighlightLength = current.HighlightLength = current.SungLengthAt(time - TotalLyricOffset);
    }

    public void RefreshTranslationVisibility()
    {
        foreach (var slice in CurrentLyricSlices) slice.RefreshDisplay();
        if (CurrentLyricIndex >= 0 && CurrentLyricIndex < CurrentLyricSlices.Count)
            CurrentLyricContent = CurrentLyricSlices[CurrentLyricIndex].DisplayContent;
    }

    public void SetLyricOffset(int milliseconds)
    {
        if (_isManuallyAdjusted) _manualLyricOffset = milliseconds;
        else _globalLyricOffset = milliseconds;
        UpdateLyricAdjustDisplay();
        _positionStamp = Stopwatch.GetTimestamp();
        UpdateCurrentLyric();
    }

    public void AddLyricAdjust()
    {
        if (!_isManuallyAdjusted)
        {
            _manualLyricOffset = _globalLyricOffset;
            _isManuallyAdjusted = true;
        }
        _manualLyricOffset += 300;
        UpdateLyricAdjustDisplay();
    }

    public void SubtractLyricAdjust()
    {
        if (!_isManuallyAdjusted)
        {
            _manualLyricOffset = _globalLyricOffset;
            _isManuallyAdjusted = true;
        }
        _manualLyricOffset -= 300;
        UpdateLyricAdjustDisplay();
    }

    private void UpdateLyricAdjustDisplay()
    {
        UpdateCurrentLyric();
        var total = TotalLyricOffset;
        LyricAdjustDisplayStr =
            total == 0 ? "0.0s" : $"{(total > 0 ? "+" : "-")}{Math.Abs(total) / 1000:F1}s";
    }

    /// <summary>
    /// 重置歌词状态
    /// </summary>
    public void Reset()
    {
        _dispatcher.TryEnqueue(() =>
        {
            CurrentLyricIndex = 0;
            CurrentLyricContent = "";
            _isManuallyAdjusted = false;
            _manualLyricOffset = 0;
            CurrentLyricSlices = [];
            HighlightLength = LyricHighlight.Upcoming;
            UpdateLyricAdjustDisplay();
        });
    }

    public void Dispose()
    {
        _state.PropertyChanged -= OnPlaybackChanged;
        _highlightTimer.Stop();
        _highlightTimer.Tick -= OnHighlightTick;
        Messenger.Unregister<FontSizeChangeMessage>(this);
        Messenger.Unregister<LyricOffsetChangeMessage>(this);
        GC.SuppressFinalize(this);
    }
}
