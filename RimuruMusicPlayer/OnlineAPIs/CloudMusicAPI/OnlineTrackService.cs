using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Playback;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

// Song details and media resolution are separate: viewing properties never opens an audio stream.
internal sealed class OnlineTrackService(HttpClient client, Func<string?> cyApiKey)
{
    private const string NetEase = "https://zm.wwoyun.cn";
    private static readonly Uri[] MediaEndpoints =
    [
        new("https://api.qijieya.cn/meting/?type=url&id="),
        new("https://api.cgpkxia.cn/?type=url&id="),
    ];
    private const string Qq = "https://cyapi.top/API/qq_music.php";
    private const string Kugou = "https://cyapi.top/API/kugou_music.php";
    // The publisher supplied this key for the public build; do not read environment variables.
    private const string CyApiKey = "62ccfd8be755cc5850046044c6348d6cac5ef31bd5874c1352287facc06f94c4";

    // An IDE or launcher opened before setup may still have an old environment block.
    internal static string GetEmbeddedCyApiKey()
        => CyApiKey;

    public bool HasCyApiKey => !string.IsNullOrWhiteSpace(cyApiKey());

    private static string Text(JsonNode? node) => node is JsonValue ? node.ToString().Trim() : "";
    private static long Number(JsonNode? node) => long.TryParse(Text(node), out var n) ? n : 0;
    private static string First(params string[] fields) => fields.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";
    private static string Escape(string value) => Uri.EscapeDataString(value);

    private static string WebAddress(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
            || uri.UserInfo.Length != 0 || uri.Host.Length == 0 || value.Any(char.IsControl))
            return "";
        return uri.AbsoluteUri;
    }

    private async Task<JsonObject> JsonAsync(string url, int timeoutSeconds = 15, CancellationToken token = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        using var response = await client.GetAsync(url, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
    }

    private async Task<JsonObject> CyApiAsync(string endpoint, string query, CancellationToken token = default)
    {
        var key = cyApiKey()?.Trim();
        if (string.IsNullOrEmpty(key)) throw new InvalidOperationException("CyAPI key not configured");
        var json = await JsonAsync($"{endpoint}?apikey={Escape(key)}&{query}", 100, token);
        if (json["code"] != null && Number(json["code"]) is not (0 or 1 or 200))
            throw new InvalidDataException("CyAPI returned an error");
        return json;
    }

    public async Task SearchKugouAsync(string keywords, CloudOnlineSongInfoList list, CancellationToken token = default)
    {
        var json = await CyApiAsync(Kugou, $"msg={Escape(keywords)}", token);
        var rows = json["list"] as JsonArray ?? throw new JsonException("Missing Kugou search results");
        list.Clear();
        list.KeyWords = keywords;
        foreach (var row in rows.OfType<JsonObject>())
        {
            var hash = Text(row["id"]);
            var title = Text(row["SongName"]);
            if (hash.Length == 0 || title.Length == 0) continue;
            var song = BriefKugouSongInfo.FromHash(hash, keywords, title, Text(row["SingerName"]));
            song.Album = Text(row["AlbumName"]);
            song.CoverUrl = KugouCover(row["Image"]);
            var seconds = Number(row["Duration"]);
            if (seconds is > 0 and <= 86400)
            {
                song.Duration = TimeSpan.FromSeconds(seconds);
                song.DurationStr = IBriefSongInfoBase.GetDurationStr(song.Duration);
            }
            list.AddResult(song);
        }
        if (rows.Count > 0 && list.Count == 0) throw new JsonException("Invalid Kugou results");
        list.HasAllLoaded = true;
    }

    private static string KugouCover(JsonNode? value) => WebAddress(Text(value).Replace("{size}", "480"));

    public async Task SearchQqAsync(string keywords, CloudOnlineSongInfoList list, CancellationToken token = default)
    {
        var json = await CyApiAsync(Qq, $"msg={Escape(keywords)}&num=30&type=json", token);
        var inner = json["data"] as JsonObject ?? json;
        var rows = json["data"] as JsonArray ?? inner["list"] as JsonArray
            ?? inner["songs"] as JsonArray ?? inner["data"] as JsonArray ?? json["list"] as JsonArray
            ?? throw new JsonException("Missing QQ search results");
        list.Clear();
        list.KeyWords = keywords;
        foreach (var row in rows.OfType<JsonObject>())
        {
            var mid = First(Text(row["mid"]), Text(row["id"]));
            var name = Text(row["name"]);
            if (mid.Length == 0 || name.Length == 0) continue;
            var song = BriefQqSongInfo.FromMid(mid, name, ArtistNames(row), Cover(row));
            song.Album = AlbumName(row);
            song.Duration = QqDuration(row);
            if (song.Duration > TimeSpan.Zero) song.DurationStr = IBriefSongInfoBase.GetDurationStr(song.Duration);
            list.AddResult(song);
        }
        if (rows.Count > 0 && list.Count == 0) throw new JsonException("Invalid QQ search results");
        list.HasAllLoaded = true;
    }

    private static string ArtistNames(JsonObject track)
    {
        var artists = track["ar"] ?? track["artists"] ?? track["singer"] ?? track["artist"];
        return artists is JsonArray array
            ? string.Join(", ", array.Select(a => a is JsonObject o ? Text(o["name"]) : Text(a))
                .Where(x => x.Length > 0).Distinct()) : Text(artists);
    }

    private static string AlbumName(JsonObject track) => (track["al"] ?? track["album"]) is JsonObject album
        ? Text(album["name"]) : Text(track["album"]);

    private static string Cover(JsonObject row) => WebAddress(row["cover"] is JsonObject covers
        ? First(Text(covers["large"]), Text(covers["medium"]), Text(covers["small"])) : Text(row["cover"]));

    private static TimeSpan QqDuration(JsonObject row)
    {
        var n = row["duration"] ?? row["interval"] ?? row["time"];
        var parts = Text(n).Split(':');
        if (parts.Length == 2 && int.TryParse(parts[0], out var min) && int.TryParse(parts[1], out var sec)
            && min is >= 0 and < 1440 && sec is >= 0 and < 60) return TimeSpan.FromSeconds(60 * min + sec);
        var value = Number(n);
        if (value <= 0 || value > 86400000) return TimeSpan.Zero;
        return value >= 10000 ? TimeSpan.FromMilliseconds(value) : TimeSpan.FromSeconds(value);
    }

    internal static string CombineLyrics(string original, string translation)
    {
        original = WebUtility.HtmlDecode(original).Trim().TrimStart('\uFEFF');
        translation = WebUtility.HtmlDecode(translation).Trim().TrimStart('\uFEFF');
        if (translation.Length == 0 || translation == original) return original;
        // LyricParser groups lines with equal timestamps; never display a separator as a lyric.
        return original.Length == 0 ? translation : original + "\n" + translation;
    }

    internal async Task<List<JsonObject>> NetEaseDetailsAsync(IEnumerable<long> ids)
    {
        var result = new List<JsonObject>();
        foreach (var chunk in ids.Where(x => x > 0).Distinct().Chunk(100))
        {
            var json = await JsonAsync($"{NetEase}/song/detail?ids={Escape(string.Join(',', chunk))}");
            if (json["songs"] is not JsonArray songs) throw new JsonException("Missing songs");
            result.AddRange(songs.OfType<JsonObject>().Where(song => chunk.Contains(Number(song["id"]))));
        }
        return result;
    }

    internal async Task<string?> NetEaseCoverAsync(long id)
    {
        try
        {
            var rows = await NetEaseDetailsAsync([id]);
            return WebAddress(Text(rows.FirstOrDefault()?["al"]?["picUrl"]));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
        {
            return null;
        }
    }

    internal async Task<string> NetEaseLyricsAsync(long id)
    {
        var response = await JsonAsync($"{NetEase}/lyric?id={id}");
        return CombineLyrics(Text(response["lrc"]?["lyric"]), Text(response["tlyric"]?["lyric"]));
    }

    private async Task<string> ResolveMediaAsync(long id)
    {
        Exception? lastError = null;
        for (var index = 0; index < MediaEndpoints.Length; index++)
        {
            var baseEndpoint = MediaEndpoints[index];
            var endpoint = new Uri(baseEndpoint.AbsoluteUri + id);
            try
            {
                var resolved = await ResolveMediaEndpointAsync(endpoint, index == 0 ? 5 : 12);
                if (resolved.Length > 0) return resolved;
                lastError = new InvalidDataException("Media endpoint returned no playable URL");
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or OperationCanceledException)
            {
                lastError = ex;
            }
        }

        throw new HttpRequestException("All NetEase media endpoints failed", lastError);
    }

    private async Task<string> ResolveMediaEndpointAsync(Uri endpoint, int timeoutSeconds)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var response = await client.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
        {
            if (response.Headers.Location is not { } location) return "";
            return ValidateTarget(new Uri(endpoint, location).AbsoluteUri);
        }
        response.EnsureSuccessStatusCode();
        var type = response.Content.Headers.ContentType?.MediaType ?? "";
        if (type.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) || type == "application/octet-stream")
            return response.Content.Headers.ContentLength == 0 ? "" : endpoint.AbsoluteUri;
        if (type.Contains("json") || type == "text/plain")
        {
            await response.Content.LoadIntoBufferAsync(65536, timeout.Token);
            var body = (await response.Content.ReadAsStringAsync(timeout.Token)).Trim();
            if (body.StartsWith('{') || body.StartsWith('['))
            {
                var node = JsonNode.Parse(body);
                if (node is JsonArray a) node = a.FirstOrDefault();
                if (node is JsonObject obj) body = Text(obj["url"] ?? (obj["data"] as JsonObject)?["url"]);
            }
            return ValidateTarget(body);
        }
        return "";

        string ValidateTarget(string value)
        {
            var url = WebAddress(value);
            if (url.Length == 0) return "";
            var target = new Uri(url);
            return target.Host == endpoint.Host && target.AbsolutePath.TrimEnd('/') == "/meting"
                ? "" : url;
        }
    }

    private static void ApplySong(JsonObject row, DetailedCloudOnlineSongInfo song)
    {
        song.Title = First(Text(row["name"]), song.Title);
        song.Album = First(AlbumName(row), song.Album);
        song.ArtistsStr = First(ArtistNames(row), song.ArtistsStr);
        if (row["al"] is JsonObject album)
        {
            song.CoverPath = WebAddress(Text(album["picUrl"]));
            song.AlbumID = Number(album["id"]);
            song.AlbumArtistsStr = ArtistNames(album);
        }
        if (row["ar"] is JsonArray { Count: > 0 } artists) song.ArtistID = Number(artists[0]?["id"]);
        if (Number(row["dt"]) is > 0 and < 86400000) song.Duration = TimeSpan.FromMilliseconds(Number(row["dt"]));
        if (Number(row["publishTime"]) is > 0 and < 253402300800000)
            song.YearStr = DateTimeOffset.FromUnixTimeMilliseconds(Number(row["publishTime"])).Year.ToString();
        song.TrackStr = Text(row["no"]);
    }

    private async Task LoadNetEaseMetadataAsync(DetailedCloudOnlineSongInfo song)
    {
        try
        {
            var rows = await NetEaseDetailsAsync([song.ID]);
            if (rows.Count == 1) ApplySong(rows[0], song);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
        {
            // A missing optional album or cover must not prevent playback. Retain search metadata.
        }
    }

    private async Task LoadLyricsAsync(DetailedCloudOnlineSongInfo song)
    {
        try { song.Lyric = await NetEaseLyricsAsync(song.ID); }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
        {
            song.Lyric = "";
        }
    }

    private async Task LoadKugouAsync(BriefKugouSongInfo info, DetailedCloudOnlineSongInfo song, bool resolveMedia)
    {
        song.KugouHash = info.FileHash;
        song.CoverPath = info.CoverUrl;
        if (!HasCyApiKey)
        {
            song.Failure = new("Playback_Metadata", "Home_CyApiKeyMissing".GetLocalized());
            return;
        }
        var query = $"msg={Escape(First(info.SearchKeyword, info.Title))}&id={Escape(info.FileHash)}";
        var json = await CyApiAsync(Kugou, query);
        var row = json["data"] as JsonObject ?? throw new JsonException("Missing Kugou track");
        song.Title = First(Text(row["songName"]), info.Title);
        song.ArtistsStr = First(Text(row["singerName"]), info.ArtistsStr);
        song.Album = First(Text(row["albumName"]), info.Album);
        song.CoverPath = First(KugouCover(row["albumImage"]), info.CoverUrl);
        var seconds = Number(row["timeLength"]);
        if (seconds is > 0 and <= 86400) song.Duration = TimeSpan.FromSeconds(seconds);
        song.Lyric = CombineLyrics(Text(row["lyrics"]), Text(row["translation"]));
        var rate = Number(row["bitRate"]);
        if (rate > 0) song.BitRate = $"{(rate > 10000 ? rate / 1000 : rate)} kbps";
        song.ItemType = AudioExtension(Text(row["extName"]));
        if (resolveMedia) song.Path = WebAddress(Text(row["url"]));
    }

    private static string AudioExtension(string value)
    {
        var ext = value.TrimStart('.').ToLowerInvariant();
        return ext is "mp3" or "flac" or "m4a" or "ogg" or "wav" or "aac" or "opus" or "ape" ? "." + ext : "";
    }

    private async Task LoadQqAsync(BriefQqSongInfo info, DetailedCloudOnlineSongInfo song, bool resolveMedia)
    {
        song.QqMid = info.Mid;
        song.CoverPath = info.CoverUrl;
        if (!HasCyApiKey)
        {
            song.Failure = new("Playback_Metadata", "Home_CyApiKeyMissing".GetLocalized());
            return;
        }
        var json = await CyApiAsync(Qq, $"mid={Escape(info.Mid)}&type=json");
        var row = json["data"] as JsonObject ?? json;
        var mid = First(Text(row["mid"]), Text(row["id"]));
        if (mid.Length > 0 && !mid.Equals(info.Mid, StringComparison.Ordinal))
            throw new InvalidDataException("Mismatched QQ song MID");
        song.Title = First(Text(row["name"]), song.Title);
        song.ArtistsStr = First(ArtistNames(row), song.ArtistsStr);
        song.Album = First(AlbumName(row), song.Album);
        song.CoverPath = First(Cover(row), info.CoverUrl);
        var duration = QqDuration(row);
        if (duration > TimeSpan.Zero) song.Duration = duration;
        var lyric = row["lyric"] as JsonObject;
        song.Lyric = CombineLyrics(Text(lyric?["text"] ?? row["lyric"]), Text(lyric?["trans"] ?? row["trans"]));
        if (resolveMedia) song.Path = WebAddress(Text(row["url"] ?? (row["audio"] as JsonObject)?["url"]));
    }

    public async Task<DetailedCloudOnlineSongInfo> LoadAsync(IBriefOnlineSongInfo info, bool resolveMedia)
    {
        var song = new DetailedCloudOnlineSongInfo
        {
            ID = info.ID, Title = info.Title, Album = info.Album, ArtistsStr = info.ArtistsStr,
            Duration = info.Duration, DurationStr = info.DurationStr, YearStr = info.YearStr, Path = "",
        };
        var stage = "Playback_Metadata";
        try
        {
            if (info is BriefKugouSongInfo kugou)
                await LoadKugouAsync(kugou, song, resolveMedia);
            else if (info is BriefQqSongInfo qq)
                await LoadQqAsync(qq, song, resolveMedia);
            else if (info is BriefCloudOnlineSongInfo cloud && info.ID > 0)
            {
                song.AlbumID = cloud.AlbumID;
                song.ArtistID = cloud.ArtistID;
                var metadata = Task.WhenAll(LoadNetEaseMetadataAsync(song), LoadLyricsAsync(song));
                if (resolveMedia)
                {
                    stage = "Playback_Url";
                    var media = ResolveMediaAsync(info.ID);
                    await Task.WhenAll(metadata, media);
                    song.Path = await media;
                }
                else
                {
                    await metadata;
                }
            }
            if (resolveMedia && song.Failure is null && string.IsNullOrEmpty(song.Path))
                song.Failure = new("Playback_Url", "Playback_NoUrl".GetLocalized());
        }
        catch (Exception ex)
        {
            // Keep request URLs (especially the CyAPI key) out of diagnostics.
            song.Failure = ex is HttpRequestException { StatusCode: { } code }
                ? new(stage, $"HTTP {(int)code}") : PlaybackFailure.FromException(stage, ex);
        }
        song.IsPlayAvailable = resolveMedia && !string.IsNullOrEmpty(song.Path) && song.Failure is null;
        if (song.Duration > TimeSpan.Zero) song.DurationStr = IBriefSongInfoBase.GetDurationStr(song.Duration);
        song.ArtistAndAlbumStr = IDetailedSongInfoBase.GetArtistAndAlbumStr(song.Album, song.ArtistsStr);
        if (song.IsPlayAvailable && song.ItemType.Length == 0)
            song.ItemType = AudioExtension(Path.GetExtension(new Uri(song.Path).AbsolutePath));
        return song;
    }
}
