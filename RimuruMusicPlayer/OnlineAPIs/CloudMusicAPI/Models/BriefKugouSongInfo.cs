using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MemoryPack;
using RimuruMusicPlayer.Contracts.Models;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

// The original keyword and file hash are both required to look up a Kugou track again.
[MemoryPackable]
public sealed partial class BriefKugouSongInfo : IBriefOnlineSongInfo
{
    public string FileHash { get; set; } = "";
    public string SearchKeyword { get; set; } = "";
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

    public static BriefKugouSongInfo FromHash(string fileHash, string keyword, string title, string artists)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("kugou:" + fileHash.ToUpperInvariant()));
        return new BriefKugouSongInfo
        {
            FileHash = fileHash,
            SearchKeyword = keyword,
            ID = long.MinValue | (BinaryPrimitives.ReadInt64LittleEndian(hash) & long.MaxValue),
            Title = title,
            ArtistsStr = artists,
        };
    }
}
