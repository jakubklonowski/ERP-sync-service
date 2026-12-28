using System.Xml.Linq;

namespace ErpSync.ArchitectureTests;

public class ProjectReferenceTests
{
    [Fact]
    public void Contracts_has_no_references()
    {
        Assert.Empty(References("ErpSync.Contracts", "ProjectReference"));
        Assert.Empty(References("ErpSync.Contracts", "PackageReference"));
    }

    [Fact]
    public void Core_references_only_Contracts() =>
        AssertProjectReferences("ErpSync.Core", "ErpSync.Contracts");

    [Fact]
    public void Core_has_no_package_references() =>
        Assert.Empty(References("ErpSync.Core", "PackageReference"));

    [Fact]
    public void Infrastructure_references_only_Core() =>
        AssertProjectReferences("ErpSync.Infrastructure", "ErpSync.Core");

    [Theory]
    [InlineData("ErpSync.Worker")]
    [InlineData("ErpSync.Api")]
    public void Host_references_only_Infrastructure(string host) =>
        AssertProjectReferences(host, "ErpSync.Infrastructure");

    private static void AssertProjectReferences(string project, params string[] allowed)
    {
        // csproj paths use '\', which is not a directory separator on Linux.
        var actual = References(project, "ProjectReference")
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')));

        Assert.Empty(actual.Except(allowed));
    }

    private static IEnumerable<string> References(string project, string element)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ErpSync.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);

        return XDocument.Load(Path.Combine(directory.FullName, "src", project, $"{project}.csproj"))
            .Descendants(element)
            .Select(reference => (string)reference.Attribute("Include")!);
    }
}