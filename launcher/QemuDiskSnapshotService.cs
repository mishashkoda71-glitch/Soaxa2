using System.Diagnostics;
using System.IO;
using System.Text;

namespace SOAXA2.Launcher;

internal static class QemuDiskSnapshotService
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);

    public static async Task<string> ListAsync(string qemuImgPath, string diskPath)
    {
        ValidateInputs(qemuImgPath, diskPath);
        using var diskLock = QemuDiskLockService.AcquireExclusive(diskPath);
        return await RunAsync(qemuImgPath, ["-f", "qcow2", "snapshot", "-l", Path.GetFullPath(diskPath)]);
    }

    public static async Task CreateAsync(string qemuImgPath, string diskPath, string name)
    {
        ValidateInputs(qemuImgPath, diskPath);
        ValidateName(name);
        using var diskLock = QemuDiskLockService.AcquireExclusive(diskPath);
        _ = await RunAsync(qemuImgPath,
            ["-f", "qcow2", "snapshot", "-c", name, Path.GetFullPath(diskPath)]);
    }

    public static async Task RestoreAsync(string qemuImgPath, string diskPath, string name)
    {
        ValidateInputs(qemuImgPath, diskPath);
        ValidateName(name);
        using var diskLock = QemuDiskLockService.AcquireExclusive(diskPath);
        _ = await RunAsync(qemuImgPath,
            ["-f", "qcow2", "snapshot", "-a", name, Path.GetFullPath(diskPath)]);
    }

    public static async Task DeleteAsync(string qemuImgPath, string diskPath, string name)
    {
        ValidateInputs(qemuImgPath, diskPath);
        ValidateName(name);
        using var diskLock = QemuDiskLockService.AcquireExclusive(diskPath);
        _ = await RunAsync(qemuImgPath,
            ["-f", "qcow2", "snapshot", "-d", name, Path.GetFullPath(diskPath)]);
    }

    private static void ValidateInputs(string qemuImgPath, string diskPath)
    {
        if (!File.Exists(qemuImgPath))
            throw new FileNotFoundException("Не найден qemu-img.exe.", qemuImgPath);
        if (!File.Exists(diskPath))
            throw new FileNotFoundException("Не найден виртуальный диск Android.", diskPath);
        if (!string.Equals(Path.GetExtension(diskPath), ".qcow2", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Снимки поддерживаются только для дисков QCOW2.");
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 48 ||
            name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new ArgumentException("Имя снимка: 1–48 символов, только латинские буквы, цифры, точка, дефис и подчёркивание.");
    }

    private static async Task<string> RunAsync(string executable, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            throw new InvalidOperationException("Не удалось запустить qemu-img.");

        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(CommandTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException("Операция со снимком диска превысила 5 минут.");
        }

        string output = (await stdout + Environment.NewLine + await stderr).Trim();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"qemu-img завершился с кодом {process.ExitCode}: {output}");
        return string.IsNullOrWhiteSpace(output) ? "Операция выполнена." : output;
    }
}
