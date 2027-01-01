#if LIQUID_GLASS
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace RimuruMusicPlayer.Helpers.Acrylics;

// The stable SDK has no ContentExternalBackdropLink. Popup windows have no
// in-app backdrop to refract; keep their suggestion and combo lists opaque.
public partial class AcrylicVisual : Grid
{
    public AcrylicVisual()
    {
        ActualThemeChanged += (_, _) => UpdateSurface();
        Loaded += (_, _) => UpdateSurface();
    }

    private void UpdateSurface() => Background = new SolidColorBrush(
        ActualTheme == ElementTheme.Dark ? Color.FromArgb(255, 35, 36, 40) : Color.FromArgb(255, 249, 250, 252));
}
#endif
