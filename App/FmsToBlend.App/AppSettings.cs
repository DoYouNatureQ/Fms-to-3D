using System.IO;
using System.Text.Json;

namespace FmsToBlend.App;

public sealed class AppSettings
{
    public int DownsampleIndex { get; set; } = 3;
    public string SeaLevel { get; set; } = "17";
    public string VerticalScale { get; set; } = "10";
    public string HorizontalScale { get; set; } = "1";
    public string Smoothing { get; set; } = "6";
    public string RiverDepth { get; set; } = "1";
    public string BeachWidth { get; set; } = "40";
    public string DetailNoise { get; set; } = "0";
    public bool? UseRivers { get; set; } = true;
    public bool? UseBiomeColors { get; set; } = true;
    public bool? IncludeWater { get; set; } = true;
    public int FormatIndex { get; set; } = 2;

    internal static string DirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FmsToBlend");

    private static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
        }
        catch
        {
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }
}
