using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FmsToBlend.App;

public sealed class AppPreset
{
    public string Name { get; set; } = string.Empty;
    public AppSettings Settings { get; set; } = new();

    [JsonIgnore]
    public string Summary
    {
        get
        {
            int index = Math.Clamp(Settings.DownsampleIndex, 0, MainWindow.Steps.Length - 1);
            string format = Settings.FormatIndex switch
            {
                1 => ".glb",
                2 => ".obj",
                _ => ".blend"
            };
            return $"降采样 {MainWindow.Steps[index]} · 海平面 {Settings.SeaLevel} · {format}";
        }
    }
}

internal static class PresetStore
{
    private static string FilePath => Path.Combine(AppSettings.DirectoryPath, "presets.json");

    public static List<AppPreset> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<List<AppPreset>>(File.ReadAllText(FilePath)) ?? [];
            }
        }
        catch
        {
        }

        return [];
    }

    public static void Save(List<AppPreset> presets)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.DirectoryPath);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(presets, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }
}
