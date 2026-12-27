using System.Diagnostics;
using System.IO.Compression;
using PolyInstall.Cli.Build;

namespace PolyInstall.Core.Build.Tests;

public sealed class PortableZipPackagerTests
{
    [Fact]
    public async Task CreateAsync_ShouldPreserveRelativeLayout_WhenPackagingPublishDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
            var runtime = Directory.CreateDirectory(Path.Combine(publish.FullName, "runtime"));
            File.WriteAllText(Path.Combine(publish.FullName, "Sample.exe"), "executable");
            File.WriteAllText(Path.Combine(runtime.FullName, "library.dll"), "runtime");
            var archive = Path.Combine(root.FullName, "out", "Sample.zip");

            await PortableZipPackager.CreateAsync(publish.FullName, archive, "windows-x64", CancellationToken.None);

            var extracted = Path.Combine(root.FullName, "extracted");
            ZipFile.ExtractToDirectory(archive, extracted);
            File.ReadAllText(Path.Combine(extracted, "Sample.exe")).Must().Be("executable");
            File.ReadAllText(Path.Combine(extracted, "runtime", "library.dll")).Must().Be("runtime");
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldRejectMissingSource_WhenPublishDirectoryDoesNotExist()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var missing = Path.Combine(root.FullName, "missing");
            var archive = Path.Combine(root.FullName, "Sample.zip");
            Func<Task> act = () => PortableZipPackager.CreateAsync(missing, archive, "windows-x64", CancellationToken.None);
            (await act.ThrowsAsync<DirectoryNotFoundException>()).WithMessageContaining("not found");
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldRejectOutputInsideSource_WhenDestinationIsNested()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
            File.WriteAllText(Path.Combine(publish.FullName, "Sample.exe"), "executable");
            var archive = Path.Combine(publish.FullName, "dist", "Sample.zip");
            Func<Task> act = () => PortableZipPackager.CreateAsync(publish.FullName, archive, "windows-x64", CancellationToken.None);
            (await act.ThrowsAsync<InvalidOperationException>()).WithMessageContaining("outside the source directory");
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldRejectMacOsTarget_WhenSourceIsNotAnAppBundle()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
            File.WriteAllText(Path.Combine(publish.FullName, "Sample"), "binary");
            var archive = Path.Combine(root.FullName, "Sample.zip");
            Func<Task> act = () => PortableZipPackager.CreateAsync(publish.FullName, archive, "osx-arm64", CancellationToken.None);
            var error = await act.ThrowsAsync<InvalidOperationException>();
            if (OperatingSystem.IsMacOS())
                error.WithMessageContaining(".app");
            else
                error.WithMessageContaining("macOS host");
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldPreservePermissionsAndSymlinks_WhenPackingAPublishDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
            var binary = Path.Combine(publish.FullName, "sample");
            File.WriteAllBytes(binary, [0x7F, (byte)'E', (byte)'L', (byte)'F', 0, 1, 2, 3]);
            File.WriteAllText(Path.Combine(publish.FullName, "readme.txt"), "docs");
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                File.SetUnixFileMode(binary,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                File.CreateSymbolicLink(Path.Combine(publish.FullName, "sample-link"), "sample");
            }

            var archive = Path.Combine(root.FullName, "sample.zip");
            await PortableZipPackager.CreateAsync(publish.FullName, archive, "linux-x64", CancellationToken.None);

            using var zip = ZipFile.OpenRead(archive);
            var binaryMode = (zip.GetEntry("sample")!.ExternalAttributes >> 16) & 0x1FF;
            (binaryMode & 0x49).Must().NotBe(0);
            ReadCentralDirectoryPlatform(archive).Must().Be(3);
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                var link = zip.GetEntry("sample-link");
                link.Must().NotBeNull();
                using var reader = new StreamReader(link!.Open());
                reader.ReadToEnd().Must().Be("sample");
                ((link.ExternalAttributes >> 16) & 0xF000).Must().Be(0xA000);
            }
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ResolveSource_ShouldFindSingleAppBundle_WhenDirectoryContainsOneApp()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        var root = Directory.CreateTempSubdirectory();
        try
        {
            var app = Directory.CreateDirectory(Path.Combine(root.FullName, "Sample.app"));
            PortableZipPackager.ResolveSource(root.FullName, "osx-arm64").Must().Be(app.FullName);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldPreserveSignedApp_WhenRunningOnMacOs()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        var root = Directory.CreateTempSubdirectory();
        var extracted = Directory.CreateDirectory(Path.Combine(root.FullName, "extracted"));
        try
        {
            var app = Path.Combine(root.FullName, "Sample.app");
            var macos = Directory.CreateDirectory(Path.Combine(app, "Contents", "MacOS"));
            var resources = Directory.CreateDirectory(Path.Combine(app, "Contents", "Resources"));
            File.Copy("/usr/bin/true", Path.Combine(macos.FullName, "Sample"));
            File.SetUnixFileMode(Path.Combine(macos.FullName, "Sample"),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(Path.Combine(resources.FullName, "data.txt"), "data");
            File.CreateSymbolicLink(Path.Combine(resources.FullName, "link.txt"), "data.txt");
            File.WriteAllText(Path.Combine(app, "Contents", "Info.plist"), """
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                <plist version="1.0"><dict>
                <key>CFBundleExecutable</key><string>Sample</string>
                <key>CFBundleIdentifier</key><string>com.example.sample</string>
                <key>CFBundlePackageType</key><string>APPL</string>
                </dict></plist>
                """);
            Run("codesign", "--force", "--sign", "-", app);
            var archive = Path.Combine(root.FullName, "Sample.zip");
            await PortableZipPackager.CreateAsync(app, archive, "osx-arm64", CancellationToken.None);
            Run("ditto", "-x", "-k", archive, extracted.FullName);
            var installedApp = Path.Combine(extracted.FullName, "Sample.app");
            Run("codesign", "--verify", "--strict", installedApp);
            new FileInfo(Path.Combine(installedApp, "Contents", "Resources", "link.txt")).LinkTarget.Must().Be("data.txt");
            File.ReadAllText(Path.Combine(installedApp, "Contents", "Resources", "data.txt")).Must().Be("data");
            File.GetUnixFileMode(Path.Combine(installedApp, "Contents", "MacOS", "Sample"))
                .HasFlag(UnixFileMode.UserExecute).Must().BeTrue();
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static byte ReadCentralDirectoryPlatform(string archive)
    {
        var bytes = File.ReadAllBytes(archive);
        for (var i = 0; i <= bytes.Length - 6; i++)
        {
            if (bytes[i] == 0x50 && bytes[i + 1] == 0x4B && bytes[i + 2] == 0x01 && bytes[i + 3] == 0x02)
                return bytes[i + 5];
        }

        throw new InvalidOperationException("The ZIP central directory was not found.");
    }

    private static void Run(string executable, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException(executable);
        process.WaitForExit(120_000).Must().BeTrue();
        process.ExitCode.Must().Be(0);
    }
}
