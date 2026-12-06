using System.IO;
using System.IO.Compression;
using System.Text;

namespace SOAXA2.Launcher;

internal static class DiagnosticBundleService
{
    private const long MaximumLogBytes = 10 * 1024 * 1024;

    public static void Create(string destinationPath, string hostReport, string qemuLogPath)
    {
        string destination = Path.GetFullPath(destinationPath);
        if (File.Exists(destination))
            throw new IOException("Файл архива уже существует. Выбери другое имя.");

        string? directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        try
        {
            using (FileStream file = new(destination, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                AddText(archive, "host-diagnostics.txt", hostReport);
                AddText(archive, "README.txt",
                    "SOAXA2 diagnostic bundle\r\n" +
                    "Contains a Windows host report and available QEMU logs.\r\n" +
                    "Review the files before sharing: logs may contain local file paths or device details.\r\n" +
                    "Launcher settings and personal account data are not included.\r\n");

                AddLogIfAvailable(archive, qemuLogPath, "qemu.log");
                AddLogIfAvailable(archive, qemuLogPath + ".1", "qemu.log.1");
            }
        }
        catch
        {
            try { if (File.Exists(destination)) File.Delete(destination); } catch { }
            throw;
        }
    }

    private static void AddText(ZipArchive archive, string entryName, string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using Stream stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void AddLogIfAvailable(ZipArchive archive, string sourcePath, string entryName)
    {
        if (!File.Exists(sourcePath))
            return;

        var info = new FileInfo(sourcePath);
        if (info.Length > MaximumLogBytes)
            throw new InvalidDataException($"Журнал {entryName} превышает допустимый размер 10 МБ.");

        archive.CreateEntryFromFile(sourcePath, entryName, CompressionLevel.Optimal);
    }
}
