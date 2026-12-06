using System.IO;

namespace SOAXA2.Launcher;

internal sealed record DllModuleEntry(string Name, bool Enabled)
{
    public string DisplayName => (Enabled ? "[Installed] " : "[Disabled] ") + Name;
}

internal static class DllModuleCatalogService
{
    public static IReadOnlyList<DllModuleEntry> List(string rootDirectory)
    {
        string root = NormalizeRoot(rootDirectory);
        string installed = Path.Combine(root, "Installed");
        string disabled = Path.Combine(root, "Disabled");
        Directory.CreateDirectory(installed);
        Directory.CreateDirectory(disabled);

        var result = new List<DllModuleEntry>();
        result.AddRange(Directory.EnumerateFiles(installed, "*.dll", SearchOption.TopDirectoryOnly)
            .Select(path => new DllModuleEntry(Path.GetFileName(path), true)));
        result.AddRange(Directory.EnumerateFiles(disabled, "*.dll", SearchOption.TopDirectoryOnly)
            .Select(path => new DllModuleEntry(Path.GetFileName(path), false)));
        return result.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static void SetEnabled(string rootDirectory, string fileName, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
            !string.Equals(Path.GetExtension(fileName), ".dll", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Выбери DLL-файл из списка модулей.");

        string root = NormalizeRoot(rootDirectory);
        string sourceDirectory = Path.Combine(root, enabled ? "Disabled" : "Installed");
        string destinationDirectory = Path.Combine(root, enabled ? "Installed" : "Disabled");
        Directory.CreateDirectory(sourceDirectory);
        Directory.CreateDirectory(destinationDirectory);

        string source = Path.GetFullPath(Path.Combine(sourceDirectory, fileName));
        string destination = Path.GetFullPath(Path.Combine(destinationDirectory, fileName));
        if (!source.StartsWith(Path.GetFullPath(sourceDirectory) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) ||
            !destination.StartsWith(Path.GetFullPath(destinationDirectory) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Недопустимый путь к DLL-модулю.");
        if (!File.Exists(source))
            throw new FileNotFoundException("DLL-модуль не найден в ожидаемой папке.", source);
        if (File.Exists(destination))
            throw new IOException("В папке назначения уже есть DLL с таким именем.");

        File.Move(source, destination);
    }

    private static string NormalizeRoot(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("Укажи папку каталога DLL-модулей.");
        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(rootDirectory.Trim()));
    }
}
