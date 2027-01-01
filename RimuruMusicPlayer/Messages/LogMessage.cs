using Microsoft.Extensions.Logging;

namespace RimuruMusicPlayer.Messages;

/// <summary>
/// 日志消息，用于通过Messenger传递给UI显示
/// </summary>
public sealed class LogMessage(LogLevel level, string message, string? details = null)
{
    public LogLevel Level { get; init; } = level;
    public string Message { get; init; } = message;
    public string? Details { get; } = details;
    public DateTime Timestamp { get; init; } = DateTime.Now;
}
