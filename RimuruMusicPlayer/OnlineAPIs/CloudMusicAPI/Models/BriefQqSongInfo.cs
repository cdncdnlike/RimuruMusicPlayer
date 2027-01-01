using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MemoryPack;
using RimuruMusicPlayer.Contracts.Models;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

// Keep the original MID for API requests and persistence. Negative keys keep the existing
// long-based queue and highlighting code disjoint from NetEase's positive song IDs.
[MemoryPackable]
public sealed partial class BriefQqSongInfo : IBriefOnlineSongInfo
{
    public string Mid { get; set; } = "";
    public string CoverUrl { get; set; } = "";
    public long ID { get; set; }
    public bool IsPlayAvailable { get; set; }
    public string Path { get; set; } = "";
    public string Title { get; set; } = "";
    public string Album { get; set; } = "";
    public string ArtistsStr { get; set; } = "";
    public TimeSpan Duration { get; set; }
    public string DurationStr { get; set; } = "";
    public string YearStr { get; set; } = "";
    public string GenreStr { get; set; } = "";

    public static BriefQqSongInfo FromMid(string mid, string title, string artists, string cover = "")
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(mid));
        return new BriefQqSongInfo
        {
            Mid = mid,
            ID = long.MinValue | (BinaryPrimitives.ReadInt64LittleEndian(hash) & long.MaxValue),
            Title = title,
            ArtistsStr = artists,
            CoverUrl = cover,
        };
    }
}
