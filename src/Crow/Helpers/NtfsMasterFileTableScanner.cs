using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Crow.Helpers;

internal static partial class NtfsMasterFileTableScanner
{
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;
    private const uint OpenExisting = 3;
    private const uint FsctlEnumUsnData = 0x000900b3;
    private const uint FsctlQueryUsnJournal = 0x000900f4;
    private const int ErrorHandleEof = 38;
    private const int UsnBufferSize = 1024 * 1024;

    public static bool TryScan(Configuration config, out IReadOnlyList<JunkYard> junkYards)
    {
        junkYards = [];

        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            var roots = GetExistingScanRoots(config).ToList();
            if (roots.Count == 0)
                return true;

            var results = new List<JunkYard>();
            foreach (var volumeGroup in roots.GroupBy(r => r.VolumeRoot, StringComparer.OrdinalIgnoreCase))
            {
                if (!IsNtfsVolume(volumeGroup.Key))
                    return false;

                var volumeEntries = EnumerateVolume(volumeGroup.Key).ToList();
                var entriesById = volumeEntries.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
                var fullPathCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var entriesWithPaths = new List<ScannedEntry>();

                foreach (var entry in volumeEntries)
                {
                    var fullPath = ResolveFullPath(volumeGroup.Key, entry, entriesById, fullPathCache);
                    if (fullPath is not null)
                        entriesWithPaths.Add(new ScannedEntry(entry, fullPath));
                }

                var scanRoots = volumeGroup.ToList();
                if (!entriesWithPaths.Any(e => IsInAnyRoot(e.FullPath, scanRoots)))
                    return false;

                results.AddRange(FindJunkYards(config, scanRoots, entriesWithPaths));
            }

            junkYards = results;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or Win32Exception)
        {
            junkYards = [];
            return false;
        }
    }

    private static IEnumerable<ScanRoot> GetExistingScanRoots(Configuration config)
    {
        foreach (var path in config.LookIns.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            var directory = new DirectoryInfo(path);
            if (!directory.Exists)
                continue;

            var volumeRoot = Path.GetPathRoot(directory.FullName);
            if (string.IsNullOrWhiteSpace(volumeRoot))
                continue;

            yield return new ScanRoot(directory.FullName, volumeRoot);
        }
    }

    private static bool IsNtfsVolume(string volumeRoot)
    {
        var drive = new DriveInfo(volumeRoot);
        return drive.IsReady && string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<JunkYard> FindJunkYards(
        Configuration config,
        IReadOnlyCollection<ScanRoot> roots,
        IReadOnlyCollection<ScannedEntry> entries
    )
    {
        var ignoredPaths = config.Ignores
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(NormalizePath)
            .ToList();

        var candidates = entries
            .Where(e => IsInAnyRoot(e.FullPath, roots))
            .Where(e => !IsIgnored(e.FullPath, ignoredPaths))
            .ToList();

        var markerParents = candidates
            .Where(e => Sherlock.MatchesPattern(config.LookFor, e.Entry.Name.AsSpan(), MatchType.Win32))
            .Select(e => e.Entry.ParentId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (markerParents.Count == 0)
            return [];

        return candidates
            .Where(e => markerParents.Contains(e.Entry.ParentId))
            .Where(e => config.RemoveCandidates.Any(target => Sherlock.MatchesPattern(target, e.Entry.Name.AsSpan(), MatchType.Win32)))
            .Select(e => new JunkYard(
                e.FullPath,
                e.Entry.IsDirectory
                    ? JunkYardScanner.CalculateDirectorySize(new DirectoryInfo(e.FullPath))
                    : JunkYardScanner.GetFileSize(e.FullPath),
                e.Entry.IsDirectory ? JunkType.Directory : JunkType.File
            ));
    }

    private static IEnumerable<MftEntry> EnumerateVolume(string volumeRoot)
    {
        var volumeName = @"\\.\" + volumeRoot.TrimEnd('\\');
        using var volume = CreateFileW(
            volumeName,
            GenericRead,
            FileShareRead | FileShareWrite | FileShareDelete,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero
        );

        if (volume.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error());

        var nextUsn = QueryNextUsn(volume);
        var input = new byte[24];
        var output = new byte[UsnBufferSize];
        ulong startFileReferenceNumber = 0;

        while (true)
        {
            WriteUInt64(input, 0, startFileReferenceNumber);
            WriteInt64(input, 8, 0);
            WriteInt64(input, 16, nextUsn);

            if (!DeviceIoControl(volume, FsctlEnumUsnData, input, input.Length, output, output.Length, out var bytesReturned, IntPtr.Zero))
            {
                var error = Marshal.GetLastWin32Error();
                if (error == ErrorHandleEof)
                    yield break;

                throw new Win32Exception(error);
            }

            if (bytesReturned <= sizeof(ulong))
                yield break;

            startFileReferenceNumber = BitConverter.ToUInt64(output, 0);

            var offset = sizeof(ulong);
            while (offset < bytesReturned)
            {
                var recordLength = BitConverter.ToUInt32(output, offset);
                if (recordLength == 0 || offset + recordLength > bytesReturned)
                    break;

                var entry = ParseUsnRecord(output, offset);
                if (entry is not null)
                    yield return entry;

                offset += (int)recordLength;
            }
        }
    }

    private static long QueryNextUsn(SafeFileHandle volume)
    {
        var output = new byte[128];
        if (!DeviceIoControl(volume, FsctlQueryUsnJournal, [], 0, output, output.Length, out _, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        return BitConverter.ToInt64(output, 16);
    }

    private static MftEntry? ParseUsnRecord(byte[] buffer, int offset)
    {
        var majorVersion = BitConverter.ToUInt16(buffer, offset + 4);
        return majorVersion switch
        {
            2 => ParseUsnRecordV2(buffer, offset),
            >= 3 => ParseUsnRecordV3(buffer, offset),
            _ => null
        };
    }

    private static MftEntry ParseUsnRecordV2(byte[] buffer, int offset)
    {
        var id = BitConverter.ToUInt64(buffer, offset + 8).ToString(CultureInfo.InvariantCulture);
        var parentId = BitConverter.ToUInt64(buffer, offset + 16).ToString(CultureInfo.InvariantCulture);
        var attributes = BitConverter.ToUInt32(buffer, offset + 52);
        var fileNameLength = BitConverter.ToUInt16(buffer, offset + 56);
        var fileNameOffset = BitConverter.ToUInt16(buffer, offset + 58);
        var name = Encoding.Unicode.GetString(buffer, offset + fileNameOffset, fileNameLength);

        return new MftEntry(id, parentId, name, IsDirectory(attributes));
    }

    private static MftEntry ParseUsnRecordV3(byte[] buffer, int offset)
    {
        var id = Convert.ToHexString(buffer.AsSpan(offset + 8, 16));
        var parentId = Convert.ToHexString(buffer.AsSpan(offset + 24, 16));
        var attributes = BitConverter.ToUInt32(buffer, offset + 68);
        var fileNameLength = BitConverter.ToUInt16(buffer, offset + 72);
        var fileNameOffset = BitConverter.ToUInt16(buffer, offset + 74);
        var name = Encoding.Unicode.GetString(buffer, offset + fileNameOffset, fileNameLength);

        return new MftEntry(id, parentId, name, IsDirectory(attributes));
    }

    private static string? ResolveFullPath(
        string volumeRoot,
        MftEntry entry,
        IReadOnlyDictionary<string, MftEntry> entriesById,
        IDictionary<string, string?> cache
    )
    {
        if (cache.TryGetValue(entry.Id, out var cached))
            return cached;

        if (entry.Id == entry.ParentId || entry.Name == ".")
        {
            cache[entry.Id] = NormalizePath(volumeRoot);
            return cache[entry.Id];
        }

        if (!entriesById.TryGetValue(entry.ParentId, out var parent))
        {
            cache[entry.Id] = null;
            return null;
        }

        var parentPath = ResolveFullPath(volumeRoot, parent, entriesById, cache);
        cache[entry.Id] = parentPath is null ? null : Path.Combine(parentPath, entry.Name);
        return cache[entry.Id];
    }

    private static bool IsDirectory(uint attributes)
    {
        const uint fileAttributeDirectory = 0x00000010;
        return (attributes & fileAttributeDirectory) != 0;
    }

    private static bool IsInAnyRoot(string path, IEnumerable<ScanRoot> roots)
    {
        return roots.Any(root => IsSameOrChildPath(path, root.Path));
    }

    private static bool IsIgnored(string path, IEnumerable<string> ignoredPaths)
    {
        return ignoredPaths.Any(ignore => IsSameOrChildPath(path, ignore));
    }

    private static bool IsSameOrChildPath(string path, string parent)
    {
        var normalizedPath = NormalizePath(path);
        var normalizedParent = NormalizePath(parent);
        return string.Equals(normalizedPath, normalizedParent, StringComparison.OrdinalIgnoreCase)
               || normalizedPath.StartsWith(normalizedParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static void WriteUInt64(byte[] buffer, int offset, ulong value)
    {
        BitConverter.GetBytes(value).CopyTo(buffer, offset);
    }

    private static void WriteInt64(byte[] buffer, int offset, long value)
    {
        BitConverter.GetBytes(value).CopyTo(buffer, offset);
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        byte[] lpInBuffer,
        int nInBufferSize,
        byte[] lpOutBuffer,
        int nOutBufferSize,
        out int lpBytesReturned,
        IntPtr lpOverlapped
    );

    private sealed record ScanRoot(string Path, string VolumeRoot);
    private sealed record MftEntry(string Id, string ParentId, string Name, bool IsDirectory);
    private sealed record ScannedEntry(MftEntry Entry, string FullPath);
}