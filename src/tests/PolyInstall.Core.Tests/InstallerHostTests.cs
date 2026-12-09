using System.Text.Json;
using PolyInstall.Hosting;
using PolyInstall.Install;
using PolyInstall.Manifest;
using PolyInstall.Pal;
using PolyInstall.Payload;

namespace PolyInstall.Core.Tests;

[Collection("Sequential")]
public sealed class InstallerHostTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
    private readonly string? previousInstallDirectory = InstallBootstrap.InstallDirectory;
    private readonly InstallMode previousMode = InstallBootstrap.SelectedInstallMode;
    private readonly ExistingInstallInfo? previousInstall = InstallBootstrap.ExistingInstall;
    private readonly HashSet<string> previousFeatures = new(InstallBootstrap.SelectedFeatures, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void RunSilent_ShouldExtractAndRepairBundle_WhenProbedInstallerIsRun()
    {
        var manifest = TestHelpers.Manifest("Sample", "1.0.0");
        manifest.Tasks = new TasksConfiguration
        {
            PreInstall =
            [
                new InstallTask
                {
                    Action = "check_prerequisite",
                    Parameters = new()
                    {
                        ["path"] = "{AppDir}/sdk.marker",
                        ["message"] = "Install the SDK before compiling.",
                    },
                },
            ],
        };
        var bundle = WriteBundle(manifest);
        var installDirectory = Path.Combine(directory.FullName, "installed");
        var probe = new InstallerHost.BundleProbe(bundle, InstallBundleReader.ReadManifestFromSeekableFile(bundle),
            new TestPal(installDirectory), null);
        string extractRoot;
        string zipPath;
        using (var session = InstallerHost.Open(probe))
        {
            extractRoot = session.ExtractRoot;
            zipPath = session.ZipPath;
            File.ReadAllText(Path.Combine(extractRoot, "payload.txt")).Must().Be("application");
            File.Exists(zipPath).Must().BeTrue();

            InstallerHost.RunSilent(session, ["--install-dir"]).Must().Be(SilentExitCodes.InvalidArguments);
            InstallerHost.RunSilent(session, ["--help"]).Must().Be(SilentExitCodes.Success);
            var installLog = Path.Combine(directory.FullName, "install.log");
            InstallerHost.RunSilent(session, ["--install-dir", installDirectory, "--features", "all",
                "--log", installLog]).Must().Be(SilentExitCodes.Success);
            File.ReadAllText(installLog).Must().Contain("Warning: Install the SDK before compiling.");

            var payload = Path.Combine(installDirectory, "payload.txt");
            File.ReadAllText(payload).Must().Be("application");
            File.Delete(payload);
            var repairLog = Path.Combine(directory.FullName, "repair.log");
            InstallerHost.RunSilent(session, ["--silent", "--install-dir", installDirectory, "--features", "default",
                "--log", repairLog]).Must().Be(SilentExitCodes.Success);
            File.ReadAllText(payload).Must().Be("application");
            File.ReadAllText(repairLog).Must().Contain("Repair complete.");
        }

        File.Exists(zipPath).Must().BeFalse();
        Directory.Exists(extractRoot).Must().BeFalse();
    }

    [Fact]
    public void RunSilent_ShouldKeepInstalledPayload_WhenAnotherProductTargetsTheSameDirectory()
    {
        var manifest = TestHelpers.Manifest("Sample", "1.0.0");
        var bundle = WriteBundle(manifest);
        var installDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, "installed")).FullName;
        var other = TestHelpers.Manifest("Other", "1.0.0");
        InstallStateIo.WriteState(installDirectory, TestHelpers.StateFor(other, installDirectory, "1.0.0", ["payload.txt"]));
        var existingPayload = Path.Combine(installDirectory, "payload.txt");
        File.WriteAllText(existingPayload, "keep this installation");
        using var session = InstallerHost.Open(new InstallerHost.BundleProbe(bundle, manifest, new TestPal(installDirectory), null));
        var logPath = Path.Combine(directory.FullName, "foreign.log");

        InstallerHost.RunSilent(session, ["--install-dir", installDirectory, "--log", logPath])
            .Must().Be(SilentExitCodes.ExistingInstallBlocks);
        File.ReadAllText(existingPayload).Must().Be("keep this installation");
        File.ReadAllText(logPath).Must().Contain("different product");
        InstallerHost.RunSilent(session, ["--install-dir", installDirectory, "--log", logPath])
            .Must().Be(SilentExitCodes.InvalidArguments);
    }

    private string WriteBundle(InstallManifest manifest)
    {
        var source = Path.Combine(directory.FullName, "source.txt");
        File.WriteAllText(source, "application");
        manifest.Build.Compression = "brotli";
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, InstallManifest.JsonOptions);
        var payload = PayloadArchive.PackAndCompress([("payload.txt", source)], PayloadCompression.Brotli);
        var path = Path.Combine(directory.FullName, "installer.bin");
        using var bundle = File.Create(path);
        bundle.Write([0x4D, 0x5A]);
        bundle.Write(manifestBytes);
        bundle.Write(payload);
        InstallPayloadTrailer.WriteFooter(bundle, manifestBytes.Length, payload.Length);
        return path;
    }

    public void Dispose()
    {
        InstallBootstrap.InstallDirectory = previousInstallDirectory;
        InstallBootstrap.SelectedInstallMode = previousMode;
        InstallBootstrap.ExistingInstall = previousInstall;
        InstallBootstrap.SelectedFeatures = previousFeatures;
        directory.Delete(recursive: true);
    }

    private sealed class TestPal(string directory) : IPolyInstallPal
    {
        public string AppDir => directory;
        public string UserHome => directory;
        public string LocalAppData => directory;
        public string Desktop => directory;
        public string ProgramFiles => directory;
        public IShortcutPal Shortcuts => throw new NotSupportedException();
        public IRegistryPal? Registry => null;
        public IDesktopEntryPal? DesktopEntries => null;
        public IFilePermissionsPal? FilePermissions => null;
        public IFileAssociationPal? FileAssociations => null;
        public IPathPal? Path => null;
        public IServiceManagerPal? Services => null;
        public IProcessManagerPal Processes { get; } = new NoOpProcessManagerPal();
        public IElevationPal Elevation { get; } = new PosixElevationPal();
    }
}
