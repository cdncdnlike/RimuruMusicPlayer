using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Views;

namespace RimuruMusicPlayer.ViewModels;

public sealed class OnlineSongsViewModel
{
    public OnlineSongsViewModel() { }

    public void OnlineSongsSongListView_ItemClick(object _, ItemClickEventArgs e)
    {
        if (e.ClickedItem is IBriefOnlineSongInfo info)
        {
            Data.MusicPlayer.PlaySelection(info, $"OnlineSongs:{Data.OnlineMusicLibrary.SearchKeyWords}", () => Data.OnlineMusicLibrary.OnlineSongInfoList);
        }
    }

    public void OnlineSongsPlayButton_Click(IBriefOnlineSongInfo info)
    {
        Data.MusicPlayer.PlaySelection(info, $"OnlineSongs:{Data.OnlineMusicLibrary.SearchKeyWords}", () => Data.OnlineMusicLibrary.OnlineSongInfoList);
    }

    public void OnlineSongsPlayNextButton_Click(IBriefOnlineSongInfo info)
    {
        if (Data.PlayQueueManager.CurrentQueue.Count == 0)
        {
            var list = new List<IBriefOnlineSongInfo> { info };
            Data.PlayQueueManager.SetNormalPlayQueue("OnlineSongs:Part", list);
            Data.MusicPlayer.PlaySongByInfo(info);
        }
        else
        {
            Data.PlayQueueManager.AddSongsToNextPlay([info]);
        }
    }

    public void AddToPlayQueueButton_Click(IBriefOnlineSongInfo info)
    {
        if (Data.PlayQueueManager.CurrentQueue.Count == 0)
        {
            var list = new List<IBriefOnlineSongInfo> { info };
            Data.PlayQueueManager.SetNormalPlayQueue("OnlineSongs:Part", list);
            Data.MusicPlayer.PlaySongByInfo(info);
        }
        else
        {
            Data.PlayQueueManager.AddSongsToEnd([info]);
        }
    }

    public async void AddToPlaylistButton_Click(IBriefOnlineSongInfo info, PlaylistInfo playlist)
    {
        await Data.PlaylistLibrary.AddToPlaylist(playlist, info);
    }

    public async void ShowAlbumButton_Click(IBriefOnlineSongInfo info)
    {
        var onlineAlbumInfo = await IBriefOnlineAlbumInfo.CreateFromSongInfoAsync(info);
        if (onlineAlbumInfo is not null)
        {
            Data.SelectedOnlineAlbum = onlineAlbumInfo;
            Data.ShellPage!.Navigate(
                nameof(OnlineAlbumDetailPage),
                "",
                new SuppressNavigationTransitionInfo()
            );
        }
    }

    public async void ShowArtistButton_Click(IBriefOnlineSongInfo info)
    {
        var onlineArtistInfo = await IBriefOnlineArtistInfo.CreateFromSongInfoAsync(info);
        if (onlineArtistInfo is not null)
        {
            Data.SelectedOnlineArtist = onlineArtistInfo;
            Data.ShellPage!.Navigate(
                nameof(OnlineArtistDetailPage),
                "",
                new SuppressNavigationTransitionInfo()
            );
        }
    }
}
