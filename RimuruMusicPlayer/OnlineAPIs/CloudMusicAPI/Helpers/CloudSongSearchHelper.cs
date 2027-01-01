using System.Text.Json;
using Microsoft.Extensions.Logging;
using RimuruMusicPlayer.Services;
using ZLogger;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI.Helpers;

public sealed class CloudSongSearchHelper
{
    private static readonly ILogger _logger = LoggingService.CreateLogger<CloudSongSearchHelper>();
    private static readonly CloudMusicApiService _api = App.GetService<CloudMusicApiService>();

    public static Task SearchSongsAsync(string keyWords, CloudOnlineSongInfoList list)
    {
        list.Clear();
        list.KeyWords = keyWords;
        return SearchMoreSongsAsync(list);
    }

    public static async Task SearchMoreSongsAsync(CloudOnlineSongInfoList list)
    {
        if (list.HasAllLoaded)
        {
            return;
        }

        var (ok, response) = await _api.RequestAsync(
            CloudMusicApiProviders.Search,
            new Dictionary<string, string>
            {
                { "keywords", list.KeyWords },
                { "type", "1" },
                { "limit", $"{CloudOnlineSongInfoList.Limit}" },
                { "offset", $"{list.Offset}" },
            }
        ).WaitAsync(TimeSpan.FromSeconds(15));

        if (!ok || response["result"] is null)
        {
            throw new HttpRequestException($"歌曲搜索失败，返回码：{response["code"]}");
        }
        using var document = JsonDocument.Parse(response["result"]!.ToJsonString());
        AppendPage(document.RootElement, list);
    }

    internal static void AppendPage(JsonElement result, CloudOnlineSongInfoList list)
    {
        int? total = result.TryGetProperty("songCount", out var count)
            && count.ValueKind == JsonValueKind.Number ? count.GetInt32() : null;
        if (!result.TryGetProperty("songs", out var songs) || songs.ValueKind == JsonValueKind.Null)
        {
            if (total > list.Offset)
            {
                throw new JsonException("搜索结果缺少歌曲列表");
            }
            list.HasAllLoaded = true;
            return;
        }

        // 分页按服务端返回的原始条数推进，不受去重或单条解析失败影响。
        var received = songs.GetArrayLength();
        var previousCount = list.Count;
        foreach (var item in songs.EnumerateArray())
        {
            try
            {
                list.AddResult(new BriefCloudOnlineSongInfo(item));
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                _logger.ZLogInformation(ex, $"处理网易云歌曲信息失败");
            }
        }
        if (received > 0 && list.Count == 0)
        {
            throw new JsonException("无法解析返回的歌曲信息");
        }
        list.Offset += received;
        list.HasAllLoaded = received == 0 || list.Count == previousCount
            || (result.TryGetProperty("hasMore", out var more) && more.ValueKind == JsonValueKind.False)
            || (total > 0 ? list.Offset >= total : received < CloudOnlineSongInfoList.Limit);
    }

    public static async Task<List<BriefCloudOnlineSongInfo>> SearchSongsByIDsAsync(long[] IDs)
    {
        if (IDs is null || IDs.Length == 0)
        {
            return [];
        }

        var rows = await App.GetService<OnlineTrackService>().NetEaseDetailsAsync(IDs);
        var songs = rows.Select(row => new BriefCloudOnlineSongInfo(row))
            .Where(song => song.ID > 0 && !string.IsNullOrWhiteSpace(song.Title))
            .DistinctBy(song => song.ID).ToDictionary(song => song.ID);
        return IDs.Where(songs.ContainsKey).Select(id => songs[id]).ToList();
    }
}
