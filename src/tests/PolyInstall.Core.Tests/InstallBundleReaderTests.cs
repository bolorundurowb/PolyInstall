using System.IO.Compression;
using System.Text;
using System.Text.Json;
using PolyInstall.Manifest;
using PolyInstall.Payload;

namespace PolyInstall.Core.Tests;

public class InstallBundleReaderTests
{
    [Fact]
    public void ReadFromStream_DecompressesPayloadZip()
    {
        var root = Path.Combine(Path.GetTempPath(), "polyinstall-bundle-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(root);
        var filePath = Path.Combine(root, "f.txt");
        File.WriteAllText(filePath, "payload-body");
        try
        {
            var manifest = new InstallManifest
            {
                Metadata = new ManifestMetadata { Name = "App", Version = "1.0.0" },
                Build = new BuildConfiguration
                {
                    OutputDir = "out",
                    Compression = "gzip",
                    Targets = ["linux-x64"],
                },
                Ui = new UiConfiguration { Theme = "dark", WizardSteps = [] },
                Files = [],
            };
            var manifestJson = JsonSerializer.Serialize(manifest, InstallManifest.JsonOptions);
            var manifestBytes = Encoding.UTF8.GetBytes(manifestJson);
            var compressed = PayloadArchive.PackAndCompress(
                [("files/f.txt", filePath)],
                PayloadCompression.GZip);

            using var bundle = new MemoryStream();
            var prefix = new byte[] { 0x4D, 0x5A };
            bundle.Write(prefix);
            bundle.Write(manifestBytes);
            bundle.Write(compressed);
            InstallPayloadTrailer.WriteFooter(bundle, manifestBytes.Length, compressed.Length);
            bundle.Write(Encoding.UTF8.GetBytes("signature-like-bytes"));
            bundle.Position = 0;

            var (readManifest, readCompressed) = InstallBundleReader.ReadFromStream(bundle);
            readManifest.Metadata.Name.Must().Be("App");
            readManifest.Build.Compression.Must().Be("gzip");

            var zipBytes = InstallBundleReader.DecompressPayload(readManifest, readCompressed);
            using var zipMs = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(zipMs, ZipArchiveMode.Read);
            var entry = zip.GetEntry("files/f.txt");
            entry.Must().NotBeNull();
            using var sr = new StreamReader(entry!.Open());
            sr.ReadToEnd().Must().Be("payload-body");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    [Theory]
    [InlineData("brotli", false)]
    [InlineData("brotli", true)]
    [InlineData("gzip", false)]
    [InlineData("gzip", true)]
    public void DecompressPayloadToFile_ShouldWriteReadableZip_WhenBundleUsesSupportedEntryMethod(
        string compressionName, bool legacyDeflate)
    {
        var root = Path.Combine(Path.GetTempPath(), "polyinstall-bundle-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(root);
        var sourcePath = Path.Combine(root, "source.txt");
        var bundlePath = Path.Combine(root, "installer.bin");
        var zipPath = Path.Combine(root, "payload.zip");
        File.WriteAllText(sourcePath, "payload-body");
        try
        {
            var manifest = new InstallManifest
            {
                Metadata = new ManifestMetadata { Name = "App", Version = "1.0.0" },
                Build = new BuildConfiguration
                {
                    OutputDir = "out",
                    Compression = compressionName,
                    Targets = ["linux-x64"],
                },
                Ui = new UiConfiguration { Theme = "dark", WizardSteps = [] },
                Files = [],
            };
            var manifestJson = JsonSerializer.Serialize(manifest, InstallManifest.JsonOptions);
            var manifestBytes = Encoding.UTF8.GetBytes(manifestJson);
            var compression = PayloadArchive.ParseCompression(compressionName);
            var compressed = legacyDeflate
                ? CreateLegacyPayload(sourcePath, compression)
                : PayloadArchive.PackAndCompress([("files/source.txt", sourcePath)], compression);

            using (var bundle = File.Create(bundlePath))
            {
                bundle.Write([0x4D, 0x5A]);
                bundle.Write(manifestBytes);
                bundle.Write(compressed);
                InstallPayloadTrailer.WriteFooter(bundle, manifestBytes.Length, compressed.Length);
            }

            var readManifest = InstallBundleReader.ReadManifestFromSeekableFile(bundlePath);
            InstallBundleReader.DecompressPayloadToFile(bundlePath, readManifest, zipPath);

            using var zipFs = File.OpenRead(zipPath);
            using var zip = new ZipArchive(zipFs, ZipArchiveMode.Read);
            var entry = zip.GetEntry("files/source.txt") ?? throw new InvalidDataException("Payload entry is missing.");
            using var sr = new StreamReader(entry.Open());
            sr.ReadToEnd().Must().Be("payload-body");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static byte[] CreateLegacyPayload(string sourcePath, PayloadCompression compression)
    {
        using var bytes = new MemoryStream();
        using (Stream outer = compression == PayloadCompression.Brotli
            ? new BrotliStream(bytes, CompressionLevel.Optimal, leaveOpen: true)
            : new GZipStream(bytes, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var zip = new ZipArchive(outer, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(sourcePath, "files/source.txt", CompressionLevel.Optimal);
        }
        return bytes.ToArray();
    }
}
