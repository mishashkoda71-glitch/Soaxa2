using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace SOAXA2.Launcher;

public partial class MainWindow : Window
{
    private string _instanceId = "default";
    private string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SOAXA2", "Configs", "settings.json");
    private FileStream? _instanceLock;
    private FileStream? _activeDiskLock;
    private readonly object _activeDiskLockSync = new();

    private bool _loading;
    private bool _snapshotOperationInProgress;
    private Process? _qemuProcess;
    private int _adbHostPort;
    private int _qmpPort;
    private readonly string _qemuLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SOAXA2", "Logs", "qemu-" + Guid.NewGuid().ToString("N") + ".log");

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
        public bool RootEnabled { get; set; } = false;
        public string QemuExecutablePath { get; set; } = "";
        public string AndroidDiskPath { get; set; } = "";
        public string AndroidIsoPath { get; set; } = "";
        public string AdbExecutablePath { get; set; } = "";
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

        try
        {
            _instanceId = ResolveInstanceId(Environment.GetCommandLineArgs());
            _settingsPath = ResolveSettingsPath(_instanceId);
            AcquireInstanceLock();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "SOAXA2 — экземпляр уже запущен или неверное имя",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            Application.Current.Shutdown();
            return;
        }

        InitializeOptions();
        DllModuleRootText.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "SOAXA2", "Modules", "DLL");
        InstanceNameText.Text = _instanceId == "default" ? "gaming-2" : _instanceId + "-copy";
        LoadSettings();
    }

    private static string ResolveInstanceId(string[] arguments)
    {
        int optionIndex = Array.FindIndex(arguments, value =>
            string.Equals(value, "--instance", StringComparison.OrdinalIgnoreCase));
        if (optionIndex < 0)
            return "default";
        if (optionIndex + 1 >= arguments.Length)
            throw new ArgumentException("После --instance укажи имя экземпляра SOAXA2.");

        string instanceId = arguments[optionIndex + 1].Trim();
        if (!IsValidInstanceId(instanceId))
            throw new ArgumentException("Имя экземпляра: 1–32 символа, только латинские буквы, цифры, дефис и подчёркивание.");
        return instanceId;
    }

    private static bool IsValidInstanceId(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 32 &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string ResolveSettingsPath(string instanceId)
    {
        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SOAXA2");
        return string.Equals(instanceId, "default", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(root, "Configs", "settings.json")
            : Path.Combine(root, "Instances", instanceId, "settings.json");
    }

    private void AcquireInstanceLock()
    {
        string directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("Не удалось определить папку настроек экземпляра.");
        Directory.CreateDirectory(directory);
        string lockPath = Path.Combine(directory, "instance.lock");
        try
        {
            _instanceLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new IOException(
                $"Экземпляр «{_instanceId}» уже открыт в другом окне. Используй другое имя для отдельного экземпляра.", ex);
        }
    }

    private void AcquireActiveDiskLock(string diskPath)
    {
        lock (_activeDiskLockSync)
        {
            if (_activeDiskLock is not null)
                throw new InvalidOperationException("Этот экземпляр уже удерживает блокировку виртуального диска.");
            _activeDiskLock = QemuDiskLockService.AcquireExclusive(diskPath);
        }
    }

    private void ReleaseActiveDiskLock()
    {
        lock (_activeDiskLockSync)
        {
            _activeDiskLock?.Dispose();
            _activeDiskLock = null;
        }
    }

    private void OpenNewInstanceButton_Click(object sender, RoutedEventArgs e)
    {
        string instanceId = InstanceNameText.Text.Trim();
        if (!IsValidInstanceId(instanceId))
        {
            MessageBox.Show("Имя экземпляра: 1–32 символа, только латинские буквы, цифры, дефис и подчёркивание.",
                "SOAXA2 — экземпляры", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.Equals(instanceId, _instanceId, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Укажи другое имя: этот экземпляр уже открыт.",
                "SOAXA2 — экземпляры", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string executable = Environment.ProcessPath
                ?? throw new InvalidOperationException("Не удалось определить путь к SOAXA2.");
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false
            };
            if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet",
                    StringComparison.OrdinalIgnoreCase))
                startInfo.ArgumentList.Add(typeof(MainWindow).Assembly.Location);
            startInfo.ArgumentList.Add("--instance");
            startInfo.ArgumentList.Add(instanceId);

            _ = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Windows не запустил новый экземпляр SOAXA2.");
            StatusText.Text = $"Открывается отдельный экземпляр «{instanceId}». Выбери для него другой QCOW2-диск.";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось открыть отдельный экземпляр: " + ex.Message,
                "SOAXA2 — экземпляры", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void InitializeOptions()
    {
        DeviceProfileCombo.ItemsSource = _profiles;
        AndroidVersionCombo.ItemsSource = new[] { "Определяется выбранным Android-образом" };
        AndroidVersionCombo.SelectedIndex = 0;
        int logicalCpuCount = Math.Max(1, Environment.ProcessorCount);
        CpuCoresCombo.ItemsSource = new[] { 1, 2, 4, 6, 8, 10, 12 }
            .Where(cores => cores <= logicalCpuCount)
            .ToArray();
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
        FpsCombo.ItemsSource = new[] { 30, 60, 90, 120, 144, 165, 240 };
    }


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
            // Android version is determined by the selected guest image; this selector is not implemented yet.
            AndroidVersionCombo.SelectedIndex = 0;
            CpuCoresCombo.SelectedItem = CpuCoresCombo.Items.Cast<int>()
                .FirstOrDefault(cores => cores == settings.CpuCores);
            if (CpuCoresCombo.SelectedItem is null)
                CpuCoresCombo.SelectedIndex = CpuCoresCombo.Items.Count - 1;
            RamText.Text = Math.Clamp(settings.RamMiB, 1024, GetMaximumGuestRamMiB()).ToString();
            ResolutionCombo.SelectedItem = settings.Resolution;
            DpiText.Text = settings.DensityDpi.ToString();
            RendererCombo.SelectedItem = settings.Renderer;
            FpsCombo.SelectedItem = settings.FpsLimit;
            ShowFpsCheck.IsChecked = settings.ShowFps;
            RootEnabledCheck.IsChecked = settings.RootEnabled;
            QemuPathText.Text = settings.QemuExecutablePath;
            AndroidDiskPathText.Text = settings.AndroidDiskPath;
            AndroidIsoPathText.Text = settings.AndroidIsoPath;
            AdbPathText.Text = settings.AdbExecutablePath;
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

    private void BrowseQemuButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите QEMU",
            Filter = "QEMU executable (qemu-system-x86_64.exe)|qemu-system-x86_64.exe|Executable files (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
            QemuPathText.Text = dialog.FileName;
    }

    private void BrowseIsoButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите установочный ISO Android x86_64",
            Filter = "ISO images (*.iso)|*.iso|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
            AndroidIsoPathText.Text = dialog.FileName;
    }

    private void BrowseDiskButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите виртуальный диск Android",
            Filter = "QEMU QCOW2 disk (*.qcow2)|*.qcow2|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
            AndroidDiskPathText.Text = dialog.FileName;
    }

    private void BrowseAdbButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите Android Debug Bridge (adb.exe)",
            Filter = "ADB executable (adb.exe)|adb.exe|Executable files (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
            AdbPathText.Text = dialog.FileName;
    }

    private void BrowseApkButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выберите Android APK",
            Filter = "Android package (*.apk)|*.apk",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
            ApkPathText.Text = dialog.FileName;
    }

    private async void InstallApkButton_Click(object sender, RoutedEventArgs e)
    {
        string adb = AdbPathText.Text.Trim();
        string apk = ApkPathText.Text.Trim();

        if (_qemuProcess is not { HasExited: false })
        {
            MessageBox.Show("Сначала запусти SOAXA2 и дождись полной загрузки Android.",
                "SOAXA2 — установка APK", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!File.Exists(adb))
        {
            MessageBox.Show("Укажи существующий adb.exe из Android SDK Platform-Tools.",
                "SOAXA2 — ADB не найден", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!File.Exists(apk) || !string.Equals(Path.GetExtension(apk), ".apk",
                StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Выбери существующий файл приложения с расширением .apk.",
                "SOAXA2 — APK не выбран", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        InstallApkButton.IsEnabled = false;
        StatusText.Text = "Подключение к Android и установка APK…";
        try
        {
            string result = await ApkInstallService.InstallAsync(adb, apk, _adbHostPort);
            StatusText.Text = "APK установлен: " + Path.GetFileName(apk);
            MessageBox.Show(result, "SOAXA2 — установка завершена",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось установить APK.";
            MessageBox.Show(ex.Message, "SOAXA2 — ошибка установки",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            InstallApkButton.IsEnabled = true;
        }
    }

    private void CreateDiskButton_Click(object sender, RoutedEventArgs e)
    {
        string qemu = QemuPathText.Text.Trim();
        if (!File.Exists(qemu))
        {
            MessageBox.Show("Сначала укажи существующий qemu-system-x86_64.exe.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string qemuImg = Path.Combine(Path.GetDirectoryName(qemu)!, "qemu-img.exe");
        if (!File.Exists(qemuImg))
        {
            MessageBox.Show("Рядом с QEMU не найден qemu-img.exe. Укажи полную установку QEMU.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string defaultDisk = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SOAXA2", "VMs", "Android", "system.qcow2");
        var dialog = new SaveFileDialog
        {
            Title = "Создать виртуальный диск Android",
            Filter = "QEMU QCOW2 disk (*.qcow2)|*.qcow2",
            FileName = Path.GetFileName(defaultDisk),
            InitialDirectory = Path.GetDirectoryName(defaultDisk)
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            QemuProcessService.CreateDiskImage(qemuImg, dialog.FileName, 32);
            AndroidDiskPathText.Text = dialog.FileName;
            StatusText.Text = "Создан пустой QCOW2-диск 32 ГБ (динамически расширяемый).";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось создать виртуальный диск: " + ex.Message, "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void CloneTesterDiskButton_Click(object sender, RoutedEventArgs e)
    {
        if (_qemuProcess is { HasExited: false })
        {
            MessageBox.Show("Сначала полностью выключи Android. Нельзя клонировать диск работающей виртуальной машины.",
                "SOAXA2 — диск занят", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string source = AndroidDiskPathText.Text.Trim();
        string qemu = QemuPathText.Text.Trim();
        if (!File.Exists(source) || !File.Exists(qemu))
        {
            MessageBox.Show("Сначала выбери существующий Android QCOW2-диск и QEMU.",
                "SOAXA2 — не хватает файлов", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string qemuImg = Path.Combine(Path.GetDirectoryName(qemu)!, "qemu-img.exe");
        if (!File.Exists(qemuImg))
        {
            MessageBox.Show("Рядом с QEMU не найден qemu-img.exe.",
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Создать отдельный Android-диск для тестировщика",
            Filter = "QEMU QCOW2 disk (*.qcow2)|*.qcow2",
            FileName = "SOAXA2-Tester.qcow2",
            InitialDirectory = Path.GetDirectoryName(source)
        };
        if (dialog.ShowDialog() != true)
            return;

        string destination = dialog.FileName;
        CloneTesterDiskButton.IsEnabled = false;
        StatusText.Text = "Клонирование диска и проверка QCOW2… Не закрывай SOAXA2.";

        try
        {
            await Task.Run(() => QemuProcessService.CloneDiskImage(qemuImg, source, destination));
            AndroidDiskPathText.Text = destination;
            if (!SaveCurrentSettings(showSuccess: false))
            {
                AndroidDiskPathText.Text = source;
                StatusText.Text = "Клон создан, но настройки не сохранены. Выбери его вручную после исправления настроек.";
                MessageBox.Show(
                    "Копия диска создана и проверена, но SOAXA2 не смог сохранить новый активный путь. " +
                    "Исходный диск оставлен выбранным. Клон находится здесь:\n" + destination,
                    "SOAXA2 — настройки не сохранены",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            StatusText.Text = "Диск тестировщика готов: " + destination;
            MessageBox.Show(
                "Создана и проверена отдельная копия Android-диска. Теперь установка игр и вход в аккаунты будут сохраняться в этой копии. " +
                "Чтобы вернуться к основному Android, снова выбери исходный QCOW2-файл.",
                "SOAXA2 — профиль тестировщика готов",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось создать копию диска.";
            MessageBox.Show(ex.Message, "SOAXA2 — ошибка клонирования",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            CloneTesterDiskButton.IsEnabled = true;
        }
    }

    private (string QemuImg, string Disk) GetSnapshotInputs()
    {
        if (_qemuProcess is { HasExited: false })
            throw new InvalidOperationException("Сначала полностью выключи Android. Нельзя менять снимки диска во время работы виртуальной машины.");

        string qemu = QemuPathText.Text.Trim();
        string disk = AndroidDiskPathText.Text.Trim();
        if (!File.Exists(qemu))
            throw new FileNotFoundException("Сначала укажи qemu-system-x86_64.exe.", qemu);

        string qemuImg = Path.Combine(Path.GetDirectoryName(qemu)!, "qemu-img.exe");
        if (!File.Exists(qemuImg))
            throw new FileNotFoundException("Рядом с QEMU не найден qemu-img.exe.", qemuImg);
        if (!File.Exists(disk))
            throw new FileNotFoundException("Выбранный Android QCOW2-диск не найден.", disk);
        return (qemuImg, disk);
    }

    private async void CreateSnapshotButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBeginSnapshotOperation())
            return;

        try
        {
            var (qemuImg, disk) = GetSnapshotInputs();
            string name = SnapshotNameText.Text.Trim();
            StatusText.Text = "Создание снимка QCOW2…";
            await QemuDiskSnapshotService.CreateAsync(qemuImg, disk, name);
            StatusText.Text = "Снимок создан: " + name;
            MessageBox.Show("Контрольная точка создана: " + name,
                "SOAXA2 — снимок диска", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось создать снимок диска.";
            MessageBox.Show(ex.Message, "SOAXA2 — снимки", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { EndSnapshotOperation(); }
    }

    private async void ListSnapshotsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBeginSnapshotOperation())
            return;

        try
        {
            var (qemuImg, disk) = GetSnapshotInputs();
            string result = await QemuDiskSnapshotService.ListAsync(qemuImg, disk);
            MessageBox.Show(string.IsNullOrWhiteSpace(result) ? "Снимков пока нет." : result,
                "SOAXA2 — снимки QCOW2", MessageBoxButton.OK, MessageBoxImage.Information);
            StatusText.Text = "Список снимков получен.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось получить список снимков.";
            MessageBox.Show(ex.Message, "SOAXA2 — снимки", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { EndSnapshotOperation(); }
    }

    private async void RestoreSnapshotButton_Click(object sender, RoutedEventArgs e)
    {
        string name = SnapshotNameText.Text.Trim();
        if (MessageBox.Show(
            $"Восстановить снимок «{name}»? Текущее состояние виртуального диска будет заменено состоянием выбранной контрольной точки. Сначала создай новый снимок, если хочешь сохранить текущее состояние.",
            "SOAXA2 — подтверждение восстановления",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        if (!TryBeginSnapshotOperation())
            return;

        try
        {
            var (qemuImg, disk) = GetSnapshotInputs();
            await QemuDiskSnapshotService.RestoreAsync(qemuImg, disk, name);
            StatusText.Text = "Восстановлен снимок: " + name;
            MessageBox.Show("Состояние диска восстановлено из снимка: " + name,
                "SOAXA2 — восстановление", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось восстановить снимок.";
            MessageBox.Show(ex.Message, "SOAXA2 — снимки", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { EndSnapshotOperation(); }
    }

    private async void DeleteSnapshotButton_Click(object sender, RoutedEventArgs e)
    {
        string name = SnapshotNameText.Text.Trim();
        if (MessageBox.Show($"Удалить снимок «{name}»? Это действие нельзя отменить.",
            "SOAXA2 — удаление снимка", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        if (!TryBeginSnapshotOperation())
            return;

        try
        {
            var (qemuImg, disk) = GetSnapshotInputs();
            await QemuDiskSnapshotService.DeleteAsync(qemuImg, disk, name);
            StatusText.Text = "Снимок удалён: " + name;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось удалить снимок.";
            MessageBox.Show(ex.Message, "SOAXA2 — снимки", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { EndSnapshotOperation(); }
    }

    private bool TryBeginSnapshotOperation()
    {
        if (_snapshotOperationInProgress)
            return false;

        _snapshotOperationInProgress = true;
        CreateSnapshotButtonState(false);
        return true;
    }

    private void EndSnapshotOperation()
    {
        _snapshotOperationInProgress = false;
        CreateSnapshotButtonState(true);
    }

    private void CreateSnapshotButtonState(bool enabled)
    {
        // Prevent overlapping QCOW2 snapshot commands while a disk operation is in progress.
        foreach (var button in FindVisualChildren<Button>(this))
        {
            if (button.Content?.ToString() is "Создать снимок" or "Список снимков" or
                "Восстановить снимок" or "Удалить снимок")
                button.IsEnabled = enabled;
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                yield return match;
            foreach (T descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    private async void StopAndroidButton_Click(object sender, RoutedEventArgs e)
    {
        if (_qemuProcess is not { HasExited: false } process)
        {
            StatusText.Text = "Android не запущен.";
            return;
        }

        StopAndroidButton.IsEnabled = false;
        try
        {
            await QemuProcessService.RequestGuestShutdownAsync(_qmpPort, TimeSpan.FromSeconds(10));
            StatusText.Text = "Запрос выключения отправлен Android. Ожидаю завершения…";
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                StatusText.Text = "Android корректно завершил работу.";
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "Android пока не завершил работу.";
                MessageBox.Show(
                    "Запрос выключения отправлен, но QEMU ещё работает. Попробуй выключить Android через меню питания гостевой системы. " +
                    "Не завершай процесс принудительно, пока виртуальный диск используется.",
                    "SOAXA2 — ожидание выключения",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось отправить запрос выключения.";
            MessageBox.Show(
                "Не удалось связаться с QEMU monitor: " + ex.Message +
                "\n\nВыключи Android через меню питания гостевой системы. Лаунчер нельзя закрыть, пока QEMU работает.",
                "SOAXA2 — выключение Android",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (process.HasExited)
                ReleaseActiveDiskLock();
            StopAndroidButton.IsEnabled = true;
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_qemuProcess is { HasExited: false })
        {
            e.Cancel = true;
            MessageBox.Show(
                "Сначала выключи Android кнопкой «Остановить Android» или через меню питания гостевой системы. " +
                "Лаунчер останется открыт, пока QEMU использует виртуальный диск.",
                "SOAXA2 — Android ещё работает",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ReleaseActiveDiskLock();
        _instanceLock?.Dispose();
        _instanceLock = null;
    }

    private void SaveHostReportButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string report = HostDiagnosticsService.CreateReport(
                QemuPathText.Text.Trim(),
                AndroidIsoPathText.Text.Trim(),
                AndroidDiskPathText.Text.Trim());

            var dialog = new SaveFileDialog
            {
                Title = "Сохранить отчёт диагностики SOAXA2",
                Filter = "Text report (*.txt)|*.txt",
                FileName = "SOAXA2-host-diagnostics.txt",
                AddExtension = true,
                DefaultExt = ".txt"
            };

            if (dialog.ShowDialog() != true)
                return;

            File.WriteAllText(dialog.FileName, report, System.Text.Encoding.UTF8);
            StatusText.Text = "Отчёт диагностики сохранён: " + dialog.FileName;
            MessageBox.Show("Отчёт сохранён. Его можно приложить к сообщению об ошибке.\n\n" +
                dialog.FileName, "SOAXA2 — диагностика", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось создать отчёт диагностики.";
            MessageBox.Show(ex.Message, "SOAXA2 — ошибка диагностики",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportDiagnosticBundleButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "Экспорт диагностического архива SOAXA2",
                Filter = "ZIP archive (*.zip)|*.zip",
                FileName = "SOAXA2-diagnostics.zip",
                AddExtension = true,
                DefaultExt = ".zip"
            };

            if (dialog.ShowDialog() != true)
                return;

            string report = HostDiagnosticsService.CreateReport(
                QemuPathText.Text.Trim(),
                AndroidIsoPathText.Text.Trim(),
                AndroidDiskPathText.Text.Trim());

            DiagnosticBundleService.Create(dialog.FileName, report, _qemuLogPath);
            StatusText.Text = "Диагностический архив сохранён: " + dialog.FileName;
            MessageBox.Show(
                "Архив создан. Перед отправкой проверь журналы: они могут содержать локальные пути и сведения об устройстве. " +
                "Файл настроек и данные аккаунтов в архив не включаются.\n\n" + dialog.FileName,
                "SOAXA2 — экспорт диагностики",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось создать диагностический архив.";
            MessageBox.Show(ex.Message, "SOAXA2 — ошибка экспорта",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void VerifyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string report = QemuProcessService.ValidateInstallation(
                QemuPathText.Text.Trim(), AndroidDiskPathText.Text.Trim());
            StatusText.Text = report.Replace(Environment.NewLine, " · ");
            MessageBox.Show(report, "Диагностика SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Диагностика: обнаружена проблема.";
            MessageBox.Show("Проверка не пройдена.\n\n" + ex.Message,
                "Диагностика SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void StartAndroidButton_Click(object sender, RoutedEventArgs e)
    {
        int maximumGuestRamMiB = GetMaximumGuestRamMiB();
        if (!int.TryParse(RamText.Text, out int ram) || ram < 1024 || ram > maximumGuestRamMiB ||
            !int.TryParse(DpiText.Text, out _))
        {
            MessageBox.Show($"RAM должна быть от 1024 до {maximumGuestRamMiB} МБ и DPI должен быть числом.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (RootEnabledCheck.IsChecked == true)
        {
            MessageBox.Show(
                "Root выбран, но KernelSU ещё не интегрирован в загрузочное ядро установленного Android-образа. " +
                "Чтобы не запускать систему без настоящего Root, выключи переключатель. " +
                "Поддержка Root появится после подготовки и проверки совместимого KernelSU-образа.",
                "SOAXA2 — KernelSU пока недоступен",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string qemu = QemuPathText.Text.Trim();
        string disk = AndroidDiskPathText.Text.Trim();
        if (!File.Exists(qemu))
        {
            MessageBox.Show("Укажите существующий qemu-system-x86_64.exe.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!File.Exists(disk))
        {
            MessageBox.Show("Укажите существующий Android-диск в формате QCOW2.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string iso = AndroidIsoPathText.Text.Trim();
        if (!string.IsNullOrWhiteSpace(iso) && !File.Exists(iso))
        {
            MessageBox.Show("Выбранный ISO-файл не найден.", "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int cores = (int?)CpuCoresCombo.SelectedItem ?? Math.Min(4, Environment.ProcessorCount);
        StartAndroidButton.IsEnabled = false;
        try
        {
            if (_qemuProcess is { HasExited: true } completedProcess)
            {
                completedProcess.Dispose();
                _qemuProcess = null;
                ReleaseActiveDiskLock();
            }

            if (_qemuProcess is { HasExited: false })
            {
                MessageBox.Show("SOAXA2 уже запущен. Сначала закрой текущее окно виртуальной машины.",
                    "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!SaveCurrentSettings(showSuccess: false))
                return;

            string validation = QemuProcessService.ValidateInstallation(qemu, disk);
            AcquireActiveDiskLock(disk);
            _adbHostPort = QemuProcessService.FindAvailableLoopbackPort();
            do { _qmpPort = QemuProcessService.FindAvailableLoopbackPort(); }
            while (_qmpPort == _adbHostPort);

            var startInfo = QemuProcessService.CreateStartInfo(qemu, disk, cores, ram,
                string.IsNullOrWhiteSpace(iso) ? null : iso, _adbHostPort, _qmpPort);
            Process startedProcess = QemuProcessService.Start(qemu, startInfo, _qemuLogPath);
            _qemuProcess = startedProcess;
            startedProcess.Exited += (_, _) =>
            {
                ReleaseActiveDiskLock();
                int exitCode;
                try { exitCode = startedProcess.ExitCode; }
                catch (InvalidOperationException) { return; }

                try
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!ReferenceEquals(_qemuProcess, startedProcess))
                            return;
                        StatusText.Text = $"Процесс QEMU завершился (код {exitCode}). Если Android не загрузился или закрылся неожиданно, проверь журнал: {_qemuLogPath}";
                    }));
                }
                catch (InvalidOperationException)
                {
                    // The window dispatcher may already be shutting down.
                }
            };

            await Task.Delay(1200);
            if (startedProcess.HasExited)
            {
                int exitCode = startedProcess.ExitCode;
                startedProcess.Dispose();
                _qemuProcess = null;
                ReleaseActiveDiskLock();
                throw new InvalidOperationException(
                    $"QEMU завершился сразу после запуска (код {exitCode}). Подробности в журнале: {_qemuLogPath}");
            }
            StatusText.Text = (string.IsNullOrWhiteSpace(iso)
                ? "QEMU запущен с виртуального диска. Ускорение: TCG. "
                : "Запущен установщик с ISO. После установки убери ISO и загружайся с диска. ")
                + validation.Replace(Environment.NewLine, " · ") + $" ADB: 127.0.0.1:{_adbHostPort}; QMP: 127.0.0.1:{_qmpPort}. Журнал: " + _qemuLogPath;
        }
        catch (Exception ex)
        {
            ReleaseActiveDiskLock();
            MessageBox.Show("Не удалось запустить QEMU: " + ex.Message, "SOAXA2",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            StartAndroidButton.IsEnabled = true;
        }
    }

    private string GetProfileDirectory()
    {
        if (string.Equals(_instanceId, "default", StringComparison.OrdinalIgnoreCase))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SOAXA2", "Profiles");
        }

        return Path.Combine(Path.GetDirectoryName(_settingsPath)!, "Profiles");
    }

    private string GetNamedProfilePath()
    {
        string name = ProfileNameText.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 40 ||
            name.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or ' ')))
            throw new ArgumentException("Имя профиля: до 40 символов, латинские буквы, цифры, пробел, дефис или подчёркивание.");
        string safeName = string.Join("_", name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Path.Combine(GetProfileDirectory(), safeName + ".json");
    }

    private void SaveProfileButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = GetNamedProfilePath();
            if (File.Exists(path) &&
                MessageBox.Show(
                    $"Профиль «{Path.GetFileNameWithoutExtension(path)}» уже существует. Перезаписать его?",
                    "SOAXA2 — подтверждение перезаписи",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            if (!SaveCurrentSettings(showSuccess: false))
                return;

            Directory.CreateDirectory(GetProfileDirectory());
            File.Copy(_settingsPath, path, overwrite: true);
            StatusText.Text = "Профиль сохранён: " + Path.GetFileName(path);
            MessageBox.Show("Профиль конфигурации сохранён локально. Данные Android-диска не копируются.",
                "SOAXA2 — профили", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось сохранить профиль.";
            MessageBox.Show(ex.Message, "SOAXA2 — профили", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LoadProfileButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = GetNamedProfilePath();
            if (!File.Exists(path))
                throw new FileNotFoundException("Профиль с таким именем не найден.", path);
            _ = JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Файл профиля не содержит корректные настройки SOAXA2.");
            if (MessageBox.Show(
                "Загрузить профиль? Текущие поля настроек будут заменены значениями из выбранного файла.",
                "SOAXA2 — загрузка профиля", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            File.Copy(path, _settingsPath, overwrite: true);
            LoadSettings();
            StatusText.Text = "Загружен профиль: " + Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось загрузить профиль.";
            MessageBox.Show(ex.Message, "SOAXA2 — профили", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DeleteProfileButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = GetNamedProfilePath();
            if (!File.Exists(path))
                throw new FileNotFoundException("Профиль с таким именем не найден.", path);
            if (MessageBox.Show("Удалить сохранённый профиль «" + Path.GetFileNameWithoutExtension(path) + "»?",
                "SOAXA2 — удаление профиля", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            File.Delete(path);
            StatusText.Text = "Профиль удалён: " + Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось удалить профиль.";
            MessageBox.Show(ex.Message, "SOAXA2 — профили", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshDllModulesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DllModuleList.ItemsSource = DllModuleCatalogService.List(DllModuleRootText.Text);
            StatusText.Text = "Каталог DLL обновлён.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось прочитать каталог DLL.";
            MessageBox.Show(ex.Message, "AXIOM Mod Center", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void EnableDllModuleButton_Click(object sender, RoutedEventArgs e)
    {
        SetDllModuleEnabled(enabled: true);
    }

    private void DisableDllModuleButton_Click(object sender, RoutedEventArgs e)
    {
        SetDllModuleEnabled(enabled: false);
    }

    private void SetDllModuleEnabled(bool enabled)
    {
        if (DllModuleList.SelectedItem is not DllModuleEntry selected)
        {
            MessageBox.Show("Сначала выбери DLL-модуль в списке.",
                "AXIOM Mod Center", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (selected.Enabled == enabled)
        {
            MessageBox.Show(enabled ? "Этот модуль уже находится в Installed." : "Этот модуль уже отключён.",
                "AXIOM Mod Center", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string action = enabled ? "переместить в Installed" : "переместить в Disabled";
        if (MessageBox.Show(
            $"Переместить {selected.Name} в папку {action}? Файл не будет загружен в игру.",
            "AXIOM Mod Center", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            DllModuleCatalogService.SetEnabled(DllModuleRootText.Text, selected.Name, enabled);
            DllModuleList.ItemsSource = DllModuleCatalogService.List(DllModuleRootText.Text);
            StatusText.Text = enabled ? "Модуль перемещён в Installed." : "Модуль перемещён в Disabled.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось переместить DLL-модуль.";
            MessageBox.Show(ex.Message, "AXIOM Mod Center", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentSettings(showSuccess: true);
    }

    private static int GetMaximumGuestRamMiB()
    {
        long availableBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (availableBytes <= 0)
            return 2048;

        long hostMemoryMiB = availableBytes / (1024L * 1024L);
        long reserveMiB = Math.Max(2048L, hostMemoryMiB / 4L);
        return (int)Math.Clamp(hostMemoryMiB - reserveMiB, 1024L, 65536L);
    }

    private bool SaveCurrentSettings(bool showSuccess)
    {
        int maximumGuestRamMiB = GetMaximumGuestRamMiB();
        if (!int.TryParse(RamText.Text, out int ram) || ram < 1024 || ram > maximumGuestRamMiB)
        {
            MessageBox.Show($"RAM должна быть числом от 1024 до {maximumGuestRamMiB} МБ с учётом памяти хоста.",
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(DpiText.Text, out int dpi) || dpi < 72 || dpi > 1000)
        {
            MessageBox.Show("DPI должен быть числом от 72 до 1000.",
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var profile = DeviceProfileCombo.SelectedItem as DeviceProfile ?? _profiles[0];
        var settings = new LauncherSettings
        {
            DeviceProfileId = profile.Id,
            Manufacturer = ManufacturerText.Text.Trim(),
            Model = ModelText.Text.Trim(),
            AndroidVersion = "Определяется выбранным Android-образом",
            CpuCores = (int?)CpuCoresCombo.SelectedItem ?? Math.Min(4, Environment.ProcessorCount),
            RamMiB = ram,
            Resolution = ResolutionCombo.SelectedItem?.ToString() ?? "1920x1080",
            DensityDpi = dpi,
            Renderer = RendererCombo.SelectedItem?.ToString() ?? "Auto",
            FpsLimit = (int?)FpsCombo.SelectedItem ?? 120,
            ShowFps = ShowFpsCheck.IsChecked == true,
            RootEnabled = RootEnabledCheck.IsChecked == true,
            QemuExecutablePath = QemuPathText.Text.Trim(),
            AndroidDiskPath = AndroidDiskPathText.Text.Trim(),
            AndroidIsoPath = AndroidIsoPathText.Text.Trim(),
            AdbExecutablePath = AdbPathText.Text.Trim()
        };

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, options));
            if (showSuccess)
                StatusText.Text = "Сохранено: " + _settingsPath;
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось сохранить настройки. " + ex.Message,
                "SOAXA2", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
