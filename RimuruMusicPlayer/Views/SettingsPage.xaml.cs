using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Controls;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Helpers.Animations;
using RimuruMusicPlayer.Services;
using RimuruMusicPlayer.ViewModels;
using Windows.Storage;
using Windows.System;

namespace RimuruMusicPlayer.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; set; }
    private bool _isInitialized = false;

    public SettingsPage()
    {
        ViewModel = App.GetService<SettingsViewModel>();
        InitializeComponent();
        if (Models.Settings.Appearance.LiquidGlass)
        {
            _isInitialized = true;
            Content = new GlassPreferences(ContentPanel, ViewModel.VersionDescription);
        }
    }

    // Create the color picker on demand to keep the settings page light.
    private void ChooseLyricColor(object sender, RoutedEventArgs args)
    {
        if (sender is not Button { DataContext: LyricStyleViewModel style, Tag: string key } button) return;
        var picker = new ColorPicker
        {
            IsAlphaEnabled = false,
            IsColorChannelTextInputVisible = true,
            IsHexInputVisible = true,
            Color = key switch
            {
                nameof(style.Active) => style.Active,
                nameof(style.Past) => style.Past,
                nameof(style.Upcoming) => style.Upcoming,
                nameof(style.Outline) => style.Outline,
                _ => style.Background,
            },
        };
        picker.ColorChanged += (_, e) =>
        {
            switch (key)
            {
                case nameof(style.Active): style.Active = e.NewColor; break;
                case nameof(style.Past): style.Past = e.NewColor; break;
                case nameof(style.Upcoming): style.Upcoming = e.NewColor; break;
                case nameof(style.Outline): style.Outline = e.NewColor; break;
                case nameof(style.Background): style.Background = e.NewColor; break;
            }
        };
        new Flyout { Content = picker }.ShowAt(button);
    }

    private async void RemoveMusicFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string folder })
        {
            var folderName = (await StorageFolder.GetFolderFromPathAsync(folder)).DisplayName;
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Style = Application.Current.Resources["NormalContentDialogStyle"] as Style,
                RequestedTheme = ThemeSelectorService.IsDarkTheme
                    ? ElementTheme.Dark
                    : ElementTheme.Light,
                Title = new TextBlock { Text = "Settings_RemoveFolderDialogTitle".GetLocalized() },
                Content = "Settings_RemoveFolderDialogContent".GetLocalizedWithReplace(
                    "{title}",
                    folderName
                ),
                PrimaryButtonText = "Settings_RemoveFolderDialogPrimary".GetLocalized(),
                CloseButtonText = "Settings_RemoveFolderDialogClose".GetLocalized(),
                DefaultButton = ContentDialogButton.Primary,
            };
            dialog.EnableLightDismiss();

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                ViewModel.RemoveMusicFolder(folder);
            }
        }
    }

    public async void HyperlinkButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["NormalContentDialogStyle"] as Style,
            RequestedTheme = ThemeSelectorService.IsDarkTheme
                ? ElementTheme.Dark
                : ElementTheme.Light,
            Title = new TextBlock { Text = "Settings_OpenSettingDialogTitle".GetLocalized() },
            Content = "Settings_OpenSettingDialogContent".GetLocalized(),
            PrimaryButtonText = "Settings_OpenSettingDialogPrimary".GetLocalized(),
            CloseButtonText = "Settings_OpenSettingDialogClose".GetLocalized(),
            DefaultButton = ContentDialogButton.Close,
        };
        dialog.EnableLightDismiss();

        var result = await dialog.ShowAsync();

        if (result == ContentDialogResult.Primary)
        {
            await Launcher.LaunchUriAsync(new Uri("ms-settings:search"));
        }
    }

    private async void ImportIndividualPlaylistButton_Click(object sender, RoutedEventArgs e)
    {
        (sender as Button)!.IsEnabled = false;
        var dialog = new ImportPlaylistDialog { XamlRoot = XamlRoot };
        await dialog.ShowAsync();
        (sender as Button)!.IsEnabled = true;
    }

    private async void ResetSoftwareButton_Click(object sender, RoutedEventArgs e)
    {
        (sender as Button)!.IsEnabled = false;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Style = Application.Current.Resources["NormalContentDialogStyle"] as Style,
            RequestedTheme = ThemeSelectorService.IsDarkTheme
                ? ElementTheme.Dark
                : ElementTheme.Light,
            Title = new TextBlock { Text = "Settings_ResetSoftwareDialogTitle".GetLocalized() },
            Content = "Settings_ResetSoftwareDialogContent".GetLocalized(),
            PrimaryButtonText = "Settings_ResetSoftwareDialogPrimary".GetLocalized(),
            CloseButtonText = "Settings_ResetSoftwareDialogClose".GetLocalized(),
            DefaultButton = ContentDialogButton.Close,
        };
        dialog.EnableLightDismiss();

        var result = await dialog.ShowAsync();

        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.ResetSoftwareButton_Click();
        }
        (sender as Button)!.IsEnabled = true;
    }

    private async void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_isInitialized)
        {
            return;
        }
        const int delayMs = 10;
        const int fromOffsetY = 80;
        const int durationMs = 300;
        const int staggerMs = 50;

        var targets = GetEntranceTargets(ContentPanel);
        ContentScroller.ChangeView(null, 0, null, true);
        CompositionFactory.PlayEntrance(
            targets,
            delayMs,
            fromOffsetY,
            durationMs: durationMs,
            staggerMs: staggerMs
        );

        ContentPanel.Opacity = 1;

        var totalAnimationMs = delayMs + durationMs;
        if (targets.Count > 1)
        {
            totalAnimationMs += (targets.Count - 1) * staggerMs;
        }
        await Task.Delay(totalAnimationMs);
        SetRepositionTransitions();
        _isInitialized = true;
    }

    private static List<UIElement> GetEntranceTargets(Panel panel)
    {
        var targets = new List<UIElement>();
        foreach (var child in panel.Children)
        {
            if (child is StackPanel childPanel && childPanel.Children.Count > 0)
            {
                foreach (var nested in childPanel.Children)
                {
                    targets.Add(nested);
                }
            }
            else
            {
                targets.Add(child);
            }
        }
        return targets;
    }

    private void SetRepositionTransitions()
    {
        ApplyRepositionTransition(ContentPanel);
        foreach (var child in ContentPanel.Children)
        {
            if (child is StackPanel childPanel)
            {
                ApplyRepositionTransition(childPanel);
            }
        }
    }

    private static void ApplyRepositionTransition(StackPanel panel)
    {
        panel.ChildrenTransitions = [new RepositionThemeTransition { IsStaggeringEnabled = false }];
    }
}
