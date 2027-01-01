using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

namespace RimuruMusicPlayer.Models;

public enum SourceMode
{
    Null = -1,
    Local = 0,
    Unknown = 1,
    Netease = 2,
    QqMusic = 3,
    Kugou = 4,
}

public static class SourceModeHelper
{
    public static SourceMode GetSourceMode(IBriefSongInfoBase? info)
    {
        return info switch
        {
            BriefLocalSongInfo => SourceMode.Local,
            BriefUnknownSongInfo => SourceMode.Unknown,
            BriefCloudOnlineSongInfo => SourceMode.Netease,
            BriefQqSongInfo => SourceMode.QqMusic,
            BriefKugouSongInfo => SourceMode.Kugou,
            _ => SourceMode.Null,
        };
    }
}
