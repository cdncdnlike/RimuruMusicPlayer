using System.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Services;

namespace RimuruMusicPlayer.Controls;

public sealed partial class EqualizerDialog
    : ContentDialog,
        INotifyPropertyChanged,
        IRecipient<ThemeChangeMessage>
{
    private bool IsEqualizerOn
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            OnPropertyChanged(nameof(IsEqualizerOn));
            Settings.IsEqualizerOn = value;
            _ = Data.MusicPlayer.ApplyEqualizerAsync();
        }
    } = Settings.IsEqualizerOn;

    private bool MoveNearby
    {
        get => Settings.IsMoveNearby;
        set => Settings.IsMoveNearby = value;
    }

    private readonly string[] _presets = "EqualizerDialog_Presets".GetLocalized().Split(',', StringSplitOptions.TrimEntries);
    private static readonly float[][] Curves =
    [
        [0, 0, 0, 0, 0, 0, 0, 0, 0],
        [-2, -2, -1, 0, 1, 2, 3, 5, 6],
        [6, 5, 3, 1, 0, -1, -1, -1, -1],
        [3, 2, 0, -1, 0, 2, 1, 2, 3],
        [-2, 2, 4, 2, 0, 1, 3, 2, 0],
        [-3, 3, 2, 0, -1, 1, 2, 3, 1],
        [2, 1, 0, -1, 0, 0, 1, 1, 2],
        [-2, -1, 0, 1, 3, 4, 2, 0, -1],
        [4, 2, 0, -2, -1, 1, 2, 3, 2],
    ];
    private readonly Slider[] _bands;
    private bool _updating;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public EqualizerDialog()
    {
        StrongReferenceMessenger.Default.Register(this);
        RequestedTheme = ThemeSelectorService.IsDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
        InitializeComponent();
        if (Settings.Appearance.LiquidGlass)
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("ms-appx:///Styles/GlassInputs.xaml") });
        _bands = [Band0, Band1, Band2, Band3, Band4, Band5, Band6, Band7, Band8];
        Loaded += OnLoaded;
    }

    public void Receive(ThemeChangeMessage message)
    {
        RequestedTheme = message.IsDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Loaded -= OnLoaded;
        var selected = Array.FindIndex(Curves, curve => curve.SequenceEqual(Settings.EqualizerGains));
        PresetBox.SelectedIndex = selected < 0 ? Curves.Length : selected;
        for (var i = 0; i < _bands.Length; i++)
        {
            _bands[i].Value = Settings.EqualizerGains[i];
            _bands[i].ValueChanged += OnBandChanged;
        }
        PresetBox.SelectionChanged += OnPresetChanged;
    }

    private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        var index = PresetBox.SelectedIndex;
        if (_updating || index < 0) return;
        var gains = index < Curves.Length ? Curves[index] : Settings.CustomGains;
        _updating = true;
        for (var i = 0; i < _bands.Length; i++) _bands[i].Value = gains[i];
        _updating = false;
        Settings.EqualizerGains = [.. gains];
        _ = Data.MusicPlayer.ApplyEqualizerAsync();
    }

    private void OnBandChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updating) return;
        _updating = true;
        var center = Array.IndexOf(_bands, (Slider)sender);
        if (MoveNearby)
        {
            var delta = e.NewValue - e.OldValue;
            for (var i = 0; i < _bands.Length; i++)
            {
                var distance = Math.Abs(i - center);
                if (distance is 1 or 2)
                    _bands[i].Value = Math.Clamp(_bands[i].Value + delta / (1 << distance), -12, 12);
            }
        }
        PresetBox.SelectedIndex = Curves.Length;
        Settings.CustomGains = Settings.EqualizerGains = _bands.Select(b => (float)b.Value).ToArray();
        _updating = false;
        _ = Data.MusicPlayer.ApplyEqualizerAsync();
    }

    private async void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        StrongReferenceMessenger.Default.Unregister<ThemeChangeMessage>(this);
        await Settings.SaveEqualizerAsync();
    }
}
