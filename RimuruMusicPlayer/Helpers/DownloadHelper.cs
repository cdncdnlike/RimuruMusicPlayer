using System.Text;
using ATL;
using Microsoft.Extensions.Logging;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using RimuruMusicPlayer.Contracts.Models;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.Services;
using ZLogger;

namespace RimuruMusicPlayer.Helpers;

public static class DownloadHelper
{
    private static readonly ILogger _logger = LoggingService.CreateLogger(nameof(DownloadHelper));
    private static readonly HttpClient _sharedHttpClient = new()
    {
        Timeout = TimeSpan.FromMinutes(5), // 增加超时时间
    };

    private static CancellationTokenSource? _currentDownloadCts;
    public static bool IsDownloading => Volatile.Read(ref _currentDownloadCts) is not null;

    private static void ShowStatus(string key, string title) =>
        Data.MainWindow?.Receive(new Messages.LogMessage(LogLevel.None, $"{key.GetLocalized()} · {title}"));

    // Notifications may be unavailable for an unpackaged or elevated process.
    private static async Task NotifyAsync(Func<Task> notify)
    {
        try { await notify(); }
        catch (Exception ex) { _logger.ZLogInformation(ex, $"无法显示下载通知"); }
    }

    public static async Task DownloadOnlineSongAsync(
        IBriefSongInfoBase info,
        CancellationToken cancellationToken = default
    )
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (Interlocked.CompareExchange(ref _currentDownloadCts, request, null) is not null)
        {
            ShowStatus("OnlineMusicLibrary_DownloadingSong", "TrayBusy".GetLocalized());
            return;
        }

        string? tempPath = null;
        var suppressWatcher = false;
        var imported = false;
        var token = request.Token;
        try
        {
            token.ThrowIfCancellationRequested();
            ShowStatus("OnlineMusicLibrary_StartDownloading", info.Title);
            await NotifyAsync(() => ShowStartNotificationAsync(info.Title));
            var song = (IDetailedOnlineSongInfo)await IDetailedSongInfoBase
                .CreateDetailedSongInfoAsync(info, resolveMedia: true).WaitAsync(token);
            if (!song.IsPlayAvailable) throw new InvalidDataException("无有效的音频地址");
            var location = await LoadSongDownloadLocationAsync();
            Directory.CreateDirectory(location);
            var stem = SanitizeFileName(song.Title).TrimEnd('.', ' ');
            if (string.IsNullOrEmpty(stem)) stem = "Untitled";
            var extension = song.ItemType;
            tempPath = Path.Combine(location, $".{Guid.NewGuid():N}.crdownload");
            var progress = new Progress<int>(async value =>
            {
                if (ReferenceEquals(_currentDownloadCts, request) && !token.IsCancellationRequested)
                    await NotifyAsync(() => UpdateProgressAsync(info.Title, value));
            });
            await Task.Run(() => DownloadFileWithProgressAsync(song.Path, tempPath, progress, token), token);
            extension = DetectAudioExtension(tempPath, extension);
            var finalPath = GetUniqueFilePath(Path.Combine(location, stem + extension));
            var staging = tempPath + extension;
            suppressWatcher = !Data.IsMusicProcessing;
            Data.IsMusicProcessing = true;
            File.Move(tempPath, staging);
            tempPath = staging;
            await Task.Run(() => WriteSongInfoAsync(staging, song, token), token);
            token.ThrowIfCancellationRequested();
            File.Move(staging, finalPath); // Never replace a file created by another application.
            tempPath = null;
            imported = true;
            ShowStatus("OnlineMusicLibrary_DownloadCompleted", Path.GetFileName(finalPath));
            await NotifyAsync(() => ShowCompletionNotificationAsync(song.Title, finalPath));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            ShowStatus("OnlineMusicLibrary_DownloadCancelled", info.Title);
            await NotifyAsync(ShowCancelNotificationAsync);
        }
        catch (Exception ex)
        {
            _logger.ZLogInformation(ex, $"下载{info.Title}失败");
            ShowStatus("OnlineMusicLibrary_DownloadFailed", info.Title);
            await NotifyAsync(() => ShowErrorNotificationAsync(info.Title));
        }
        finally
        {
            if (tempPath is not null)
            {
                try { File.Delete(tempPath); }
                catch (Exception ex) { _logger.ZLogInformation(ex, $"清理临时下载文件失败"); }
            }
            if (suppressWatcher) Data.IsMusicProcessing = false;
            Interlocked.CompareExchange(ref _currentDownloadCts, null, request);
            if (imported) _ = Data.MusicLibrary.LoadLibraryAgainAsync();
        }
    }

    private static string DetectAudioExtension(string path, string? declared)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[12];
        stream.ReadExactly(header);
        if (header.StartsWith("fLaC"u8)) return ".flac";
        if (header.StartsWith("RIFF"u8) && header[8..].StartsWith("WAVE"u8)) return ".wav";
        if (header.StartsWith("OggS"u8)) return declared == ".opus" ? ".opus" : ".ogg";
        if (header[4..].StartsWith("ftyp"u8)) return ".m4a";
        if (header.StartsWith("MAC "u8)) return ".ape";
        if (header[0] == 0xFF && (header[1] & 0xF6) == 0xF0) return ".aac";
        if (header.StartsWith("ID3"u8) || (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0))
            return declared is ".flac" or ".aac" ? declared : ".mp3";
        throw new InvalidDataException("下载内容不是受支持的音频文件");
    }

    private static async Task DownloadFileWithProgressAsync(
        string url,
        string savePath,
        IProgress<int> progress,
        CancellationToken cancellationToken
    )
    {
        using var response = await _sharedHttpClient.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;
        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(
            savePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 8192,
            useAsync: true
        );

        var buffer = new byte[8192];
        var totalRead = 0L;
        var lastProgressUpdate = 0;
        var lastUpdateTime = DateTime.UtcNow;

        // 立即报告0%进度
        progress.Report(0);

        int bytesRead;
        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            totalRead += bytesRead;

            if (totalBytes.HasValue)
            {
                // 计算进度，但最高只到99%
                var actualProgress = (int)(totalRead * 100 / totalBytes.Value);
                var progressPercentage = Math.Min(actualProgress, 99);
                var now = DateTime.UtcNow;

                // 优化的进度更新逻辑
                if (
                    ShouldUpdateProgress(
                        progressPercentage,
                        lastProgressUpdate,
                        now,
                        lastUpdateTime
                    )
                )
                {
                    lastProgressUpdate = progressPercentage;
                    lastUpdateTime = now;
                    progress.Report(progressPercentage);
                }
            }
        }

        // 下载完成但不报告100%，保持在99%
        progress.Report(99);
    }

    public static async Task CancelCurrentDownloadAsync()
    {
        var current = Volatile.Read(ref _currentDownloadCts);
        if (current is null) return;
        try { await current.CancelAsync(); }
        catch (ObjectDisposedException) { } // Completed just before cancellation.
    }

    private static bool ShouldUpdateProgress(
        int current,
        int last,
        DateTime now,
        DateTime lastUpdate
    )
    {
        var timeSinceLastUpdate = (now - lastUpdate).TotalMilliseconds;

        return current > last
            && (
                current - last >= 1 && timeSinceLastUpdate >= 250 // 常规更新：1%且250ms
                || current - last >= 10 // 强制更新：每10%
                || timeSinceLastUpdate >= 1000 // 最长1秒必须更新一次
            );
    }

    public static async Task WriteSongInfoAsync(
        string savePath,
        IDetailedOnlineSongInfo detailedInfo,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            ATL.Settings.ID3v2_tagSubVersion = 3;
            var musicFile = new Track(savePath)
            {
                Title = detailedInfo.Title,
                Album = detailedInfo.Album,
                Artist = detailedInfo.ArtistsStr,
                Composer = detailedInfo.ArtistsStr,
                AlbumArtist = detailedInfo.AlbumArtistsStr,
                Year = int.TryParse(detailedInfo.YearStr, out var year) ? year : 0,
            };
            musicFile.Lyrics.Clear();
            musicFile.Lyrics.Add(new LyricsInfo { UnsynchronizedLyrics = detailedInfo.Lyric });
            if (!string.IsNullOrEmpty(detailedInfo.CoverPath))
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(12));
                    var bytes = await _sharedHttpClient.GetByteArrayAsync(detailedInfo.CoverPath, timeout.Token);
                    var picture = PictureInfo.fromBinaryData(bytes);
                    musicFile.EmbeddedPictures.Clear();
                    musicFile.EmbeddedPictures.Add(picture);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.ZLogInformation(ex, $"封面不可用，继续保存音频");
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (!await musicFile.SaveAsync())
            {
                throw new Exception($"保存{detailedInfo.Title}歌曲信息失败");
            }
        }
        catch (Exception ex)
        {
            _logger.ZLogError(ex, $"写入{detailedInfo.Title}歌曲信息失败");
            throw; // 重新抛出异常以便上层处理
        }
    }

    // 通知相关方法
    private static async Task ShowStartNotificationAsync(string title)
    {
        var notification = new AppNotificationBuilder()
            .AddText("OnlineMusicLibrary_DownloadingSong".GetLocalized())
            .AddProgressBar(
                new AppNotificationProgressBar { Title = title }
                    .BindValue()
                    .BindValueStringOverride()
                    .BindStatus()
            )
            .AddButton(
                new AppNotificationButton("OnlineMusicLibrary_Cancel".GetLocalized()).AddArgument(
                    "CancelAction",
                    "Cancel"
                )
            )
            .BuildNotification();

        var data = new AppNotificationProgressData(1)
        {
            Title = title,
            Value = 0,
            ValueStringOverride = $"{"OnlineMusicLibrary_Progress".GetLocalized()}: 0%",
            Status = "OnlineMusicLibrary_StartDownloading".GetLocalized(),
        };

        notification.Tag = "OnlineMusicDownload";
        notification.Group = "Downloads";
        notification.Progress = data;

        await AppNotificationManager.Default.RemoveByTagAndGroupAsync("OnlineMusicDownload", "Downloads");
        AppNotificationManager.Default.Show(notification);
    }

    private static async Task UpdateProgressAsync(string title, int progress)
    {
        var data = new AppNotificationProgressData((uint)progress + 2)
        {
            Title = title,
            Value = progress / 100.0,
            ValueStringOverride = $"{"OnlineMusicLibrary_Progress".GetLocalized()}: {progress}%",
            Status =
                progress < 99
                    ? "OnlineMusicLibrary_Downloading".GetLocalized()
                    : "OnlineMusicLibrary_Processing".GetLocalized(), // 99%时显示"正在处理"
        };

        await AppNotificationManager.Default.UpdateAsync(data, "OnlineMusicDownload", "Downloads");
    }

    private static async Task ShowCompletionNotificationAsync(string title, string savePath)
    {
        await AppNotificationManager.Default.RemoveByTagAndGroupAsync("OnlineMusicDownload", "Downloads");

        var directoryPath = Path.GetDirectoryName(savePath) ?? savePath;
        var notification = new AppNotificationBuilder()
            .AddText("OnlineMusicLibrary_DownloadCompleted".GetLocalized())
            .AddText(title)
            .AddButton(
                new AppNotificationButton(
                    "OnlineMusicLibrary_OpenFolder".GetLocalized()
                ).SetInvokeUri(new Uri($"file:///{directoryPath}"))
            )
            .BuildNotification();

        AppNotificationManager.Default.Show(notification);
    }

    private static async Task ShowCancelNotificationAsync()
    {
        await AppNotificationManager.Default.RemoveByTagAndGroupAsync("OnlineMusicDownload", "Downloads");

        var notification = new AppNotificationBuilder()
            .AddText("OnlineMusicLibrary_DownloadCancelled".GetLocalized())
            .BuildNotification();

        AppNotificationManager.Default.Show(notification);
    }

    private static async Task ShowErrorNotificationAsync(string title)
    {
        await AppNotificationManager.Default.RemoveByTagAndGroupAsync("OnlineMusicDownload", "Downloads");

        var notification = new AppNotificationBuilder()
            .AddText("OnlineMusicLibrary_DownloadFailed".GetLocalized())
            .AddText(title)
            .BuildNotification();

        AppNotificationManager.Default.Show(notification);
    }

    public static void CancelCurrentDownload()
    {
        _ = CancelCurrentDownloadAsync();
    }

    private static string GetUniqueFilePath(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? "";
        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);

        for (var count = 1; ; count++)
        {
            var uniquePath = Path.Combine(directory, $"{fileNameWithoutExt}({count}){extension}");
            if (!File.Exists(uniquePath))
            {
                return uniquePath;
            }
        }
    }

    /// <summary>
    /// 规范化文件名
    /// </summary>
    /// <param name="name"></param>
    /// <param name="replacement"></param>
    /// <returns></returns>
    private static string SanitizeFileName(string name, char replacement = '_')
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Untitled";
        }

        char[] invalids =
        [
            .. Path.GetInvalidFileNameChars()
                .Concat([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar])
                .Distinct(),
        ];

        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            sb.Append(invalids.Contains(ch) ? replacement : ch);
        }
        var result = sb.ToString().Trim();

        // 避免文件名以点开头或尾部包含空白，限制长度
        if (result.Length == 0)
        {
            result = "Untitled";
        }
        else if (result.Length > 200)
        {
            result = result[..200];
        }
        return result;
    }

    private static async Task<string> LoadSongDownloadLocationAsync()
    {
        var localSettingsService = App.GetService<ILocalSettingsService>();
        var location = await localSettingsService.ReadSettingAsync<string>("SongDownloadLocation");

        if (!string.IsNullOrWhiteSpace(location))
        {
            return location;
        }

        location = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic, Environment.SpecialFolderOption.Create);
        return location;
    }
}
