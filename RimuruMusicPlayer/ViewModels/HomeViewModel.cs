using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Controls;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Views;

namespace RimuruMusicPlayer.ViewModels;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly ILocalSettingsService _localSettingsService =
        App.GetService<ILocalSettingsService>();

    private SelectorBar? _selectorBar;
    private readonly Task _initialized;

    /// <summary>
    /// 页面索引, 0为歌曲, 1为专辑, 2为艺术家, 3为歌单
    /// </summary>
    public byte PageIndex
    {
        get;
        set
        {
            field = value;
            Data.OnlineMusicLibrary.PageIndex = value;
            SavePageIndex();
        }
    }

    [ObservableProperty]
    public partial byte MusicLibraryIndex { get; set; } = 0;

    partial void OnMusicLibraryIndexChanged(byte value)
    {
        var library = Data.OnlineMusicLibrary;
        library.MusicLibraryIndex = value;
        library.ClearSuggestResult();
        SaveMusicLibraryIndex();
        var switchToSongs = value != 0 && PageIndex != 0;
        if (switchToSongs)
        {
            PageIndex = 0;
            if (_selectorBar is not null) _selectorBar.SelectedItem = _selectorBar.Items[0];
        }
        NetEaseTabsVisibility = value == 0 ? Visibility.Visible : Visibility.Collapsed;
        RestoreSearch();
    }

    [ObservableProperty]
    public partial Visibility NetEaseTabsVisibility { get; set; } = Visibility.Visible;

    public HomeViewModel()
    {
        _initialized = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var page = await LoadPageIndex();
        var source = await LoadMusicLibraryIndex();
        PageIndex = page < 4 && source == 0 ? page : (byte)0;
        MusicLibraryIndex = source <= 2 ? source : (byte)0;
        Data.OnlineMusicLibrary.MusicLibraryIndex = MusicLibraryIndex;
    }

    private static void RestoreSearch()
    {
        var library = Data.OnlineMusicLibrary;
        library.ClearSuggestResult();
        library.RestoreResults();
        Data.HomePage?.SetSearchText(library.SearchKeyWords);
    }

    public Task SearchSongsAsync(string keywords) => SubmitAsync(keywords, 0);

    private async Task SubmitAsync(string keywords, int page)
    {
        await _initialized;
        if (_selectorBar is not null && _selectorBar.SelectedItem != _selectorBar.Items[page])
            _selectorBar.SelectedItem = _selectorBar.Items[page];
        PageIndex = (byte)page;
        var library = Data.OnlineMusicLibrary;
        library.ClearSuggestResult();
        library.SearchKeyWords = keywords.Trim();
        Data.HomePage?.SetSearchText(library.SearchKeyWords);
        await library.ForceSearch();
    }

    public async void SuggestBox_TextChanged(
        AutoSuggestBox sender,
        AutoSuggestBoxTextChangedEventArgs args
    )
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            Data.OnlineMusicLibrary.SuggestKeyWords = sender.Text;
            await Data.OnlineMusicLibrary.UpdateSuggestResult();
        }
    }

    public async void SuggestBox_QuerySubmitted(
        AutoSuggestBox _,
        AutoSuggestBoxQuerySubmittedEventArgs args
    )
    {
        if (args.ChosenSuggestion is SuggestResult result)
        {
            var keyWords = result.Label;
            Data.OnlineMusicLibrary.ClearSuggestResult();
            var currentSelectedIndex = result.Icon switch
            {
                "\uE940" => 0,
                "\uE93C" => 1,
                "\uE77B" => 2,
                "\uE728" => 3,
                _ => 0,
            };
            await SubmitAsync(keyWords, currentSelectedIndex);
        }
        else
        {
            await SubmitAsync(args.QueryText, PageIndex);
        }
    }

    public async void SelectorBar_Loaded(object sender, RoutedEventArgs _)
    {
        await _initialized;
        if (sender is SelectorBar selectorBar)
        {
            _selectorBar = selectorBar;
            var selectedItem = selectorBar.Items[PageIndex];
            selectorBar.SelectedItem = selectedItem;
            if (Data.HomePage?.GetFrame().Content is null)
            {
                Navigate(PageIndex);
            }
        }
    }

    public void SelectorBar_SelectionChanged(
        SelectorBar sender,
        SelectorBarSelectionChangedEventArgs _
    )
    {
        if (_selectorBar is null) return;
        var selectedItem = sender.SelectedItem;
        var currentSelectedIndex = sender.Items.IndexOf(selectedItem);

        if (currentSelectedIndex >= 0)
        {
            Navigate(currentSelectedIndex);
        }
    }

    public void MusicLibraryIndex_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized.IsCompleted && sender is UXRadioButtons buttons)
        {
            var currentSelectedIndex = buttons.SelectedIndex;
            if (currentSelectedIndex is < 0 or > 2)
            {
                return;
            }
            MusicLibraryIndex = (byte)currentSelectedIndex;
        }
    }

    public void Navigate(int currentSelectedIndex)
    {
        var page = currentSelectedIndex switch
        {
            0 => typeof(OnlineSongsPage),
            1 => typeof(OnlineAlbumsPage),
            2 => typeof(OnlineArtistsPage),
            3 => typeof(OnlinePlayListsPage),
            _ => typeof(OnlineSongsPage),
        };
        var slideNavigationTransitionEffect =
            currentSelectedIndex - PageIndex > 0
                ? SlideNavigationTransitionEffect.FromRight
                : SlideNavigationTransitionEffect.FromLeft;
        PageIndex = (byte)currentSelectedIndex;
        _selectorBar?.SelectedItem = _selectorBar.Items[currentSelectedIndex];

        RestoreSearch();
        Data.HomePage?.GetFrame()
            .Navigate(
                page,
                null,
                new SlideNavigationTransitionInfo() { Effect = slideNavigationTransitionEffect }
            );
    }

    public async Task<byte> LoadPageIndex()
    {
        return await _localSettingsService.ReadSettingAsync<byte>("HomePageIndex");
    }

    public async Task<byte> LoadMusicLibraryIndex()
    {
        return await _localSettingsService.ReadSettingAsync<byte>("HomeMusicLibraryIndex");
    }

    public async void SavePageIndex()
    {
        await _localSettingsService.SaveSettingAsync("HomePageIndex", PageIndex);
    }

    public async void SaveMusicLibraryIndex()
    {
        await _localSettingsService.SaveSettingAsync("HomeMusicLibraryIndex", MusicLibraryIndex);
    }
}
