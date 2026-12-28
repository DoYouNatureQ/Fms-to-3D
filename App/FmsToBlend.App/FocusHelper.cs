using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FmsToBlend.App;

internal static class FocusHelper
{
    public static void Attach(Window window)
    {
        window.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!IsInteractive(e.OriginalSource as DependencyObject))
            {
                Keyboard.Focus(null);
            }
        };
    }

    private static bool IsInteractive(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TextBoxBase or ComboBox or ListBox)
            {
                return true;
            }
            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
}
