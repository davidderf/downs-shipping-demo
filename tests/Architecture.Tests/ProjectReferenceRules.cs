using System.Xml.Linq;

namespace Downs.Architecture.Tests;

/// <summary>
/// Checks project files instead of compiled assemblies, because the compiler drops references
/// that no code uses yet.
/// </summary>
public static class ProjectReferenceRules
{
    private const string AppsFolder = "src/apps/";
    private const string DatabaseConfigFolder = "src/database-config/";

    public static IReadOnlyList<string> FindViolations(string repositoryRoot) =>
        Directory
            .EnumerateFiles(
                Path.Combine(repositoryRoot, "src"),
                "*.csproj",
                SearchOption.AllDirectories
            )
            .SelectMany(projectFile => FindViolationsInProject(repositoryRoot, projectFile))
            .ToList();

    private static IEnumerable<string> FindViolationsInProject(
        string repositoryRoot,
        string projectFile
    )
    {
        var project = ToRepositoryPath(repositoryRoot, projectFile);
        foreach (var referencedFile in ReadReferencedFiles(projectFile))
        {
            var referencedProject = ToRepositoryPath(repositoryRoot, referencedFile);
            var referencedApp = GetAppName(referencedProject);
            if (referencedApp is not null && referencedApp != GetAppName(project))
            {
                yield return $"{project} must not reference {referencedProject}: only projects in the {referencedApp} app may.";
            }

            if (IsDatabaseConfig(referencedProject) && !IsDatabaseConfig(project))
            {
                yield return $"{project} must not reference {referencedProject}: only its tests may.";
            }
        }
    }

    private static IEnumerable<string> ReadReferencedFiles(string projectFile) =>
        XDocument
            .Load(projectFile)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>()
            .Select(path =>
                Path.GetFullPath(
                    Path.Combine(Path.GetDirectoryName(projectFile)!, path.Replace('\\', '/'))
                )
            );

    private static string? GetAppName(string projectPath) =>
        projectPath.StartsWith(AppsFolder, StringComparison.Ordinal)
            ? projectPath[AppsFolder.Length..].Split('/')[0]
            : null;

    private static bool IsDatabaseConfig(string projectPath) =>
        projectPath.StartsWith(DatabaseConfigFolder, StringComparison.Ordinal);

    private static string ToRepositoryPath(string repositoryRoot, string file) =>
        Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/');
}
