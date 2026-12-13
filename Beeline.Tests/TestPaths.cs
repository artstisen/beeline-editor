namespace Beeline.Tests;

/// <summary>
/// The folders of the repository, for the tests that read the source, the language files and the guides: found once,
/// by going up from the folder the tests run in to the folder with Beeline.sln
/// </summary>
internal static class TestPaths
{
    /// <summary>
    /// The folder of the repository, where Beeline.sln is
    /// </summary>
    internal static string Root => field ??= FindRoot();

    /// <summary>
    /// The source of Beeline: the folder Beeline in the repository
    /// </summary>
    internal static string Source => Path.Combine(Root, "Beeline");

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Beeline.sln"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException($"Beeline.sln was not found above {AppContext.BaseDirectory}");
    }
}
