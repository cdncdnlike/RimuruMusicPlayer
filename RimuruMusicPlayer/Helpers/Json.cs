using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using RimuruMusicPlayer.Models;
using RimuruMusicPlayer.OnlineAPIs.CloudMusicAPI;
using Windows.UI;

namespace RimuruMusicPlayer.Helpers;

[JsonSerializable(typeof(LyricStyle))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(char))]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(ushort))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(ulong))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(float[]))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(Color))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(BriefLocalSongInfo))]
[JsonSerializable(typeof(BriefUnknownSongInfo))]
[JsonSerializable(typeof(BriefCloudOnlineSongInfo))]
[JsonSerializable(typeof(BriefQqSongInfo))]
[JsonSerializable(typeof(BriefKugouSongInfo))]
[JsonSerializable(typeof(Dictionary<string, string>))]
public sealed partial class JsonContext : JsonSerializerContext;

public static class Json
{
    public static async Task<T?> ToObjectAsync<T>(string value)
    {
        return await Task.Run(() =>
        {
            if (JsonContext.Default.GetTypeInfo(typeof(T)) is not JsonTypeInfo<T> jsonTypeInfo)
            {
                throw new ArgumentNullException(
                    nameof(T),
                    $"JsonSerializable特性中未声明 {typeof(T)}."
                );
            }
            return JsonSerializer.Deserialize(value, jsonTypeInfo);
        });
    }

    public static async Task<string> StringifyAsync(object value)
    {
        return await Task.Run(() =>
        {
            var type = value.GetType();
            var jsonTypeInfo = JsonContext.Default.GetTypeInfo(type);
            return jsonTypeInfo is null
                ? throw new ArgumentNullException(
                    nameof(value),
                    $"JsonSerializable特性中未声明 {type}."
                )
                : JsonSerializer.Serialize(value, jsonTypeInfo);
        });
    }
}
