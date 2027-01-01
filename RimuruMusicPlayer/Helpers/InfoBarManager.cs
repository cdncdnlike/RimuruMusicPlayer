using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using RimuruMusicPlayer.Messages;
using RimuruMusicPlayer.Services;
using Windows.ApplicationModel.DataTransfer;
using ZLogger;

namespace RimuruMusicPlayer.Helpers;

/// <summary>
/// InfoBar管理器，提供高级的InfoBar显示功能
/// </summary>
public sealed partial class InfoBarManager : IDisposable
{
    private readonly ILogger _logger = LoggingService.CreateLogger<InfoBarManager>();
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly InfoBar _infoBar;
    private readonly HyperlinkButton _sendFeedbackButton;
    private readonly HyperlinkButton _errorDetailsButton;
    private LogMessage? _currentMessage;
    private readonly Storyboard _showInfoBarStoryboard;
    private readonly Storyboard _hideInfoBarStoryboard;
    private readonly Queue<LogMessage> _messageQueue = [];
    private bool _isDisplaying;
    private bool _closing;
    private bool _allowClose;
    private Timer? _autoCloseTimer;

    public InfoBarManager(
        InfoBar infoBar,
        HyperlinkButton sendFeedbackButton,
        HyperlinkButton errorDetailsButton,
        Storyboard showInfoBarStoryboard,
        Storyboard hideInfoBarStoryBoard
    )
    {
        _infoBar = infoBar;
        _sendFeedbackButton = sendFeedbackButton;
        _errorDetailsButton = errorDetailsButton;
        _errorDetailsButton.Content = "Main_ErrorDetails".GetLocalized();
        _errorDetailsButton.Click += ShowErrorDetails;
        _showInfoBarStoryboard = showInfoBarStoryboard;
        _hideInfoBarStoryboard = hideInfoBarStoryBoard;
        _infoBar.Closing += OnInfoBarClosing;
        _hideInfoBarStoryboard.Completed += FinishHide;
    }

    /// <summary>
    /// 显示日志消息
    /// </summary>
    /// <param name="logMessage">日志消息</param>
    /// <param name="autoCloseSeconds">自动关闭时间（秒）</param>
    public void ShowMessage(LogMessage logMessage, int autoCloseSeconds = 5)
    {
        // 如果当前正在显示消息，加入队列
        if (_isDisplaying)
        {
            _messageQueue.Enqueue(logMessage);
            return;
        }

        DisplayMessage(logMessage, autoCloseSeconds);
    }

    private void DisplayMessage(LogMessage logMessage, int autoCloseSeconds)
    {
        try
        {
            _isDisplaying = true;
            _autoCloseTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            _sendFeedbackButton.Visibility =
                logMessage.Level == LogLevel.None ? Visibility.Collapsed : Visibility.Visible;
            _currentMessage = logMessage;
            _errorDetailsButton.Visibility = logMessage.Details is null
                ? Visibility.Collapsed : Visibility.Visible;
            _infoBar.Title = logMessage.Message;
            _hideInfoBarStoryboard.Stop();
            _infoBar.IsOpen = true;
            _infoBar.Opacity = 0;
            _infoBar.Visibility = Visibility.Visible;
            _showInfoBarStoryboard.Begin();
            if (autoCloseSeconds > 0)
            {
                _autoCloseTimer ??= new Timer(
                    _ =>
                        _dispatcher.TryEnqueue(
                            DispatcherQueuePriority.Low,
                            HideInfoBar
                        ),
                    null,
                    Timeout.Infinite,
                    Timeout.Infinite
                );

                _autoCloseTimer.Change(
                    TimeSpan.FromSeconds(logMessage.Details is null ? autoCloseSeconds : Math.Max(12, autoCloseSeconds)),
                    Timeout.InfiniteTimeSpan
                );
            }
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"显示InfoBar消息失败");
            _isDisplaying = false;
        }
    }

    private async void ShowErrorDetails(object sender, RoutedEventArgs args)
    {
        if (_closing || _currentMessage is not { Details: { } details } message || !_errorDetailsButton.IsEnabled)
        {
            return;
        }

        _errorDetailsButton.IsEnabled = false;
        _autoCloseTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        try
        {
            var text = $"{message.Timestamp:yyyy-MM-dd HH:mm:ss}  ·  RimuruMusicPlayer {typeof(App).Assembly.GetName().Version}\n\n{details}";
            var dialog = new ContentDialog
            {
                XamlRoot = _infoBar.XamlRoot,
                Style = Application.Current.Resources["NormalContentDialogStyle"] as Style,
                RequestedTheme = _infoBar.ActualTheme,
                Title = "Main_ErrorDetails".GetLocalized(),
                Content = new ScrollViewer
                {
                    MaxHeight = 300,
                    Content = new TextBlock
                    {
                        Text = text,
                        TextWrapping = TextWrapping.Wrap,
                        IsTextSelectionEnabled = true,
                    },
                },
                PrimaryButtonText = "Main_CopyDetails".GetLocalized(),
                CloseButtonText = "Main_CloseDetails".GetLocalized(),
                DefaultButton = ContentDialogButton.Close,
            };
            dialog.PrimaryButtonClick += (_, e) =>
            {
                e.Cancel = true;
                try
                {
                    var data = new DataPackage();
                    data.SetText(text);
                    Clipboard.SetContent(data);
                    dialog.PrimaryButtonText = "Main_Copied".GetLocalized();
                }
                catch (Exception ex)
                {
                    _logger.ZLogInformation(ex, $"复制播放错误详情失败");
                    dialog.PrimaryButtonText = "Main_CopyFailed".GetLocalized();
                }
            };
            dialog.EnableLightDismiss();
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"显示播放错误详情失败");
        }
        finally
        {
            _errorDetailsButton.IsEnabled = true;
            if (_infoBar.IsOpen && ReferenceEquals(message, _currentMessage))
            {
                _autoCloseTimer?.Change(5000, Timeout.Infinite);
            }
        }
    }

    private void OnInfoBarClosing(InfoBar sender, InfoBarClosingEventArgs args)
    {
        if (_allowClose) return;
        args.Cancel = true;
        if (args.Reason == InfoBarCloseReason.CloseButton) _messageQueue.Clear();
        // Closing runs while IsOpen is already false. Wait for WinUI to apply Cancel first.
        _dispatcher.TryEnqueue(HideInfoBar);
    }

    private void HideInfoBar()
    {
        if (_closing || !_infoBar.IsOpen || !_errorDetailsButton.IsEnabled) return;
        _closing = true;
        _autoCloseTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        _showInfoBarStoryboard.Stop();
        _hideInfoBarStoryboard.Begin();
    }

    private void FinishHide(object? sender, object e)
    {
        _allowClose = true;
        _infoBar.IsOpen = false;
        _infoBar.Visibility = Visibility.Collapsed;
        _allowClose = _closing = _isDisplaying = false;
        _currentMessage = null;
        if (_messageQueue.TryDequeue(out var next)) DisplayMessage(next, 5);
    }

    public void Dispose()
    {
        _autoCloseTimer?.Dispose();
        _autoCloseTimer = null;
        _errorDetailsButton.Click -= ShowErrorDetails;
        _infoBar.Closing -= OnInfoBarClosing;
        _hideInfoBarStoryboard.Completed -= FinishHide;
        _showInfoBarStoryboard.Stop();
        _hideInfoBarStoryboard.Stop();
        _messageQueue.Clear();
    }
}
