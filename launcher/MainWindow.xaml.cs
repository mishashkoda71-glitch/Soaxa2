using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace SOAXA2.Launcher;

public partial class MainWindow : Window
{
    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SOAXA2", "Configs", "settings.json");

    private bool _loading;

    private sealed record DeviceProfile(string Id, string Name, string Manufacturer, string Model);
    private sealed class LauncherSettings
    {
        public string DeviceProfileId { get; set; } = "custom";
        public string Manufacturer { get; set; } = "Custom";
        public string Model { get; set; } = "SOAXA2 Virtual Device";
        public string AndroidVersion { get; set; } = "Android image not installed";
        public int CpuCores { get; set; } = 4;
        public int RamMiB { get; set; } = 4096;
        public string Resolution { get; set; } = "1920x1080";
        public int DensityDpi { get; set; } = 240;
        public string Renderer { get; set; } = "Auto";
        public int FpsLimit { get; set; } = 120;
        public bool ShowFps { get; set; }
    }

    private readonly List<DeviceProfile> _profiles =
    [
        new("custom", "Собственное устройство", "Custom", "SOAXA2 Virtual Device"),
        new("samsung", "Samsung Galaxy (шаблон)", "Samsung", "Укажите модель"),
        new("pixel", "Google Pixel (шаблон)", "Google", "Укажите модель"),
        new("xiaomi", "Xiaomi (шаблон)", "Xiaomi", "Укажите модель"),
        new("asus-rog", "ASUS ROG Phone (шаблон)", "ASUS", "Укажите модель"),
        new("oneplus", "OnePlus (шаблон)", "OnePlus", "Укажите модель")
    ];

    public MainWindow()
    {
        InitializeComponent();
        InitializeOptions();
        LoadSettings();
    }

    private void InitializeOptions()
    {
        DeviceProfileCombo.ItemsSource = _profiles;
        AndroidVersionCombo.ItemsSource = new[]
        {
            "Android image not installed", "Android 15", "Android 14",
            "Android 13", "Android 12"
        };
        CpuCoresCombo.ItemsSource = new[] { 1, 2, 4, 6, 8, 10, 12 };
        ResolutionCombo.ItemsSource = new[]
        {
            "1280x720", "1600x900", "1920x1080", "2560x1440",
            "1080x1920", "1440x2560", "Custom"
        };
        RendererCombo.ItemsSource = new[]
        {
            "Auto", "Software (fallback)", "VirGL (if supported)",
            "ANGLE (if supported)"
        };
        FpsCombo.ItemsSource = new[] { 30, 60, 90, 120, 144, 165, 240,  unlimitedFps() };
    }

    private static int unlimitedFps() => 0;

    private void LoadSettings()
    {
        _loading = true;
        try
        {
            LauncherSettings settings = new();
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath);
                settings = JsonSerializer.Deserialize<LauncherSettings>(json) ?? new();
            }

            DeviceProfileCombo.SelectedItem =
                _profiles.FirstOrDefault(p => p.Id == settings.DeviceProfileId) ?? _profiles[0];
            ManufacturerText.Text = settings.Manufacturer;
            ModelText.Text = settings.Model;
            AndroidVersionCombo.SelectedItem = settings.AndroidVersion;
            CpuCoresCombo.SelectedItem = settings.CpuCores;
            RamText.Text = settings.RamMiB.ToString();
            ResolutionCombo.SelectedItem = settings.Resolution;
            DpiText.Text = settings.DensityDpi.ToString();
            RendererCombo.SelectedItem = settings.Renderer;
            FpsCombo.SelectedItem = settings.FpsLimit;
            ShowFpsCheck.IsChecked = settings.ShowFps;
            StatusText.Text = "Настройки загружены";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось загрузить настройки: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private void DeviceProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DeviceProfileCombo.SelectedItem is not DeviceProfile profile)
            return;

        ManufacturerText.Text = profile.Manufacturer;
        ModelText.Text = profile.Model;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(RamText.Text, out int ram) || ram < 1024 || ram > 65536)
        {
            MessageBox.Show("RAM должна быть числом от 1024 до 65536 МБ.",
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(DpiText.Text, out int dpi) || dpi < 72 || dpi > 1000)
        {
            MessageBox.Show("DPI должен быть числом от 72 до 1000.",
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var profile = DeviceProfileCombo.SelectedItem as DeviceProfile ?? _profiles[0];
        var settings = new LauncherSettings
        {
            DeviceProfileId = profile.Id,
            Manufacturer = ManufacturerText.Text.Trim(),
            Model = ModelText.Text.Trim(),
            AndroidVersion = AndroidVersionCombo.SelectedItem?.ToString() ?? "Android image not installed",
            CpuCores = (int?)CpuCoresCombo.SelectedItem ?? 4,
            RamMiB = ram,
            Resolution = ResolutionCombo.SelectedItem?.ToString() ?? "1920x1080",
            DensityDpi = dpi,
            Renderer = RendererCombo.SelectedItem?.ToString() ?? "Auto",
            FpsLimit = (int?)FpsCombo.SelectedItem ?? 120,
            ShowFps = ShowFpsCheck.IsChecked == true
        };

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, options));
            StatusText.Text = "Сохранено: " + _settingsPath;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось сохранить настройки. " + ex.Message,
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
