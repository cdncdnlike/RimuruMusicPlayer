using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using RimuruMusicPlayer.Helpers;
using Windows.System;

namespace RimuruMusicPlayer.Views;

public sealed partial class GlassShell : UserControl
{
    private readonly ShellPage _owner;
    private readonly Style _normal;
    private readonly Dictionary<string, Button> _buttons = [];
    internal UIElement DragRegion => Handle;

    internal GlassShell(ShellPage owner)
    {
        _owner = owner;
        InitializeComponent();
        _normal = Preferences.Style;
        var shortcut = new KeyboardAccelerator { Key = VirtualKey.E, Modifiers = VirtualKeyModifiers.Control };
        shortcut.Invoked += FocusSearch;
        KeyboardAccelerators.Add(shortcut);
        Search.TextChanged += owner.ShellSearch_TextChanged;
        Search.QuerySubmitted += owner.OnlineSearch_QuerySubmitted;
        GlassMaterial.Connect(NavigationGlass, 23, 12);
        GlassMaterial.Connect(LibrarySurface, 28, 18);
        SizeChanged += (_, _) => LayoutHeader();
        var nav = owner.GetNavigationView();
        NavigationViewItem Item(int i) => (NavigationViewItem)nav.MenuItems[i];
        var settingsItem = (NavigationViewItem)nav.FooterMenuItems[0];
        Add(nameof(GlassHomePage), Item(0).Content.ToString()!, Item(0).Icon);
        Add(nameof(HomePage), "Search_Online".GetLocalized(), new FontIcon { Glyph = "\uE721" }, VirtualKey.F, true);
        Add(nameof(MusicLibraryPage), Item(1).Content.ToString()!, Item(1).Icon, VirtualKey.R);
        Add(nameof(PlayListsPage), Item(4).Content.ToString()!, Item(4).Icon, VirtualKey.Y);
        Add(nameof(PlayQueuePage), Item(3).Content.ToString()!, Item(3).Icon, VirtualKey.Q);
        Add(nameof(SettingsPage), settingsItem.Content.ToString()!, settingsItem.Icon, VirtualKey.G);
        AutomationProperties.SetName(Back, "GlassBack".GetLocalized());
    }

    internal static PathIcon VectorIcon(string key) =>
        (PathIcon)((DataTemplate)Application.Current.Resources[key]).LoadContent();

    internal static IconElement CopyIcon(IconElement icon) => icon is FontIcon font
        ? new FontIcon { Glyph = font.Glyph, FontFamily = font.FontFamily, FontSize = 18 }
        : new SymbolIcon(Symbol.MusicInfo);

    private void Add(string page, string label, IconElement sourceIcon, VirtualKey key = VirtualKey.None, bool shift = false)
    {
        var button = page == nameof(SettingsPage) ? Preferences : new Button();
        if (button != Preferences)
        {
            button.Style = Preferences.Style;
            Rail.Children.Add(button);
        }
        button.Content = page switch
        {
            nameof(PlayListsPage) => VectorIcon("PlaylistVector"),
            nameof(PlayQueuePage) => VectorIcon("QueueVector"),
            nameof(SettingsPage) => new SymbolIcon(Symbol.Setting),
            _ => CopyIcon(sourceIcon),
        };
        ToolTipService.SetToolTip(button, label);
        AutomationProperties.SetName(button, label);
        if (key != VirtualKey.None)
            button.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = key,
                Modifiers = shift ? VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift : VirtualKeyModifiers.Control });
        button.Click += (_, _) =>
        {
            if (_owner.GetFrame().Content?.GetType().Name == page) return;
            _owner.ViewModel.PrevPlaylistInfo = null;
            _owner.Navigate(page, "");
        };
        _buttons.Add(page, button);
    }

    internal void Attach(Frame frame)
    {
        PageHost.Children.Add(frame);
        frame.Navigating += OnNavigating;
        frame.Navigated += OnNavigated;
    }

    internal void Detach()
    {

        _owner.GetFrame().Navigating -= OnNavigating;
        _owner.GetFrame().Navigated -= OnNavigated;
        PageHost.Children.Clear();
    }

    private void OnNavigating(object sender, NavigatingCancelEventArgs args) =>
        RimuruMusicPlayer.Models.Data.MainWindow?.ResetGlassNavigationFeedback();

    private void OnNavigated(object sender, NavigationEventArgs args)
    {
        var frame = _owner.GetFrame();
        Back.IsEnabled = frame.CanGoBack;
        var onStage = args.Content is GlassHomePage;
        LibrarySurface.Visibility = onStage || args.Content is SettingsPage ? Visibility.Collapsed : Visibility.Visible;
        PageTint.Visibility = onStage ? Visibility.Collapsed : Visibility.Visible;
        TopBar.RequestedTheme = onStage ? ElementTheme.Dark : ElementTheme.Default;
        LayoutHeader();
        var selected = args.Content?.GetType().Name switch
        {
            nameof(LocalArtistDetailPage) or nameof(LocalAlbumDetailPage) => nameof(MusicLibraryPage),
            nameof(PlayListDetailPage) => nameof(PlayListsPage),
            nameof(OnlineAlbumDetailPage) or nameof(OnlineArtistDetailPage) or nameof(OnlinePlayListDetailPage) => nameof(HomePage),
            var name => name,
        };
        foreach (var (page, button) in _buttons)
            button.Style = page == selected ? (Style)Resources["ActiveRailItem"] : _normal;
    }

    private void LayoutHeader()
    {
        bool show = ActualWidth >= 790 && PageTint.Visibility == Visibility.Visible;
        Back.Visibility = ActualWidth < 555 ? Visibility.Collapsed : Visibility.Visible;
        Search.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Handle.Margin = new Thickness(show ? 312 : 0, 0, 0, 0);
    }

    private void BackClick(object sender, RoutedEventArgs args) => _owner.GoBack();
    private void FocusSearch(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Search.Visibility == Visibility.Collapsed)
        {
            if (_owner.GetFrame().Content is not HomePage) _owner.Navigate(nameof(HomePage), "");
            if (ActualWidth < 790)
            {
                _owner.DispatcherQueue.TryEnqueue(() =>
                {
                    if (_owner.GetFrame().Content is HomePage home && home.FindName("AutoSuggestBox") is AutoSuggestBox box)
                        box.Focus(FocusState.Keyboard);
                });
                args.Handled = true;
                return;
            }
        }
        Search.Focus(FocusState.Keyboard);
        args.Handled = true;
    }
}
