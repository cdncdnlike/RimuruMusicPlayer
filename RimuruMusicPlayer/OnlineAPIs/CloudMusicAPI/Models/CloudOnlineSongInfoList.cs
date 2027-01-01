using RimuruMusicPlayer.Contracts.Models;

namespace RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;

public sealed partial class CloudOnlineSongInfoList : IOnlineSongInfoList
{
    public const byte Limit = 30;
    public int Offset { get; set; }
    private readonly HashSet<long> _songIds = [];

    public void AddResult(IBriefOnlineSongInfo song)
    {
        if (_songIds.Add(song.ID))
        {
            Add(song);
        }
    }

    protected override void ClearItems()
    {
        _songIds.Clear();
        Offset = 0;
        HasAllLoaded = false;
        base.ClearItems();
    }
}
