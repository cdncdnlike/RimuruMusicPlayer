using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Services;
using ZLogger;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI.Models;

public class BriefCloudOnlineAlbumInfo : IBriefOnlineAlbumInfo
{
    protected static readonly ILogger _logger =
        LoggingService.CreateLogger<BriefCloudOnlineAlbumInfo>();
    public long ID { get; set; }
    public string Name { get; set; } = null!;
    public BitmapImage? Cover { get; set; }
    public string? CoverPath { get; set; }
    public long ArtistID { get; set; }
    public string ArtistsStr { get; set; } = null!;

    public static async Task<BriefCloudOnlineAlbumInfo> CreateAsync(JsonElement jInfo)
    {
        var info = new BriefCloudOnlineAlbumInfo();
        try
        {
            Task? coverTask = null;
            info.CoverPath = jInfo.GetProperty("picUrl").GetString();
            if (!string.IsNullOrEmpty(info.CoverPath))
            {
                coverTask = LoadCoverAsync(info);
            }
            info.ID = jInfo.GetProperty("id").GetInt64();
            info.Name = jInfo.GetProperty("name").GetString()!;
            var artistsElement = jInfo.GetProperty("artists");
            if (artistsElement.GetArrayLength() > 0)
            {
                info.ArtistID = artistsElement[0].GetProperty("id").GetInt64();
            }
            string[] artists =
            [
                .. artistsElement
                    .EnumerateArray()
                    .Select(t => t.GetProperty("name").GetString()!)
                    .Distinct()
                    .DefaultIfEmpty(IBriefOnlineAlbumInfo._unknownArtist),
            ];
            info.ArtistsStr = IAlbumInfoBase.GetArtistsStr(artists);
            if (coverTask is not null)
            {
                await coverTask;
            }
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"读取网易云专辑信息失败");
        }
        return info;
    }

    public static async Task<BriefCloudOnlineAlbumInfo> CreateFromSongInfoAsync(
        BriefCloudOnlineSongInfo briefInfo
    )
    {
        var info = new BriefCloudOnlineAlbumInfo
        {
            ID = briefInfo.AlbumID,
            Name = briefInfo.Album,
            CoverPath = await App.GetService<OnlineTrackService>().NetEaseCoverAsync(briefInfo.ID),
        };
        if (!string.IsNullOrEmpty(info.CoverPath))
        {
            await LoadCoverAsync(info);
        }
        return info;
    }

    private static async Task<bool> LoadCoverAsync(BriefCloudOnlineAlbumInfo info)
    {
        try
        {
            var tcs = new TaskCompletionSource<bool>();
            App.MainWindow?.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low,
                () =>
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
                }
            );

            return await tcs.Task;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class DetailedCloudOnlineAlbumInfo
    : BriefCloudOnlineAlbumInfo,
        IDetailedOnlineAlbumInfo
{
    public int TotalNum { get; set; } = 0;
    public TimeSpan TotalDuration { get; set; } = TimeSpan.Zero;
    public ushort Year { get; set; } = 0;
    public string DescriptionStr { get; set; } = null!;
    public string? Introduction { get; set; }
    public List<IBriefOnlineSongInfo> SongList { get; set; } = [];

    public static async Task<DetailedCloudOnlineAlbumInfo> CreateAsync(
        BriefCloudOnlineAlbumInfo briefInfo
    )
    {
        var info = new DetailedCloudOnlineAlbumInfo
        {
            ID = briefInfo.ID,
            Name = briefInfo.Name,
            Cover = briefInfo.Cover,
            CoverPath = briefInfo.CoverPath,
            ArtistID = briefInfo.ArtistID,
        };
        try
        {
            var api = App.GetService<CloudMusicApiService>();
            var (_, result) = await api.RequestAsync(
                CloudMusicApiProviders.Album,
                new Dictionary<string, string> { { "id", $"{briefInfo.ID}" } }
            );
            using var document = JsonDocument.Parse(result.ToJsonString());
            var root = document.RootElement;
            var albumElement = root.GetProperty("album");
            var songsElement = root.GetProperty("songs");
            info.Introduction = albumElement.GetProperty("description").GetString();
            info.Year = (ushort)
                DateTimeOffset
                    .FromUnixTimeMilliseconds(albumElement.GetProperty("publishTime").GetInt64())
                    .Year;
            var artistsElement = albumElement.GetProperty("artists");
            string[] artists =
            [
                .. artistsElement
                    .EnumerateArray()
                    .Select(t => t.GetProperty("name").GetString()!)
                    .Distinct()
                    .DefaultIfEmpty(IBriefOnlineAlbumInfo._unknownArtist),
            ];
            info.ArtistsStr = IAlbumInfoBase.GetArtistsStr(artists);
            ProcessSongs(songsElement, info);
            info.DescriptionStr = IDetailedOnlineAlbumInfo.GetDescriptionStr(
                info.Year,
                info.TotalNum,
                info.TotalDuration
            );
            return info;
        }
        catch
        {
            return info;
        }
    }

    private static void ProcessSongs(
        JsonElement songsElement,
        DetailedCloudOnlineAlbumInfo info
    )
    {
        var actualCount = songsElement.GetArrayLength();
        if (actualCount == 0)
        {
            return;
        }

        // Album metadata should not depend on a separate playability request.
        for (var i = 0; i < actualCount; i++)
        {
            try
            {
                var songInfo = new BriefCloudOnlineSongInfo(songsElement[i], info.Year);
                if (songInfo.ID <= 0 || string.IsNullOrEmpty(songInfo.Title)) continue;
                info.SongList.Add(songInfo);
                info.TotalNum++;
                info.TotalDuration += songInfo.Duration;
            }
            catch (Exception ex)
            {
                _logger.ZLogInformation(ex, $"读取网易云专辑内的音乐信息失败");
            }
        }
    }
}

public sealed class CloudOnlineArtistAlbumInfo : IOnlineArtistAlbumInfo
{
    private static readonly ILogger _logger =
        LoggingService.CreateLogger<CloudOnlineArtistAlbumInfo>();
    public bool IsAvailable { get; set; } = false;
    public long ID { get; set; }
    public string Name { get; set; } = null!;
    public BitmapImage? Cover { get; set; }
    public string? CoverPath { get; set; }
    public string YearStr { get; set; } = null!;
    public List<IBriefSongInfoBase> SongList { get; set; } = [];

    public static async Task<CloudOnlineArtistAlbumInfo> CreateAsync(
        JsonElement jInfo,
        CloudMusicApiService api,
        bool isDetailed = true
    )
    {
        var info = new CloudOnlineArtistAlbumInfo();
        try
        {
            info.ID = jInfo.GetProperty("id").GetInt64();
            var year = (ushort)
                DateTimeOffset
                    .FromUnixTimeMilliseconds(jInfo.GetProperty("publishTime").GetInt64())
                    .Year;
            Task? coverTask = null;
            if (isDetailed)
            {
                info.CoverPath = jInfo.GetProperty("picUrl").GetString();
                if (!string.IsNullOrEmpty(info.CoverPath))
                {
                    coverTask = LoadCoverAsync(info);
                }
                info.Name = jInfo.GetProperty("name").GetString()!;
                info.YearStr = IArtistAlbumInfoBase.GetYearStr(year);
            }
            var (_, result) = await api.RequestAsync(
                CloudMusicApiProviders.Album,
                new Dictionary<string, string> { { "id", $"{info.ID}" } }
            );
            using var document = JsonDocument.Parse(result.ToJsonString());
            var root = document.RootElement;
            var songsElement = root.GetProperty("songs");
            ProcessSongs(songsElement, info, year);
            info.IsAvailable = info.SongList.Count > 0;
            if (!info.IsAvailable)
            {
                return info;
            }
            if (isDetailed && coverTask is not null)
            {
                await coverTask;
            }
            return info;
        }
        catch
        {
            info.IsAvailable = false;
            return info;
        }
    }

    private static void ProcessSongs(
        JsonElement songsElement,
        CloudOnlineArtistAlbumInfo info,
        ushort year
    )
    {
        var actualCount = songsElement.GetArrayLength();
        if (actualCount == 0)
        {
            return;
        }

        // Album metadata should not depend on a separate playability request.
        for (var i = 0; i < actualCount; i++)
        {
            try
            {
                var songInfo = new BriefCloudOnlineSongInfo(songsElement[i], year);
                if (songInfo.ID <= 0 || string.IsNullOrEmpty(songInfo.Title)) continue;
                info.SongList.Add(songInfo);
            }
            catch (Exception ex)
            {
                _logger.ZLogInformation(ex, $"读取网易云专辑内的音乐信息失败");
            }
        }
    }

    private static async Task<bool> LoadCoverAsync(CloudOnlineArtistAlbumInfo info)
    {
        try
        {
            var tcs = new TaskCompletionSource<bool>();
            App.MainWindow?.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low,
                () =>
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
                }
            );

            return await tcs.Task;
        }
        catch
        {
            return false;
        }
    }
}
