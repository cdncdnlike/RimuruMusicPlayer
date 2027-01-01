using System.Text.Json;
using System.Text.Json.Nodes;
using MemoryPack;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Media.Imaging;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Playback;
using RimuruMusicPlayer.Services;
using ZLogger;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

[MemoryPackable]
public partial class BriefCloudOnlineSongInfo : IBriefOnlineSongInfo
{
    protected static readonly ILogger _logger =
        LoggingService.CreateLogger<BriefCloudOnlineSongInfo>();
    public bool IsPlayAvailable { get; set; } = false;
    public string Path { get; set; } = null!;
    public string Title { get; set; } = "";
    public long ID { get; set; } = 0;
    public virtual string Album { get; set; } = "";
    public long AlbumID { get; set; } = 0;
    public virtual string ArtistsStr { get; set; } = "";
    public long ArtistID { get; set; } = 0;
    public TimeSpan Duration { get; set; } = TimeSpan.Zero;
    public virtual string DurationStr { get; set; } = "";
    public string YearStr { get; set; } = "";
    public string GenreStr { get; set; } = "";

    [MemoryPackConstructor]
    public BriefCloudOnlineSongInfo() { }

    // 搜索只解析元数据。能否播放要以点播时服务器返回的结果为准。
    public BriefCloudOnlineSongInfo(JsonElement song)
    {
        ID = song.GetProperty("id").GetInt64();
        Title = song.GetProperty("name").GetString() ?? "";
        if (ID <= 0 || string.IsNullOrWhiteSpace(Title))
        {
            throw new JsonException("歌曲缺少有效的 ID 或名称");
        }

        Album = IBriefSongInfoBase._unknownAlbum;
        if (song.TryGetProperty("album", out var album) && album.ValueKind == JsonValueKind.Object)
        {
            AlbumID = ReadNumber(album, "id");
            if (album.TryGetProperty("name", out var name) && !string.IsNullOrWhiteSpace(name.GetString()))
            {
                Album = name.GetString()!;
            }
            var published = ReadNumber(album, "publishTime");
            if (published is >= -62135596800000 and <= 253402300799999)
            {
                YearStr = IBriefSongInfoBase.GetYearStr(
                    (ushort)DateTimeOffset.FromUnixTimeMilliseconds(published).Year
                );
            }
        }

        ArtistsStr = IBriefSongInfoBase._unknownArtist;
        if (song.TryGetProperty("artists", out var artists) && artists.ValueKind == JsonValueKind.Array)
        {
            var names = new List<string>();
            foreach (var artist in artists.EnumerateArray())
            {
                if (artist.ValueKind != JsonValueKind.Object || !artist.TryGetProperty("name", out var name)
                    || string.IsNullOrWhiteSpace(name.GetString()))
                {
                    continue;
                }
                if (names.Count == 0)
                {
                    ArtistID = ReadNumber(artist, "id");
                }
                names.Add(name.GetString()!);
            }
            if (names.Count > 0)
            {
                ArtistsStr = IBriefSongInfoBase.GetArtistsStr([.. names.Distinct()]);
            }
        }
        var duration = ReadNumber(song, "duration");
        if (duration > 0 && duration < TimeSpan.MaxValue.TotalMilliseconds)
        {
            Duration = TimeSpan.FromMilliseconds(duration);
            DurationStr = IBriefSongInfoBase.GetDurationStr(Duration);
        }
    }

    private static long ReadNumber(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number) ? number : 0;

    /// <summary>
    /// 从OnlineAlbumInfo创建的构造函数
    /// </summary>
    /// <param name="jInfo"></param>
    /// <param name="isAvailable"></param>
    /// <param name="year"></param>
    /// <param name="duration"></param>
    public BriefCloudOnlineSongInfo(JsonElement jInfo, ushort year)
    {
        try
        {
            ID = jInfo.GetProperty("id").GetInt64();
            Title = jInfo.GetProperty("name").GetString()!;
            var albumElement = jInfo.GetProperty("al");
            var album = albumElement.GetProperty("name").GetString()!;
            Album = string.IsNullOrWhiteSpace(album) ? IBriefSongInfoBase._unknownAlbum : album;
            AlbumID = albumElement.GetProperty("id").GetInt64();
            var artistsElement = jInfo.GetProperty("ar");
            if (artistsElement.GetArrayLength() > 0)
            {
                ArtistID = artistsElement[0].GetProperty("id").GetInt64();
            }
            string[] artists =
            [
                .. artistsElement
                    .EnumerateArray()
                    .Select(t => t.GetProperty("name").GetString()!)
                    .Distinct()
                    .DefaultIfEmpty(IBriefSongInfoBase._unknownArtist),
            ];
            ArtistsStr = IBriefSongInfoBase.GetArtistsStr(artists);
            Duration = TimeSpan.FromMilliseconds(jInfo.GetProperty("dt").GetInt64());
            DurationStr = IBriefSongInfoBase.GetDurationStr(Duration);
            YearStr = IBriefSongInfoBase.GetYearStr(year);
            IsPlayAvailable = true;
        }
        catch
        {
            IsPlayAvailable = false;
        }
    }

    public BriefCloudOnlineSongInfo(JsonNode jInfo)
    {
        try
        {
            ID = (long)jInfo["id"]!;
            Title = (string)jInfo["name"]!;
            Album = (string)jInfo["al"]!["name"]!;
            AlbumID = (long)jInfo["al"]!["id"]!;
            ArtistID = (long)jInfo["ar"]![0]!["id"]!;
            ArtistsStr = IBriefSongInfoBase.GetArtistsStr([
                .. jInfo["ar"]!
                    .AsArray()
                    .Select(t => (string)t!["name"]!)
                    .Distinct()
                    .DefaultIfEmpty(IBriefSongInfoBase._unknownArtist),
            ]);
            Duration = TimeSpan.FromMilliseconds((long)jInfo["dt"]!);
            DurationStr = IBriefSongInfoBase.GetDurationStr(Duration);
            YearStr = IBriefSongInfoBase.GetYearStr(
                (ushort)DateTimeOffset.FromUnixTimeMilliseconds((long)jInfo["publishTime"]!).Year
            );
            IsPlayAvailable = true;
        }
        catch (Exception ex)
        {
            IsPlayAvailable = false;
            _logger.ZLogInformation(ex, $"读取网易云音乐歌曲信息时发生错误");
        }
    }
}

public sealed class DetailedCloudOnlineSongInfo : BriefCloudOnlineSongInfo, IDetailedOnlineSongInfo
{
    public bool IsOnline { get; set; } = true;
    public string AlbumArtistsStr { get; set; } = "";
    public string ArtistAndAlbumStr { get; set; } = "";
    public BitmapImage? Cover { get; set; }
    public string? CoverPath { get; set; }
    public string ItemType { get; set; } = "";
    public string BitRate { get; set; } = "";
    public string TrackStr { get; set; } = "";
    public string Lyric { get; set; } = "";

    internal PlaybackFailure? Failure { get; set; }
    internal string? KugouHash { get; set; }
    internal string? QqMid { get; set; }

    public DetailedCloudOnlineSongInfo() { }

    public static async Task<DetailedCloudOnlineSongInfo> CreateAsync(
        IBriefOnlineSongInfo info, bool resolveMedia = false
    )
    {
        var song = await App.GetService<OnlineTrackService>().LoadAsync(info, resolveMedia);
        if (!string.IsNullOrWhiteSpace(song.CoverPath) && App.MainWindow is not null)
        {
            await LoadCoverAsync(song);
        }
        return song;
    }

    private static async Task<bool> LoadCoverAsync(DetailedCloudOnlineSongInfo info)
    {
        try
        {
            var tcs = new TaskCompletionSource<bool>();
            if (App.MainWindow?.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    var bitmap = new BitmapImage(new Uri(info.CoverPath!));
                    info.Cover = bitmap;
                    tcs.SetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            }) != true) return false;
            return await tcs.Task;
        }
        catch
        {
            return false;
        }
    }
}
