namespace DockCore.Tests.Infrastructure;

/// <summary>
/// Утилиты для поиска корня репозитория и сбора исходных файлов C# без артефактов сборки.
/// </summary>
internal static class RepositorySourceFiles
{
    private static readonly HashSet<string> ExcludedDirectoryNames =
    [
        with(comparer: StringComparer.OrdinalIgnoreCase),
        "bin",
        "obj",
        "artifacts",
        ".git",
    ];

    /// <summary>
    /// Поднимается от каталога тестовой сборки вверх до директории, содержащей файл решения DockCore.slnx.
    /// </summary>
    public static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new DirectoryInfo(path: AppContext.BaseDirectory);

        while (current is not null)
        {
            string solutionPath = Path.Combine(path1: current.FullName, path2: DockCoreProjects.SolutionFileName);
            if (File.Exists(path: solutionPath))
                return current.FullName;

            current = current.Parent;
        }

        throw new InvalidOperationException(
            message: $"Could not locate '{DockCoreProjects.SolutionFileName}' above '{AppContext.BaseDirectory}'."
        );
    }

    /// <summary>
    /// Собирает все файлы .cs из корневых директорий .NET-проектов, пропуская каталоги сборки и служебные папки.
    /// </summary>
    public static List<string> CollectCSharpFiles(string repositoryRoot)
    {
        List<string> files = [];

        foreach (string rootDirectory in DockCoreProjects.SourceRootDirectories)
        {
            string rootPath = Path.Combine(path1: repositoryRoot, path2: rootDirectory);
            if (!Directory.Exists(path: rootPath))
                continue;

            CollectCSharpFilesRecursive(directoryPath: rootPath, files: files);
        }

        return files;
    }

    /// <summary>
    /// Рекурсивно добавляет файлы .cs из каталога, отсекая исключённые поддиректории.
    /// </summary>
    private static void CollectCSharpFilesRecursive(string directoryPath, List<string> files)
    {
        files.AddRange(collection: Directory.EnumerateFiles(path: directoryPath, searchPattern: "*.cs"));

        foreach (string subdirectory in Directory.EnumerateDirectories(path: directoryPath))
        {
            string directoryName = Path.GetFileName(path: subdirectory);
            if (ExcludedDirectoryNames.Contains(item: directoryName))
                continue;

            CollectCSharpFilesRecursive(directoryPath: subdirectory, files: files);
        }
    }
}
