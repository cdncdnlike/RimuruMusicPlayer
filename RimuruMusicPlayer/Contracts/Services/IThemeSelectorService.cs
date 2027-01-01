using Microsoft.UI.Xaml;

namespace RimuruMusicPlayer.Contracts.Services;

public interface IThemeSelectorService
{
    ElementTheme Theme { get; set; }
    void Initialize();
    void SetThemeAsync(ElementTheme theme);
    void SetRequestedThemeAsync();
}
