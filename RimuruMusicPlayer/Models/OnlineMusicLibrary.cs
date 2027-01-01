using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI.Helpers;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI.Models;
using RimuruMusicPlayer.Services;
using ZLogger;

namespace RimuruMusicPlayer.Models;

public sealed partial class OnlineMusicLibrary : ObservableObject
{
    private static readonly ILogger _logger = LoggingService.CreateLogger<OnlineMusicLibrary>();
    // One session per source and tab. Navigation only changes which session is displayed.
    private sealed class SearchSession(string keywords)
    {
        public string Keywords { get; } = keywords;
        public object? Results { get; set; }
        public CancellationTokenSource? Pending { get; set; }
        public bool LoadingMore { get; set; }
        public string? Error { get; set; }
        public string? Hint { get; set; }
    }

    private readonly Dictionary<(byte Source, byte Page), SearchSession> _sessions = [];
    private (byte Source, byte Page) CurrentKey => (MusicLibraryIndex, PageIndex);
    private int _suggestVersion;

    /// <summary>
    /// 页面索引, 0为歌曲, 1为专辑, 2为艺术家, 3为歌单
    /// </summary>
    public byte PageIndex { get; set; }

    /// <summary>
    /// 乐库索引：0 网易云，1 QQ 音乐，2 酷狗
    /// </summary>
    public byte MusicLibraryIndex { get; set; }

    /// <summary>
    /// 搜索建议关键词
    /// </summary>
    public string SuggestKeyWords { get; set; } = null!;

    /// <summary>
    /// 实际搜索关键词
    /// </summary>
    [ObservableProperty]
    public partial string SearchKeyWords { get; set; } = "";

    /// <summary>
    /// 显示"...的搜索结果"的文本块可见性
    /// </summary>
    [ObservableProperty]
    public partial Visibility KeyWordsTextBlockVisibility { get; set; } = Visibility.Collapsed;

    /// <summary>
    /// 网络错误可见性
    /// </summary>
    [ObservableProperty]
    public partial Visibility NetworkErrorVisibility { get; set; } = Visibility.Collapsed;

    /// <summary>
    /// 结果列表可见性
    /// </summary>
    [ObservableProperty]
    public partial Visibility ListViewVisibility { get; set; } = Visibility.Collapsed;

    /// <summary>
    /// 加载进度环可见性
    /// </summary>
    [ObservableProperty]
    public partial bool IsSearchProgressRingActive { get; set; } = false;

    /// <summary>
    /// 加载更多进度环可见性
    /// </summary>
    [ObservableProperty]
    public partial bool IsSearchMoreProgressRingActive { get; set; } = false;

    [ObservableProperty]
    public partial IOnlineSongInfoList OnlineSongInfoList { get; set; } = null!;

    [ObservableProperty]
    public partial IOnlineAlbumInfoList OnlineAlbumInfoList { get; set; } = null!;

    [ObservableProperty]
    public partial IOnlineArtistInfoList OnlineArtistInfoList { get; set; } = null!;

    [ObservableProperty]
    public partial IOnlinePlaylistInfoList OnlinePlaylistInfoList { get; set; } = null!;

    [ObservableProperty]
    public partial List<SuggestResult> SuggestResultList { get; set; } = [];

    [ObservableProperty]
    public partial Visibility NoSongsVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    public partial string ErrorTitle { get; set; } = "";

    [ObservableProperty]
    public partial string ErrorHint { get; set; } = "";

    public void RestoreResults()
    {
        var session = _sessions.GetValueOrDefault(CurrentKey);
        SearchKeyWords = session?.Keywords ?? "";
        IsSearchProgressRingActive = session?.Pending is not null;
        IsSearchMoreProgressRingActive = session?.LoadingMore == true;
        ErrorTitle = session?.Error ?? "";
        ErrorHint = session?.Hint ?? "";
        NetworkErrorVisibility = session?.Error is null ? Visibility.Collapsed : Visibility.Visible;
        var visible = session?.Results is null ? Visibility.Collapsed : Visibility.Visible;
        if (PageIndex == 0) OnlineSongInfoList = session?.Results as IOnlineSongInfoList ?? new CloudOnlineSongInfoList();
        if (session?.Results is IOnlineAlbumInfoList albums) OnlineAlbumInfoList = albums;
        if (session?.Results is IOnlineArtistInfoList artists) OnlineArtistInfoList = artists;
        if (session?.Results is IOnlinePlaylistInfoList playlists) OnlinePlaylistInfoList = playlists;
        KeyWordsTextBlockVisibility = ListViewVisibility = visible;
        NoSongsVisibility = session?.Results is IOnlineSongInfoList { Count: 0 }
            ? Visibility.Visible : Visibility.Collapsed;
    }

    public async Task ForceSearch()
    {
        var key = CurrentKey;
        var keywords = SearchKeyWords.Trim();
        _sessions.GetValueOrDefault(key)?.Pending?.Cancel();
        var session = new SearchSession(keywords);
        _sessions[key] = session;
        var cyApi = key.Source is 1 or 2;
        if (string.IsNullOrEmpty(keywords) || (cyApi && key.Page != 0))
        {
            RestoreResults();
            return;
        }
        if (cyApi && !App.GetService<OnlineTrackService>().HasCyApiKey)
        {
            session.Error = "Home_CyApiKeyMissing".GetLocalized();
            session.Hint = "Home_CyApiKeyHint".GetLocalized();
            RestoreResults();
            return;
        }
        using var cancellation = new CancellationTokenSource();
        session.Pending = cancellation;
        RestoreResults();
        try
        {
            switch (key.Page)
            {
                case 0:
                    var songs = new CloudOnlineSongInfoList();
                    if (key.Source == 2)
                        await App.GetService<OnlineTrackService>().SearchKugouAsync(keywords, songs, cancellation.Token);
                    else if (key.Source == 1)
                        await App.GetService<OnlineTrackService>().SearchQqAsync(keywords, songs, cancellation.Token);
                    else await CloudSongSearchHelper.SearchSongsAsync(keywords, songs);
                    session.Results = songs;
                    break;
                case 1:
                    var albums = new CloudOnlineAlbumInfoList();
                    await CloudAlbumSearchHelper.SearchAlbumsAsync(keywords, albums);
                    session.Results = albums;
                    break;
                case 2:
                    var artists = new CloudOnlineArtistInfoList();
                    await CloudArtistSearchHelper.SearchArtistsAsync(keywords, artists);
                    session.Results = artists;
                    break;
                case 3:
                    var playlists = new CloudOnlinePlaylistInfoList();
                    await CloudPlaylistSearchHelper.SearchPlaylistsAsync(keywords, playlists);
                    session.Results = playlists;
                    break;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            session.Error = "Home_ServerError/Text".GetLocalized();
            session.Hint = (cyApi ? "Home_CyApiRetry" : "Home_UnableToAccess/Text").GetLocalized();
            _logger.ZLogInformation($"在线搜索失败：{ex.GetType().Name}");
        }
        finally
        {
            session.Pending = null;
            if (CurrentKey == key && _sessions[key] == session) RestoreResults();
        }
    }

    public async Task SearchMore()
    {
        if (IsSearchMoreProgressRingActive || IsSearchProgressRingActive || MusicLibraryIndex is 1 or 2
            || ListViewVisibility != Visibility.Visible)
        {
            return;
        }
        var key = CurrentKey;
        if (!_sessions.TryGetValue(key, out var session) || session.LoadingMore) return;
        session.LoadingMore = true;
        IsSearchMoreProgressRingActive = true;
        try
        {
            switch (PageIndex)
            {
                case 0 when OnlineSongInfoList is CloudOnlineSongInfoList { HasAllLoaded: false } songs:
                    await CloudSongSearchHelper.SearchMoreSongsAsync(songs);
                    break;
                case 1 when OnlineAlbumInfoList is CloudOnlineAlbumInfoList { HasAllLoaded: false } albums:
                    await CloudAlbumSearchHelper.SearchMoreAlbumsAsync(albums);
                    break;
                case 2 when OnlineArtistInfoList is CloudOnlineArtistInfoList { HasAllLoaded: false } artists:
                    await CloudArtistSearchHelper.SearchMoreArtistsAsync(artists);
                    break;
                case 3 when OnlinePlaylistInfoList is CloudOnlinePlaylistInfoList { HasAllLoaded: false } playlists:
                    await CloudPlaylistSearchHelper.SearchMorePlaylistsAsync(playlists);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"在线搜索更多{SearchKeyWords}时发生错误");
        }
        finally
        {
            session.LoadingMore = false;
            if (_sessions.GetValueOrDefault(key) == session) IsSearchMoreProgressRingActive = false;
        }
    }

    public async Task UpdateSuggestResult()
    {
        if (string.IsNullOrWhiteSpace(SuggestKeyWords) || MusicLibraryIndex != 0)
        {
            ClearSuggestResult();
            return;
        }
        var version = ++_suggestVersion;
        var suggestions = await CloudSuggestSearchHelper.GetSuggestAsync(SuggestKeyWords);
        if (version == _suggestVersion)
        {
            SuggestResultList = suggestions;
        }
    }

    public void ClearSuggestResult()
    {
        _suggestVersion++;
        SuggestResultList = [];
    }

    public void AutoSuggestBox_Loaded(object sender, RoutedEventArgs _)
    {
        if (sender is AutoSuggestBox autoSuggestBox)
        {
            if (!string.IsNullOrEmpty(SearchKeyWords)) autoSuggestBox.Text = SearchKeyWords;
        }
    }

    public async void RetryButton_Click(object _1, RoutedEventArgs _2)
    {
        await ForceSearch();
    }
}
