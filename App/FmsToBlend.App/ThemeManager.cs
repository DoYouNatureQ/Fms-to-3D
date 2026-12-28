using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace FmsToBlend.App;

internal static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";

    public static bool IsDark { get; private set; }

    public static event Action? ThemeChanged;

    public static void Initialize()
    {
        Apply(ResolveDark());
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public static void Shutdown()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            Apply(ResolveDark());
        }
    }

    private static bool ResolveDark()
    {
        string? overrideTheme = Environment.GetEnvironmentVariable("FMS_TO_3D_THEME");
        if (overrideTheme is "Dark")
        {
            return true;
        }
        if (overrideTheme is "Light")
        {
            return false;
        }
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }

    public static Color AccentColor
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(DwmKey);
                if (key?.GetValue("AccentColor") is int c)
                {
                    return Color.FromRgb((byte)(c & 0xFF), (byte)((c >> 8) & 0xFF), (byte)((c >> 16) & 0xFF));
                }
            }
            catch
            {
            }
            return Color.FromRgb(0x00, 0x67, 0xC0);
        }
    }

    private static void Apply(bool dark)
    {
        IsDark = dark;

        var palette = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Styles/WinUI3.{(dark ? "Dark" : "Light")}.xaml")
        };

        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var merged = app.Resources.MergedDictionaries;
        if (merged.Count > 0)
        {
            merged[0] = palette;
        }
        else
        {
            merged.Add(palette);
        }

        app.Resources["AccentBrush"] = new SolidColorBrush(AccentColor);
        ThemeChanged?.Invoke();
    }
}
