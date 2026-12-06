using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SOAXA2.Launcher;

internal static class QemuProcessService
{
    private static readonly object LogLock = new();

    public static string ValidateInstallation(string executablePath, string diskImagePath)
    {
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("Не найден qemu-system-x86_64.exe.", executablePath);

        string qemuImgPath = Path.Combine(
            Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory, "qemu-img.exe");
        if (!File.Exists(qemuImgPath))
            throw new FileNotFoundException("Рядом с QEMU не найден qemu-img.exe.", qemuImgPath);

        string version = RunTool(executablePath, ["--version"]);
        if (string.IsNullOrWhiteSpace(version))
            throw new InvalidOperationException("QEMU не вернул номер версии.");

        string report = "QEMU: " + version.Split('\n', StringSplitOptions.RemoveEmptyEntries)[0].Trim();

        if (!string.IsNullOrWhiteSpace(diskImagePath))
        {
            if (!File.Exists(diskImagePath))
                throw new FileNotFoundException("Файл виртуального диска не найден.", diskImagePath);

            string info = RunTool(qemuImgPath,
                ["info", "--output=json", "-f", "qcow2", Path.GetFullPath(diskImagePath)]);
            using JsonDocument document = JsonDocument.Parse(info);
            string? format = document.RootElement.TryGetProperty("format", out var formatElement)
                ? formatElement.GetString() : null;
            if (!string.Equals(format, "qcow2", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Выбранный файл не распознан как QCOW2.");

            long virtualSize = document.RootElement.TryGetProperty("virtual-size", out var sizeElement)
                ? sizeElement.GetInt64() : 0;
            report += Environment.NewLine +
                $"Диск: QCOW2, виртуальный размер {virtualSize / (1024d * 1024 * 1024):F1} ГБ.";
        }
        else
        {
            report += Environment.NewLine + "Диск не выбран — проверена только установка QEMU.";
        }

        return report + Environment.NewLine + "Проверка завершена успешно.";
    }

    private static string RunTool(string executable, IEnumerable<string> arguments, int timeoutMilliseconds = 15000)
    {
        var info = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info)
            ?? throw new InvalidOperationException("Не удалось запустить: " + executable);
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeoutMilliseconds))
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            try { process.WaitForExit(5000); } catch { }
            throw new TimeoutException($"Команда не ответила за {timeoutMilliseconds / 1000} секунд: " + executable);
        }

        Task.WaitAll(stdoutTask, stderrTask);
        string output = (stdoutTask.Result + Environment.NewLine + stderrTask.Result).Trim();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"Команда завершилась с кодом {process.ExitCode}: {output}");
        return output;
    }

    public static void CreateDiskImage(string qemuImgPath, string outputPath, int sizeGiB)
    {
        if (!File.Exists(qemuImgPath))
            throw new FileNotFoundException("qemu-img.exe не найден.", qemuImgPath);
        if (sizeGiB is < 8 or > 256)
            throw new ArgumentOutOfRangeException(nameof(sizeGiB), "Размер QCOW2 должен быть от 8 до 256 ГБ.");

        string fullOutputPath = Path.GetFullPath(outputPath);
        if (File.Exists(fullOutputPath))
            throw new IOException("Файл уже существует. Выбери новый путь, чтобы не перезаписать данные.");

        string? directory = Path.GetDirectoryName(fullOutputPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        using var destinationDiskLock = QemuDiskLockService.AcquireExclusiveForCreation(fullOutputPath);
        if (File.Exists(fullOutputPath))
            throw new IOException("Файл уже создан другой операцией. Выбери новый путь.");

        try
        {
            _ = RunTool(qemuImgPath,
                ["create", "-f", "qcow2", fullOutputPath, $"{sizeGiB}G"],
                2 * 60 * 1000);

            string info = RunTool(qemuImgPath,
                ["info", "--output=json", "-f", "qcow2", fullOutputPath]);
            using JsonDocument document = JsonDocument.Parse(info);
            if (!document.RootElement.TryGetProperty("format", out var format) ||
                !string.Equals(format.GetString(), "qcow2", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Созданный файл не прошёл проверку формата QCOW2.");

            long expectedSize = checked((long)sizeGiB * 1024 * 1024 * 1024);
            if (!document.RootElement.TryGetProperty("virtual-size", out var size) ||
                size.GetInt64() != expectedSize)
                throw new InvalidDataException("Размер созданного QCOW2-диска не совпадает с запрошенным.");
        }
        catch
        {
            try { if (File.Exists(fullOutputPath)) File.Delete(fullOutputPath); } catch { }
            throw;
        }
    }

    public static void CloneDiskImage(string qemuImgPath, string sourcePath, string destinationPath)
    {
        if (!File.Exists(qemuImgPath))
            throw new FileNotFoundException("qemu-img.exe не найден.", qemuImgPath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Исходный QCOW2-диск не найден.", sourcePath);

        string fullSourcePath = Path.GetFullPath(sourcePath);
        using var sourceDiskLock = QemuDiskLockService.AcquireExclusive(fullSourcePath);
        string fullDestinationPath = Path.GetFullPath(destinationPath);
        if (string.Equals(fullSourcePath, fullDestinationPath, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Исходный и целевой пути диска должны отличаться.");
        if (File.Exists(fullDestinationPath))
            throw new IOException("Файл назначения уже существует. Выбери другое имя.");

        string? directory = Path.GetDirectoryName(fullDestinationPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        using var destinationDiskLock = QemuDiskLockService.AcquireExclusiveForCreation(fullDestinationPath);
        if (File.Exists(fullDestinationPath))
            throw new IOException("Файл назначения создан другой операцией. Выбери другое имя.");

        var info = new ProcessStartInfo
        {
            FileName = qemuImgPath,
            WorkingDirectory = Path.GetDirectoryName(qemuImgPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.ArgumentList.Add("convert");
        info.ArgumentList.Add("-p");
        info.ArgumentList.Add("-f");
        info.ArgumentList.Add("qcow2");
        info.ArgumentList.Add("-O");
        info.ArgumentList.Add("qcow2");
        info.ArgumentList.Add(fullSourcePath);
        info.ArgumentList.Add(fullDestinationPath);

        try
        {
            using var process = Process.Start(info)
                ?? throw new InvalidOperationException("Не удалось запустить qemu-img для копирования диска.");
            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
            Task<string> stderrTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(10 * 60 * 1000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                try { process.WaitForExit(5000); } catch { }
                throw new TimeoutException("Копирование виртуального диска превысило 10 минут.");
            }

            Task.WaitAll(stdoutTask, stderrTask);
            string output = (stdoutTask.Result + Environment.NewLine + stderrTask.Result).Trim();
            if (process.ExitCode != 0)
                throw new InvalidOperationException(
                    $"Не удалось клонировать QCOW2 (код {process.ExitCode}): {output}");

            // Large disk images may need longer than the short timeout used for simple QEMU probes.
            _ = RunTool(qemuImgPath,
                ["check", "-f", "qcow2", fullDestinationPath], 10 * 60 * 1000);
        }
        catch
        {
            // Never leave a partial or unverified tester disk that could be mistaken for a valid clone.
            try { if (File.Exists(fullDestinationPath)) File.Delete(fullDestinationPath); } catch { }
            throw;
        }
    }

    public static Process Start(string executablePath, ProcessStartInfo startInfo, string logPath)
    {
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("Исполняемый файл QEMU не найден.", executablePath);

        string? logDirectory = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrWhiteSpace(logDirectory))
            Directory.CreateDirectory(logDirectory);

        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        AppendLog(logPath, $"\n===== SOAXA2 QEMU start: {DateTimeOffset.Now:O} =====");
        AppendLog(logPath, $"Executable: {executablePath}");
        AppendLog(logPath, $"Arguments: {string.Join(" ", startInfo.ArgumentList)}");

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null) AppendLog(logPath, "[stdout] " + e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null) AppendLog(logPath, "[stderr] " + e.Data);
        };
        process.Exited += (_, _) =>
        {
            try
            {
                AppendLog(logPath, $"QEMU exited with code {process.ExitCode} at {DateTimeOffset.Now:O}");
            }
            catch (ObjectDisposedException)
            {
                // A late Exited callback must not escape onto the process event thread.
            }
            catch (InvalidOperationException)
            {
                // The process may not have exposed its exit code yet.
            }
        };

        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Windows не подтвердил запуск QEMU.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return process;
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    private static void AppendLog(string path, string line)
    {
        lock (LogLock)
        {
            try
            {
                const long maximumLogBytes = 5 * 1024 * 1024;
                if (File.Exists(path) && new FileInfo(path).Length >= maximumLogBytes)
                {
                    string backupPath = path + ".1";
                    File.Move(path, backupPath, overwrite: true);
                }

                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch (IOException)
            {
                // Logging must never crash the QEMU process event handlers.
            }
            catch (UnauthorizedAccessException)
            {
                // Keep the emulator lifecycle independent from log-file permissions.
            }
        }
    }

    public static async Task RequestGuestShutdownAsync(int port, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port, cancellation.Token);

        using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
        {
            AutoFlush = true
        };

        string? greeting = await reader.ReadLineAsync(cancellation.Token);
        if (string.IsNullOrWhiteSpace(greeting) || !greeting.Contains("\"QMP\"", StringComparison.Ordinal))
            throw new InvalidDataException("QEMU monitor не вернул корректное приветствие QMP.");

        await SendQmpCommandAsync(reader, writer, "qmp_capabilities", "soaxa2-capabilities", cancellation.Token);
        await SendQmpCommandAsync(reader, writer, "system_powerdown", "soaxa2-powerdown", cancellation.Token);
    }

    private static async Task SendQmpCommandAsync(
        StreamReader reader, StreamWriter writer, string command, string id, CancellationToken cancellationToken)
    {
        string request = JsonSerializer.Serialize(new { execute = command, id });
        await writer.WriteLineAsync(request.AsMemory(), cancellationToken);

        while (true)
        {
            string? line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
                throw new IOException("Соединение с QEMU monitor закрыто до получения ответа.");

            using JsonDocument response = JsonDocument.Parse(line);
            JsonElement root = response.RootElement;
            if (!root.TryGetProperty("id", out JsonElement responseId) ||
                !string.Equals(responseId.ToString(), id, StringComparison.Ordinal))
                continue;

            if (root.TryGetProperty("error", out JsonElement error))
                throw new InvalidOperationException("QEMU monitor отклонил команду " + command + ": " + error);
            return;
        }
    }

    public static int FindAvailableLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public static ProcessStartInfo CreateStartInfo(
        string executablePath,
        string diskImagePath,
        int cpuCores,
        int ramMiB,
        string? installerIsoPath = null,
        int adbHostPort = 5555,
        int qmpPort = 5556)
    {
        if (adbHostPort is < 1024 or > 65535 || qmpPort is < 1024 or > 65535 || adbHostPort == qmpPort)
            throw new ArgumentOutOfRangeException(nameof(adbHostPort), "ADB и QMP должны использовать разные TCP-порты в диапазоне 1024–65535.");

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false
        };

        string[] arguments =
        [
            "-machine", "q35",
            "-accel", "tcg,thread=multi",
            "-cpu", "max",
            "-smp", Math.Clamp(cpuCores, 1, 32).ToString(),
            "-m", Math.Clamp(ramMiB, 1024, 65536).ToString(),
            "-drive", $"file={Path.GetFullPath(diskImagePath)},if=virtio,format=qcow2",
            "-boot", string.IsNullOrWhiteSpace(installerIsoPath) ? "order=c" : "order=d,menu=on",
            "-vga", "std",
            "-netdev", $"user,id=net0,hostfwd=tcp:127.0.0.1:{adbHostPort}-:5555",
            "-qmp", $"tcp:127.0.0.1:{qmpPort},server=on,wait=off",
            "-device", "virtio-net-pci,netdev=net0",
            "-device", "qemu-xhci",
            "-device", "usb-kbd",
            "-device", "usb-tablet",
            "-name", "SOAXA2 Android"
        ];

        if (!string.IsNullOrWhiteSpace(installerIsoPath))
            arguments = arguments.Concat(["-cdrom", Path.GetFullPath(installerIsoPath)]).ToArray();

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return startInfo;
    }
}