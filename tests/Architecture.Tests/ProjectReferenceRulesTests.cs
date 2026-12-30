using Xunit;

namespace Downs.Architecture.Tests;

public sealed class ProjectReferenceRulesTests : IDisposable
{
    private const string PortalApi = "src/apps/operations-portal/api/Portal.Api.csproj";
    private const string PortalHelper = "src/apps/operations-portal/helper/Portal.Helper.csproj";
    private const string TrackingProcessor = "src/apps/tracking-processor/Tracking.csproj";
    private const string SharedLibrary = "src/lib/shared/Shared.csproj";
    private const string UsersModule = "src/lib/modules/Users/Users.csproj";
    private const string DatabaseConfig = "src/database-config/Database.Config.csproj";

    private readonly string _exampleRoot = Directory.CreateTempSubdirectory("downs-arch-").FullName;

    public void Dispose() => Directory.Delete(_exampleRoot, recursive: true);

    [Fact]
    public void AppReferencingAnotherApp_IsAViolation()
    {
        AddProject(PortalApi, @"..\..\tracking-processor\Tracking.csproj");
        AddProject(TrackingProcessor);

        var violation = Assert.Single(ProjectReferenceRules.FindViolations(_exampleRoot));

        Assert.Contains(PortalApi, violation);
        Assert.Contains(TrackingProcessor, violation);
    }

    [Fact]
    public void LibraryReferencingAnApp_IsAViolation()
    {
        AddProject(SharedLibrary, @"..\..\apps\operations-portal\api\Portal.Api.csproj");
        AddProject(PortalApi);

        var violation = Assert.Single(ProjectReferenceRules.FindViolations(_exampleRoot));

        Assert.Contains(SharedLibrary, violation);
        Assert.Contains(PortalApi, violation);
    }

    [Fact]
    public void AppReferencingALibrary_IsAllowed()
    {
        AddProject(PortalApi, @"..\..\..\lib\shared\Shared.csproj");
        AddProject(SharedLibrary);

        Assert.Empty(ProjectReferenceRules.FindViolations(_exampleRoot));
    }

    [Fact]
    public void ProjectsInTheSameApp_MayReferenceEachOther()
    {
        AddProject(PortalApi, @"..\helper\Portal.Helper.csproj");
        AddProject(PortalHelper);

        Assert.Empty(ProjectReferenceRules.FindViolations(_exampleRoot));
    }

    [Fact]
    public void AppReferencingTheDatabaseConfig_IsAViolation()
    {
        AddProject(PortalApi, @"..\..\..\database-config\Database.Config.csproj");
        AddProject(DatabaseConfig);

        var violation = Assert.Single(ProjectReferenceRules.FindViolations(_exampleRoot));

        Assert.Contains(PortalApi, violation);
        Assert.Contains(DatabaseConfig, violation);
    }

    [Fact]
    public void LibraryReferencingTheDatabaseConfig_IsAViolation()
    {
        AddProject(SharedLibrary, @"..\..\database-config\Database.Config.csproj");
        AddProject(DatabaseConfig);

        var violation = Assert.Single(ProjectReferenceRules.FindViolations(_exampleRoot));

        Assert.Contains(SharedLibrary, violation);
        Assert.Contains(DatabaseConfig, violation);
    }

    [Fact]
    public void DatabaseConfigReferencingAnApp_IsAViolation()
    {
        AddProject(DatabaseConfig, @"..\apps\operations-portal\api\Portal.Api.csproj");
        AddProject(PortalApi);

        var violation = Assert.Single(ProjectReferenceRules.FindViolations(_exampleRoot));

        Assert.Contains(DatabaseConfig, violation);
        Assert.Contains(PortalApi, violation);
    }

    [Fact]
    public void DatabaseConfigReferencingAModule_IsAllowed()
    {
        AddProject(DatabaseConfig, @"..\lib\modules\Users\Users.csproj");
        AddProject(UsersModule);

        Assert.Empty(ProjectReferenceRules.FindViolations(_exampleRoot));
    }

    [Fact]
    public void ThisRepository_FollowsTheRules()
    {
        var repositoryRoot = FindRepositoryRoot();
        Assert.True(
            File.Exists(
                Path.Combine(
                    repositoryRoot,
                    "src/apps/operations-portal/api/Downs.OperationsPortal.Api.csproj"
                )
            )
        );

        var violations = ProjectReferenceRules.FindViolations(repositoryRoot);
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private void AddProject(string projectPath, params string[] referencedProjects)
    {
        var references = referencedProjects.Select(path =>
            $"<ProjectReference Include=\"{path}\" />"
        );
        var fullPath = Path.Combine(_exampleRoot, projectPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(
            fullPath,
            $"<Project><ItemGroup>{string.Concat(references)}</ItemGroup></Project>"
        );
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            directory is not null && !File.Exists(Path.Combine(directory.FullName, "DOWNS.slnx"))
        )
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("No parent folder contains DOWNS.slnx.");
    }
}
