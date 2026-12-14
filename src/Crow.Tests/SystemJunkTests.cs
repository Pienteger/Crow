using Crow.Helpers;
using Crow.Models;
using FluentAssertions;

namespace Crow.Tests;

[TestClass]
public class SystemJunkTests
{
    private string root = null!;

    [TestInitialize]
    public void Setup()
    {
        root = Path.Combine(Path.GetTempPath(), "crow-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [TestCleanup]
    public void Teardown()
    {
        if (!Directory.Exists(root))
            return;

        // Some tests leave read-only files behind, which Directory.Delete refuses to remove.
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        foreach (var file in Directory.EnumerateFiles(root, "*", options))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(root, true);
    }

    [TestMethod]
    public void Parse_Should_Read_Flags()
    {
        var config = SystemJunkConfiguration.Parse(
            ["clean", Flags.DRY_RUN, Flags.ALL, Flags.OLDER_THAN, "48"]);

        config.IsDryRun.Should().BeTrue();
        config.IncludeAll.Should().BeTrue();
        config.IsForceEnabled.Should().BeFalse();
        config.OlderThan.Should().Be(TimeSpan.FromHours(48));
    }

    [TestMethod]
    public void Parse_Should_Reject_Invalid_Age()
    {
        var act = () => SystemJunkConfiguration.Parse(["clean", Flags.OLDER_THAN, "soon"]);

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Clean_Should_Remove_Only_Old_Files_And_Keep_Root()
    {
        var oldFolder = Directory.CreateDirectory(Path.Combine(root, "old"));
        var oldFile = WriteFile(Path.Combine(oldFolder.FullName, "old.tmp"), 100, TimeSpan.FromDays(3));
        var newFile = WriteFile(Path.Combine(root, "new.tmp"), 50, TimeSpan.Zero);
        oldFolder.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);

        var location = new SystemJunkLocation("Test", "Test", [root], TimeSpan.FromDays(1), true);

        var scan = location.Measure(location.MinAge);
        scan.FileCount.Should().Be(1);
        scan.Size.Should().Be(100);

        var result = scan.Clean();

        result.FreedBytes.Should().Be(100);
        result.DeletedCount.Should().Be(1);
        File.Exists(oldFile).Should().BeFalse();
        Directory.Exists(oldFolder.FullName).Should().BeFalse();
        File.Exists(newFile).Should().BeTrue();
        Directory.Exists(root).Should().BeTrue();
    }

    [TestMethod]
    public void Clean_Should_Remove_ReadOnly_Files()
    {
        var file = WriteFile(Path.Combine(root, "locked.tmp"), 10, TimeSpan.FromDays(2));
        File.SetAttributes(file, FileAttributes.ReadOnly);

        var location = new SystemJunkLocation("Test", "Test", [root], TimeSpan.Zero, true);
        var result = location.Measure(TimeSpan.Zero).Clean();

        result.DeletedCount.Should().Be(1);
        File.Exists(file).Should().BeFalse();
    }

    [TestMethod]
    public void Dev_Scan_Should_Find_Nested_Projects_And_Skip_Removal_Targets()
    {
        // A .NET project nested inside a Node.js monorepo.
        File.WriteAllText(Path.Combine(root, "package.json"), "{}");
        var nodeModules = Directory.CreateDirectory(Path.Combine(root, "node_modules"));
        WriteFile(Path.Combine(nodeModules.FullName, "lib.js"), 30, TimeSpan.Zero);
        // A dependency with its own marker must not be reported separately.
        var dependency = Directory.CreateDirectory(Path.Combine(nodeModules.FullName, "dep"));
        File.WriteAllText(Path.Combine(dependency.FullName, "package.json"), "{}");
        Directory.CreateDirectory(Path.Combine(dependency.FullName, "node_modules"));

        var api = Directory.CreateDirectory(Path.Combine(root, "services", "api"));
        File.WriteAllText(Path.Combine(api.FullName, "Api.csproj"), "<Project />");
        var bin = Directory.CreateDirectory(Path.Combine(api.FullName, "bin"));
        WriteFile(Path.Combine(bin.FullName, "Api.dll"), 70, TimeSpan.Zero);
        Directory.CreateDirectory(Path.Combine(api.FullName, "obj"));
        Directory.CreateDirectory(Path.Combine(api.FullName, "src"));

        var config = DevScanConfiguration.Parse($"dev {Flags.IN} {root}");
        var junkYards = config.ScanJunkYards().ToList();

        junkYards.Select(j => j.Path).Should().BeEquivalentTo(
            [nodeModules.FullName, bin.FullName, Path.Combine(api.FullName, "obj")]);
        junkYards.Single(j => j.Path == bin.FullName).Size.Should().Be(70);
        junkYards.Single(j => j.Path == bin.FullName).Label.Should().Be(".NET");
    }

    [TestMethod]
    public void Dev_Parse_Should_Not_Treat_Command_As_Ignore()
    {
        var config = DevScanConfiguration.Parse($"dev {Flags.IN} {root}");

        config.Ignores.Should().BeEmpty();
        config.LookIns.Should().BeEquivalentTo([root]);
    }

    [TestMethod]
    public void Dev_Scan_Should_Respect_Ignores()
    {
        var ignored = Directory.CreateDirectory(Path.Combine(root, "ignored"));
        File.WriteAllText(Path.Combine(ignored.FullName, "Cargo.toml"), "");
        Directory.CreateDirectory(Path.Combine(ignored.FullName, "target"));

        var config = DevScanConfiguration.Parse($"dev {Flags.IN} {root} {Flags.IG} {ignored.FullName}\\");

        config.ScanJunkYards().Should().BeEmpty();
    }

    [TestMethod]
    public void Dev_Scan_Should_Not_Report_Ignored_Removal_Targets()
    {
        File.WriteAllText(Path.Combine(root, "package.json"), "{}");
        var nodeModules = Directory.CreateDirectory(Path.Combine(root, "node_modules"));
        var next = Directory.CreateDirectory(Path.Combine(root, ".next"));

        var config = DevScanConfiguration.Parse($"dev {Flags.IN} {root} {Flags.IG} {nodeModules.FullName}");

        config.ScanJunkYards().Select(j => j.Path).Should().BeEquivalentTo([next.FullName]);
    }

    [TestMethod]
    public void Custom_Scan_Should_Not_Report_Ignored_Removal_Targets()
    {
        File.WriteAllText(Path.Combine(root, "App.csproj"), "<Project />");
        var bin = Directory.CreateDirectory(Path.Combine(root, "bin"));
        var log = WriteFile(Path.Combine(root, "build.log"), 10, TimeSpan.Zero);

        var config = ScanDeleteConfiguration.Parse(
            $"{Flags.LF} *.csproj {Flags.IN} {root} {Flags.RM} bin *.log {Flags.IG} {bin.FullName} {log}");

        config.ScanJunkYards().Should().BeEmpty();
    }

    [TestMethod]
    public void DeleteTree_Should_Remove_Links_And_ReadOnly_Files_Without_Touching_Targets()
    {
        var target = Directory.CreateDirectory(Path.Combine(root, "target"));
        var targetFile = WriteFile(Path.Combine(target.FullName, "keep.txt"), 5, TimeSpan.Zero);

        var junk = Directory.CreateDirectory(Path.Combine(root, ".next", "node_modules"));
        var readOnly = WriteFile(Path.Combine(junk.FullName, "ro.js"), 40, TimeSpan.Zero);
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        WriteFile(Path.Combine(Directory.CreateDirectory(Path.Combine(junk.FullName, "deep", "er")).FullName, "x.js"), 60, TimeSpan.Zero);

        // What Node creates on Windows: a *file* symlink that points at a folder.
        try
        {
            File.CreateSymbolicLink(Path.Combine(junk.FullName, "firebase-admin-c1f692ba"), target.FullName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Assert.Inconclusive("Creating symlinks needs Developer Mode or admin rights.");
        }

        var result = SafeFileSystem.DeleteTree(Path.Combine(root, ".next"));

        result.SkippedCount.Should().Be(0);
        result.FreedBytes.Should().Be(100);
        Directory.Exists(Path.Combine(root, ".next")).Should().BeFalse();
        File.Exists(targetFile).Should().BeTrue();
    }

    [TestMethod]
    public void DeleteTree_Should_Keep_Going_Past_Locked_Files()
    {
        var junk = Directory.CreateDirectory(Path.Combine(root, "build"));
        var locked = WriteFile(Path.Combine(junk.FullName, "locked.bin"), 10, TimeSpan.Zero);
        var free = WriteFile(Path.Combine(junk.FullName, "free.bin"), 20, TimeSpan.Zero);

        CleanResult result;
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = SafeFileSystem.DeleteTree(junk.FullName);
        }

        result.FreedBytes.Should().Be(20);
        result.DeletedCount.Should().Be(1);
        result.SkippedCount.Should().BeGreaterThan(0);
        File.Exists(free).Should().BeFalse();
        File.Exists(locked).Should().BeTrue();
    }

    [TestMethod]
    public void OldSquirrelVersions_Should_Keep_Newest_And_Clean_Should_Remove_Old_Folders()
    {
        var old = Directory.CreateDirectory(Path.Combine(root, "app-9.10.0"));
        var older = Directory.CreateDirectory(Path.Combine(root, "app-9.2.1"));
        var newest = Directory.CreateDirectory(Path.Combine(root, "app-10.1.0"));
        Directory.CreateDirectory(Path.Combine(root, "packages"));
        WriteFile(Path.Combine(old.FullName, "Postman.exe"), 10, TimeSpan.FromDays(30));
        Directory.CreateDirectory(Path.Combine(older.FullName, "resources")).CreationTimeUtc = DateTime.UtcNow.AddDays(-60);

        SystemJunkCatalog.OldSquirrelVersions(root).Should().BeEmpty("the newest version is too fresh");

        newest.CreationTimeUtc = DateTime.UtcNow.AddDays(-2);
        var paths = SystemJunkCatalog.OldSquirrelVersions(root);
        paths.Should().BeEquivalentTo([old.FullName, older.FullName]);

        var location = new SystemJunkLocation("Old", "Test", paths, TimeSpan.Zero, true, RemoveRoots: true);
        location.Measure(TimeSpan.Zero).Clean();

        Directory.Exists(old.FullName).Should().BeFalse();
        Directory.Exists(older.FullName).Should().BeFalse();
        Directory.Exists(newest.FullName).Should().BeTrue();
    }

    [TestMethod]
    public void Clean_Should_Run_Tool_Commands_And_Report_Their_Output()
    {
        var cmd = SystemJunkCatalog.FindOnPath("cmd");
        cmd.Should().NotBeNull();

        var location = new SystemJunkLocation(
            "Tool", "Test", [], TimeSpan.Zero, true,
            Commands: [new ToolCommand(cmd!, "/c echo Total reclaimed space: 1MB"), new ToolCommand(cmd!, "/c exit 3")]);

        var result = new SystemJunkScanResult(location, 0, 0, TimeSpan.Zero).Clean();

        result.DeletedCount.Should().Be(1);
        result.SkippedCount.Should().Be(1);
        result.Note.Should().Be("Total reclaimed space: 1MB");
        SystemJunkCatalog.FindOnPath("crow-no-such-tool").Should().BeNull();
    }

    private static string WriteFile(string path, int bytes, TimeSpan age)
    {
        File.WriteAllBytes(path, new byte[bytes]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow - age);
        return path;
    }
}
