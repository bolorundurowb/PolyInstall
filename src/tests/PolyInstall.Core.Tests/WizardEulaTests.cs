using PolyInstall.Hosting;

namespace PolyInstall.Core.Tests;

public class WizardEulaTests
{
    [Fact]
    public void CanAdvance_ShouldRequireLoadedLicenceAndAcceptance_WhenLeavingTheLicenceStep()
    {
        WizardEula.CanAdvance(licenceLoaded: true, accepted: true).Must().BeTrue();
        WizardEula.CanAdvance(licenceLoaded: true, accepted: false).Must().BeFalse();
        WizardEula.CanAdvance(licenceLoaded: false, accepted: true).Must().BeFalse();
    }

    [Fact]
    public void ResolvePath_ShouldCombineExtractRoot_WhenSourceIsRelative()
    {
        var extract = Path.Combine(Path.GetTempPath(), "polyinstall-eula");
        var resolved = WizardEula.ResolvePath(extract, "docs/licence.txt");
        resolved.Must().Be(Path.Combine(extract, "docs", "licence.txt"));
    }

    [Fact]
    public void MissingFileMessage_ShouldOmitExtractPath_WhenLicenceIsUnavailable()
    {
        WizardEula.MissingFileMessage.Must().NotContain("\\");
        WizardEula.MissingFileMessage.Must().NotContain("/");
        WizardEula.MissingFileMessage.Contains("licence", StringComparison.OrdinalIgnoreCase).Must().BeTrue();
    }
}
