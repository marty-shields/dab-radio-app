namespace DabRadio.Core.Tests;

/// <summary>Source files in the repo, found from the test output folder.</summary>
internal static class RepoFiles
{
    /// <summary>Repo root: the folder that holds DabRadio.slnx.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>Full path of a file or folder under the repo root.</summary>
    public static string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>Text of a file under the repo root.</summary>
    public static string Read(params string[] parts) => File.ReadAllText(PathOf(parts));

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "DabRadio.slnx")))
        {
            directory = directory.Parent!;
        }

        return directory.FullName;
    }
}
