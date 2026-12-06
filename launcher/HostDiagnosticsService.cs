using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace SOAXA2.Launcher;

[SupportedOSPlatform("windows")]
internal static class HostDiagnosticsService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus buffer);

    public static string CreateReport(string qemuPath, string isoPath, string diskPath)
    {
        var report = new StringBuilder();
        report.AppendLine("SOAXA2 — HOST DIAGNOSTICS");
        report.AppendLine("Generated: " + DateTimeOffset.Now.ToString("O"));
        report.AppendLine();

        report.AppendLine("[HOST]");
        report.AppendLine("OS: " + Environment.OSVersion.VersionString);
        report.AppendLine("OS architecture: " + RuntimeInformation.OSArchitecture);
        report.AppendLine("64-bit OS: " + Environment.Is64BitOperatingSystem);
        report.AppendLine("Process architecture: " + RuntimeInformation.ProcessArchitecture);
        report.AppendLine(".NET runtime: " + RuntimeInformation.FrameworkDescription);
        report.AppendLine("Logical processors visible to process: " + Environment.ProcessorCount);

        var memory = new MemoryStatus();
        if (GlobalMemoryStatusEx(memory))
        {
            report.AppendLine($"Physical RAM: {FormatBytes(memory.TotalPhysical)}");
            report.AppendLine($"Available physical RAM: {FormatBytes(memory.AvailablePhysical)}");
            report.AppendLine($"Memory load: {memory.MemoryLoad}%");
        }
        else
        {
            report.AppendLine("Physical RAM: unavailable (Windows API error " + Marshal.GetLastWin32Error() + ")");
        }

        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        report.AppendLine("Local application data: " + localData);
        try
        {
            string root = Path.GetPathRoot(localData) ?? Environment.SystemDirectory;
            var drive = new DriveInfo(root);
            report.AppendLine($"System drive free space: {FormatBytes(drive.AvailableFreeSpace)} / {FormatBytes(drive.TotalSize)}");
        }
        catch (Exception ex)
        {
            report.AppendLine("System drive free space: unavailable (" + ex.Message + ")");
        }

        report.AppendLine();
        report.AppendLine("[QEMU]");
        AppendFileStatus(report, "qemu-system-x86_64.exe", qemuPath);
        string qemuImg = string.IsNullOrWhiteSpace(qemuPath)
            ? string.Empty
            : Path.Combine(Path.GetDirectoryName(qemuPath) ?? string.Empty, "qemu-img.exe");
        AppendFileStatus(report, "qemu-img.exe", qemuImg);
        report.AppendLine("Configured acceleration: TCG software emulation");
        report.AppendLine("Hyper-V dependency: not required by the configured TCG profile");

        report.AppendLine();
        report.AppendLine("[ANDROID MEDIA]");
        AppendFileStatus(report, "Android installer ISO", isoPath);
        AppendFileStatus(report, "Android QCOW2 disk", diskPath);

        report.AppendLine();
        report.AppendLine("[LIMITATIONS]");
        report.AppendLine("This report does not prove that the Android guest boots.");
        report.AppendLine("It does not detect firmware virtualization settings or guarantee GPU acceleration.");
        report.AppendLine("TCG performance is expected to be lower than hardware-assisted virtualization.");
        return report.ToString();
    }

    private static void AppendFileStatus(StringBuilder report, string label, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            report.AppendLine(label + ": not configured");
            return;
        }

        try
        {
            var info = new FileInfo(path);
            report.AppendLine(info.Exists
                ? $"{label}: found — {info.FullName} ({FormatBytes(info.Length)})"
                : $"{label}: missing — {info.FullName}");
        }
        catch (Exception ex)
        {
            report.AppendLine($"{label}: unable to inspect — {ex.Message}");
        }
    }

    private static string FormatBytes(ulong bytes) =>
        $"{bytes / (1024d * 1024 * 1024):F2} GiB";

    private static string FormatBytes(long bytes) =>
        $"{bytes / (1024d * 1024 * 1024):F2} GiB";
}
