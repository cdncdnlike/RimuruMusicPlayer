using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using RimuruMusicPlayer.LyricRenderer;
using RimuruMusicPlayer.Models;
using Windows.UI;
using Windows.UI.Text;

namespace RimuruMusicPlayer.ViewModels;

public sealed class LyricStyleViewModel(bool floating) : ObservableObject
{
    private LyricStyle Style => floating ? Settings.FloatingLyrics : Settings.MainLyrics;

    private void Apply(LyricStyle value)
    {
        if (value == Style) return;
        Settings.UpdateLyrics(floating, value);
        if (floating) Data.DesktopLyricWindow?.ApplyStyle();
        else Data.LyricPage?.ApplyLyricStyle();
        LyricHighlight.RefreshAll(floating);
        OnPropertyChanged(string.Empty);
    }

    public void Reset() => Apply(floating ? LyricStyle.FloatingDefault : LyricStyle.MainDefault);
    public Color Active { get => LyricStyle.Decode(Style.Active); set => Apply(Style with { Active = LyricStyle.Encode(value) }); }
    public Color Past { get => LyricStyle.Decode(Style.Past); set => Apply(Style with { Past = LyricStyle.Encode(value) }); }
    public Color Upcoming { get => LyricStyle.Decode(Style.Upcoming); set => Apply(Style with { Upcoming = LyricStyle.Encode(value) }); }
    public Color Background { get => LyricStyle.Decode(Style.Background); set => Apply(Style with { Background = LyricStyle.Encode(value) }); }
    public Color Outline { get => LyricStyle.Decode(Style.OutlineColor); set => Apply(Style with { OutlineColor = LyricStyle.Encode(value) }); }
    public double OutlineThickness { get => Style.OutlineThickness; set => Apply(Style with { OutlineThickness = (int)Math.Clamp(value, 0, 8) }); }
    public string OutlineTooltip => Style.OutlineThickness > 0 ? $"描边 {Style.OutlineThickness}px" : "描边关闭";
    public SolidColorBrush ActiveBrush => new(Active);
    public SolidColorBrush PastBrush => new(Past);
    public SolidColorBrush UpcomingBrush => new(Upcoming);
    public SolidColorBrush ColorSwatch => new(Background);
    public SolidColorBrush OutlineBrush => new(Outline);
    public SolidColorBrush BackgroundBrush => Style.BackgroundBrush();
    public double BackgroundOpacity { get => Style.BackgroundOpacity; set => Apply(Style with { BackgroundOpacity = (int)Math.Clamp(value, 0, 100) }); }
    public double Size { get => Style.Size; set => Apply(Style with { Size = (int)Math.Clamp(value, 18, 72) }); }
    public double Radius { get => Style.Radius; set => Apply(Style with { Radius = (int)Math.Clamp(value, 0, 60) }); }
    public double Spacing { get => Style.Spacing; set => Apply(Style with { Spacing = (int)Math.Clamp(value, 0, 200) }); }
    public int CharacterSpacing => Style.Spacing;
    public bool Italic { get => Style.Italic; set => Apply(Style with { Italic = value }); }
    public bool Bold { get => Style.Bold; set => Apply(Style with { Bold = value }); }
    public bool DarkPreview { get => Style.DarkPreview; set => Apply(Style with { DarkPreview = value }); }
    public SolidColorBrush PreviewSurface => new(DarkPreview ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);
    public CornerRadius Corners => new(floating ? Radius : 8);
    public FontStyle Slant => Italic ? FontStyle.Italic : FontStyle.Normal;
    public FontWeight Weight => Bold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
    public FontFamily PreviewFont => new(Style.Family);
    public string Family
    {
        get => Style.Family;
        set { if (!string.IsNullOrWhiteSpace(value)) Apply(Style with { Family = value }); }
    }
}
