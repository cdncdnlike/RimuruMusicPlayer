using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using RimuruMusicPlayer.Models;

namespace RimuruMusicPlayer.LyricRenderer;

public sealed partial class LyricSlice(double startTime, string content) : ObservableObject
{
    public string Content { get; } = content;
    public string DisplayContent => Settings.ShowLyricTranslations
        ? Content
        : Content.Split('\n', 2)[0];

    public void RefreshDisplay() => OnPropertyChanged(nameof(DisplayContent));

    [ObservableProperty]
    public partial double HighlightLength { get; set; } = LyricHighlight.Upcoming;

    // Character indices are UTF-16 offsets into the main line, not the translation.
    internal List<(int Index, double Time)>? Timing { get; init; }
    private int[]? _characters;
    private double[]? _starts;

    internal double SungLengthAt(double time)
    {
        if (time < StartTime) return LyricHighlight.Upcoming;
        if (_starts is null) BuildTiming();
        var low = 0;
        var high = _starts!.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (_starts[middle] <= time) low = middle + 1;
            else high = middle;
        }
        if (low == 0 || time >= EndTime) return _characters![low];
        var active = low - 1;
        var until = low < _starts.Length ? _starts[low] : EndTime;
        var span = until - _starts[active];
        var fraction = span > 0 ? Math.Clamp((time - _starts[active]) / span, 0, 1) : 1;
        return _characters![active] + fraction * (_characters[low] - _characters[active]);
    }

    private void BuildTiming()
    {
        var main = Content.Split('\n', 2)[0];
        // Do not split surrogate pairs, combining marks, or emoji sequences.
        _characters = [.. StringInfo.ParseCombiningCharacters(main), main.Length];
        _starts = new double[_characters.Length - 1];
        var from = 0;
        var start = StartTime;
        if (Timing is not null)
        {
            foreach (var (index, time) in Timing)
            {
                var to = Array.BinarySearch(_characters, index);
                if (to < from || time < start || time > EndTime) continue;
                Fill(to, time);
            }
        }
        Fill(_starts.Length, EndTime);

        void Fill(int to, double end)
        {
            // Enhanced LRC supplies word boundaries. Plain LRC uses one span for the line.
            for (var i = from; i < to; i++)
                _starts[i] = start + (end - start) * (i - from) / (to - from);
            from = to;
            start = end;
        }
    }

    /// <summary>
    /// 歌词切片开始时间，单位为毫秒
    /// </summary>
    public double StartTime { get; set; } = startTime;

    /// <summary>
    /// 歌词切片结束时间，单位为毫秒
    /// </summary>
    public double EndTime { get; set; }

    /// <summary>
    /// 是否为当前播放的歌词
    /// </summary>
    public bool IsCurrent
    {
        get;
        set
        {
            field = value;
            UpdateStyle();
        }
    } = false;

    [ObservableProperty]
    public partial double FontSize { get; set; } = Settings.LyricPageNotCurrentFontSize;

    [ObservableProperty]
    public partial Thickness Margin { get; set; } = new(0, 20, 0, 20);

    [ObservableProperty]
    public partial double Opacity { get; set; } = 0.5;

    public void UpdateStyle()
    {
        FontSize = IsCurrent
            ? Settings.LyricPageCurrentFontSize
            : Settings.LyricPageNotCurrentFontSize;
        Margin = IsCurrent ? new Thickness(0, 40, 0, 40) : new Thickness(0, 20, 0, 20);
        Opacity = IsCurrent ? 1.0 : 0.5;
    }
}
