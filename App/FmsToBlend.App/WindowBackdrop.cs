using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace FmsToBlend.App;

internal static class WindowBackdrop
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmwcpRound = 2;
    private const int DwmsbtNone = 1;
    private const int DwmsbtMainWindow = 2;

    public static bool SupportsFluent => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    public static bool SupportsBackdrop => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

    public static void Apply(Window window, bool dark)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var source = HwndSource.FromHwnd(hwnd);
        var surface = (Color)window.FindResource("WindowSurfaceColor");

        SetDarkTitleBar(hwnd, dark);
        SetCorner(hwnd, DwmwcpRound);

        if (SupportsFluent && SupportsBackdrop && TrySetBackdrop(hwnd, DwmsbtMainWindow))
        {
            if (source?.CompositionTarget != null)
            {
                source.CompositionTarget.BackgroundColor = Colors.Transparent;
            }
            ExtendFrame(hwnd, true);
            window.Background = Brushes.Transparent;
            return;
        }

        TrySetBackdrop(hwnd, DwmsbtNone);
        ExtendFrame(hwnd, false);
        if (source?.CompositionTarget != null)
        {
            source.CompositionTarget.BackgroundColor = surface;
        }
        window.Background = new SolidColorBrush(surface);
    }

    public static void ApplyDialog(Window window, bool dark)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        SetDarkTitleBar(hwnd, dark);
        SetCorner(hwnd, DwmwcpRound);
    }

    private static void SetDarkTitleBar(IntPtr hwnd, bool dark)
    {
        int flag = dark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref flag, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref flag, sizeof(int));
        }
    }

    private static void SetCorner(IntPtr hwnd, int preference)
    {
        if (SupportsFluent)
        {
            DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }
    }

    private static bool TrySetBackdrop(IntPtr hwnd, int backdrop)
    {
        if (!SupportsBackdrop)
        {
            return false;
        }
        return DwmSetWindowAttribute(hwnd, DwmwaSystemBackdropType, ref backdrop, sizeof(int)) == 0;
    }

    private static void ExtendFrame(IntPtr hwnd, bool extend)
    {
        var margins = extend
            ? new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 }
            : default;
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
}
