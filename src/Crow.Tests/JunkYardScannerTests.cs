using Crow.Helpers;
using Crow.Models;
using FluentAssertions;

namespace Crow.Tests;

[TestClass]
public class JunkYardScannerTests
{
    [TestMethod]
    public void ScanJunkYards_Should_Find_Nested_Project_Junk_After_Parent_Project_Match()
    {
        using var workspace = new TestWorkspace();
        var parent = workspace.CreateDirectory("parent");
        workspace.CreateFile("parent", "parent.csproj");
        workspace.CreateDirectory("parent", "bin");
        workspace.CreateFile("parent", "bin", "parent.dll");

        workspace.CreateDirectory("parent", "child");
        workspace.CreateFile("parent", "child", "child.csproj");
        workspace.CreateDirectory("parent", "child", "bin");
        workspace.CreateFile("parent", "child", "bin", "child.dll");

        var config = new ScanDeleteConfiguration
        {
            LookFor = "*.csproj",
            LookIns = [parent],
            RemoveCandidates = ["bin"],
            Ignores = []
        };

        var result = config.ScanJunkYards().Select(j => j.Path).ToList();

        result.Should().BeEquivalentTo([
            Path.Combine(parent, "bin"),
            Path.Combine(parent, "child", "bin")
        ]);
    }

    [TestMethod]
    public void ScanJunkYards_Should_Treat_Matching_Directory_As_Project_Marker()
    {
        using var workspace = new TestWorkspace();
        var project = workspace.CreateDirectory("repo");
        workspace.CreateDirectory("repo", ".git");
        workspace.CreateDirectory("repo", "bin");
        workspace.CreateFile("repo", "bin", "app.dll");

        var config = new ScanDeleteConfiguration
        {
            LookFor = ".git",
            LookIns = [project],
            RemoveCandidates = ["bin"],
            Ignores = []
        };

        var result = config.ScanJunkYards().Should().ContainSingle().Subject;

        result.Path.Should().Be(Path.Combine(project, "bin"));
        result.JunkType.Should().Be(JunkType.Directory);
    }

    private sealed class TestWorkspace : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        public TestWorkspace()
        {
            Directory.CreateDirectory(Root);
        }

        public string CreateDirectory(params string[] pathParts)
        {
            var path = Path.Combine([Root, .. pathParts]);
            Directory.CreateDirectory(path);
            return path;
        }

        public void CreateFile(params string[] pathParts)
        {
            var path = Path.Combine([Root, .. pathParts]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "test");
        }

        public void Dispose()
        {
            Directory.Delete(Root, true);
        }
    }
}