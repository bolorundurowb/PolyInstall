#:project ../src/PolyInstall.Core/PolyInstall.Core.csproj

using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using PolyInstall.Payload;

var compression = PayloadCompression.Brotli;
if (args.FirstOrDefault() == "--gzip")
{
    compression = PayloadCompression.GZip;
    args = args[1..];
}

if (!OperatingSystem.IsWindows() || args.Length < 2)
{
    Console.Error.WriteLine("Usage: dotnet run --file tools/benchmark-payload.cs -- [--gzip] <Windows silent stub> <fixture directory> [...]");
    return 1;
}

var stub = Path.GetFullPath(args[0]);
var scratch = Directory.CreateTempSubdirectory("polyinstall-benchmark-");
var installer = Path.Combine(scratch.FullName, "benchmark.exe");
var compressedPath = Path.Combine(scratch.FullName, "payload.bin");
var intermediateZip = Path.Combine(scratch.FullName, "payload.zip");
var compressionName = compression == PayloadCompression.GZip ? "gzip" : "brotli";
var manifest = Encoding.UTF8.GetBytes($$"""
    {
      "metadata": { "name": "{{scratch.Name}}", "version": "1.0.0", "publisher": "PolyInstall" },
      "build": { "compression": "{{compressionName}}", "windows": { "install_scope": "user", "register_arp": false } },
      "ui": { "mode": "silent" }
    }
    """);
(string Name, int? Quality)[] variants = compression == PayloadCompression.GZip
    ? [("deflate-current", null), ("store-current", null)]
    : [("deflate-current", null), ("store-current", null), ("store-q6", 6)];

try
{
    Console.WriteLine("fixture,variant,source_bytes,installer_bytes,build_ms,install_ms,build_temp_bytes,install_temp_bytes");
    foreach (var fixture in args.Skip(1))
    {
        var root = Path.GetFullPath(fixture);
        var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => (EntryName: Path.GetRelativePath(root, path).Replace('\\', '/'), FullPath: path))
            .OrderBy(file => file.EntryName, StringComparer.Ordinal)
            .ToArray();
        if (files.Length == 0)
            throw new ArgumentException($"Fixture is empty: {root}");

        var sourceBytes = files.Sum(file => new FileInfo(file.FullPath).Length);
        var hashes = files.Select(file => HashFile(file.FullPath)).ToArray();
        foreach (var variant in variants)
        {
            var buildTimes = new double[3];
            var installTimes = new double[3];
            long payloadBytes = 0;
            long installerBytes = 0;
            long zipBytes = 0;
            for (var run = 0; run <= buildTimes.Length; run++)
            {
                var stopwatch = Stopwatch.StartNew();
                payloadBytes = variant.Name == "store-current"
                    ? PayloadArchive.PackAndCompressToFile(files, compression, compressedPath)
                    : PackVariant(files, compressedPath, compression, variant.Quality);
                File.Copy(stub, installer, overwrite: true);
                using (var bundle = File.Open(installer, FileMode.Append))
                using (var payload = File.OpenRead(compressedPath))
                {
                    bundle.Write(manifest);
                    payload.CopyTo(bundle);
                    InstallPayloadTrailer.WriteFooter(bundle, manifest.Length, payloadBytes);
                }
                var buildMs = stopwatch.Elapsed.TotalMilliseconds;
                installerBytes = new FileInfo(installer).Length;
                File.Delete(compressedPath);

                var embedded = InstallBundleReader.ReadManifestFromSeekableFile(installer);
                InstallBundleReader.DecompressPayloadToFile(installer, embedded, intermediateZip);
                zipBytes = new FileInfo(intermediateZip).Length;
                File.Delete(intermediateZip);

                var destination = Path.Combine(scratch.FullName, "installed");
                var log = Path.Combine(scratch.FullName, "install.log");
                var start = new ProcessStartInfo(installer) { UseShellExecute = false };
                start.ArgumentList.Add("--install-dir");
                start.ArgumentList.Add(destination);
                start.ArgumentList.Add("--log");
                start.ArgumentList.Add(log);
                var runtimeTemp = Directory.CreateDirectory(Path.Combine(scratch.FullName, "runtime-temp"));
                start.Environment["TEMP"] = runtimeTemp.FullName;
                start.Environment["TMP"] = runtimeTemp.FullName;
                start.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = Path.Combine(scratch.FullName, "bundle-cache");
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                stopwatch.Restart();
                using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start installer.");
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                Task.WaitAll(stdout, stderr);
                var installMs = stopwatch.Elapsed.TotalMilliseconds;
                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"Installer exited with code {process.ExitCode}.{Environment.NewLine}{stderr.Result}{stdout.Result}");

                for (var index = 0; index < files.Length; index++)
                {
                    var installedPath = Path.Combine(destination, files[index].EntryName);
                    if (!HashFile(installedPath).AsSpan().SequenceEqual(hashes[index]))
                        throw new InvalidDataException($"Installed bytes differ: {files[index].EntryName}");
                }
                var leftoverPayloads = runtimeTemp.GetFileSystemInfos("polyinstall-*");
                if (leftoverPayloads.Length != 0)
                    throw new IOException($"Installer left temporary payloads: {string.Join(", ", leftoverPayloads.Select(item => item.Name))}");
                File.Delete(log);
                Directory.Delete(destination, recursive: true);
                if (run > 0)
                {
                    buildTimes[run - 1] = buildMs;
                    installTimes[run - 1] = installMs;
                }
            }
            Array.Sort(buildTimes);
            Array.Sort(installTimes);
            var fixtureName = Path.GetFileName(Path.TrimEndingDirectorySeparator(root)).Replace("\"", "\"\"");
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"\"{fixtureName}\",{variant.Name},{sourceBytes},{installerBytes},{buildTimes[1]:F1},{installTimes[1]:F1},{payloadBytes},{zipBytes + sourceBytes}"));
        }
    }
    return 0;
}
finally
{
    scratch.Delete(recursive: true);
}

static long PackVariant((string EntryName, string FullPath)[] files, string outputPath, PayloadCompression compression, int? quality)
{
    var entryCompression = quality.HasValue ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
    using (var output = File.Create(outputPath))
    using (var compressed = compression switch
    {
        PayloadCompression.GZip => (Stream)new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true),
        _ when quality is int level => new BrotliStream(output, new BrotliCompressionOptions { Quality = level }, leaveOpen: true),
        _ => new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true),
    })
    using (var zip = new ZipArchive(compressed, ZipArchiveMode.Create))
    {
        foreach (var (name, path) in files)
        {
            using var source = File.OpenRead(path);
            using var entry = zip.CreateEntry(name, entryCompression).Open();
            source.CopyTo(entry);
        }
    }
    return new FileInfo(outputPath).Length;
}

static byte[] HashFile(string path)
{
    using var file = File.OpenRead(path);
    return SHA256.HashData(file);
}
