using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace RimuruMusicPlayer.Models;

public sealed record LyricStyle(uint Active, uint Past, uint Upcoming, uint Background,
    int BackgroundOpacity, string Family = "Microsoft YaHei", int Size = 32, int Radius = 30,
    int Spacing = 0, bool Bold = false, bool Italic = false, bool DarkPreview = true, uint OutlineColor = 0xFF101010, int OutlineThickness = 0)
{
    public static LyricStyle MainDefault { get; } = new(0xFF1888E8, 0xFF359FEF, 0xFFE4EAF2, 0xFF000000, 0);
    public static LyricStyle FloatingDefault { get; } = new(0xFF42B5FF, 0xFF91D2FF, 0xFFFFFFFF, 0xFF121522, 82);

    public static Color Decode(uint c) => Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);
    public static uint Encode(Color c) => 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
    public SolidColorBrush BackgroundBrush() => new(Decode(Background)) { Opacity = BackgroundOpacity / 100d };
}
