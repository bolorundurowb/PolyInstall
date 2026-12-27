using PolyInstall.Hosting;
using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class WizardPresentationTests
{
    [Fact]
    public void Welcome_ShouldDescribeFreshInstall_WhenNoExistingInstallIsPresent()
    {
        var manifest = new InstallManifest { Metadata = new ManifestMetadata { Name = "SampleApp", Version = "1.2.3" } };
        var text = WizardPresentation.Welcome(manifest, existing: null, InstallMode.Install);
        text.Must().Contain("SampleApp 1.2.3");
        text.Must().Contain("install");
    }

    [Fact]
    public void Welcome_ShouldShowExistingFolder_WhenRepairing()
    {
        var manifest = new InstallManifest { Metadata = new ManifestMetadata { Name = "SampleApp", Version = "1.2.3" } };
        var existing = new ExistingInstallInfo { InstallLocation = @"C:\Program Files\SampleApp", DisplayVersion = "1.0.0" };
        var text = WizardPresentation.Welcome(manifest, existing, InstallMode.Repair);
        text.Must().Contain(@"C:\Program Files\SampleApp");
        text.Must().Contain("repair");
    }

    [Fact]
    public void StatusLine_ShouldHideInternalPayloadPaths_WhenProgressMentionsPolyinstallTools()
    {
        WizardPresentation.IsInternalLogEntry(@"Copy file: .polyinstall\tools\PolyInstall.Uninstall.exe").Must().BeTrue();
        WizardPresentation.StatusLine(@"Copy file: .polyinstall\tools\PolyInstall.Uninstall.exe")
            .Must().Be("Copying application files…");
        WizardPresentation.StatusLine("Copying application files").Must().Be("Copying application files");
    }
}
