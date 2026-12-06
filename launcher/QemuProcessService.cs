using System.Diagnostics;

namespace SOAXA2.Launcher;

internal static class QemuProcessService
{
    public static ProcessStartInfo CreateStartInfo(
        string executablePath,
        string diskImagePath,
        int cpuCores,
        int ramMiB)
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
            "-boot", "c",
            "-vga", "std",
            "-netdev", "user,id=net0",
            "-device", "virtio-net-pci,netdev=net0",
            "-device", "qemu-xhci",
            "-device", "usb-kbd",
            "-device", "usb-tablet",
            "-name", "SOAXA2 Android"
        ];

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return startInfo;
    }
}
