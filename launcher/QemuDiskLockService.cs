using System.IO;

namespace SOAXA2.Launcher;

internal static class QemuDiskLockService
{
    public static FileStream AcquireExclusive(string diskPath)
    {
        string fullPath = NormalizePath(diskPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("QCOW2-диск для блокировки не найден.", fullPath);
        return AcquireLock(fullPath);
    }

    public static FileStream AcquireExclusiveForCreation(string diskPath)
    {
        string fullPath = NormalizePath(diskPath);
        if (Directory.Exists(fullPath))
            throw new IOException("Путь для нового QCOW2-диска указывает на папку.");
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        return AcquireLock(fullPath);
    }

    private static string NormalizePath(string diskPath)
    {
        if (string.IsNullOrWhiteSpace(diskPath))
            throw new ArgumentException("Укажи путь к QCOW2-диску.", nameof(diskPath));
        return Path.GetFullPath(diskPath);
    }

    private static FileStream AcquireLock(string fullPath)
    {
        string lockPath = fullPath + ".soaxa2.lock";
        try
        {
            return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new IOException(
                "Этот QCOW2-диск уже используется другой SOAXA2-виртуальной машиной или операцией. " +
                "Выбери отдельную копию диска либо дождись завершения операции.",
                ex);
        }
    }
}
