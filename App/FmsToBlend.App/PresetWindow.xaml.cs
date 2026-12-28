using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FmsToBlend.App;

public partial class PresetWindow : Window
{
    public PresetWindow(AppPreset preset)
    {
        InitializeComponent();
        FocusHelper.Attach(this);
        PresetTitle.Text = preset.Name;
        BuildRows(preset);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowBackdrop.ApplyDialog(this, ThemeManager.IsDark);
    }

    private static DependencyObject? ParentOf(DependencyObject d)
    {
        DependencyObject? parent = VisualTreeHelper.GetParent(d);
        return parent ?? LogicalTreeHelper.GetParent(d);
    }

    private static bool HasAncestor(DependencyObject? source, Func<DependencyObject, bool> match)
    {
        for (DependencyObject? d = source; d is not null; d = ParentOf(d))
        {
            if (match(d))
            {
                return true;
            }
        }

        return false;
    }

    private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!HasAncestor(e.OriginalSource as DependencyObject, d => d is UIElement { Focusable: true }))
        {
            Focus();
        }
    }

    private void OnWindowMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (HasAncestor(e.OriginalSource as DependencyObject, d => d is ButtonBase or ComboBoxItem))
        {
            Focus();
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Focus();
        }
    }

    private void BuildRows(AppPreset preset)
    {
        AppSettings s = preset.Settings;
        (string Label, string Value)[] rows =
        [
            ("降采样", MainWindow.Steps[Math.Clamp(s.DownsampleIndex, 0, MainWindow.Steps.Length - 1)].ToString()),
            ("海平面阈值", s.SeaLevel),
            ("垂直夸张", s.VerticalScale),
            ("水平比例", s.HorizontalScale),
            ("平滑半径", s.Smoothing),
            ("河流雕刻", OnOff(s.UseRivers)),
            ("河道深度", s.RiverDepth),
            ("海滩宽度", s.BeachWidth),
            ("地貌细节噪声", s.DetailNoise),
            ("群系配色", OnOff(s.UseBiomeColors)),
            ("水面平面", OnOff(s.IncludeWater)),
            ("输出格式", s.FormatIndex switch { 1 => ".glb", 2 => ".obj", _ => ".blend" })
        ];

        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0)
            {
                RowsPanel.Children.Add(new Border
                {
                    Height = 1,
                    Background = (Brush)FindResource("DividerBrush")
                });
            }

            Grid row = new() { MinHeight = 42 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock label = new()
            {
                Text = rows[i].Label,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center
            };

            TextBlock value = new()
            {
                Text = rows[i].Value,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap
            };

            Grid.SetColumn(value, 1);
            row.Children.Add(label);
            row.Children.Add(value);
            RowsPanel.Children.Add(row);
        }
    }

    private static string OnOff(bool? value) => value == true ? "开" : "关";

    private void OnApply(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
