using Microsoft.UI.Xaml.Media.Animation;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using RimuruMusicPlayer.Models;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace RimuruMusicPlayer.Views;

// One movable, input-transparent lens per window. Never capture the pointer: the
// underlying slider, list or button retains ownership of its normal gestures.
public sealed partial class GlassInteraction : UserControl
{
    private readonly UISettings _ui = new();
    private readonly AccessibilitySettings _access = new();
    private FrameworkElement? _target;
    private uint? _pressed;
    private Point _anchor;
    private ScaleTransform? _scale;
    private Storyboard? _motion;
    private bool _elastic;
    private bool _popupCheckQueued;
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, ScaleTransform> _returning = new();
    private bool _enabled;
    private bool _pending;
    private Point _point;
    private FrameworkElement? _next;

    public GlassInteraction()
    {
        InitializeComponent();
        GlassMaterial.Connect(Optics, 20, 8);
    }

    internal void Attach(Grid root)
    {
        // Popups have their own visual root. Check after input, not on every frame.
        root.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => CheckPopups()), true);
        root.AddHandler(KeyUpEvent, new KeyEventHandler((_, _) => CheckPopups()), true);
        AttachInput(root);
        root.Loaded += (_, _) =>
        {
            Settings.Appearance.PropertyChanged += ModeChanged;
            ModeChanged(null, null);
        };
        root.Unloaded += (_, _) => { Settings.Appearance.PropertyChanged -= ModeChanged; Clear(); };
    }

    private void CheckPopups()
    {
        if (!_enabled || _popupCheckQueued) return;
        _popupCheckQueued = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _popupCheckQueued = false;
            if (!_enabled || XamlRoot == null) return;
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot))
            {
                if (popup.Child is not FrameworkElement child || child is ToolTip || !child.IsLoaded) continue;
                // Only use a template's outer grid. Do not wrap the popup or change its owner.
                DependencyObject current = child;
                for (int depth = 0; depth < 5; depth++)
                {
                    if (current is Grid grid)
                    {
                        if (grid.Children.OfType<GlassInteraction>().Any()) break;
                        var lens = new GlassInteraction { _enabled = true };
                        Grid.SetColumnSpan(lens, Math.Max(1, grid.ColumnDefinitions.Count));
                        Grid.SetRowSpan(lens, Math.Max(1, grid.RowDefinitions.Count));
                        Canvas.SetZIndex(lens, 100);
                        grid.Children.Add(lens);
                        lens.AttachInput(grid);
                        grid.Unloaded += (_, _) => lens.Clear();
                        grid.Loaded += (_, _) => lens._enabled = Settings.Appearance.LiquidGlass;
                        break;
                    }
                    if (VisualTreeHelper.GetChildrenCount(current) != 1) break;
                    current = VisualTreeHelper.GetChild(current, 0);
                }
            }
        });
    }

    private void AttachInput(Grid root)
    {
        root.AddHandler(PointerMovedEvent, new PointerEventHandler(Move), true);
        root.AddHandler(PointerPressedEvent, new PointerEventHandler(Press), true);
        root.AddHandler(PointerReleasedEvent, new PointerEventHandler(Release), true);
        root.AddHandler(PointerCanceledEvent, new PointerEventHandler(Cancel), true);
        root.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, e) =>
        {
            if (_pressed == e.Pointer.PointerId && !e.GetCurrentPoint(Layer).Properties.IsLeftButtonPressed) Release(root, e);
            else if (_pressed == e.Pointer.PointerId) Clear();
        }), true);
        root.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(Cancel), true);
        root.PointerExited += Cancel;
        root.SizeChanged += (_, _) => Clear();
    }

    private void ModeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs? e)
    {
        _enabled = Settings.Appearance.LiquidGlass;
        if (!_enabled) Clear();
    }

    private static FrameworkElement? FindTarget(object source)
    {
        for (var node = source as DependencyObject; node != null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is Control { IsEnabled: false }) return null;
            if (node is ScrollBar) return null;
            if (node is ButtonBase or Slider or ToggleSwitch or ComboBox or TextBox or NumberBox
                or AutoSuggestBox or SelectorItem or MenuFlyoutItemBase or SettingsCard or SettingsExpander
                or DropDownButton or SplitButton or TreeViewItem or NavigationViewItem)
                return (FrameworkElement)node;
        }
        return null;
    }

    private void Move(object sender, PointerRoutedEventArgs e)
    {
        if (!_enabled || (_pressed != null && e.Pointer.PointerId != _pressed)) return;
        _point = e.GetCurrentPoint(Layer).Position;
        _next = _pressed != null ? _target : FindTarget(e.OriginalSource);
        if (_pending) return;
        _pending = true;
        CompositionTarget.Rendering += Flush;
    }

    private void Flush(object? sender, object e)
    {
        CompositionTarget.Rendering -= Flush;
        _pending = false;
        if (_enabled && IsLoaded) Illuminate(_next, _point);
    }

    private void Press(object sender, PointerRoutedEventArgs e)
    {
        if (!_enabled || _pressed != null || !e.GetCurrentPoint(Layer).Properties.IsLeftButtonPressed) return;
        _anchor = _point = e.GetCurrentPoint(Layer).Position;
        _next = FindTarget(e.OriginalSource);
        Illuminate(_next, _point);
        if (_target == null) return;
        _pressed = e.Pointer.PointerId;
        Bounce(.925f, .91f, false);
        GlassMaterial.Pulse(Optics, true);
        Light.Opacity = 1;
    }

    private void Release(object sender, PointerRoutedEventArgs e)
    {
        if (_pressed != e.Pointer.PointerId) return;
        _pressed = null;
        GlassMaterial.Pulse(Optics, false);
        var pos = _point = e.GetCurrentPoint(Layer).Position;
        _next = FindTarget(e.OriginalSource);
        if (_target == null || e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch)
        {
            Clear();
            return;
        }
        if (!TryGetBounds(_target, out var bounds))
        {
            Clear();
            return;
        }
        if (!bounds.Contains(pos))
        {
            Clear();
            return;
        }
        Bounce(1.035f, 1.035f, true);
        Illuminate(_next, pos);
        Flash();
    }

    private void Cancel(object sender, PointerRoutedEventArgs e)
    {
        if (_enabled) Clear();
    }

    private bool TryGetBounds(FrameworkElement item, out Rect bounds)
    {
        bounds = default;
        if (!item.IsLoaded || !Layer.IsLoaded || item.XamlRoot is null || item.XamlRoot != Layer.XamlRoot)
            return false;
        try
        {
            bounds = item.TransformToVisual(Layer).TransformBounds(new Rect(0, 0, item.ActualWidth, item.ActualHeight));
            return true;
        }
        catch (ArgumentException)
        {
            // Navigation can detach an element before WinUI raises Unloaded.
            return false;
        }
    }

    internal void ResetForNavigation() => Clear(immediate: true);

    private void Illuminate(FrameworkElement? item, Point pos)
    {
        if (item == null || !item.IsLoaded || item.XamlRoot != XamlRoot || item.ActualWidth < 2 || item.ActualHeight < 2 || _access.HighContrast)
        {
            Clear();
            return;
        }
        if (item != _target)
        {
            ResetTarget();
            _target = item;
            item.Unloaded += TargetUnloaded;
            // RenderTransform is independent of the composition visual used by page transitions.
            // Never replace transforms owned by an existing control or animation.
            if (_returning.TryGetValue(item, out var previous))
            {
                _returning.Remove(item);
                if (item.RenderTransform == previous) item.ClearValue(RenderTransformProperty);
            }
            _elastic = _ui.AnimationsEnabled && item.ReadLocalValue(RenderTransformProperty) == DependencyProperty.UnsetValue &&
                (item.RenderTransform is null or MatrixTransform { Matrix.IsIdentity: true }) &&
                item is not (Slider or TextBox or NumberBox or AutoSuggestBox);
            if (_elastic)
            {
                _scale = new ScaleTransform { CenterX = item.ActualWidth / 2, CenterY = item.ActualHeight / 2 };
                item.RenderTransform = _scale;
            }
            Lens.Visibility = Visibility.Visible;
            Bounce(1.035f, 1.035f, true);
            Flash();
        }
        if (!TryGetBounds(item, out var rect))
        {
            Clear(immediate: true);
            return;
        }
        var w = rect.Width;
        var h = rect.Height;
        if (w < 1 || h < 1) { Clear(); return; }
        Canvas.SetLeft(Lens, rect.X);
        Canvas.SetTop(Lens, rect.Y);
        Lens.Width = w;
        Lens.Height = h;
        var radius = Math.Min(Math.Min(w, h) / 2, w < 70 ? 28 : 16);
        Light.CornerRadius = Optics.CornerRadius = Lens.CornerRadius = new CornerRadius(radius);
        var x = Math.Clamp(pos.X - rect.X, 0, w);
        var y = Math.Clamp(pos.Y - rect.Y, 0, h);
        var angle = Math.Atan2(y - h / 2, x - w / 2);
        double dx = Math.Cos(angle) * .5, dy = Math.Sin(angle) * .5;
        Rim.StartPoint = new Point(.5 + dx, .5 + dy);
        Rim.EndPoint = new Point(.5 - dx, .5 - dy);
        Glow.Center = Glow.GradientOrigin = new Point(x, y);
        Glow.RadiusX = Math.Clamp(w * .62, 38, 145);
        Glow.RadiusY = Math.Clamp(h * 1.15, 36, 110);
        Light.Opacity = _pressed != null ? 1 : .67;
        GlassMaterial.Aim(Optics, angle);
        if (_pressed != null && _elastic && item.ActualWidth < 260)
        {
            var sx = (float)Math.Min(.065, Math.Abs(pos.X - _anchor.X) * .002);
            var sy = (float)Math.Min(.065, Math.Abs(pos.Y - _anchor.Y) * .002);
            Bounce(.925f + sx - sy * .35f, .91f + sy - sx * .35f, false);
        }
    }

    private void Bounce(float x, float y, bool spring)
    {
        if (_target == null || _scale == null) return;
        var item = _target;
        var transform = _scale;
        var weight = Math.Min(1, 82 / Math.Max(1, Math.Max(item.ActualWidth, item.ActualHeight)));
        var fromX = transform.ScaleX;
        var fromY = transform.ScaleY;
        _motion?.Stop();
        var timeline = new Storyboard();
        void Axis(string property, double from, double to)
        {
            var tween = new DoubleAnimation
            {
                From = from, To = 1 + (to - 1) * weight,
                Duration = TimeSpan.FromMilliseconds(spring ? 375 : 95),
                EasingFunction = spring
                    ? new ElasticEase { Oscillations = 2, Springiness = 5, EasingMode = EasingMode.EaseOut }
                    : new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(tween, transform);
            Storyboard.SetTargetProperty(tween, property);
            timeline.Children.Add(tween);
        }
        Axis("ScaleX", fromX, x);
        Axis("ScaleY", fromY, y);
        if (x == 1 && y == 1)
        {
            _returning.AddOrUpdate(item, transform);
            timeline.Completed += (_, _) =>
            {
                if (!_returning.TryGetValue(item, out var current) || current != transform) return;
                _returning.Remove(item);
                if (item.RenderTransform == transform) item.ClearValue(RenderTransformProperty);
            };
        }
        _motion = timeline;
        timeline.Begin();
    }

    private void Flash()
    {
        if (!_ui.AnimationsEnabled) return;
        var visual = ElementCompositionPreview.GetElementVisual(Lens);
        var pulse = visual.Compositor.CreateScalarKeyFrameAnimation();
        pulse.InsertKeyFrame(0, .34f);
        pulse.InsertKeyFrame(.34f, 1);
        pulse.InsertKeyFrame(1, .86f);
        pulse.Duration = TimeSpan.FromMilliseconds(290);
        visual.StartAnimation("Opacity", pulse);
    }

    private void TargetUnloaded(object sender, RoutedEventArgs e) => Clear(immediate: true);
    private void ResetTarget(bool immediate = false)
    {
        if (_target == null) return;
        _target.Unloaded -= TargetUnloaded;
        if (_scale != null && (immediate || !_target.IsLoaded || !_enabled))
        {
            _motion?.Stop();
            if (_target.RenderTransform == _scale) _target.ClearValue(RenderTransformProperty);
        }
        else Bounce(1, 1, true);
        _motion = null;
        _scale = null;
        _target = null;
    }

    private void Clear(bool immediate = false)
    {
        if (_pending) { CompositionTarget.Rendering -= Flush; _pending = false; }
        if (_pressed != null) GlassMaterial.Pulse(Optics, false);
        _next = null;
        _pressed = null;
        ResetTarget(immediate);
        Lens.Visibility = Visibility.Collapsed;
    }
}
