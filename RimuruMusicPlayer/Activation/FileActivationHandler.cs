using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using RimuruMusicPlayer.Models;
using Windows.Storage;

namespace RimuruMusicPlayer.Activation;

/// <summary>
/// 处理通过文件关联启动应用程序的激活器
/// </summary>
public sealed class FileActivationHandler : ActivationHandler<LaunchActivatedEventArgs>
{
    // Explorer passes paths as command-line arguments to an unpackaged EXE.
    private static IEnumerable<string> GetAudioPaths()
    {
        var files = AppInstance.GetCurrent().GetActivatedEventArgs()?.Data
            is Windows.ApplicationModel.Activation.IFileActivatedEventArgs fileArgs
            ? fileArgs.Files.OfType<StorageFile>().Select(file => file.Path)
            : Environment.GetCommandLineArgs().Skip(1);
        return files.Where(path =>
            Data.SupportedAudioTypes.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
            && File.Exists(path)
        );
    }

    protected override bool CanHandleInternal(LaunchActivatedEventArgs args) => GetAudioPaths().Any();

    protected async override Task HandleInternalAsync(LaunchActivatedEventArgs args)
    {
        Data.IsFileActivationLaunch = true;
        var paths = GetAudioPaths().Select(Path.GetFullPath).ToArray();
        await WaitForInitializationAsync();
        var musicFiles = await Task.Run(() => paths
            .Select(path => new BriefLocalSongInfo(path, Path.GetDirectoryName(path) ?? ""))
            .Where(song => song.IsPlayAvailable)
            .ToList());
        if (musicFiles.Count > 0)
        {
            PlayMusicFiles(musicFiles);
        }
    }

    /// <summary>
    /// 等待应用程序初始化完成
    /// </summary>
    private static async Task WaitForInitializationAsync()
    {
        // 等待数据对象初始化
        await Data.MusicPlayer.WhenLoadedAsync();

        // 再等待一小段时间确保UI完全加载
        await Task.Delay(500);
    }

    /// <summary>
    /// 播放音乐文件
    /// </summary>
    private static void PlayMusicFiles(List<BriefLocalSongInfo> musicFiles)
    {
        Data.PlayQueueManager.SetNormalPlayQueue("LocalSongs:Part", musicFiles);
        Data.MusicPlayer.PlaySongByInfo(musicFiles[0]);
        Data.RootPlayBarViewModel?.DetailModeUpdate();
    }
}
