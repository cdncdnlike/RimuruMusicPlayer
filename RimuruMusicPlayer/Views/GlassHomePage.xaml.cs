using System.ComponentModel;
using System.Numerics;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using Windows.Media.Playback;
using Windows.UI.ViewManagement;

namespace RimuruMusicPlayer.Views;

public sealed partial class GlassHomePage : Page, IRecipient<HaveMusicMessage>
{
    private readonly Storyboard _rotation = new();
    private readonly UISettings _ui = new();
    private BriefLocalSongInfo[] _recent = [];
    private ImageSource? _preview;
    private int _revision;
    private bool _active;

    public GlassHomePage()
    {
        InitializeComponent();
        GlassMaterial.Connect(RecordSurface, 162, 23);
        Sleeve.Shadow = new ThemeShadow();
        Sleeve.Translation = new Vector3(0, 0, 42);
        RecordSurface.Shadow = new ThemeShadow();
        RecordSurface.Translation = new Vector3(0, 0, 24);
        for (int i = 0; i < 37; i++)
        {
            var size = 316 - 5.5 * i;
            Grooves.Children.Add(new Ellipse
            {
                Width = size, Height = size, StrokeThickness = i % 4 == 0 ? 1.1 : .55,
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb((byte)(i % 4 == 0 ? 85 : 40), 255, 255, 255)),
            });
        }
        var turn = new DoubleAnimation { From = 0, To = 360, Duration = TimeSpan.FromSeconds(18), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(turn, Spin);
        Storyboard.SetTargetProperty(turn, "Angle");
        _rotation.Children.Add(turn);
    }

    private void OnLoad(object sender, RoutedEventArgs args)
    {
        _active = true;
        Data.PlayState.PropertyChanged += PlaybackChanged;
        Data.LyricManager.PropertyChanged += LyricChanged;
        StrongReferenceMessenger.Default.Register<HaveMusicMessage>(this);
        _rotation.Begin();
        UpdateRecord();
        RefreshPreview();
    }

    private void OnUnload(object sender, RoutedEventArgs args)
    {
        _active = false;
        ++_revision;
        Data.PlayState.PropertyChanged -= PlaybackChanged;
        Data.LyricManager.PropertyChanged -= LyricChanged;
        StrongReferenceMessenger.Default.Unregister<HaveMusicMessage>(this);
        _rotation.Stop();
        Data.MainWindow?.HideListeningStage(this);
    }

    public void Receive(HaveMusicMessage message) => RefreshPreview();

    private async void RefreshPreview()
    {
        int revision = ++_revision;
        var songs = await Task.Run(() => Data.MusicLibrary.Songs.Where(s => s.IsPlayAvailable)
            .OrderByDescending(s => s.ModifiedDate).Take(10).ToArray());
        if (!_active || revision != _revision) return;
        _recent = songs;
        _preview = songs.Length > 0 && songs[0].HasCover ? CoverManager.GetAlbumCoverBitmap(new LocalAlbumInfo(songs[0])) : null;
        UpdateRecord();
    }

    private void PlaybackChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "CurrentSong" or "CurrentBriefSong" or "PlayState") UpdateRecord();
    }

    private void LyricChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "CurrentLyricContent" or "CurrentLyricSlices") UpdateCaption();
    }

    private void UpdateRecord()
    {
        var state = Data.PlayState;
        var art = state.CurrentSong?.Cover ?? (state.CurrentBriefSong == null ? _preview : null);
        AlbumCover.Source = LabelArt.Source = art;
        Data.MainWindow?.ShowListeningStage(this, art);
        if (state.PlayState == MediaPlaybackState.Playing && _ui.AnimationsEnabled) _rotation.Resume();
        else _rotation.Pause();
        UpdateCaption();
    }

    private void UpdateCaption()
    {
        var track = Data.PlayState.CurrentBriefSong;
        var lyric = Data.LyricManager;
        var lines = track != null && lyric.CurrentLyricSlices.Count != 0
            ? lyric.CurrentLyricContent.Split('\n', 2, StringSplitOptions.TrimEntries) : [];
        var song = track ?? _recent.FirstOrDefault();
        Headline.Text = lines.Length > 0 && lines[0].Length > 0 ? lines[0] : song?.Title ?? "GlassWelcome".GetLocalized();
        Subtitle.Text = lines.Length > 1 ? lines[1] : lines.Length > 0 ? "" : song?.ArtistsStr ?? "GlassHint".GetLocalized();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Sleeve, song?.Title ?? "GlassImport".GetLocalized());
    }

    private void OpenRecord(object sender, RoutedEventArgs args)
    {
        if (Data.PlayState.CurrentBriefSong != null) Data.RootPlayBarViewModel?.DetailModeUpdate();
        else if (_recent.Length == 0) Data.ShellPage!.Navigate(nameof(SettingsPage), "");
        else { var songs = _recent; Data.MusicPlayer.PlaySelection(songs[0], "GlassRecent", () => songs); }
    }
}
