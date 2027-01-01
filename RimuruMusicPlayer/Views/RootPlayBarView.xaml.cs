using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Controls;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Playback;
using RimuruMusicPlayer.ViewModels;
using Windows.Media.Playback;
using Windows.System;

namespace RimuruMusicPlayer.Views;

public sealed partial class RootPlayBarView : UserControl
{
    private bool _hasPointerPressed = false;

    public RootPlayBarViewModel ViewModel { get; }

    public RootPlayBarView()
    {
        RootPlayBarViewModel.RootPlayBarView = this;
        InitializeComponent();
        ViewModel = App.GetService<RootPlayBarViewModel>();
        Data.RootPlayBarView = this;
        SizeChanged += (_, e) => UpdateClassicTransport(e.NewSize.Width);
        Loaded += (_, _) =>
        {
            Settings.Appearance.PropertyChanged += AppearanceChanged;
            UpdateBar();
        };
        Unloaded += (_, _) => Settings.Appearance.PropertyChanged -= AppearanceChanged;
    }

    private GlassDock? _dock;

    private void UpdateClassicTransport(double width)
    {
        // One decision owns both copies, independent of adaptive state reattachment.
        bool compact = width > 0 && width < 641;
        var hidden = compact ? PlayStackPanel : RightControlStackPanel;
        var shown = compact ? RightControlStackPanel : PlayStackPanel;
        hidden.Visibility = Visibility.Collapsed;
        shown.Visibility = Visibility.Visible;
    }
    private bool _stage;
    internal void SetStage(bool active)
    {
        _stage = active;
        _dock?.SetStage(active);
    }

    private void AppearanceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => UpdateBar();

    private void UpdateBar()
    {
        if (Settings.Appearance.LiquidGlass)
        {
            if (_dock is null)
            {
                _dock = new GlassDock(this, SongButton.ContextFlyout, MoreButton.Flyout);
                BarHost.Children.Add(_dock);
                _dock.SetStage(_stage);
            }
            // Only the selected implementation participates in layout and shortcuts.
            if (BarHost.Children.Contains(RootGrid)) BarHost.Children.Remove(RootGrid);
            _dock.Visibility = Visibility.Visible;
            return;
        }

        if (_dock is not null)
        {
            _dock.CloseVolumeFlyout();
            BarHost.Children.Remove(_dock);
            _dock = null;
        }
        UpdateClassicTransport(ActualWidth);
        if (!BarHost.Children.Contains(RootGrid)) BarHost.Children.Insert(0, RootGrid);
        RootGrid.Visibility = Visibility.Visible;
    }

    public string GetCurrent(TimeSpan current) =>
        current.Hours > 0 ? $"{current:hh\\:mm\\:ss}" : $"0:{current:mm\\:ss}";

    public string GetRemaining(TimeSpan current, TimeSpan total)
    {
        var remaining = total - current;
        return remaining.Hours > 0 ? $"{remaining:hh\\:mm\\:ss}" : $"0:{remaining:mm\\:ss}";
    }

    public double GetPositionPercentage(TimeSpan current, TimeSpan total) =>
        total.TotalMilliseconds == 0
            ? 0
            : current.TotalMilliseconds / total.TotalMilliseconds * 100;

    public string GetPlayPauseIcon(MediaPlaybackState playstate) =>
        playstate switch
        {
            MediaPlaybackState.Playing => "\uE62E",
            _ => "\uF5B0",
        };

    internal Visibility DownloadVisibility(IBriefSongInfoBase? song) =>
        song is IBriefOnlineSongInfo ? Visibility.Visible : Visibility.Collapsed;

    internal async void DownloadCurrent_Click(object sender, RoutedEventArgs args)
    {
        if (Data.PlayState.CurrentBriefSong is IBriefOnlineSongInfo song)
            await DownloadHelper.DownloadOnlineSongAsync(song);
    }

    public string GetPlayPauseTooltip(MediaPlaybackState playstate) =>
        playstate switch
        {
            MediaPlaybackState.Playing => "PlayBar_Pause".GetLocalized(),
            _ => "PlayBar_Play".GetLocalized(),
        };

    public Visibility GetSliderVisibility(MediaPlaybackState playstate) =>
        playstate switch
        {
            MediaPlaybackState.Buffering => Visibility.Collapsed,
            _ => Visibility.Visible,
        };

    public Visibility GetProgressVisibility(MediaPlaybackState playstate) =>
        playstate switch
        {
            MediaPlaybackState.Buffering => Visibility.Visible,
            _ => Visibility.Collapsed,
        };

    public Visibility GetArtistAndAlbumStrVisibility(IDetailedSongInfoBase? detailedLocalSongInfo)
    {
        if (detailedLocalSongInfo is null)
        {
            return Visibility.Collapsed;
        }
        return detailedLocalSongInfo.ArtistAndAlbumStr == ""
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    public Visibility GetNotDetailedVisibility(bool isdetail) =>
        isdetail ? Visibility.Collapsed : Visibility.Visible;

    public Thickness GetSongTitleMargin(string artistAndAlbumStr) =>
        string.IsNullOrWhiteSpace(artistAndAlbumStr)
            ? new Thickness(11, 0, 4, -8)
            : new Thickness(11, 0, 4, 4);

    public string GetShuffleModeToolTip(ShuffleState shufflemode) =>
        shufflemode == ShuffleState.Shuffled
            ? "PlayBar_ShuffleOn".GetLocalized()
            : "PlayBar_ShuffleOff".GetLocalized();

    public string GetShuffleModeIcon(ShuffleState shufflemode) =>
        shufflemode == ShuffleState.Shuffled ? "\uE8B1" : "\uE30D";

    public string GetRepeatModeIcon(RepeatState repeatmode) =>
        repeatmode switch
        {
            RepeatState.RepeatAll => "\uE8EE",
            RepeatState.RepeatOne => "\uE8ED",
            _ => "\uF5E7",
        };

    public string GetRepeatModeToolTip(RepeatState repeatmode) =>
        repeatmode switch
        {
            RepeatState.RepeatAll => "PlayBar_RepeatAll".GetLocalized(),
            RepeatState.RepeatOne => "PlayBar_RepeatOne".GetLocalized(),
            _ => "PlayBar_RepeatOff".GetLocalized(),
        };

    public string GetVolumeIcon(double volume, bool ismute) =>
        ismute
            ? "\uE74F"
            : volume switch
            {
                >= 67 => "\uE995",
                >= 34 => "\uE994",
                >= 1 => "\uE993",
                _ => "\uE74F",
            };

    public string GetMoreShuffleModeText(ShuffleState shufflemode) =>
        shufflemode == ShuffleState.Shuffled
            ? "PlayBar_More_ShuffleOn".GetLocalized()
            : "PlayBar_More_ShuffleOff".GetLocalized();

    public string GetMoreRepeatModeText(RepeatState repeatmode) =>
        repeatmode switch
        {
            RepeatState.RepeatAll => "PlayBar_More_RepeatAll".GetLocalized(),
            RepeatState.RepeatOne => "PlayBar_More_RepeatOne".GetLocalized(),
            _ => "PlayBar_More_RepeatOff".GetLocalized(),
        };

    public string GetFullScreenIcon(bool isFullscreen) => isFullscreen ? "\uE73F" : "\uE740";

    private void SpeedListView_Loaded(object sender, RoutedEventArgs e) =>
        (sender as ListView)!.SelectedIndex = Data.PlayState.Speed switch
        {
            0.25 => 0,
            0.5 => 1,
            1 => 2,
            1.5 => 3,
            2 => 4,
            _ => 2,
        };

    private void SpeedListView_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        Data.PlayState.Speed = (sender as ListView)!.SelectedIndex switch
        {
            0 => 0.25,
            1 => 0.5,
            2 => 1,
            3 => 1.5,
            4 => 2,
            _ => 1,
        };

    private async void PlayBarProperty_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PropertiesDialog(Data.PlayState.CurrentSong!) { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
    }

    private void ProgressSlider_Loaded(object sender, RoutedEventArgs e) => ConnectSeek((Slider)sender);

    internal void ConnectSeek(Slider slider)
    {
        slider.AddHandler(
            PointerPressedEvent,
            new PointerEventHandler(PointerPressedLyricUpdate),
            true
        );
        slider.AddHandler(
            PointerMovedEvent,
            new PointerEventHandler(PointerMovedLyricUpdate),
            true
        );
        slider.AddHandler(
            PointerReleasedEvent,
            new PointerEventHandler(PointerReleasedPositionUpdate),
            true
        );
        slider.AddHandler(KeyDownEvent, new KeyEventHandler(KeyDownLyricUpdate), true);
        slider.AddHandler(KeyUpEvent, new KeyEventHandler(KeyUpPositionUpdate), true);
    }

    public void PointerPressedLyricUpdate(object sender, PointerRoutedEventArgs _)
    {
        _hasPointerPressed = true;
        Data.MusicPlayer.LyricUpdateByPercentage(((Slider)sender).Value, true);
    }

    public void PointerMovedLyricUpdate(object sender, PointerRoutedEventArgs _)
    {
        if (_hasPointerPressed)
        {
            Data.MusicPlayer.LyricUpdateByPercentage(((Slider)sender).Value, false);
        }
    }

    public void PointerReleasedPositionUpdate(object sender, PointerRoutedEventArgs _)
    {
        _hasPointerPressed = false;
        Data.MusicPlayer.SetPositionByPercentage(((Slider)sender).Value);
    }

    public void KeyDownLyricUpdate(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Left || e.Key == VirtualKey.Right)
        {
            Data.MusicPlayer.LyricUpdateByPercentage(((Slider)sender).Value, true);
        }
    }

    public void KeyUpPositionUpdate(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Left || e.Key == VirtualKey.Right)
        {
            Data.MusicPlayer.SetPositionByPercentage(((Slider)sender).Value);
        }
    }

    private async void CastButton_Click(object sender, RoutedEventArgs args)
    {
        var player = Data.MusicPlayer;
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var devices = new ListView { MaxHeight = 270, SelectionMode = ListViewSelectionMode.Single,
            DisplayMemberPath = "Name" };
        var loading = new ProgressRing { Width = 28, Height = 28, IsActive = true };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Style = Application.Current.Resources["NormalContentDialogStyle"] as Style,
            Title = "Cast_Title".GetLocalized(),
            Content = new StackPanel { Spacing = 12, Children = { status, loading, devices } },
            CloseButtonText = "Main_CloseDetails".GetLocalized(),
            PrimaryButtonText = "Cast_Start".GetLocalized(),
            SecondaryButtonText = "Cast_Refresh".GetLocalized(),
            IsPrimaryButtonEnabled = false,
        };
        OutputDiscovery? scan = null;
        bool switching = false;
        static bool HasSource() => !string.IsNullOrWhiteSpace(Data.PlayState.CurrentSong?.Path);
        void Refresh()
        {
            scan?.Dispose();
            scan = new OutputDiscovery();
            devices.ItemsSource = scan.Devices;
            dialog.IsPrimaryButtonEnabled = false;
            scan.Changed += () =>
            {
                if (switching) return;
                loading.IsActive = scan.Scanning && !scan.Devices.Any(d => !d.IsEndpoint);
                status.Text = (!HasSource() ? "Cast_PlayFirst" : scan.CastFailed ? "Cast_ScanFailed" : loading.IsActive ? "Cast_Scanning"
                    : scan.Devices.Any(d => !d.IsEndpoint) ? "Cast_Select" : "Output_Hint").GetLocalized();
            };
            scan.Start();
        }
        var connected = player.CastDeviceName;
        if (connected is not null)
        {
            status.Text = "Cast_Connected".GetLocalizedWithReplace("{name}", connected);
            loading.IsActive = false;
            dialog.PrimaryButtonText = "Cast_Stop".GetLocalized();
            dialog.SecondaryButtonText = "";
            dialog.IsPrimaryButtonEnabled = true;
        }
        else
        {
            dialog.Opened += (_, _) => Refresh();
            dialog.SecondaryButtonClick += (_, e) => { e.Cancel = true; if (!switching) Refresh(); };
            devices.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = HasSource() && devices.SelectedItem is not null;
        }
        dialog.PrimaryButtonClick += async (_, e) =>
        {
            var deferral = e.GetDeferral();
            switching = true;
            devices.IsEnabled = dialog.IsSecondaryButtonEnabled = false;
            try
            {
                loading.IsActive = true;
                status.Text = "Cast_Connecting".GetLocalized();
                if (connected is not null) await player.DisconnectCastAsync();
                else if (HasSource() && devices.SelectedItem is OutputTarget target)
                    await player.CastToAsync(target);
                else e.Cancel = true;
            }
            catch
            {
                e.Cancel = true;
                status.Text = "Cast_Failed".GetLocalized();
            }
            finally
            {
                switching = false;
                devices.IsEnabled = dialog.IsSecondaryButtonEnabled = true;
                loading.IsActive = false;
                deferral.Complete();
            }
        };
        try { await dialog.ShowAsync(); }
        finally { scan?.Dispose(); }
    }

    private async void EqualizerButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new EqualizerDialog { XamlRoot = XamlRoot };
        dialog.EnableLightDismiss();
        await dialog.ShowAsync();
    }

    private void CoverBtnClickToDetail(object sender, RoutedEventArgs e) =>
        ViewModel.DetailModeUpdate();

    private void AddToSubItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutSubItem menuItem)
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
                    DataContext = playlist,
                };
                playlistMenuItem.Click += PlaylistMenuItem_Click;
                menuItem.Items.Add(playlistMenuItem);
            }
        }
    }

    private void PlaylistMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { DataContext: PlaylistInfo playlist })
        {
            ViewModel.AddToPlaylistButton_Click(playlist);
        }
    }

    private async void AddToNewPlaylistButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NewPlaylistInfoDialog() { XamlRoot = XamlRoot };
        var result = await dialog.ShowAsync();

        if (result == ContentDialogResult.Primary && dialog.CreatedPlaylist is not null)
        {
            ViewModel.AddToPlaylistButton_Click(dialog.CreatedPlaylist);
        }
    }

    private async void PropertiesButton_Click(object sender, RoutedEventArgs e)
    {
        var currentSong = Data.PlayState.CurrentSong;
        var dialog = new PropertiesDialog(currentSong!) { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
    }
}
