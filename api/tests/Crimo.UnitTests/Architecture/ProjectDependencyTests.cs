using System.Xml.Linq;
using Xunit;

namespace Crimo.UnitTests.Architecture;

public class ProjectDependencyTests
{
    [Theory]
    [InlineData("Crimo.Domain", "")]
    [InlineData("Crimo.Application", "Crimo.Domain")]
    [InlineData("Crimo.Infrastructure", "Crimo.Application")]
    [InlineData("Crimo.Api", "Crimo.Application,Crimo.Infrastructure")]
    public void Project_references_only_the_allowed_projects(string project, string allowedProjects)
    {
        var allowed = allowedProjects.Split(',', StringSplitOptions.RemoveEmptyEntries);

        var references = LoadProject(project)
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(path => Path.GetFileNameWithoutExtension(path));

        Assert.Empty(references.Except(allowed));
    }

    [Fact]
    public void Domain_does_not_use_external_packages()
    {
        Assert.Empty(LoadProject("Crimo.Domain").Descendants("PackageReference"));
    }

    private static XDocument LoadProject(string project) =>
        XDocument.Load(Path.Combine(FindSolutionDirectory(), "src", project, $"{project}.csproj"));

    private static string FindSolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Crimo.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Crimo.slnx was not found above the test directory.");
    }
}
