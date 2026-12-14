namespace Crow.Helpers;

public static class SystemJunkCatalog
{
    private const string SYSTEM = "System";
    private const string BROWSERS = "Browsers";
    private const string APPS = "Apps";
    private const string DEVELOPER = "Developer";

    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

    private static readonly string[] ChromiumCacheFolders = ["Cache", "Code Cache", "GPUCache"];
    private static readonly string[] ElectronCacheFolders = ["Cache", "Code Cache", "GPUCache", "CachedData"];

    /// <summary>
    /// Returns the junk locations that exist on this machine.
    /// </summary>
    public static IReadOnlyList<SystemJunkLocation> GetLocations()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        List<SystemJunkLocation> locations =
        [
            new("User temp files", SYSTEM, [Path.GetTempPath()], OneDay, true),
            new("Windows temp files", SYSTEM, [Path.Combine(windows, "Temp")], OneDay, true, RequiresAdmin: true),
            new("Crash dumps", SYSTEM, [Path.Combine(local, "CrashDumps")], TimeSpan.Zero, true),
            new(
                "Windows error reports",
                SYSTEM,
                [Path.Combine(local, "Microsoft", "Windows", "WER"), Path.Combine(programData, "Microsoft", "Windows", "WER")],
                TimeSpan.Zero,
                true
            ),
            new("DirectX shader cache", SYSTEM, [Path.Combine(local, "D3DSCache")], TimeSpan.Zero, true),
            new(
                "Thumbnail and icon cache",
                SYSTEM,
                [Path.Combine(local, "Microsoft", "Windows", "Explorer")],
                TimeSpan.Zero,
                true
            ),
            new("Recycle Bin", SYSTEM, RecycleBins(), TimeSpan.Zero, false),
            new(
                "Windows Update downloads",
                SYSTEM,
                [Path.Combine(windows, "SoftwareDistribution", "Download")],
                OneDay,
                false,
                RequiresAdmin: true
            ),
            new(
                "Internet cache",
                BROWSERS,
                [Path.Combine(local, "Microsoft", "Windows", "INetCache")],
                TimeSpan.Zero,
                true
            ),
            new(
                "Chrome cache",
                BROWSERS,
                ChromiumCaches(Path.Combine(local, "Google", "Chrome", "User Data")),
                TimeSpan.Zero,
                true
            ),
            new(
                "Edge cache",
                BROWSERS,
                ChromiumCaches(Path.Combine(local, "Microsoft", "Edge", "User Data")),
                TimeSpan.Zero,
                true
            ),
            new(
                "Brave cache",
                BROWSERS,
                ChromiumCaches(Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
                TimeSpan.Zero,
                true
            ),
            new(
                "Firefox cache",
                BROWSERS,
                SubFolders(Path.Combine(local, "Mozilla", "Firefox", "Profiles"), "cache2"),
                TimeSpan.Zero,
                true
            ),
            new(
                "App caches (VS Code, Discord, Slack, Teams, Postman, Docker Desktop)",
                APPS,
                ElectronCaches(
                    roaming,
                    ["Code", "discord", "Slack", Path.Combine("Microsoft", "Teams"), "Postman", "Docker Desktop"]
                ),
                TimeSpan.Zero,
                true
            ),
            new(
                "New Teams cache",
                APPS,
                ChromiumCaches(
                    Path.Combine(local, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache", "Microsoft", "MSTeams", "EBWebView")
                ),
                TimeSpan.Zero,
                true
            ),
            new(
                "AI app caches (Claude, ChatGPT, Cursor, Windsurf)",
                APPS,
                ElectronCaches(roaming, ["Claude", "ChatGPT", "Cursor", "Windsurf"]),
                TimeSpan.Zero,
                true
            ),
            new(
                "Old app versions (Postman, Claude, Discord, Slack, GitHub Desktop)",
                APPS,
                new[] { "Postman", "AnthropicClaude", "Discord", "slack", "GitHubDesktop" }
                    .SelectMany(app => OldSquirrelVersions(Path.Combine(local, app)))
                    .ToList(),
                TimeSpan.Zero,
                true,
                RemoveRoots: true
            ),
            new("Docker Desktop logs", APPS, [Path.Combine(local, "Docker", "log")], OneDay, false),
            new(
                "NVIDIA shader cache",
                APPS,
                [Path.Combine(local, "NVIDIA", "DXCache"), Path.Combine(local, "NVIDIA", "GLCache")],
                TimeSpan.Zero,
                false
            ),
            new("npm cache", DEVELOPER, [Path.Combine(local, "npm-cache")], TimeSpan.Zero, false),
            new("Yarn cache", DEVELOPER, [Path.Combine(local, "Yarn", "Cache")], TimeSpan.Zero, false),
            new("pip cache", DEVELOPER, [Path.Combine(local, "pip", "cache")], TimeSpan.Zero, false),
            new(
                "NuGet HTTP cache",
                DEVELOPER,
                [Path.Combine(local, "NuGet", "v3-cache"), Path.Combine(local, "NuGet", "plugins-cache")],
                TimeSpan.Zero,
                false
            ),
            new("NuGet packages", DEVELOPER, [Path.Combine(home, ".nuget", "packages")], TimeSpan.Zero, false),
            new("Gradle caches", DEVELOPER, [Path.Combine(home, ".gradle", "caches")], TimeSpan.Zero, false),
            new(
                "JetBrains IDE caches and logs",
                DEVELOPER,
                [
                    .. SubFolders(Path.Combine(local, "JetBrains"), "caches"),
                    .. SubFolders(Path.Combine(local, "JetBrains"), "log"),
                ],
                TimeSpan.Zero,
                false
            ),
            new(
                "Android Studio caches and logs",
                DEVELOPER,
                [
                    .. SubFolders(Path.Combine(local, "Google"), "caches", "AndroidStudio*"),
                    .. SubFolders(Path.Combine(local, "Google"), "log", "AndroidStudio*"),
                    Path.Combine(home, ".android", "cache"),
                ],
                TimeSpan.Zero,
                false
            ),
            new(
                "Hugging Face and PyTorch model caches",
                DEVELOPER,
                [Path.Combine(home, ".cache", "huggingface"), Path.Combine(home, ".cache", "torch")],
                TimeSpan.Zero,
                false
            ),
            new(
                "pnpm, Bun, uv, Go and Cargo caches",
                DEVELOPER,
                [
                    Path.Combine(local, "pnpm", "store"),
                    Path.Combine(home, ".bun", "install", "cache"),
                    Path.Combine(local, "uv", "cache"),
                    Path.Combine(local, "go-build"),
                    Path.Combine(home, ".cargo", "registry", "cache"),
                ],
                TimeSpan.Zero,
                false
            ),
        ];

        return locations
            .Select(l => l with { Paths = l.Paths.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList() })
            .Where(l => l.Paths.Count > 0)
            .ToList();
    }

    private static List<string> ChromiumCaches(string userDataPath)
    {
        if (!Directory.Exists(userDataPath))
            return [];

        var profiles = Directory
            .EnumerateDirectories(userDataPath)
            .Where(p => Path.GetFileName(p) is var name
                        && (name == "Default" || name.StartsWith("Profile ") || name == "Guest Profile"));

        return profiles
            .SelectMany(profile => ChromiumCacheFolders.Select(cache => Path.Combine(profile, cache)))
            .Append(Path.Combine(userDataPath, "ShaderCache"))
            .Append(Path.Combine(userDataPath, "GrShaderCache"))
            .ToList();
    }

    private static List<string> ElectronCaches(string root, string[] apps)
    {
        return apps
            .SelectMany(app => ElectronCacheFolders.Select(cache => Path.Combine(root, app, cache)))
            .ToList();
    }

    /// <summary>
    /// The current user's Recycle Bin folder on every fixed drive. Other users'
    /// bins are left alone.
    /// </summary>
    private static List<string> RecycleBins()
    {
        if (!OperatingSystem.IsWindows())
            return [];

        var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
        if (sid is null)
            return [];

        return DriveInfo
            .GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => Path.Combine(d.RootDirectory.FullName, "$Recycle.Bin", sid))
            .ToList();
    }

    private static List<string> SubFolders(string root, string child, string pattern = "*")
    {
        return Directory.Exists(root)
            ? Directory.EnumerateDirectories(root, pattern).Select(p => Path.Combine(p, child)).ToList()
            : [];
    }

    /// <summary>
    /// Squirrel installed apps (Postman, Discord, Slack...) keep every app-x.y.z folder
    /// after an update. Returns all but the newest, once the newest has been there a day,
    /// so an old version still running until restart is not pulled from under it.
    /// </summary>
    internal static List<string> OldSquirrelVersions(string appRoot)
    {
        if (!Directory.Exists(appRoot))
            return [];

        var versions = Directory
            .EnumerateDirectories(appRoot, "app-*")
            .Select(path => (Path: path, Version: Version.TryParse(Path.GetFileName(path)[4..], out var v) ? v : null))
            .Where(x => x.Version is not null)
            .OrderByDescending(x => x.Version)
            .ToList();

        if (versions.Count < 2 || Directory.GetCreationTimeUtc(versions[0].Path) > DateTime.UtcNow - OneDay)
            return [];

        return versions.Skip(1).Select(x => x.Path).ToList();
    }
}
