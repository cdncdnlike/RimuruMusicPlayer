using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace RimuruMusicPlayer.Views;

public sealed partial class GlassDock : UserControl
{
    private RootPlayBarView Player { get; }

    internal GlassDock(RootPlayBarView player, FlyoutBase song, FlyoutBase more)
    {
        Player = player;
        InitializeComponent();
        GlassMaterial.Connect(TransportGlass, 43, 16);
        Artwork.ContextFlyout = song;
        More.Flyout = more;
        Player.ConnectSeek(Seek);
        LayoutControls(ActualWidth);
    }

    internal void CloseVolumeFlyout() => Volume.Flyout.Hide();

    private string Clock(TimeSpan current, TimeSpan total)
    {
        var format = total.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss";
        return $"{current.ToString(format)}  /  {total.ToString(format)}";
    }

    private bool _onStage;
    internal void SetStage(bool active)
    {
        if (_onStage == active) return;
        _onStage = active;
        RequestedTheme = active ? ElementTheme.Dark : ElementTheme.Default;
        TransportGlass.MaxWidth = active ? 700 : double.PositiveInfinity;
        TransportGlass.Margin = active ? new Thickness(12, 12, 12, 19) : new Thickness(12, 10, 12, 12);
        DockBody.CornerRadius = TransportGlass.CornerRadius = new CornerRadius(active ? 43 : 24);
        if (active)
        {
            DockBody.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(54, 14, 18, 29));
            Play.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White);
            Play.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        }
        else
        {
            DockBody.ClearValue(Panel.BackgroundProperty);
            Play.ClearValue(ForegroundProperty);
            Play.ClearValue(BackgroundProperty);
        }
        LayoutControls(ActualWidth);
    }

    private void LayoutControls(double width)
    {
        Time.Visibility = width >= 750 && !_onStage ? Visibility.Visible : Visibility.Collapsed;
        Full.Visibility = width > 860 ? Visibility.Visible : Visibility.Collapsed;
        Shuffle.Visibility = Repeat.Visibility = width > 640 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ResizeDock(object sender, SizeChangedEventArgs args)
    {
        LayoutControls(args.NewSize.Width);
    }
}
