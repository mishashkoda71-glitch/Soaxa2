using System.IO;

namespace SOAXA2.Launcher;

internal static class QemuDiskLockService
{
    public static FileStream AcquireExclusive(string diskPath)
    {
        if (string.IsNullOrWhiteSpace(diskPath))
            throw new ArgumentException("Укажи путь к QCOW2-диску.", nameof(diskPath));

        string fullPath = Path.GetFullPath(diskPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("QCOW2-диск для блокировки не найден.", fullPath);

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
