using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Services;
using ZLinq;

namespace RimuruMusicPlayer.ViewModels;

public sealed partial class MusicLibraryViewModel
    : ObservableRecipient,
        IRecipient<HaveMusicMessage>,
        IDisposable
{
    private readonly ILogger _logger = LoggingService.CreateLogger<MusicLibraryViewModel>();
    private readonly ILocalSettingsService _localSettingsService =
        App.GetService<ILocalSettingsService>();

    /// <summary>
    /// 是否显示加载进度环
    /// </summary>
    [ObservableProperty]
    public partial bool IsProgressRingActive { get; set; } = true;

    [ObservableProperty]
    public partial Visibility NoMusicControlVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    public partial Visibility HaveMusicControlVisibility { get; set; } = Visibility.Collapsed;

    public MusicLibraryViewModel()
        : base(StrongReferenceMessenger.Default)
    {
        Messenger.Register(this);
        InitializeLibraryAsync();
    }

    public void Receive(HaveMusicMessage message)
    {
        NoMusicControlVisibility = message.HasMusic ? Visibility.Collapsed : Visibility.Visible;
        HaveMusicControlVisibility = message.HasMusic ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void InitializeLibraryAsync()
    {
        if (!Data.MusicLibrary.HasLoaded)
        {
            await Data.MusicLibrary.LoadLibraryAsync();
        }
        IsProgressRingActive = false;
        NoMusicControlVisibility = Data.MusicLibrary.Songs.IsEmpty
            ? Visibility.Visible
            : Visibility.Collapsed;
        HaveMusicControlVisibility = Data.MusicLibrary.Songs.IsEmpty
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    public async void PickMusicFolderButton_Click(object sender, RoutedEventArgs _)
    {
        if (sender is not Button button) return;
        button.IsEnabled = false;
        try
        {
            var picker = new FolderPicker(App.MainWindow!.AppWindow.Id)
            {
                SuggestedStartLocation = PickerLocationId.MusicLibrary,
                CommitButtonText = "Settings_AddFolderToMusic".GetLocalized(),
            };
            var folder = await picker.PickSingleFolderAsync();
            if (folder is null) return;
            await Data.MusicLibrary.EnsureFoldersLoadedAsync();
            await Data.MusicLibrary.RestoreSongsInFolderAsync(folder.Path);
            NoMusicControlVisibility = Visibility.Collapsed;
            HaveMusicControlVisibility = Visibility.Collapsed;
            IsProgressRingActive = true;
            if (!Data.MusicLibrary.Folders.Contains(folder.Path, StringComparer.OrdinalIgnoreCase))
            {
                Data.MusicLibrary.Folders.Add(folder.Path);
                await SettingsViewModel.SaveFoldersAsync();
            }
            await Data.MusicLibrary.LoadLibraryAgainAsync();
        }
        catch (Exception ex) { _logger.LogError(ex, "添加音乐文件夹失败"); }
        finally { button.IsEnabled = true; IsProgressRingActive = false; }
    }

    public async Task<int> LoadSelectionBarSelectedIndex()
    {
        return await _localSettingsService.ReadSettingAsync<int>(
            "HaveMusicSelectionBarSelectedIndex"
        );
    }

    public async void SaveSelectionBarSelectedIndex(int selectedIndex)
    {
        await _localSettingsService.SaveSettingAsync(
            "HaveMusicSelectionBarSelectedIndex",
            selectedIndex
        );
    }

    public void Dispose() => Messenger.Unregister<HaveMusicMessage>(this);
}
