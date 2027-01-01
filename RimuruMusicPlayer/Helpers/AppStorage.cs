using Windows.Storage;

namespace RimuruMusicPlayer.Helpers;

internal static class AppStorage
{
    public static string RootPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RimuruMusicPlayer"
    );

    public static StorageFolder LocalFolder { get; private set; } = null!;

    public static async Task InitializeAsync()
    {
        var path = Directory.CreateDirectory(Path.Combine(RootPath, "ApplicationData")).FullName;
        LocalFolder = await StorageFolder.GetFolderFromPathAsync(path);
    }

    public static async Task ClearAsync()
    {
        // Only reset this application's state, never the user's music or download folders.
        foreach (var name in new[] { "LocalSettings.json", "MusicFolders.json", "LibraryData",
            "PlayQueueData", "PlaylistData", "PlaylistM3u8Data", "PlaylistCover" })
        {
            if (await LocalFolder.TryGetItemAsync(name) is { } item)
            {
                await item.DeleteAsync();
            }
        }
    }
}
