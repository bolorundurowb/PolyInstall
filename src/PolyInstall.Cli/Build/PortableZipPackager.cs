using System.Diagnostics;
using System.IO.Compression;

namespace PolyInstall.Cli.Build;

internal static class PortableZipPackager
{
    public static async Task CreateAsync(string source, string destination, string target, CancellationToken ct)
    {
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException($"Portable ZIP source directory not found: {source}");

        var isApp = source.EndsWith(".app", StringComparison.OrdinalIgnoreCase);
        if (target.StartsWith("osx-", StringComparison.OrdinalIgnoreCase) &&
            (!OperatingSystem.IsMacOS() || !isApp))
            throw new InvalidOperationException("Portable macOS ZIP packaging requires a pre-built .app directory on a macOS host.");

        var outputDirectory = Path.GetDirectoryName(destination) ?? throw new ArgumentException("Missing output directory.");
        if (Path.GetRelativePath(source, outputDirectory) is var relative &&
            relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !Path.IsPathRooted(relative))
            throw new InvalidOperationException("The portable ZIP output directory must be outside the source directory.");

        Directory.CreateDirectory(outputDirectory);
        using var temporary = new TemporaryDirectory();
        var archive = Path.Combine(temporary.Path, "portable.zip");
        if (isApp && OperatingSystem.IsMacOS())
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
        else
        {
            await Task.Run(() => ZipFile.CreateFromDirectory(source, archive, CompressionLevel.Optimal, false), ct);
        }

        ct.ThrowIfCancellationRequested();
        File.Move(archive, destination, overwrite: true);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("polyinstall-zip-");
        public string Path => directory.FullName;
        public void Dispose() => directory.Delete(recursive: true);
    }
}
