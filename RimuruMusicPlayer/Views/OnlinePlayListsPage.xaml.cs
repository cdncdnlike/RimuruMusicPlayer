using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Controls;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.ViewModels;

namespace RimuruMusicPlayer.Views;

public sealed partial class OnlinePlayListsPage : Page
{
    public OnlinePlayListsViewModel ViewModel { get; set; }
    private bool _isInitialized = false;
    private ScrollViewer? _scrollViewer;
    private bool _isSearching;

    public OnlinePlayListsPage()
    {
        ViewModel = App.GetService<OnlinePlayListsViewModel>();
        InitializeComponent();
    }

    private void AddToSubItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutSubItem { DataContext: IBriefOnlinePlaylistInfo info } menuItem)
        {
            while (menuItem.Items.Count > 3)
            {
                menuItem.Items.RemoveAt(3);
            }
            foreach (var playlist in Data.PlaylistLibrary.Playlists)
            {
                var playlistMenuItem = new MenuFlyoutItem
                {
                    Text = playlist.Name,
                    DataContext = new Tuple<IBriefOnlinePlaylistInfo, PlaylistInfo>(info, playlist),
                };
                playlistMenuItem.Click += PlaylistMenuItem_Click;
                menuItem.Items.Add(playlistMenuItem);
            }
        }
    }

    private void PlaylistMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (
            sender is MenuFlyoutItem
            {
                DataContext: Tuple<IBriefOnlinePlaylistInfo, PlaylistInfo> tuple
            }
        )
        {
            var (playlistInfo, playlist) = tuple;
            ViewModel.AddToPlaylistButton_Click(playlistInfo, playlist);
        }
    }

    private void Grid_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        var grid = sender as Grid;
        var checkBox = grid?.FindName("ItemCheckBox") as CheckBox;
        var playButton = grid?.FindName("PlayButton") as Button;
        var menuButton = grid?.FindName("MenuButton") as Button;
        // checkBox?.Visibility = Visibility.Visible;
        playButton?.Visibility = Visibility.Visible;
        menuButton?.Visibility = Visibility.Visible;
    }

    private void Grid_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        var grid = sender as Grid;
        var checkBox = grid?.FindName("ItemCheckBox") as CheckBox;
        var playButton = grid?.FindName("PlayButton") as Button;
        var menuButton = grid?.FindName("MenuButton") as Button;
        checkBox?.Visibility = Visibility.Collapsed;
        playButton?.Visibility = Visibility.Collapsed;
        menuButton?.Visibility = Visibility.Collapsed;
    }

    private async void PlaylistGridView_Loaded(object sender, RoutedEventArgs e)
    {
        var gridView = (sender as GridView)!;
        _scrollViewer = gridView.FindDescendant<ScrollViewer>();
        _scrollViewer?.ViewChanged += ScrollViewer_ViewChanged;
        if (gridView.Visibility == Visibility.Collapsed) return;

        if (!_isInitialized && Data.SelectedOnlinePlaylist is not null)
        {
            gridView.ScrollIntoView(Data.SelectedOnlinePlaylist, ScrollIntoViewAlignment.Leading);
            gridView.UpdateLayout();
            if (!Settings.Appearance.LiquidGlass && ConnectedAnimationService.GetForCurrentView()
                    .GetAnimation("BackConnectedAnimation") is { } animation)
            {
                animation.Configuration = new DirectConnectedAnimationConfiguration();
                await gridView.TryStartConnectedAnimationAsync(
                    animation,
                    Data.SelectedOnlinePlaylist,
                    "CoverBorder"
                );
            }
            gridView.Focus(FocusState.Programmatic);
        }
        _isInitialized = true;
    }

    private async void ScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (
            !_isSearching
            && Data.OnlineMusicLibrary.OnlinePlaylistInfoList is { HasAllLoaded: false }
            && _scrollViewer is { VerticalOffset: > 0 }
            && _scrollViewer.VerticalOffset + _scrollViewer.ViewportHeight
                >= _scrollViewer.ExtentHeight - 50
        )
        {
            _isSearching = true;
            await Data.OnlineMusicLibrary.SearchMore();
            _isSearching = false;
        }
    }

    private void PlaylistGridView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is IBriefOnlinePlaylistInfo info)
        {
            if (!Settings.Appearance.LiquidGlass &&
                PlaylistGridView.ContainerFromItem(e.ClickedItem) is ContentControl { ContentTemplateRoot: FrameworkElement root } &&
                root.FindName("CoverBorder") is Border { IsLoaded: true } border)
            {
                ConnectedAnimationService.GetForCurrentView()
                    .PrepareToAnimate("ForwardConnectedAnimation", border);
            }
            Data.SelectedOnlinePlaylist = info;
            Data.ShellPage!.Navigate(
                nameof(OnlinePlayListDetailPage),
                nameof(OnlinePlayListsPage),
                new SuppressNavigationTransitionInfo()
            );
        }
    }

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: IBriefOnlinePlaylistInfo info })
        {
            ViewModel.PlayButton_Click(info);
        }
    }

    private void PlayNextButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: IBriefOnlinePlaylistInfo info })
        {
            ViewModel.PlayNextButton_Click(info);
        }
    }

    private void AddToPlayQueueButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: IBriefOnlinePlaylistInfo info })
        {
            ViewModel.AddToPlayQueueButton_Click(info);
        }
    }

    private async void AddToNewPlaylistButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: IBriefOnlinePlaylistInfo info })
        {
            var dialog = new NewPlaylistInfoDialog() { XamlRoot = XamlRoot };
            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary && dialog.CreatedPlaylist is not null)
            {
                ViewModel.AddToPlaylistButton_Click(info, dialog.CreatedPlaylist);
            }
        }
    }

    private void ShowPlaylistButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: IBriefOnlinePlaylistInfo info })
        {
            if (!Settings.Appearance.LiquidGlass &&
                PlaylistGridView.ContainerFromItem(info) is ContentControl { ContentTemplateRoot: FrameworkElement root } &&
                root.FindName("CoverBorder") is Border { IsLoaded: true } border)
            {
                ConnectedAnimationService.GetForCurrentView()
                    .PrepareToAnimate("ForwardConnectedAnimation", border);
            }
            Data.SelectedOnlinePlaylist = info;
            Data.ShellPage!.Navigate(
                nameof(OnlinePlayListDetailPage),
                nameof(OnlinePlayListsPage),
                new SuppressNavigationTransitionInfo()
            );
        }
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e) { }

    private void OnlinePlaylistPage_Unloaded(object sender, RoutedEventArgs e)
    {
        _scrollViewer?.ViewChanged -= ScrollViewer_ViewChanged;
    }
}
