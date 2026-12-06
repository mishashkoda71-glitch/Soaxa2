using System.Diagnostics;
using System.IO;

namespace SOAXA2.Launcher;

internal static class ApkInstallService
{
    public static async Task<string> InstallAsync(string adbExecutablePath, string apkPath, int adbHostPort)
    {
        if (adbHostPort is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(adbHostPort), "ADB host port must be between 1024 and 65535.");
        string deviceSerial = $"127.0.0.1:{adbHostPort}";

        if (!File.Exists(adbExecutablePath))
            throw new FileNotFoundException("Не найден adb.exe. Укажи Android SDK Platform-Tools.", adbExecutablePath);
        if (!File.Exists(apkPath))
            throw new FileNotFoundException("Выбранный APK-файл не найден.", apkPath);
        if (!string.Equals(Path.GetExtension(apkPath), ".apk", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Можно устанавливать только файлы .apk.");

        string connect = await RunAdbAsync(adbExecutablePath,
            ["connect", deviceSerial], TimeSpan.FromSeconds(20));
        if (!connect.Contains("connected to", StringComparison.OrdinalIgnoreCase) &&
            !connect.Contains("already connected", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Не удалось подключиться к Android на {deviceSerial}. " +
                "Убедись, что SOAXA2 запущен, Android полностью загрузился и в гостевой системе доступен ADB по TCP-порту 5555. " +
                "Проверь, что Android слушает гостевой TCP-порт 5555 и локальное подключение не блокируется. Ответ ADB: " + connect);
        }

        string install = await RunAdbAsync(adbExecutablePath,
            ["-s", deviceSerial, "install", "-r", "-t", Path.GetFullPath(apkPath)],
            TimeSpan.FromMinutes(3));

        if (!install.Contains("Success", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ADB не подтвердил установку APK. Ответ: " + install);

        return "APK успешно установлен.\n" + install.Trim();
    }

    private static async Task<string> RunAdbAsync(
        string adbExecutablePath, IEnumerable<string> arguments, TimeSpan timeout)
    {
        var info = new ProcessStartInfo
        {
            FileName = adbExecutablePath,
            WorkingDirectory = Path.GetDirectoryName(adbExecutablePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = info };
        if (!process.Start())
            throw new InvalidOperationException("Не удалось запустить Android Debug Bridge.");

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        using var cancellation = new CancellationTokenSource(timeout);

        try
        {
            await process.WaitForExitAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            try { await process.WaitForExitAsync(); } catch { }
            try { await Task.WhenAll(stdoutTask, stderrTask); } catch { }
            throw new TimeoutException($"ADB не завершил команду за {timeout.TotalSeconds:0} секунд.");
        }

        string stdout = await stdoutTask;
        string stderr = await stderrTask;
        string output = (stdout + Environment.NewLine + stderr).Trim();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"ADB завершился с кодом {process.ExitCode}: {output}");
        return output;
    }
}
