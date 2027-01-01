using System.Text;
using System.Text.Json.Nodes;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

namespace RimuruMusicPlayer.Playback;

// Capture the failure at its source. Never copy raw API responses, URLs, or file paths.
internal sealed record PlaybackFailure(string Stage, string Reason)
{
    public static PlaybackFailure FromResponse(bool success, JsonObject response)
    {
        var track = response["data"] is JsonArray { Count: > 0 } data ? data[0] as JsonObject : null;
        var reason = !success ? "Playback_RequestFailed" : track is null ? "Playback_NoData" : "Playback_NoUrl";
        var text = new StringBuilder(reason.GetLocalized());
        if (response["_requestError"] is JsonValue error && error.TryGetValue<string>(out var kind)
            && kind.Length <= 64 && kind.All(c => char.IsAsciiLetterOrDigit(c) || c == '.'))
        {
            // The transport layer synthesizes code 502; it is not the server's response code.
            text.AppendLine().Append(kind);
            if (response["_httpStatus"] is JsonValue status && status.TryGetValue<int>(out var http))
            {
                text.Append($" (HTTP {http})");
            }
        }
        else if (int.TryParse(response["code"]?.ToString(), out var code))
        {
            text.AppendLine().Append($"{"Playback_ApiCode".GetLocalized()}: {code}");
        }
        if (int.TryParse(track?["code"]?.ToString(), out var trackCode))
        {
            text.AppendLine().Append($"{"Playback_TrackCode".GetLocalized()}: {trackCode}");
        }
        return new("Playback_Url", text.ToString());
    }

    public static PlaybackFailure FromException(string stage, Exception exception)
    {
        var cause = exception.GetBaseException();
        return new(stage, $"{cause.GetType().Name} (HRESULT 0x{cause.HResult:X8})");
    }

    public static PlaybackFailure FromBass(string stage, int code)
    {
        var name = code switch
        {
            2 => "BASS_ERROR_FILEOPEN",
            3 => "BASS_ERROR_DRIVER",
            6 => "BASS_ERROR_FORMAT",
            8 => "BASS_ERROR_INIT",
            10 => "BASS_ERROR_SSL",
            17 => "BASS_ERROR_NOTAUDIO",
            20 => "BASS_ERROR_ILLPARAM",
            23 => "BASS_ERROR_DEVICE",
            32 => "BASS_ERROR_NONET",
            37 => "BASS_ERROR_NOTAVAIL",
            40 => "BASS_ERROR_TIMEOUT",
            41 => "BASS_ERROR_FILEFORM",
            44 => "BASS_ERROR_CODEC",
            46 => "BASS_ERROR_BUSY",
            _ => "BASS",
        };
        return new(stage, code == 0 ? "Playback_NoCode".GetLocalized() : $"{name} ({code})");
    }

    public string Describe(IBriefSongInfoBase? song, bool exclusive)
    {
        var text = new StringBuilder();
        if (song is not null)
        {
            var source = song switch
            {
                DetailedCloudOnlineSongInfo { KugouHash: { } hash } => $"酷狗音乐 · ID {hash}",
                BriefKugouSongInfo kugou => $"酷狗音乐 · ID {kugou.FileHash}",
                DetailedCloudOnlineSongInfo { QqMid: { } mid } => $"QQ音乐 · MID {mid}",
                BriefQqSongInfo qq => $"QQ音乐 · MID {qq.Mid}",
                BriefCloudOnlineSongInfo cloud => $"{"Playback_Cloud".GetLocalized()} · ID {cloud.ID}",
                IDetailedSongInfoBase { IsOnline: true } => "Playback_Online".GetLocalized(),
                _ => "Playback_Local".GetLocalized(),
            };
            text.AppendLine($"{"Playback_Song".GetLocalized()}: {song.Title}");
            text.AppendLine($"{"Playback_Source".GetLocalized()}: {source}");
        }
        var mode = exclusive ? "Playback_Exclusive" : "Playback_Shared";
        text.AppendLine($"{"Playback_Mode".GetLocalized()}: {mode.GetLocalized()}");
        text.AppendLine($"{"Playback_Stage".GetLocalized()}: {Stage.GetLocalized()}");
        text.Append($"{"Playback_Reason".GetLocalized()}: {Reason}");
        return text.ToString();
    }
}
