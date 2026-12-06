using System.Diagnostics;
using System.IO;
using System.Linq;

namespace SOAXA2.Launcher;

internal static class QemuProcessService
{
    public static void CreateDiskImage(string qemuImgPath, string outputPath, int sizeGiB)
    {
        if (!File.Exists(qemuImgPath))
            throw new FileNotFoundException("qemu-img.exe не найден.", qemuImgPath);
        if (File.Exists(outputPath))
            throw new IOException("Файл уже существует. Выбери новый путь, чтобы не перезаписать данные.");

        string? directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var startInfo = new ProcessStartInfo
        {
            FileName = qemuImgPath,
            WorkingDirectory = Path.GetDirectoryName(qemuImgPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("create");
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add("qcow2");
        startInfo.ArgumentList.Add(outputPath);
        startInfo.ArgumentList.Add($"{Math.Clamp(sizeGiB, 8, 256)}G");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить qemu-img.");
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"qemu-img завершился с кодом {process.ExitCode}. {stderr} {stdout}".Trim());
    }

    public static ProcessStartInfo CreateStartInfo(
        string executablePath,
        string diskImagePath,
        int cpuCores,
        int ramMiB,
        string? installerIsoPath = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false
        };

        // TCG is software emulation: it avoids a Hyper-V dependency but is slower
        // than hardware-assisted virtualization. This initial profile targets
        // x86_64 Android guest images and a broadly compatible VGA device.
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
            "-netdev", "user,id=net0",
            "-device", "virtio-net-pci,netdev=net0",
            "-device", "qemu-xhci",
            "-device", "usb-kbd",
            "-device", "usb-tablet",
            "-name", "SOAXA2 Android"
        ];

        if (!string.IsNullOrWhiteSpace(installerIsoPath))
        {
            arguments = arguments.Concat(["-cdrom", Path.GetFullPath(installerIsoPath)]).ToArray();
        }

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return startInfo;
    }
}
