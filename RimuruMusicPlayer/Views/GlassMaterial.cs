using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Dispatching;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if LIQUID_GLASS
using LiquidGlassWinUI;
using RimuruMusicPlayer.Services;
using RimuruMusicPlayer.Models;
using Windows.UI.ViewManagement;
using ZLogger;
#endif

namespace RimuruMusicPlayer.Views;

internal static class GlassMaterial
{
    private sealed class RadiusState { internal double Value; }
    private static readonly ConditionalWeakTable<Border, RadiusState> RadiusStates = new();

    internal static void SetRadius(Border surface, double radius)
    {
        RadiusStates.GetValue(surface, _ => new RadiusState()).Value = radius;
#if LIQUID_GLASS
        if (surface.Background is LiquidGlassBrush brush)
        {
            var side = Math.Min(surface.ActualWidth, surface.ActualHeight);
            if (side > 0) brush.ShapeRadius = Math.Min(1, 2 * radius / side);
        }
#endif
    }

#if LIQUID_GLASS
    private sealed record PendingSurface(Border Surface, Action Connect);
    private static readonly Queue<PendingSurface> Pending = new();
    private static DispatcherQueueTimer? _timer;
    private static bool _shaderBusy;
    internal static bool HasPendingInitialization => _shaderBusy || Pending.Count > 0 || _timer?.IsRunning == true;

    // Let WinUI present its first frame before installing any compositor-native
    // shader. The fallback is intentionally usable and opaque while each glass
    // surface connects; initialization is serialized to avoid a burst of DWM work.
    private static void Schedule(Border surface, Action connect)
    {
        var queue = surface.DispatcherQueue;
        if (queue == null) return;
        queue.TryEnqueue(() =>
        {
            if (!surface.IsLoaded || !Settings.Appearance.LiquidGlass) return;
            Pending.Enqueue(new PendingSurface(surface, connect));
            _timer ??= queue.CreateTimer();
            if (_timer.IsRunning) return;
            _timer.Interval = TimeSpan.FromMilliseconds(850);
            _timer.Tick -= ConnectNext;
            _timer.Tick += ConnectNext;
            _timer.Start();
        });
    }

    private static void ConnectNext(DispatcherQueueTimer timer, object args)
    {
        if (_shaderBusy || Pending.Count == 0)
        {
            if (Pending.Count == 0) timer.Stop();
            return;
        }
        var pending = Pending.Dequeue();
        if (!pending.Surface.IsLoaded || !Settings.Appearance.LiquidGlass) return;
        _shaderBusy = true;
        try { if (pending.Surface.IsLoaded) pending.Connect(); }
        finally
        {
            _shaderBusy = false;
            timer.Interval = TimeSpan.FromMilliseconds(240);
            if (Pending.Count == 0) timer.Stop();
        }
    }
#endif
    internal static async Task WaitForIdleAsync(TimeSpan timeout)
    {
#if LIQUID_GLASS
        var started = Environment.TickCount64;
        while (HasPendingInitialization && Environment.TickCount64 - started < timeout.TotalMilliseconds)
            await Task.Delay(100);
#endif
    }

    internal static void Aim(Border surface, double radians)
    {
#if LIQUID_GLASS
        if (surface.Background is LiquidGlassBrush brush)
            brush.GlareAngle = radians * 180 / Math.PI;
#endif
    }

    internal static void Pulse(Border surface, bool down)
    {
#if LIQUID_GLASS
        if (surface.Background is not LiquidGlassBrush brush) return;
        double duration = down ? 85 : 330;
        brush.AnimateScalar("GlareFactor", down ? 82 : 38, duration);
        brush.AnimateScalar("RefFactor", down ? 2.05f : 1.55f, duration);
        brush.AnimateScalar("RefDispersion", down ? 1.2f : 0.45f, duration);
#endif
    }

    // One brush per surface: the shader uses the shorter half-side as its radius unit.
    internal static void Connect(Border surface, double radius, double thickness)
    {
#if LIQUID_GLASS
        var radiusState = RadiusStates.GetValue(surface, _ => new RadiusState());
        radiusState.Value = radius;
        var accessibility = new AccessibilitySettings();
        var settings = new UISettings();
        var queued = false;
        LiquidGlassBrush? brush = null;
        void Update()
        {
            if (!surface.IsLoaded) return;
            if (accessibility.HighContrast || !settings.AdvancedEffectsEnabled || LiquidGlassBrush.LastError != null)
            {
                Reset();
                return;
            }
            if (brush != null || queued) return;
            queued = true;
            Schedule(surface, () =>
            {
                queued = false;
                if (!surface.IsLoaded || !Settings.Appearance.LiquidGlass) return;
                try
                {
                    brush = new LiquidGlassBrush
                    {
                        BlurAmount = 5.5, BloomAmount = 0.85, Saturation = 1.0,
                        RefThickness = thickness, RefFactor = 1.55, RefDispersion = 0.45,
                        DispersionRange = 0.08, RefFresnelFactor = 11, RefFresnelRange = 52,
                        ShapeRoundness = 2.4, GlareAngle = -135, GlareFactor = 38,
                        GlareConvergence = 85, GlareHardness = 16, GlareRange = 32,
                    };
                    var side = Math.Min(surface.ActualWidth, surface.ActualHeight);
                    if (side > 0) brush.ShapeRadius = Math.Min(1, 2 * radiusState.Value / side);
                    surface.Background = brush;
                    surface.BorderThickness = new Thickness(0);
                    surface.DispatcherQueue.TryEnqueue(() =>
                    {
                        if (LiquidGlassBrush.LastError is not { } error) return;
                        Reset();
                        LoggingService.CreateLogger("LiquidGlass").ZLogWarning($"LiquidGlassWinUI: {error}");
                    });
                }
                catch (Exception ex)
                {
                    Reset();
                    LoggingService.CreateLogger("LiquidGlass").ZLogWarning($"Delayed liquid glass initialization failed: {ex}");
                }
            });
        }
        void Reset()
        {
            queued = false;
            brush = null;
            surface.Background = new SolidColorBrush(surface.ActualTheme == ElementTheme.Light
                ? Windows.UI.Color.FromArgb(118, 236, 244, 252)
                : Windows.UI.Color.FromArgb(82, 25, 31, 46));
            surface.BorderThickness = new Thickness(1);
        }
        surface.SizeChanged += (_, _) =>
        {
            var side = Math.Min(surface.ActualWidth, surface.ActualHeight);
            if (brush != null && side > 0) brush.ShapeRadius = Math.Min(1, 2 * radiusState.Value / side);
        };
        surface.PointerMoved += (_, e) =>
        {
            if (brush == null) return;
            var pt = e.GetCurrentPoint(surface).Position;
            Aim(surface, Math.Atan2(pt.Y - surface.ActualHeight / 2, pt.X - surface.ActualWidth / 2));
        };
        surface.PointerExited += (_, _) => { if (brush != null) brush.GlareAngle = -135; };
        surface.ActualThemeChanged += (_, _) => Update();
        surface.Loaded += (_, _) =>
        {
            surface.Background = new SolidColorBrush(surface.ActualTheme == ElementTheme.Light
                ? Windows.UI.Color.FromArgb(118, 236, 244, 252)
                : Windows.UI.Color.FromArgb(82, 25, 31, 46));
            surface.BorderThickness = new Thickness(1);
            Update();
        };
        surface.Unloaded += (_, _) => Reset();
#endif
    }
}
