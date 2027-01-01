using Microsoft.UI.Xaml.Media.Imaging;

namespace RimuruMusicPlayer.Contracts.Models;

public interface IArtistInfoBase
{
    string Name { get; set; }
    BitmapImage? Cover { get; set; }
    string? CoverPath { get; set; }
}
