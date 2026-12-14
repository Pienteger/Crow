namespace Crow.Helpers;

public static class SystemJunkCatalog
{
    private const string SYSTEM = "System";
    private const string BROWSERS = "Browsers";
    private const string APPS = "Apps";
    private const string DEVELOPER = "Developer";

    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);
    private static readonly TimeSpan OneWeek = TimeSpan.FromDays(7);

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
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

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
                "Windows Defender scan history",
                SYSTEM,
                [Path.Combine(programData, "Microsoft", "Windows Defender", "Scans", "History")],
                OneWeek,
                true,
                RequiresAdmin: true
            ),
            new(
                "Old Windows logs",
                SYSTEM,
                [Path.Combine(windows, "Logs", "CBS"), Path.Combine(windows, "Logs", "DISM"), Path.Combine(windows, "Panther")],
                OneWeek,
                true,
                RequiresAdmin: true
            ),
            new(
                "Windows Installer patch cache",
                SYSTEM,
                [Path.Combine(windows, "Installer", "$PatchCache$")],
                TimeSpan.Zero,
                false,
                RequiresAdmin: true
            ),
            new(
                "Previous Windows installation (Windows.old)",
                SYSTEM,
                [Path.Combine(Path.GetPathRoot(windows) ?? "C:\\", "Windows.old")],
                TimeSpan.Zero,
                false,
                RequiresAdmin: true,
                RemoveRoots: true
            ),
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
                "Vivaldi and Opera caches",
                BROWSERS,
                [
                    .. ChromiumCaches(Path.Combine(local, "Vivaldi", "User Data")),
                    Path.Combine(local, "Opera Software", "Opera Stable", "Cache"),
                    Path.Combine(local, "Opera Software", "Opera GX Stable", "Cache"),
                ],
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
                "App caches (VS Code, Discord, Slack, Teams, Postman, Docker Desktop, Figma, Notion, Obsidian, Signal)",
                APPS,
                [
                    .. ElectronCaches(
                        roaming,
                        [
                            "Code", "discord", "Slack", Path.Combine("Microsoft", "Teams"), "Postman", "Docker Desktop",
                            "Figma", "Notion", "obsidian", "Signal",
                        ]
                    ),
                    Path.Combine(roaming, "Code", "CachedExtensionVSIXs"),
                ],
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
                "Old app versions (Postman, Claude, Discord, Slack, GitHub Desktop, Figma, WhatsApp)",
                APPS,
                new[] { "Postman", "AnthropicClaude", "Discord", "slack", "GitHubDesktop", "Figma", "WhatsApp" }
                    .SelectMany(app => OldSquirrelVersions(Path.Combine(local, app)))
                    .ToList(),
                TimeSpan.Zero,
                true,
                RemoveRoots: true
            ),
            new("Docker Desktop logs", APPS, [Path.Combine(local, "Docker", "log")], OneDay, false),
            new(
                "Steam web cache",
                APPS,
                [
                    Path.Combine(local, "Steam", "htmlcache"),
                    Path.Combine(programFilesX86, "Steam", "appcache", "httpcache"),
                ],
                TimeSpan.Zero,
                true
            ),
            new(
                "Spotify offline cache",
                APPS,
                [Path.Combine(local, "Spotify", "Data"), Path.Combine(local, "Spotify", "Storage")],
                TimeSpan.Zero,
                false
            ),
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
                "Bun, uv, Go and Cargo caches",
                DEVELOPER,
                [
                    Path.Combine(home, ".bun", "install", "cache"),
                    Path.Combine(local, "uv", "cache"),
                    Path.Combine(local, "go-build"),
                    Path.Combine(home, ".cargo", "registry", "cache"),
                ],
                TimeSpan.Zero,
                false
            ),
            new(
                "Visual Studio component cache",
                DEVELOPER,
                SubFolders(Path.Combine(local, "Microsoft", "VisualStudio"), "ComponentModelCache"),
                TimeSpan.Zero,
                false
            ),
            new("Maven repository", DEVELOPER, [Path.Combine(home, ".m2", "repository")], TimeSpan.Zero, false),
            new("Dart and Flutter package cache", DEVELOPER, [Path.Combine(local, "Pub", "Cache", "hosted")], TimeSpan.Zero, false),
            new(
                "Playwright and Puppeteer browsers",
                DEVELOPER,
                [Path.Combine(local, "ms-playwright"), Path.Combine(home, ".cache", "puppeteer")],
                TimeSpan.Zero,
                false
            ),
        ];

        // Tools that clean up after themselves better than deleting their files.
        // Each only shows up when its program is installed.
        locations.AddRange(
        [
            Tool("Delivery Optimization cache", SYSTEM, true, true,
                ("powershell", "-NoProfile -Command Delete-DeliveryOptimizationCache -Force")),
            Tool("Windows component store (DISM)", SYSTEM, false, true,
                ("dism", "/Online /Cleanup-Image /StartComponentCleanup")),
            Tool("Docker dangling images and build cache", DEVELOPER, true, false,
                ("docker", "image prune -f"), ("docker", "builder prune -f")),
            Tool("Docker stopped containers and unused networks", DEVELOPER, false, false,
                ("docker", "container prune -f"), ("docker", "network prune -f")),
            Tool("Podman dangling images", DEVELOPER, true, false, ("podman", "image prune -f")),
            Tool("pnpm store (unused packages)", DEVELOPER, false, false, ("pnpm", "store prune")),
            Tool("Leftover .NET workload packs", DEVELOPER, false, false, ("dotnet", "workload clean")),
            Tool("Conda package cache", DEVELOPER, false, false, ("conda", "clean --all -y")),
        ]);

        return locations
            .Select(l => l with { Paths = l.Paths.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList() })
            .Where(l => l.Paths.Count > 0 || l.Commands is not null)
            .ToList();
    }

    /// <summary>
    /// A location cleaned by running commands. Its commands stay null, which drops
    /// the location, unless every program is installed.
    /// </summary>
    private static SystemJunkLocation Tool(
        string name, string category, bool selectedByDefault, bool requiresAdmin,
        params (string Program, string Arguments)[] commands)
    {
        var resolved = commands
            .Select(c => FindOnPath(c.Program) is { } path ? new ToolCommand(path, c.Arguments) : null)
            .ToList();

        return new SystemJunkLocation(
            name, category, [], TimeSpan.Zero, selectedByDefault, requiresAdmin,
            Commands: resolved.TrueForAll(c => c is not null) ? resolved! : null);
    }

    /// <summary>
    /// Finds a program the way the shell would, trying each PATHEXT extension.
    /// </summary>
    internal static string? FindOnPath(string program)
    {
        var extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(dir => extensions.Select(ext => Path.Combine(dir.Trim('"'), program + ext)))
            .FirstOrDefault(File.Exists);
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
