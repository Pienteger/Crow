namespace Crow.Models;

/// <summary>
/// A well-known place where the OS or apps leave disposable files.
/// Only the contents of <see cref="Paths"/> are cleaned; the folders themselves stay
/// unless <see cref="RemoveRoots"/> is set.
/// </summary>
/// <param name="Name">Display name.</param>
/// <param name="Category">Group the location belongs to.</param>
/// <param name="Paths">Existing directories that make up this location.</param>
/// <param name="MinAge">Files modified more recently than this are left alone.</param>
/// <param name="SelectedByDefault">Whether the location is safe to clean without thinking about it.</param>
/// <param name="RequiresAdmin">Whether cleaning it fully needs an elevated shell.</param>
/// <param name="RemoveRoots">Whether the folders in <see cref="Paths"/> are deleted too once empty.</param>
/// <param name="Commands">Tool commands that clean the location instead of deleting files, such as docker prune.</param>
public sealed record SystemJunkLocation(
    string Name,
    string Category,
    IReadOnlyList<string> Paths,
    TimeSpan MinAge,
    bool SelectedByDefault,
    bool RequiresAdmin = false,
    bool RemoveRoots = false,
    IReadOnlyList<ToolCommand>? Commands = null
);

/// <summary>A program to run, given as its full path, and its arguments.</summary>
public sealed record ToolCommand(string FileName, string Arguments);

public sealed record SystemJunkScanResult(
    SystemJunkLocation Location,
    long Size,
    int FileCount,
    TimeSpan MinAge
);

/// <param name="Note">What a tool command reported, shown instead of the freed size.</param>
public sealed record CleanResult(long FreedBytes, int DeletedCount, int SkippedCount, string? Note = null);
