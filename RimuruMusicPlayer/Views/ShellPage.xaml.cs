using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.ViewModels;
using ZLinq;

namespace RimuruMusicPlayer.Views;

public sealed partial class ShellPage : Page, IRecipient<HavePlaylistMessage>
{
    public ShellViewModel ViewModel { get; }

    private readonly string _appTitleBarText = "AppDisplayName".GetLocalized();

    public ShellPage() //注意修改, 不能有参数
    {
        InitializeComponent();
        Data.ShellPage = this;
        ViewModel = App.GetService<ShellViewModel>();
        _classic = Content;
        ApplyAppearance();
    }

    private readonly UIElement _classic;
    private GlassShell? _glass;

    // Only the navigation frame travels between shells. It owns history and page state.
    private void ApplyAppearance()
    {
        if (Settings.Appearance.LiquidGlass)
        {
            _glass ??= new GlassShell(this);
            NavigationViewControl.Content = null;
            Content = _glass;
            _glass.Attach(NavigationFrame);
            Data.MainWindow!.SetTitleBar(_glass.DragRegion);
            ViewModel.IsFirstLoaded = false;
            Navigate(nameof(GlassHomePage), "", new SuppressNavigationTransitionInfo());
        }
        else
        {
            if (_glass is not null)
            {
                _glass.Detach();
                Content = _classic;
                NavigationViewControl.Content = NavigationFrame;
                for (int i = NavigationFrame.BackStack.Count - 1; i >= 0; i--)
                    if (NavigationFrame.BackStack[i].SourcePageType == typeof(GlassHomePage))
                        NavigationFrame.BackStack.RemoveAt(i);
                if (NavigationFrame.Content is GlassHomePage) Navigate(nameof(HomePage), "");
                else if (NavigationFrame.Content is SettingsPage)
                {
                    // Restore the classic layout without leaving a duplicate settings entry.
                    Navigate(nameof(SettingsPage), "", new SuppressNavigationTransitionInfo());
                    if (NavigationFrame.BackStack.Count > 0)
                        NavigationFrame.BackStack.RemoveAt(NavigationFrame.BackStack.Count - 1);
                }
            }
            Data.MainWindow!.SetTitleBar(AppTitleBar);
        }
    }

    private void AppearanceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (IsLoaded && Settings.Appearance.LiquidGlass != (Content is GlassShell))
                ApplyAppearance();
        });
    }

    public void Receive(HavePlaylistMessage message)
    {
        PlaylistsNavItem.MenuItems.Clear();
        if (!message.HasPlaylist)
        {
            return;
        }
        foreach (var playlist in Data.PlaylistLibrary.Playlists)
        {
            var playlistItem = new NavigationViewItem
            {
                Content = playlist.Name,
                Tag = nameof(PlayListDetailPage),
                DataContext = playlist,
            };
            ToolTipService.SetToolTip(playlistItem, playlist.Name);
            PlaylistsNavItem.MenuItems.Add(playlistItem);
        }
    }

    private void ShellPage_Loaded(object sender, RoutedEventArgs e)
    {
        Settings.Appearance.PropertyChanged += AppearanceChanged;
        StrongReferenceMessenger.Default.Register(this);
    }

    private void ShellPage_Unloaded(object sender, RoutedEventArgs e)
    {
        Settings.Appearance.PropertyChanged -= AppearanceChanged;
        StrongReferenceMessenger.Default.Unregister<HavePlaylistMessage>(this);
    }

    public void NavigationViewControl_DisplayModeChanged(
        NavigationView sender,
        NavigationViewDisplayModeChangedEventArgs args
    )
    {
        AppTitleBar.Margin = new Thickness()
        {
            Left =
                sender.CompactPaneLength
                * (sender.DisplayMode == NavigationViewDisplayMode.Minimal ? 2 : 1),
            Top = AppTitleBar.Margin.Top,
            Right = AppTitleBar.Margin.Right,
            Bottom = AppTitleBar.Margin.Bottom,
        };
    }

    public Frame GetFrame()
    {
        return NavigationFrame;
    }

    public NavigationView GetNavigationView()
    {
        return NavigationViewControl;
    }

    private int _suggestionVersion;
    private sealed record SearchHit(string Label, object Item)
    {
        public override string ToString() => Label;
    }

    private void FocusSearch(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        NavigationViewControl.IsPaneOpen = true;
        DispatcherQueue.TryEnqueue(() => ShellSearch.Focus(FocusState.Keyboard));
        e.Handled = true;
    }

    internal async void ShellSearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        var version = ++_suggestionVersion;
        var query = sender.Text.Trim();
        sender.ItemsSource = null;
        if (query.Length == 0) return;
        await Task.Delay(150);
        if (version != _suggestionVersion) return;
        var matches = await Task.Run(() => FindLocalMatches(query));
        if (version != _suggestionVersion || sender.Text.Trim() != query) return;
        foreach (var playlist in Data.PlaylistLibrary.Playlists
            .Where(p => p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).Take(3))
            matches.Add(new SearchHit($"{"Search_Playlist".GetLocalized()} · {playlist.Name}", playlist));
        matches.Add(new SearchHit($"{"Search_Online".GetLocalized()} · {query}", query));
        sender.ItemsSource = matches;
    }

    private static List<SearchHit> FindLocalMatches(string query)
    {
        bool Matches(string? value) => value?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
        var hits = new List<SearchHit>();
        foreach (var song in Data.MusicLibrary.Songs
            .Where(s => Matches(s.Title) || Matches(s.ArtistsStr) || Matches(s.Album)).Take(6))
            hits.Add(new SearchHit($"♫  {song.Title} — {song.ArtistsStr}", song));
        foreach (var album in Data.MusicLibrary.Albums.Values.Where(a => Matches(a.Name)).Take(3))
            hits.Add(new SearchHit($"{"Search_Album".GetLocalized()} · {album.Name}", album));
        foreach (var artist in Data.MusicLibrary.Artists.Values.Where(a => Matches(a.Name)).Take(3))
            hits.Add(new SearchHit($"{"Search_Artist".GetLocalized()} · {artist.Name}", artist));
        return hits;
    }

    internal async void OnlineSearch_QuerySubmitted(
        AutoSuggestBox sender,
        AutoSuggestBoxQuerySubmittedEventArgs args
    )
    {
        _suggestionVersion++;
        var keywords = args.QueryText.Trim();
        if (args.ChosenSuggestion is SearchHit hit)
        {
            switch (hit.Item)
            {
                case BriefLocalSongInfo song:
                    Data.MusicPlayer.PlaySelection(song, "LocalSearch:" + song.Title,
                        () => (sender.ItemsSource as List<SearchHit>)?.Select(item => item.Item).OfType<BriefLocalSongInfo>().ToArray() ?? [song]);
                    return;
                case LocalAlbumInfo album:
                    Data.SelectedLocalAlbum = album;
                    Navigate(nameof(LocalAlbumDetailPage), "");
                    return;
                case LocalArtistInfo artist:
                    Data.SelectedLocalArtist = artist;
                    Navigate(nameof(LocalArtistDetailPage), "");
                    return;
                case PlaylistInfo playlist:
                    Data.SelectedPlaylist = ViewModel.PrevPlaylistInfo = playlist;
                    Navigate(nameof(PlayListDetailPage), "");
                    return;
                case string query:
                    sender.Text = keywords = query;
                    break;
            }
        }
        if (keywords.Length == 0)
        {
            return;
        }
        if (NavigationFrame.Content is not HomePage)
        {
            Navigate(nameof(HomePage), "", new SuppressNavigationTransitionInfo());
        }
        if (NavigationFrame.Content is HomePage home)
        {
            await home.SearchSongsAsync(keywords);
        }
    }

    private void NavigationViewControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsFirstLoaded)
        {
            var pageToNavigate = ViewModel.CurrentPage switch
            {
                nameof(HomePage)
                or nameof(OnlineAlbumDetailPage)
                or nameof(OnlineArtistDetailPage)
                or nameof(OnlinePlayListDetailPage) => nameof(HomePage),

                nameof(MusicLibraryPage)
                or nameof(LocalAlbumDetailPage)
                or nameof(LocalArtistDetailPage) => nameof(MusicLibraryPage),

                nameof(PlayQueuePage) => nameof(PlayQueuePage),
                nameof(PlayListsPage) or nameof(PlayListDetailPage) => nameof(PlayListsPage),
                nameof(SettingsPage) => nameof(SettingsPage),
                _ => nameof(HomePage),
            };
            Navigate(pageToNavigate, "", new SuppressNavigationTransitionInfo());
            ViewModel.IsFirstLoaded = false;
        }
    }

    private void PlaylistsNavItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is NavigationViewItem navItem)
        {
            navItem.MenuItems.Clear();
            foreach (var playlist in Data.PlaylistLibrary.Playlists)
            {
                var playlistItem = new NavigationViewItem
                {
                    Content = playlist.Name,
                    Tag = nameof(PlayListDetailPage),
                    DataContext = playlist,
                };
                ToolTipService.SetToolTip(playlistItem, playlist.Name);
                navItem.MenuItems.Add(playlistItem);
            }
        }
    }

    private void NavigationViewControl_BackRequested(
        NavigationView sender,
        NavigationViewBackRequestedEventArgs args
    )
    {
        if (NavigationFrame.CanGoBack)
        {
            NavigationFrame.GoBack();
        }
    }

    private void NavigationViewControl_ItemInvoked(
        NavigationView sender,
        NavigationViewItemInvokedEventArgs args
    )
    {
        if (args.InvokedItemContainer is NavigationViewItem invokedItem)
        {
            var tag = $"{invokedItem.Tag}";
            if (
                tag == nameof(PlayListDetailPage)
                && invokedItem.DataContext is PlaylistInfo playlist
            )
            {
                if (ViewModel.PrevPlaylistInfo == playlist)
                {
                    return;
                }
                Data.SelectedPlaylist = playlist;
                ViewModel.PrevPlaylistInfo = playlist;
            }
            else if (ViewModel.CurrentPage == tag)
            {
                return; // 避免重复导航到同一页面
            }
            else
            {
                ViewModel.PrevPlaylistInfo = null;
            }
            var pageToNavigate = tag switch
            {
                nameof(HomePage) => typeof(HomePage),
                nameof(MusicLibraryPage) => typeof(MusicLibraryPage),
                nameof(PlayQueuePage) => typeof(PlayQueuePage),
                nameof(PlayListsPage) => typeof(PlayListsPage),
                nameof(PlayListDetailPage) => typeof(PlayListDetailPage),
                nameof(SettingsPage) => typeof(SettingsPage),
                _ => typeof(HomePage),
            };
            NavigationFrame.Navigate(pageToNavigate);
        }
    }

    public void Navigate(
        string destPage,
        string parameter,
        NavigationTransitionInfo? infoOverride = null
    )
    {
        ViewModel.NavigatePage = parameter;
        var pageToNavigate = destPage switch
        {
            nameof(GlassHomePage) => typeof(GlassHomePage),
            nameof(HomePage) => typeof(HomePage),
            nameof(MusicLibraryPage) => typeof(MusicLibraryPage),
            nameof(PlayQueuePage) => typeof(PlayQueuePage),
            nameof(PlayListsPage) => typeof(PlayListsPage),
            nameof(SettingsPage) => typeof(SettingsPage),
            nameof(LocalAlbumDetailPage) => typeof(LocalAlbumDetailPage),
            nameof(LocalArtistDetailPage) => typeof(LocalArtistDetailPage),
            nameof(PlayListDetailPage) => typeof(PlayListDetailPage),
            nameof(OnlineAlbumDetailPage) => typeof(OnlineAlbumDetailPage),
            nameof(OnlineArtistDetailPage) => typeof(OnlineArtistDetailPage),
            nameof(OnlinePlayListDetailPage) => typeof(OnlinePlayListDetailPage),
            _ => typeof(HomePage),
        };
        NavigationFrame.Navigate(pageToNavigate, null, infoOverride);
    }

    public void GoBack()
    {
        if (NavigationFrame.CanGoBack)
        {
            var page = NavigationFrame.BackStack.AsValueEnumerable().LastOrDefault();
            if (page?.SourcePageType == typeof(PlayListDetailPage) && Data.SelectedPlaylist is null)
            {
                NavigationFrame.BackStack.Remove(page);
                GoBack();
            }
            else
            {
                NavigationFrame.GoBack();
            }
        }
    }
}
