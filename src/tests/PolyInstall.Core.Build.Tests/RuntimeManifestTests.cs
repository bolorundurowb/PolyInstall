using System.Text.Json;
using PolyInstall.Cli.Build;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Build.Tests;

public class RuntimeManifestTests
{
    [Fact]
    public void SerializeRuntimeManifest_ShouldOmitSigning_WhenBuildSettingsContainSigningDetails()
    {
        var signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions { CertificatePath = "signing-cert.pfx" },
            Macos = new MacOsSigningOptions { Keychain = "signing.keychain" },
        };
        var manifest = new InstallManifest
        {
            Build = new BuildConfiguration
            {
                Signing = signing,
                InstallerTarget = "windows-x64",
            },
        };

        using var json = JsonDocument.Parse(InstallerBuildPipeline.SerializeRuntimeManifest(manifest));
        var build = json.RootElement.GetProperty("build");

        build.TryGetProperty("signing", out _).Must().BeFalse();
        build.GetProperty("installer_target").GetString().Must().Be("windows-x64");
        ReferenceEquals(signing, manifest.Build.Signing).Must().BeTrue();
    }

    [Fact]
    public void SerializeRuntimeManifest_ShouldOmitPortableZip_WhenBuildSettingsContainPortableZip()
    {
        var portable = new PortableZipOptions { SourceDir = "publish/{target}", Mode = "alongside" };
        var manifest = new InstallManifest
        {
            Build = new BuildConfiguration
            {
                PortableZip = portable,
                InstallerTarget = "windows-x64",
            },
        };

        using var json = JsonDocument.Parse(InstallerBuildPipeline.SerializeRuntimeManifest(manifest));
        var build = json.RootElement.GetProperty("build");

        build.TryGetProperty("portable_zip", out _).Must().BeFalse();
        ReferenceEquals(portable, manifest.Build.PortableZip).Must().BeTrue();
        portable.SourceDir.Must().Be("publish/{target}");
    }

    [Fact]
    public void SerializeRuntimeManifest_ShouldOmitAppBundle_WhenBuildSettingsContainDirectDmgPath()
    {
        var macos = new MacOsBuildOptions { Package = "dmg", AppBundle = "Release/MyApp.app" };
        var manifest = new InstallManifest
        {
            Build = new BuildConfiguration
            {
                Macos = macos,
                InstallerTarget = "osx-arm64",
            },
        };

        using var json = JsonDocument.Parse(InstallerBuildPipeline.SerializeRuntimeManifest(manifest));
        var build = json.RootElement.GetProperty("build");

        build.GetProperty("macos").TryGetProperty("app_bundle", out _).Must().BeFalse();
        macos.AppBundle.Must().Be("Release/MyApp.app");
    }
}
