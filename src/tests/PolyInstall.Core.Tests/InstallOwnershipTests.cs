using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class InstallOwnershipTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemoveOwnedFiles_ShouldPreserveUntrackedFiles_WhenUninstalling(bool hasInventory)
    {
        var root = TestHelpers.NewTempDir();
        var unrelatedRoot = TestHelpers.NewTempDir();
        try
        {
            var payload = Path.Combine(root, "payload.txt");
            var userData = Path.Combine(root, "user-data.txt");
            var toolData = Path.Combine(InstallStatePaths.PolyDir(root), "user-data.txt");
            var unrelatedFile = Path.Combine(unrelatedRoot, "outside.txt");
            InstallStateIo.WriteState(root, new InstallStateDocument());
            InstallStateIo.WriteEmbeddedManifest(root, new InstallManifest());
            File.WriteAllText(payload, "payload");
            File.WriteAllText(userData, "user data");
            File.WriteAllText(toolData, "user data");
            File.WriteAllText(unrelatedFile, "outside");
            var outsideRelativePath = Path.GetRelativePath(root, unrelatedFile);

            var defer = UninstallCoordinator.RemoveOwnedFiles(
                root, hasInventory ? ["payload.txt", outsideRelativePath, unrelatedFile] : null,
                Path.Combine(unrelatedRoot, "host"), ownsWindowsHost: false);

            defer.Must().BeFalse();
            File.Exists(payload).Must().Be(!hasInventory);
            File.Exists(userData).Must().BeTrue();
            File.Exists(toolData).Must().BeTrue();
            File.Exists(unrelatedFile).Must().BeTrue();
            File.Exists(InstallStatePaths.InstallStatePath(root)).Must().BeFalse();
            File.Exists(InstallStatePaths.EmbeddedManifestPath(root)).Must().BeFalse();
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(root);
            TestHelpers.TryDeleteDirectory(unrelatedRoot);
        }
    }

    [Fact]
    public void WriteState_ShouldReplaceTheFile_WhenAReaderHasItOpen()
    {
        var root = TestHelpers.NewTempDir();
        try
        {
            InstallStateIo.WriteState(root, new InstallStateDocument { DisplayVersion = "1.0.0" });
            using var original = new FileStream(InstallStatePaths.InstallStatePath(root), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(original);

            InstallStateIo.WriteState(root, new InstallStateDocument { DisplayVersion = "2.0.0" });

            reader.ReadToEnd().Must().Contain("1.0.0");
            InstallStateIo.ReadState(root).DisplayVersion.Must().Be("2.0.0");
            Directory.EnumerateFiles(InstallStatePaths.PolyDir(root)).Count().Must().Be(1);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(root);
        }
    }
}
