using System.IO.Compression;
using System.Text;
using PolyInstall.Payload;

namespace PolyInstall.Core.Tests;

public class PayloadArchiveTests
{
    [Theory]
    [InlineData("lzma")]
    [InlineData("xz")]
    [InlineData("deflate")]
    public void ParseCompression_WithUnsupportedName_ThrowsArgumentException(string name)
    {
        ((Action)(() => PayloadArchive.ParseCompression(name))).Throws<ArgumentException>()
            .WithMessageContaining("brotli")
            .WithMessageContaining("gzip");
    }

    [Theory]
    [InlineData("brotli")]
    [InlineData("gzip")]
    [InlineData("Brotli")]
    public void ParseCompression_WithSupportedName_DoesNotThrow(string name)
    {
        ((Action)(() => PayloadArchive.ParseCompression(name))).NotThrow();
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void PackAndCompress_WithSingleFile_RoundTripsSuccessfully(PayloadCompression compression)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("n") + ".txt");
        var content = new string('a', 4096);
        File.WriteAllText(tempFile, content);
        try
        {
            var compressed = PayloadArchive.PackAndCompress(
                [("files/test.txt", tempFile)],
                compression);

            var decompressed = PayloadArchive.Decompress(compressed, compression);

            using var ms = new MemoryStream(decompressed);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            var entry = zip.GetEntry("files/test.txt") ?? throw new InvalidDataException("Payload entry is missing.");
            AssertEntryCompression(entry, compression);
            using var sr = new StreamReader(entry.Open());
            sr.ReadToEnd().Must().Be(content);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void PackAndCompress_WithMultipleFiles_IncludesAllEntries(PayloadCompression compression)
    {
        var dir = TestHelpers.NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.txt"), "A");
            File.WriteAllText(Path.Combine(dir, "b.txt"), "B");

            var compressed = PayloadArchive.PackAndCompress(
                [("a.txt", Path.Combine(dir, "a.txt")), ("b.txt", Path.Combine(dir, "b.txt"))],
                compression);

            var decompressed = PayloadArchive.Decompress(compressed, compression);
            using var ms = new MemoryStream(decompressed);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            zip.Entries.Select(e => e.FullName).Must().BeEquivalentTo(["a.txt", "b.txt"]);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(dir);
        }
    }

    [Fact]
    public void PackAndCompress_WithBackslashEntryName_NormalizesToForwardSlash()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("n") + ".txt");
        File.WriteAllText(tempFile, "x");
        try
        {
            var compressed = PayloadArchive.PackAndCompress(
                [("dir\\file.txt", tempFile)],
                PayloadCompression.GZip);

            var decompressed = PayloadArchive.Decompress(compressed, PayloadCompression.GZip);
            using var ms = new MemoryStream(decompressed);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            zip.Entries.Select(e => e.FullName).Must().Contain("dir/file.txt");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void PackAndCompressToFile_WithSingleFile_WritesCompressedPayload(PayloadCompression compression)
    {
        var dir = TestHelpers.NewTempDir();
        var payloadPath = Path.Combine(dir, "payload.bin");
        try
        {
            var sourcePath = Path.Combine(dir, "app.txt");
            var content = new string('b', 4096);
            File.WriteAllText(sourcePath, content);

            var length = PayloadArchive.PackAndCompressToFile(
                [("app.txt", sourcePath)],
                compression,
                payloadPath);

            length.Must().BeGreaterThan(0);
            new FileInfo(payloadPath).Length.Must().Be(length);

            var decompressed = PayloadArchive.Decompress(File.ReadAllBytes(payloadPath), compression);
            using var ms = new MemoryStream(decompressed);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            var entry = zip.GetEntry("app.txt") ?? throw new InvalidDataException("Payload entry is missing.");
            AssertEntryCompression(entry, compression);
            using var sr = new StreamReader(entry.Open());
            sr.ReadToEnd().Must().Be(content);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(dir);
        }
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void Decompress_WithAlreadyCancelledToken_ThrowsOperationCanceledException(PayloadCompression compression)
    {
        var compressed = PayloadArchive.PackAndCompress(
            [("test.txt", CreateTempFile("data"))],
            compression);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        ((Action)(() => PayloadArchive.Decompress(compressed, compression, cts.Token)))
            .Throws<OperationCanceledException>();
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void PackAndCompress_WithAlreadyCancelledToken_ThrowsOperationCanceledException(PayloadCompression compression)
    {
        var dir = TestHelpers.NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.txt"), "A");

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            ((Action)(() => PayloadArchive.PackAndCompress(
                [("a.txt", Path.Combine(dir, "a.txt"))],
                compression,
                cts.Token)))
                .Throws<OperationCanceledException>();
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(dir);
        }
    }

    [Theory]
    [InlineData(PayloadCompression.Brotli)]
    [InlineData(PayloadCompression.GZip)]
    public void PackAndCompress_ShouldRecordUnixMode_WhenHostHasOne(PayloadCompression compression)
    {
        var dir = TestHelpers.NewTempDir();
        try
        {
            var source = Path.Combine(dir, "hello");
            File.WriteAllText(source, "#!/bin/sh\necho hi\n");
            const UnixFileMode mode =
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                File.SetUnixFileMode(source, mode);

            var compressed = PayloadArchive.PackAndCompress([("hello", source)], compression);
            var zipBytes = PayloadArchive.Decompress(compressed, compression);

            using var ms = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            var recorded = (zip.GetEntry("hello")!.ExternalAttributes >> 16) & 0xFFF;

            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                recorded.Must().Be((int)mode);
            else
                recorded.Must().Be(0);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(dir);
        }
    }

    private static void AssertEntryCompression(ZipArchiveEntry entry, PayloadCompression compression)
    {
        if (compression == PayloadCompression.Brotli)
            entry.CompressedLength.Must().Be(entry.Length);
        else
            entry.CompressedLength.Must().BeLessThan(entry.Length);
    }

    private static string CreateTempFile(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("n") + ".txt");
        File.WriteAllText(path, content);
        return path;
    }
}
