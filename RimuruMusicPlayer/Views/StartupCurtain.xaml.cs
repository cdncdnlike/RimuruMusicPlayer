using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace RimuruMusicPlayer.Views;

public sealed partial class StartupCurtain : UserControl
{
    private readonly Storyboard _vinyl = new();
    private readonly Storyboard _breath = new();
    private readonly Storyboard _progress = new();

    public StartupCurtain()
    {
        InitializeComponent();
        var spin = new DoubleAnimation { From = 0, To = 360, Duration = TimeSpan.FromSeconds(6), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(spin, VinylRotation);
        Storyboard.SetTargetProperty(spin, "Angle");
        _vinyl.Children.Add(spin);
        var pulseX = new DoubleAnimation { From = 1, To = 1.13, Duration = TimeSpan.FromSeconds(1.1), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        var pulseY = new DoubleAnimation { From = 1, To = 1.13, Duration = TimeSpan.FromSeconds(1.1), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(pulseX, LabelPulse);
        Storyboard.SetTarget(pulseY, LabelPulse);
        Storyboard.SetTargetProperty(pulseX, "ScaleX");
        Storyboard.SetTargetProperty(pulseY, "ScaleY");
        _breath.Children.Add(pulseX);
        _breath.Children.Add(pulseY);
        var sweep = new DoubleAnimation { From = -24, To = 150, Duration = TimeSpan.FromSeconds(1.5), RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        Storyboard.SetTarget(sweep, ProgressOffset);
        Storyboard.SetTargetProperty(sweep, "X");
        _progress.Children.Add(sweep);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (Visibility != Visibility.Visible) return;
        _vinyl.Begin();
        _breath.Begin();
        _progress.Begin();
    }

    internal void SetStatus(string text) => Status.Text = text;

    internal async Task DismissAsync(bool animate)
    {
        _vinyl.Stop();
        _breath.Stop();
        _progress.Stop();
        if (!animate) { Visibility = Visibility.Collapsed; return; }
        var fade = new DoubleAnimation { From = 1, To = 0, Duration = TimeSpan.FromMilliseconds(720), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        var story = new Storyboard();
        story.Children.Add(fade);
        Storyboard.SetTarget(fade, this);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var done = new TaskCompletionSource();
        story.Completed += (_, _) => done.TrySetResult();
        story.Begin();
        await done.Task;
        Visibility = Visibility.Collapsed;
        Opacity = 1;
    }
}
