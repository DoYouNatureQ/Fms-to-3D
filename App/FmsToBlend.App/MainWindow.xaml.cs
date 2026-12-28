using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FmsToBlend.Core;
using Microsoft.Win32;

namespace FmsToBlend.App;

public partial class MainWindow : Window
{
    internal static readonly int[] Steps = [1, 2, 3, 4, 6, 8];

    private FmsMap? _map;
    private string? _sourcePath;
    private string? _blenderExe;
    private List<AppPreset> _presets = [];

    public MainWindow()
    {
        InitializeComponent();
        FocusHelper.Attach(this);
        SourceInitialized += (_, _) =>
        {
            ClampToScreen();
            WindowBackdrop.Apply(this, ThemeManager.IsDark);
        };
        ThemeManager.ThemeChanged += OnThemeChanged;

        ApplySettings(AppSettings.Load());
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            SaveSettings();
        };

        _presets = PresetStore.Load();
        RefreshPresetList();
        PresetList.SelectionChanged += (_, _) => UpdatePresetButtons();

        _blenderExe = BlenderConverter.FindBlender();
        BlendFormatItem.IsEnabled = _blenderExe is not null;
    }

    private void ApplySettings(AppSettings settings)
    {
        DownsampleBox.SelectedIndex = Math.Clamp(settings.DownsampleIndex, 0, DownsampleBox.Items.Count - 1);
        SeaLevelBox.Text = settings.SeaLevel;
        VerticalScaleBox.Text = settings.VerticalScale;
        HorizontalScaleBox.Text = settings.HorizontalScale;
        SmoothingBox.Text = settings.Smoothing;
        RiverDepthBox.Text = settings.RiverDepth;
        BeachWidthBox.Text = settings.BeachWidth;
        DetailBox.Text = settings.DetailNoise;
        RiverCheck.IsChecked = settings.UseRivers;
        BiomeColorCheck.IsChecked = settings.UseBiomeColors;
        WaterCheck.IsChecked = settings.IncludeWater;
        FormatBox.SelectedIndex = Math.Clamp(settings.FormatIndex, 0, FormatBox.Items.Count - 1);
    }

    private void SaveSettings()
    {
        CollectSettings().Save();
    }

    private AppSettings CollectSettings()
    {
        return new AppSettings
        {
            DownsampleIndex = DownsampleBox.SelectedIndex,
            SeaLevel = SeaLevelBox.Text,
            VerticalScale = VerticalScaleBox.Text,
            HorizontalScale = HorizontalScaleBox.Text,
            Smoothing = SmoothingBox.Text,
            RiverDepth = RiverDepthBox.Text,
            BeachWidth = BeachWidthBox.Text,
            DetailNoise = DetailBox.Text,
            UseRivers = RiverCheck.IsChecked,
            UseBiomeColors = BiomeColorCheck.IsChecked,
            IncludeWater = WaterCheck.IsChecked,
            FormatIndex = FormatBox.SelectedIndex
        };
    }

    private void RefreshPresetList()
    {
        PresetList.ItemsSource = null;
        PresetList.ItemsSource = _presets;
        PresetEmptyText.Visibility = _presets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdatePresetButtons();
    }

    private void UpdatePresetButtons()
    {
        bool hasSelection = PresetList.SelectedItem is AppPreset;
        ViewPresetButton.IsEnabled = hasSelection;
        ApplyPresetButton.IsEnabled = hasSelection;
        DeletePresetButton.IsEnabled = hasSelection;
    }

    private void OnPresetNameTextChanged(object sender, TextChangedEventArgs e)
    {
        SavePresetButton.IsEnabled = PresetNameBox.Text.Trim().Length > 0;
    }

    private void OnPresetNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SavePresetButton.IsEnabled)
        {
            SavePreset();
        }
    }

    private void OnOpenLicense(object sender, RoutedEventArgs e)
    {
        new LicenseWindow { Owner = this }.ShowDialog();
    }

    private void OnSavePreset(object sender, RoutedEventArgs e)
    {
        SavePreset();
    }

    private void SavePreset()
    {
        string name = PresetNameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show("请先输入参数存档名称", "保存失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _presets.RemoveAll(p => p.Name == name);
        _presets.Add(new AppPreset { Name = name, Settings = CollectSettings() });
        PresetStore.Save(_presets);
        RefreshPresetList();
        PresetList.SelectedItem = _presets.Last(p => p.Name == name);
    }

    private void OnApplyPreset(object sender, RoutedEventArgs e)
    {
        if (PresetList.SelectedItem is AppPreset preset)
        {
            ApplySettings(preset.Settings);
        }
    }

    private void OnViewPreset(object sender, RoutedEventArgs e)
    {
        if (PresetList.SelectedItem is not AppPreset preset)
        {
            return;
        }

        var window = new PresetWindow(preset) { Owner = this };
        if (window.ShowDialog() == true)
        {
            ApplySettings(preset.Settings);
        }
    }

    private void OnDeletePreset(object sender, RoutedEventArgs e)
    {
        if (PresetList.SelectedItem is not AppPreset preset)
        {
            return;
        }

        if (MessageBox.Show(this, $"确定删除参数存档“{preset.Name}”吗？", "删除存档",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            _presets.Remove(preset);
            PresetStore.Save(_presets);
            RefreshPresetList();
        }
    }

    private void OnThemeChanged()
    {
        WindowBackdrop.Apply(this, ThemeManager.IsDark);
    }

    private void ClampToScreen()
    {
        MaxHeight = Math.Min(MaxHeight, SystemParameters.WorkArea.Height - 16);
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

    private void SetDropHighlight(bool active)
    {
        DropZone.Background = (Brush)FindResource(active ? "SegHoverBrush" : "InputBrush");
        DropZone.BorderBrush = (Brush)FindResource(active ? "AccentBrush" : "InputStrokeBrush");
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        SetDropHighlight(true);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        Point p = e.GetPosition(this);
        if (p.X < 0 || p.Y < 0 || p.X > ActualWidth || p.Y > ActualHeight)
        {
            SetDropHighlight(false);
        }
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        SetDropHighlight(false);
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            LoadFile(files[0]);
        }
    }

    private void OnPickFile(object sender, MouseButtonEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "FMS 存档 (*.fms)|*.fms|所有文件 (*.*)|*.*",
            Title = "选择 FMS 存档"
        };

        if (dialog.ShowDialog() == true)
        {
            LoadFile(dialog.FileName);
        }
    }

    private void LoadFile(string path)
    {
        try
        {
            FmsMap map = FmsFile.Load(path);
            _map = map;
            _sourcePath = path;

            int maxHeight = map.HeightData.Max();
            int riverCells = map.CellRiver?.Count(r => r > 0) ?? 0;
            FileNameText.Text = Path.GetFileName(path);
            FileInfoText.Text = $"{map.Width} × {map.Height} 像素 | {map.CellCount} 单元格 | 高度 0–{maxHeight} | 建议海平面 {map.SeaLevelHint}"
                + (riverCells > 0 ? $" | 河网 {riverCells} 格" : " | 无河网数据");
            SeaLevelBox.Text = map.SeaLevelHint.ToString(CultureInfo.InvariantCulture);
            ExportButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _map = null;
            _sourcePath = null;
            ExportButton.IsEnabled = false;
            FileNameText.Text = "载入失败";
            FileInfoText.Text = ex.Message;
        }
    }

    private async void OnExport(object sender, RoutedEventArgs e)
    {
        if (_map is null || _sourcePath is null)
        {
            return;
        }

        int step = Steps[Math.Clamp(DownsampleBox.SelectedIndex, 0, Steps.Length - 1)];
        if (!float.TryParse(SeaLevelBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float seaLevel) ||
            !float.TryParse(VerticalScaleBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float verticalScale) ||
            !float.TryParse(HorizontalScaleBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float horizontalScale) ||
            !float.TryParse(SmoothingBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float smoothing) ||
            !float.TryParse(RiverDepthBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float riverDepth) ||
            !float.TryParse(BeachWidthBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float beachWidth) ||
            !float.TryParse(DetailBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float detail))
        {
            MessageBox.Show("参数格式不正确，请检查数值输入", "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ExportFormat format = FormatBox.SelectedIndex switch
        {
            1 => ExportFormat.Glb,
            2 => ExportFormat.Obj,
            _ => ExportFormat.Blend
        };

        string ext = format switch
        {
            ExportFormat.Glb => ".glb",
            ExportFormat.Obj => ".obj",
            _ => ".blend"
        };

        string filter = format switch
        {
            ExportFormat.Glb => "glTF 二进制 (*.glb)|*.glb",
            ExportFormat.Obj => "Wavefront OBJ (*.obj)|*.obj",
            _ => "Blender 工程 (*.blend)|*.blend"
        };

        var saveDialog = new SaveFileDialog
        {
            Filter = filter,
            FileName = Path.GetFileNameWithoutExtension(_sourcePath) + ext,
            Title = "导出地形模型"
        };

        if (saveDialog.ShowDialog() != true)
        {
            return;
        }

        if (format == ExportFormat.Blend && _blenderExe is null)
        {
            MessageBox.Show("未检测到 Blender，无法导出 .blend", "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ExportButton.IsEnabled = false;
        ExportButton.Content = "正在导出…";

        var options = new TerrainOptions
        {
            Downsample = step,
            SeaLevel = seaLevel,
            VerticalScale = verticalScale,
            HorizontalScale = horizontalScale,
            Smoothing = smoothing,
            RiverDepth = riverDepth,
            BeachWidth = beachWidth,
            DetailNoise = detail,
            UseRivers = RiverCheck.IsChecked == true,
            UseBiomeColors = BiomeColorCheck.IsChecked == true,
            IncludeWater = WaterCheck.IsChecked == true
        };

        try
        {
            ExportResult result = await Task.Run(() => Exporter.Export(_map, options, saveDialog.FileName, format));

            if (result.BlenderConversionPending)
            {
                string blendPath = saveDialog.FileName;
                string error = string.Empty;
                bool ok = await Task.Run(() => BlenderConverter.Convert(_blenderExe!, result.Path, blendPath, out error));
                if (File.Exists(result.Path))
                {
                    File.Delete(result.Path);
                }
                if (!ok)
                {
                    MessageBox.Show(error, "Blender 转换失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ExportButton.Content = "导出模型";
            ExportButton.IsEnabled = true;
        }
    }
}
