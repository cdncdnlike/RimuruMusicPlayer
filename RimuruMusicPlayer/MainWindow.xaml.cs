using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Helpers;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Services;
using RimuruMusicPlayer.ViewModels;
using RimuruMusicPlayer.Views;
using Windows.Foundation;
using Windows.System;
using WinRT.Interop;
using WinUIEx;
using ZLogger;

namespace RimuruMusicPlayer;

public sealed partial class MainWindow : WindowEx, IRecipient<LogMessage>
{
    private readonly ILogger _logger = LoggingService.CreateLogger<MainWindow>();
    private readonly InfoBarManager? _infoBarManager;
    private bool _isClosingWorkDone;
    private bool _exiting;
    private TrayIcon? _tray;

    private void InitializeTray()
    {
        try
        {
            _tray = new TrayIcon(1, Path.Combine(AppContext.BaseDirectory, "Assets/AppIcon/Icon.ico"), "RimuruMusicPlayer");
            _tray.Selected += (_, _) => RestoreFromTray();
            _tray.LeftDoubleClick += (_, _) => RestoreFromTray();
            _tray.ContextMenu += (_, args) => args.Flyout = CreateTrayMenu();
            _tray.IsVisible = true;
        }
        catch (Exception ex)
        {
            _tray?.Dispose();
            _tray = null;
            _logger.ZLogInformation(ex, $"无法创建托盘图标，关闭窗口时将正常退出");
        }
    }

    private MenuFlyout CreateTrayMenu()
    {
        var menu = new MenuFlyout();
        void Add(string text, string glyph, Action action, bool enabled = true)
        {
            var item = new MenuFlyoutItem
            {
                Text = text,
                Icon = new FontIcon { Glyph = glyph },
                IsEnabled = enabled && !_exiting,
            };
            item.Click += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                if (!_exiting) action();
            });
            menu.Items.Add(item);
        }

        var state = Data.PlayState;
        var track = state?.CurrentBriefSong;
        if (track is not null)
        {
            var title = string.IsNullOrWhiteSpace(track.ArtistsStr) ? track.Title : $"{track.Title} · {track.ArtistsStr}";
            Add(title.Length > 42 ? title[..41] + "…" : title, "\uE8D6", RestoreFromTray);
        }
        Add("TrayShow".GetLocalized(), "\uE8A7", RestoreFromTray);
        if (state is not null && Data.RootPlayBarView is { } bar && Data.RootPlayBarViewModel is { } vm)
        {
            var player = Data.MusicPlayer;
            var queue = Data.PlayQueueManager;
            var playing = state.PlayState == Windows.Media.Playback.MediaPlaybackState.Playing;
            menu.Items.Add(new MenuFlyoutSeparator());
            Add("TrayPrevious".GetLocalized(), "\uE892", player.PlayPreviousSong, queue.CurrentQueue.Count > 0);
            Add(bar.GetPlayPauseTooltip(state.PlayState), playing ? "\uE769" : "\uE768", player.PlayPauseUpdate, track is not null);
            Add("TrayNext".GetLocalized(), "\uE893", player.PlayNextSong, queue.CurrentQueue.Count > 0);
            Add(bar.GetMoreShuffleModeText(state.ShuffleMode), "\uE8B1", queue.ShuffleModeUpdate);
            Add(bar.GetMoreRepeatModeText(state.RepeatMode), "\uE8EE", queue.RepeatModeUpdate);
            menu.Items.Add(new MenuFlyoutSeparator());
            var volume = "TrayVolume".GetLocalized();
            Add($"{volume}  −5%", "\uE738", () => AdjustVolume(-5), state.Volume > 0);
            Add($"{volume}  +5%", "\uE710", () => AdjustVolume(5), state.Volume < 100);
            Add($"{(state.IsMute ? "TrayUnmute" : "TrayMute").GetLocalized()}  ·  {state.Volume:0}%",
                state.IsMute ? "\uE767" : "\uE74F", player.MuteUnmuteUpdate);
            Add("DesktopLyricWindowTitle".GetLocalized(), vm.IsDesktopLyricWindowStarted ? "\uE73E" : "\uE70A", vm.ToggleDesktopLyrics);
            if (track is IBriefOnlineSongInfo online)
                Add("TrayDownload".GetLocalized(), "\uE896", () => _ = DownloadHelper.DownloadOnlineSongAsync(online), !DownloadHelper.IsDownloading);
            if (DownloadHelper.IsDownloading)
                Add("OnlineMusicLibrary_Cancel".GetLocalized() + " · " + "TrayDownload".GetLocalized(), "\uE711", DownloadHelper.CancelCurrentDownload);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        Add("TrayExit".GetLocalized(), "\uE7E8", ExitPlayer);
        return menu;
    }

    private static void AdjustVolume(int delta)
    {
        var state = Data.PlayState;
        state.Volume = Math.Clamp(state.Volume + delta, 0, 100);
        state.IsMute = false;
    }

    private void RestoreFromTray()
    {
        if (_exiting) return;
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        Activate();
    }

    private Timer? _playBarHideTimer;
    private bool _playBarTimerEnabled = false;
    private bool _isPlayBarHidden = false;
    private Timer? _cursorHideTimer;
    private bool _cursorTimerEnabled = false;
    private bool _isCursorHidden = false;
    private readonly Visual _rootPlayBarVisual;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _shellFrameMarginAnimationTimer;
    private DateTimeOffset _shellFrameMarginAnimationStart;
    private double _shellFrameMarginFrom;
    private double _shellFrameMarginTo;
    private double _shellFrameMarginAnimationDuration;
    private Point? _lastPointerPosition;
    private const double MOUSE_MOVE_THRESHOLD = 15.0;

    // 热键 ID
    private const int HOTKEY_ID_VOLUME_UP = 1;
    private const int HOTKEY_ID_VOLUME_DOWN = 2;

    private nint _windowHandle;
    private nint _oldWndProc;

    // 必须保持委托引用防止 GC 回收
    private readonly WndProcDelegate _wndProcDelegate;

    public MainWindow()
    {
        InitializeComponent();
        StartupOverlay.Visibility = Settings.Appearance.LiquidGlass ? Visibility.Visible : Visibility.Collapsed;
        Interaction.Attach(RootGrid);
        RootGrid.Loaded += OnGlassLoaded;
        RootGrid.Unloaded += OnGlassUnloaded;
        ApplyCustomBackground();
        Data.MainWindow = this;

        AppWindow.SetTaskbarIcon(Path.Combine(AppContext.BaseDirectory, "Assets/AppIcon/Icon.ico"));
        AppWindow.SetTitleBarIcon(
            Path.Combine(AppContext.BaseDirectory, "Assets/AppIcon/Icon.ico")
        );
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets/AppIcon/Icon.ico"));
        Title = "AppDisplayName".GetLocalized();
        ExtendsContentIntoTitleBar = true;
        InitializeWindowTopEdge();

        ShellFrame.Navigate(typeof(ShellPage));

        // 初始化InfoBar管理器
        _infoBarManager = new InfoBarManager(
            ErrorInfoBar,
            SendFeedbackButton,
            ErrorDetailsButton,
            ShowInfoBarStoryboard,
            HideInfoBarStoryboard
        );

        // 注册日志消息接收
        StrongReferenceMessenger.Default.Register(this);

        ErrorInfoBar.Translation += new Vector3(0, 0, 40);

        _rootPlayBarVisual = ElementCompositionPreview.GetElementVisual(RootPlayBar);
        ElementCompositionPreview.SetIsTranslationEnabled(RootPlayBar, true);
        RootPlayBar.Translation = Vector3.Zero;
        RootPlayBar.Opacity = 1;

        // 注册AppWindow.Closing事件来处理窗口关闭
        AppWindow.Closing += AppWindow_Closing;
        InitializeTray();

        // 注册全局键盘和指针事件（用于ESC键和鼠标侧键导航）
        RootGrid.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnGlobalKeyDown), true);
        RootGrid.AddHandler(
            UIElement.PointerPressedEvent,
            new PointerEventHandler(OnGlobalPointerPressed),
            true
        );

        // 创建委托并保持引用（防止被 GC 回收）
        _wndProcDelegate = NewWindowProc;

        // 注册系统级全局热键
        Activated += MainWindow_Activated;

        Data.RootPlayBarViewModel?.PropertyChanged += OnRootPlayBarChanged;
    }

    private void OnRootPlayBarChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (
            Settings.IsAutoHidePlaybackControlBar
            && e.PropertyName
                is nameof(RootPlayBarViewModel.IsDetail)
                    or nameof(RootPlayBarViewModel.IsFullScreen)
        )
        {
            if (Data.RootPlayBarViewModel!.IsDetail && Data.RootPlayBarViewModel.IsFullScreen)
            {
                RootGrid.PointerMoved += RootGrid_PointerMoved;
            }
            else
            {
                RootGrid.PointerMoved -= RootGrid_PointerMoved;
                if (_isPlayBarHidden)
                {
                    AnimateShellFrameBottomMargin(117, 300);
                    AnimatePlayBarVisibility(true, 300);
                    _isPlayBarHidden = false;
                    StopPlayBarTimer();
                }

                if (_isCursorHidden)
                {
                    RootGrid.SetCursorVisibility(true);
                    _isCursorHidden = false;
                }
                StopCursorTimer();
            }
        }
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var pointerPoint = e.GetCurrentPoint(RootGrid);
        var position = pointerPoint.Position;

        if (_lastPointerPosition.HasValue)
        {
            var deltaX = position.X - _lastPointerPosition.Value.X;
            var deltaY = position.Y - _lastPointerPosition.Value.Y;
            var distance = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));

            if (distance < MOUSE_MOVE_THRESHOLD)
            {
                return;
            }
        }

        _lastPointerPosition = position;

        // 移动后显示鼠标
        if (_isCursorHidden)
        {
            RootGrid.SetCursorVisibility(true);
            _isCursorHidden = false;
        }
        StopCursorTimer();

        var height = RootGrid.ActualHeight;

        if (position.Y > height - 117) // 如果鼠标在底部 117 像素范围内
        {
            if (_isPlayBarHidden)
            {
                AnimateShellFrameBottomMargin(117, 300);
                AnimatePlayBarVisibility(true, 300);
                _isPlayBarHidden = false;
            }
            StopPlayBarTimer();
        }
        else if (!_isPlayBarHidden) // 鼠标离开了底部，开始定时器
        {
            StartPlayBarTimer();
        }

        // 鼠标自动隐藏逻辑：position.Y >= 33 && position.Y <= height - 117
        if (position.Y >= 33 && position.Y <= height - 117)
        {
            StartCursorTimer();
        }
    }

    private void PlayBarHideTimerTick(object? state)
    {
        StopPlayBarTimer();
        DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                if (
                    Data.RootPlayBarViewModel!.IsDetail
                    && Data.RootPlayBarViewModel.IsFullScreen
                    && !_isPlayBarHidden
                )
                {
                    AnimateShellFrameBottomMargin(0, 600);
                    AnimatePlayBarVisibility(false, 600);
                    _isPlayBarHidden = true;
                }
            }
        );
    }

    private void StartPlayBarTimer()
    {
        if (!_playBarTimerEnabled)
        {
            _playBarHideTimer ??= new Timer(
                PlayBarHideTimerTick,
                null,
                Timeout.Infinite,
                Timeout.Infinite
            );
            _playBarHideTimer.Change(TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
            _playBarTimerEnabled = true;
        }
    }

    private void StopPlayBarTimer()
    {
        if (_playBarTimerEnabled)
        {
            _playBarHideTimer?.Dispose();
            _playBarHideTimer = null;
            _playBarTimerEnabled = false;
        }
    }

    private void CursorHideTimerTick(object? state)
    {
        StopCursorTimer();
        if (
            Data.RootPlayBarViewModel!.IsDetail
            && Data.RootPlayBarViewModel.IsFullScreen
            && !_isCursorHidden
        )
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                RootGrid.SetCursorVisibility(false);
                _isCursorHidden = true;
            });
        }
    }

    private void StartCursorTimer()
    {
        if (!_cursorTimerEnabled)
        {
            _cursorHideTimer ??= new Timer(
                CursorHideTimerTick,
                null,
                Timeout.Infinite,
                Timeout.Infinite
            );
            _cursorHideTimer.Change(TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
            _cursorTimerEnabled = true;
        }
    }

    private void StopCursorTimer()
    {
        if (_cursorTimerEnabled)
        {
            _cursorHideTimer?.Dispose();
            _cursorHideTimer = null;
            _cursorTimerEnabled = false;
        }
    }

    private void AnimateShellFrameBottomMargin(double targetBottom, double durationMs)
    {
        var currentBottom = ShellFrame.Margin.Bottom;
        if (Math.Abs(currentBottom - targetBottom) < 0.1)
        {
            ShellFrame.Margin = new Thickness(0, 0, 0, targetBottom);
            return;
        }

        _shellFrameMarginAnimationTimer ??= DispatcherQueue.CreateTimer();
        _shellFrameMarginAnimationTimer.Stop();
        _shellFrameMarginAnimationTimer.Interval = TimeSpan.FromMilliseconds(16);
        _shellFrameMarginAnimationTimer.Tick -= ShellFrameMarginAnimationTick;
        _shellFrameMarginAnimationTimer.Tick += ShellFrameMarginAnimationTick;

        _shellFrameMarginFrom = currentBottom;
        _shellFrameMarginTo = targetBottom;
        _shellFrameMarginAnimationDuration = durationMs;
        _shellFrameMarginAnimationStart = DateTimeOffset.Now;

        _shellFrameMarginAnimationTimer.Start();
    }

    private void ShellFrameMarginAnimationTick(
        Microsoft.UI.Dispatching.DispatcherQueueTimer sender,
        object args
    )
    {
        var elapsedMs = (DateTimeOffset.Now - _shellFrameMarginAnimationStart).TotalMilliseconds;
        var progress = Math.Clamp(elapsedMs / _shellFrameMarginAnimationDuration, 0d, 1d);

        // 显示 (To > From): EaseOut (1 - (1-x)^3)
        // 隐藏 (To < From): EaseIn (x^3)
        var easedProgress =
            _shellFrameMarginTo > _shellFrameMarginFrom
                ? 1 - Math.Pow(1 - progress, 3)
                : Math.Pow(progress, 3);

        var currentBottom =
            _shellFrameMarginFrom + ((_shellFrameMarginTo - _shellFrameMarginFrom) * easedProgress);
        ShellFrame.Margin = new Thickness(0, 0, 0, currentBottom);

        if (progress >= 1)
        {
            sender.Stop();
            sender.Tick -= ShellFrameMarginAnimationTick;
            ShellFrame.Margin = new Thickness(0, 0, 0, _shellFrameMarginTo);
        }
    }

    private void AnimatePlayBarVisibility(bool isVisible, double durationMs)
    {
        var targetY = isVisible ? 0f : 117f;
        var targetOpacity = isVisible ? 1f : 0f;

        _rootPlayBarVisual.StopAnimation("Translation.Y");
        _rootPlayBarVisual.StopAnimation("Opacity");

        var compositor = _rootPlayBarVisual.Compositor;
        var easing = isVisible
            ? compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.2f, 1f))
            : compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.4f, 0f),
                new Vector2(1f, 1f)
            );

        var slideAnimation = compositor.CreateScalarKeyFrameAnimation();
        slideAnimation.InsertKeyFrame(1f, targetY, easing);
        slideAnimation.Duration = TimeSpan.FromMilliseconds(durationMs);

        var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
        opacityAnimation.InsertKeyFrame(1f, targetOpacity, easing);
        opacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMs);

        _rootPlayBarVisual.StartAnimation("Translation.Y", slideAnimation);
        _rootPlayBarVisual.StartAnimation("Opacity", opacityAnimation);
    }

    /// <summary>
    /// 窗口激活时注册全局热键
    /// </summary>
    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        Activated -= MainWindow_Activated; // 只在第一次激活时注册
        _windowHandle = WindowNative.GetWindowHandle(this); // 获取窗口句柄
        SubclassWindow(); // 子类化窗口以接收 WM_HOTKEY 消息
        RegisterGlobalHotKeys(); // 注册全局热键
    }

    // 窗口过程委托
    private delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>
    /// 子类化窗口以拦截消息
    /// </summary>
    private void SubclassWindow()
    {
        const int GWL_WNDPROC = -4;
        var newWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate); // 使用保存的委托引用
        _oldWndProc = ExternFunction.SetWindowLong(_windowHandle, GWL_WNDPROC, newWndProc); // 替换窗口过程
    }

    /// <summary>
    /// 新的窗口过程，用于拦截 WM_HOTKEY 消息
    /// </summary>
    private nint NewWindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == ExternFunction.WM_HOTKEY)
        {
            var hotkeyId = wParam.ToInt32();
            DispatcherQueue.TryEnqueue(() => // 在 UI 线程上处理热键
            {
                switch (hotkeyId)
                {
                    case HOTKEY_ID_VOLUME_UP: // Alt + Up: 增加音量
                        var currentVolumeUp = Data.PlayState.Volume;
                        Data.PlayState.Volume = Math.Min(100, currentVolumeUp + 5);
                        break;
                    case HOTKEY_ID_VOLUME_DOWN: // Alt + Down: 减少音量
                        var currentVolumeDown = Data.PlayState.Volume;
                        Data.PlayState.Volume = Math.Max(0, currentVolumeDown - 5);
                        break;
                }
            });
            return nint.Zero;
        }
        return ExternFunction.CallWindowProc(_oldWndProc, hWnd, msg, wParam, lParam); // 调用原始窗口过程
    }

    /// <summary>
    /// 注册系统级全局热键
    /// </summary>
    private void RegisterGlobalHotKeys()
    {
        try
        {
            // 注册 Alt + Up (增加音量)
            var success1 = ExternFunction.RegisterHotKey(
                _windowHandle,
                HOTKEY_ID_VOLUME_UP,
                ExternFunction.MOD_ALT,
                ExternFunction.VK_UP
            );

            // 注册 Alt + Down (减少音量)
            var success2 = ExternFunction.RegisterHotKey(
                _windowHandle,
                HOTKEY_ID_VOLUME_DOWN,
                ExternFunction.MOD_ALT,
                ExternFunction.VK_DOWN
            );

            if (!success1 || !success2)
            {
                _logger.ZLogWarning($"注册全局热键失败。上: {success1}, 下: {success2}");
            }
        }
        catch (Exception ex)
        {
            _logger.ZLogWarning(ex, $"注册全局热键时出错");
        }
    }

    /// <summary>
    /// 注销系统级全局热键
    /// </summary>
    private void UnregisterGlobalHotKeys()
    {
        if (_windowHandle != nint.Zero)
        {
            ExternFunction.UnregisterHotKey(_windowHandle, HOTKEY_ID_VOLUME_UP);
            ExternFunction.UnregisterHotKey(_windowHandle, HOTKEY_ID_VOLUME_DOWN);
        }
    }

    /// <summary>
    /// 处理全局键盘按键事件（ESC键返回，Alt+上/下键调音量）
    /// </summary>
    private void OnGlobalKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape) // ESC 键返回
        {
            if (Data.RootPlayBarViewModel?.IsDetail == true)
            {
                Data.RootPlayBarViewModel.DetailModeUpdate();
            }
            else
            {
                Data.ShellPage?.GoBack();
            }
            e.Handled = true;
            return;
        }
    }

    /// <summary>
    /// 处理全局鼠标按键事件（侧键返回）
    /// </summary>
    private void OnGlobalPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var properties = e.GetCurrentPoint(RootGrid).Properties;
        if (properties.IsXButton1Pressed)
        {
            if (Data.RootPlayBarViewModel?.IsDetail == true)
            {
                Data.RootPlayBarViewModel.DetailModeUpdate();
            }
            else
            {
                Data.ShellPage?.GoBack();
            }
            e.Handled = true;
        }
    }

    /// <summary>
    /// 接收日志消息并在InfoBar中显示
    /// </summary>
    /// <param name="message">日志消息</param>
    public void Receive(LogMessage message)
    {
        // 只处理Error和Critical级别的日志
        if (message.Level >= LogLevel.Error)
        {
            // 确保在UI线程上执行
            DispatcherQueue.TryEnqueue(() =>
            {
                _infoBarManager?.ShowMessage(message);
            });
        }
    }

    /// <summary>
    /// 获取导航页(ShellFrame)
    /// </summary>
    /// <returns></returns>
    public Frame GetShellFrame()
    {
        return ShellFrame;
    }

    private long _startupShownAt = Environment.TickCount64;
    private bool _startupDismissStarted;

    internal void SetStartupStatus(string status) => StartupOverlay.SetStatus(status);

    internal async Task CompleteStartupAsync()
    {
        if (_startupDismissStarted) return;
        _startupDismissStarted = true;
        if (!Settings.Appearance.LiquidGlass)
        {
            StartupOverlay.Visibility = Visibility.Collapsed;
            return;
        }
        StartupOverlay.SetStatus("Polishing liquid glass...");
        await GlassMaterial.WaitForIdleAsync(TimeSpan.FromSeconds(18));
        var minimumDisplay = 1450 - (Environment.TickCount64 - _startupShownAt);
        if (minimumDisplay > 0) await Task.Delay((int)minimumDisplay);
        if (Settings.Appearance.LiquidGlass && StartupOverlay.Visibility == Visibility.Visible)
            await StartupOverlay.DismissAsync(new Windows.UI.ViewManagement.UISettings().AnimationsEnabled);
    }
    private GlassHomePage? _listeningPage;
    private bool _blurReady;

    private const int DwmWindowBorderColor = 34;
    private const uint DwmColorNone = 0xFFFFFFFE;

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, in uint value, int size);

    private const string XamlBridgeClass = "Microsoft.UI.Content.DesktopChildSiteBridge";
    private bool _legacyTopEdgeUpdateQueued;

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowEx(nint parent, nint after, string className, string? title);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint hwnd, out ExternFunction.RECT bounds);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint hwnd, ref ExternFunction.POINT point);

    private void InitializeWindowTopEdge()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            _ = DwmSetWindowAttribute(hwnd, DwmWindowBorderColor, DwmColorNone, sizeof(uint));
            return;
        }

        RootGrid.Loaded += (_, _) => QueueLegacyTopEdgeUpdate();
        RootGrid.SizeChanged += (_, _) => QueueLegacyTopEdgeUpdate();
        Activated += (_, _) => QueueLegacyTopEdgeUpdate();
        AppWindow.Changed += (_, args) =>
        {
            if (args.DidSizeChange || args.DidPresenterChange || args.DidPositionChange)
                QueueLegacyTopEdgeUpdate();
        };
    }

    private void QueueLegacyTopEdgeUpdate()
    {
        if (_legacyTopEdgeUpdateQueued) return;
        _legacyTopEdgeUpdateQueued = DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _legacyTopEdgeUpdateQueued = false;
            FillLegacyTopEdge();
        });
    }

    private void FillLegacyTopEdge()
    {
        if (!RootGrid.IsLoaded || !ExtendsContentIntoTitleBar ||
            AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Restored }) return;

        var hwnd = WindowNative.GetWindowHandle(this);
        var bridge = FindWindowEx(hwnd, nint.Zero, XamlBridgeClass, null);
        if (bridge == nint.Zero || !GetClientRect(hwnd, out var client) || !GetClientRect(bridge, out var island)) return;

        // WinUI on Windows 10 leaves one physical row above the content bridge.
        // Fill only that exact gap. Never set a region on the top-level HWND:
        // a region can make DWM draw the old frame on the other three edges.
        var clientOrigin = new ExternFunction.POINT();
        var islandOrigin = new ExternFunction.POINT();
        if (!ClientToScreen(hwnd, ref clientOrigin) || !ClientToScreen(bridge, ref islandOrigin) ||
            islandOrigin.X != clientOrigin.X || islandOrigin.Y != clientOrigin.Y + 1 ||
            island.Right != client.Right || island.Bottom + 1 != client.Bottom) return;

        const uint preserveZOrderAndActivation = 0x0004 | 0x0010;
        _ = ExternFunction.SetWindowPos(bridge, nint.Zero, 0, 0, client.Right, client.Bottom, preserveZOrderAndActivation);
    }

    internal void ResetGlassNavigationFeedback() => Interaction.ResetForNavigation();

    private void OnGlassLoaded(object sender, RoutedEventArgs e)
    {
        Settings.Appearance.PropertyChanged += RefreshGlassBackdrop;
        Data.PlayState.PropertyChanged += RefreshGlassBackdrop;
        RefreshGlassBackdrop(null, new PropertyChangedEventArgs(null));
    }

    private void OnGlassUnloaded(object sender, RoutedEventArgs e)
    {
        Settings.Appearance.PropertyChanged -= RefreshGlassBackdrop;
        Data.PlayState.PropertyChanged -= RefreshGlassBackdrop;
    }

    private void RefreshGlassBackdrop(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not (null or "CurrentSong" or "LiquidGlass")) return;
        if (Settings.Appearance.LiquidGlass)
        {
            SetGlassBackdrop(Data.PlayState.CurrentSong?.Cover);
            return;
        }
        StartupOverlay.Visibility = Visibility.Collapsed;
        ListeningBackdrop.Visibility = Visibility.Collapsed;
        BackdropCover.Source = null;
    }

    internal void ShowListeningStage(GlassHomePage page, Microsoft.UI.Xaml.Media.ImageSource? cover)
    {
        _listeningPage = page;
        SetGlassBackdrop(cover);
        RootPlayBar.SetStage(true);
    }

    private void SetGlassBackdrop(Microsoft.UI.Xaml.Media.ImageSource? cover)
    {
        if (!_blurReady)
        {
            var compositor = ElementCompositionPreview.GetElementVisual(Diffusion).Compositor;
            using var effect = new Microsoft.Graphics.Canvas.Effects.GaussianBlurEffect
            {
                BlurAmount = 72,
                BorderMode = Microsoft.Graphics.Canvas.Effects.EffectBorderMode.Hard,
                Source = new CompositionEffectSourceParameter("Cover"),
            };
            using var factory = compositor.CreateEffectFactory(effect);
            var blur = factory.CreateBrush();
            blur.SetSourceParameter("Cover", compositor.CreateBackdropBrush());
            var visual = compositor.CreateSpriteVisual();
            visual.RelativeSizeAdjustment = Vector2.One;
            visual.Brush = blur;
            ElementCompositionPreview.SetElementChildVisual(Diffusion, visual);
            _blurReady = true;
        }
        BackdropCover.Source = cover;
        ListeningBackdrop.Visibility = Visibility.Visible;
    }

    internal void HideListeningStage(GlassHomePage page)
    {
        if (_listeningPage != page) return;
        _listeningPage = null;
        RefreshGlassBackdrop(null, new PropertyChangedEventArgs(null));
        RootPlayBar.SetStage(false);
    }

    public Grid GetBackgroundGrid() => BackgroundGrid;

    public void ApplyCustomBackground()
    {
        var path = Settings.CustomPlayerBackgroundPath;
        CustomBackgroundImage.Source = !string.IsNullOrWhiteSpace(path) && File.Exists(path)
            ? new BitmapImage(new Uri(path))
            : null;
        CustomBackgroundImage.Opacity = Settings.CustomPlayerBackgroundOpacity / 100d;
    }

    /// <summary>
    /// 处理AppWindow关闭请求 - 在窗口实际关闭前处理数据保存
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="args"></param>
    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_isClosingWorkDone) return;
        args.Cancel = true;
        if (_exiting) return;
        if (_tray?.IsVisible == true) sender.Hide();
        else ExitPlayer();
    }

    private async void ExitPlayer()
    {
        if (_exiting) return;
        _exiting = true;
        try
        {
            AppWindow.Hide(); // 立即隐藏窗口，提升视觉响应
            DownloadHelper.CancelCurrentDownload();
            await Data.MusicPlayer.Pause(); // 立即停止音乐播放
            Data.DesktopLyricWindow?.Dispose(); // 立即关闭桌面歌词
            if (Data.ImageViewerWindows is not null) // 立即关闭图片查看器
            {
                foreach (var window in Data.ImageViewerWindows.Values)
                {
                    window.Dispose();
                }
            }

            Settings.NotFirstUsed = true;
            // 并行执行保存以缩短退出后的存活时间
            await Task.WhenAll(
                Settings.SaveVisualStylesAsync(),
                Data.MusicPlayer.SaveStateAsync(),
                Data.PlaylistLibrary.SaveLibraryAsync()
            );
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"保存应用程序数据失败");
        }
        finally
        {
            PerformFinalCleanup();
            _isClosingWorkDone = true;
            Close(); // 此时真正触发关闭
        }
    }

    /// <summary>
    /// 窗口关闭时的工作
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="args"></param>
    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _tray?.Dispose();
        _tray = null;
        LoggingService.Shutdown();
    }

    private void PerformFinalCleanup()
    {
        try
        {
            Data.MusicPlayer.Dispose();
            UnregisterGlobalHotKeys();

            RootGrid.RemoveHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnGlobalKeyDown));
            RootGrid.RemoveHandler(
                UIElement.PointerPressedEvent,
                new PointerEventHandler(OnGlobalPointerPressed)
            );

            StrongReferenceMessenger.Default.Unregister<LogMessage>(this);
            _infoBarManager?.Dispose();

            App.GetService<IMaterialSelectorService>().Dispose();
            App.GetService<IDynamicBackgroundService>().Dispose();
            _playBarHideTimer?.Dispose();
            _cursorHideTimer?.Dispose();
            if (_isCursorHidden)
            {
                RootGrid.SetCursorVisibility(true);
            }
            _shellFrameMarginAnimationTimer?.Stop();
            _shellFrameMarginAnimationTimer?.Tick -= ShellFrameMarginAnimationTick;
            _shellFrameMarginAnimationTimer = null;
            Data.RootPlayBarViewModel?.PropertyChanged -= OnRootPlayBarChanged;
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"后期清理资源失败");
        }
    }
}
