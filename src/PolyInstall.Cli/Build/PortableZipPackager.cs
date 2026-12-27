using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace PolyInstall.Cli.Build;

internal static class PortableZipPackager
{
    private const int UnixFileTypeMask = 0xF000;
    private const int UnixRegularFile = 0x8000;
    private const int UnixDirectory = 0x4000;
    private const int UnixSymlink = 0xA000;
    private const int UnixDefaultFileMode = 0x1A4; // 0644
    private const int UnixDefaultExecutableMode = 0x1ED; // 0755
    private const byte UnixPlatform = 3;

    public static async Task CreateAsync(string source, string destination, string target, CancellationToken ct)
    {
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException($"Portable ZIP source directory not found: {source}");

        source = ResolveSource(source, target);

        var outputDirectory = Path.GetDirectoryName(destination) ?? throw new ArgumentException("Missing output directory.");
        if (Path.GetRelativePath(source, outputDirectory) is var relative &&
            relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !Path.IsPathRooted(relative))
            throw new InvalidOperationException("The portable ZIP output directory must be outside the source directory.");

        Directory.CreateDirectory(outputDirectory);
        var partial = destination + ".partial";
        try
        {
            if (IsAppBundle(source) && OperatingSystem.IsMacOS())
                await CreateMacOsAppArchiveAsync(source, partial, ct);
            else
                await CreateDirectoryArchiveAsync(source, partial, includeParent: IsAppBundle(source), ct);

            MarkArchiveAsUnix(partial);
            ct.ThrowIfCancellationRequested();
            File.Move(partial, destination, overwrite: true);
        }
        finally
        {
            TryDelete(partial);
        }
    }

    internal static string ResolveSource(string source, string target)
    {
        if (!target.StartsWith("osx-", StringComparison.OrdinalIgnoreCase))
            return source;

        if (!OperatingSystem.IsMacOS())
            throw new InvalidOperationException("Portable macOS ZIP packaging requires a macOS host.");

        if (IsAppBundle(source))
            return source;

        var apps = Directory.GetDirectories(source, "*.app");
        if (apps.Length == 1)
            return apps[0];

        throw new InvalidOperationException(
            "Portable macOS ZIP packaging requires a pre-built .app directory, or a directory that contains exactly one .app bundle.");
    }

    private static bool IsAppBundle(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .EndsWith(".app", StringComparison.OrdinalIgnoreCase);

    private static async Task CreateMacOsAppArchiveAsync(string source, string archive, CancellationToken ct)
    {
        var info = new ProcessStartInfo("/usr/bin/ditto") { UseShellExecute = false };
        foreach (var argument in new[] { "-c", "-k", "--sequesterRsrc", "--keepParent", source, archive })
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start ditto.");
        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill();
            await process.WaitForExitAsync();
            throw;
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"ditto failed with exit code {process.ExitCode}.");
    }

    private static async Task CreateDirectoryArchiveAsync(
        string source, string archive, bool includeParent, CancellationToken ct)
    {
        await using var stream = File.Create(archive);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        var prefix = includeParent ? Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) : "";
        if (includeParent)
            AddDirectoryEntry(zip, prefix + "/", source);
        await AddDirectoryContentsAsync(zip, source, prefix, ct);
    }

    private static async Task AddDirectoryContentsAsync(
        ZipArchive zip, string directory, string entryPrefix, CancellationToken ct)
    {
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            var entryName = string.IsNullOrEmpty(entryPrefix) ? name : entryPrefix + "/" + name;
            var linkTarget = TryGetLinkTarget(path);
            if (linkTarget is not null)
            {
                await AddSymlinkEntryAsync(zip, entryName.Replace('\\', '/'), linkTarget, path, ct);
                continue;
            }

            if (Directory.Exists(path))
            {
                AddDirectoryEntry(zip, entryName.Replace('\\', '/') + "/", path);
                await AddDirectoryContentsAsync(zip, path, entryName.Replace('\\', '/'), ct);
                continue;
            }

            var entry = zip.CreateEntry(entryName.Replace('\\', '/'), CompressionLevel.Optimal);
            entry.LastWriteTime = File.GetLastWriteTime(path);
            StampUnixMode(entry, path, UnixRegularFile, UnixDefaultFileMode);
            await using var destination = entry.Open();
            await using var source = File.OpenRead(path);
            await source.CopyToAsync(destination, ct);
        }
    }

    private static void AddDirectoryEntry(ZipArchive zip, string entryName, string path)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
        entry.LastWriteTime = Directory.GetLastWriteTime(path);
        StampUnixMode(entry, path, UnixDirectory, UnixDefaultExecutableMode);
    }

    private static async Task AddSymlinkEntryAsync(
        ZipArchive zip, string entryName, string linkTarget, string path, CancellationToken ct)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
        entry.LastWriteTime = File.GetLastWriteTime(path);
        StampUnixMode(entry, path, UnixSymlink, 0x1FF);
        await using var destination = entry.Open();
        var bytes = Encoding.UTF8.GetBytes(linkTarget.Replace('\\', '/'));
        await destination.WriteAsync(bytes, ct);
    }

    private static string? TryGetLinkTarget(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget ?? new DirectoryInfo(path).LinkTarget;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void StampUnixMode(ZipArchiveEntry entry, string path, int fileType, int fallbackMode)
    {
        var mode = fallbackMode;
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            try
            {
                var bits = (int)File.GetUnixFileMode(path) & 0xFFF;
                if (bits != 0)
                    mode = bits;
            }
            catch (PlatformNotSupportedException)
            {
            }
        }
        else if (fileType == UnixRegularFile && LooksExecutable(path))
        {
            mode = UnixDefaultExecutableMode;
        }

        entry.ExternalAttributes = (entry.ExternalAttributes & 0xFFFF) | (((fileType & UnixFileTypeMask) | mode) << 16);
    }

    private static bool LooksExecutable(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[4];
            var read = stream.Read(header);
            if (read >= 2 && header[0] == (byte)'#' && header[1] == (byte)'!')
                return true;
            if (read >= 4 && header[0] == 0x7F && header[1] == (byte)'E' && header[2] == (byte)'L' && header[3] == (byte)'F')
                return true;
            if (read < 4)
                return false;

            var magic = (uint)(header[0] << 24 | header[1] << 16 | header[2] << 8 | header[3]);
            return magic is 0xFEEDFACE or 0xCEFAEDFE or 0xFEEDFACF or 0xCFFAEDFE or 0xCAFEBABE or 0xBEBAFECA;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static void MarkArchiveAsUnix(string zipPath)
    {
        using var stream = new FileStream(zipPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        if (stream.Length < 22)
            return;

        var eocd = FindEndOfCentralDirectory(stream);
        if (eocd < 0)
            return;

        stream.Position = eocd + 10;
        Span<byte> counts = stackalloc byte[10];
        stream.ReadExactly(counts);
        var entries = BitConverter.ToUInt16(counts[..2]);
        var directoryOffset = BitConverter.ToUInt32(counts[6..]);
        if (entries == 0xFFFF || directoryOffset == 0xFFFFFFFF)
        {
            if (!TryReadZip64Directory(stream, eocd, out entries, out directoryOffset))
                return;
        }

        stream.Position = directoryOffset;
        Span<byte> header = stackalloc byte[46];
        for (var i = 0; i < entries; i++)
        {
            var start = stream.Position;
            stream.ReadExactly(header);
            if (BitConverter.ToUInt32(header[..4]) != 0x02014b50)
                return;

            stream.Position = start + 5;
            stream.WriteByte(UnixPlatform);
            var nameLength = BitConverter.ToUInt16(header[28..30]);
            var extraLength = BitConverter.ToUInt16(header[30..32]);
            var commentLength = BitConverter.ToUInt16(header[32..34]);
            stream.Position = start + 46 + nameLength + extraLength + commentLength;
        }
    }

    private static long FindEndOfCentralDirectory(FileStream stream)
    {
        var maxComment = (int)Math.Min(stream.Length, 22 + 65535);
        var buffer = new byte[maxComment];
        stream.Position = stream.Length - maxComment;
        stream.ReadExactly(buffer);
        for (var i = buffer.Length - 22; i >= 0; i--)
        {
            if (buffer[i] == 0x50 && buffer[i + 1] == 0x4B && buffer[i + 2] == 0x05 && buffer[i + 3] == 0x06)
                return stream.Length - maxComment + i;
        }

        return -1;
    }

    private static bool TryReadZip64Directory(FileStream stream, long eocd, out ushort entries, out uint directoryOffset)
    {
        entries = 0;
        directoryOffset = 0;
        if (eocd < 20)
            return false;

        stream.Position = eocd - 20;
        Span<byte> locator = stackalloc byte[20];
        stream.ReadExactly(locator);
        if (BitConverter.ToUInt32(locator[..4]) != 0x07064b50)
            return false;

        var zip64Offset = BitConverter.ToInt64(locator[8..16]);
        stream.Position = zip64Offset + 32;
        Span<byte> zip64 = stackalloc byte[24];
        stream.ReadExactly(zip64);
        var totalEntries = BitConverter.ToUInt64(zip64[..8]);
        var offset = BitConverter.ToUInt64(zip64[16..]);
        if (totalEntries > ushort.MaxValue || offset > uint.MaxValue)
            return false;

        entries = (ushort)totalEntries;
        directoryOffset = (uint)offset;
        return true;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup of a partial archive.
        }
    }
}
