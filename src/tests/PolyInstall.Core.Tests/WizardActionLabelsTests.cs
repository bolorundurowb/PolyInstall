using PolyInstall.Hosting;
using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class WizardActionLabelsTests
{
    private static readonly List<WizardStep> Steps =
    [
        new() { Type = "welcome" },
        new() { Type = "eula" },
        new() { Type = "destination" },
        new() { Type = "progress" },
        new() { Type = "finish" },
    ];

    [Fact]
    public void Forward_ShouldReturnIAccept_WhenStepIsEula()
    {
        WizardActionLabels.Forward(Steps, 1, InstallMode.Install, installCompleted: false).Must().Be("I accept");
    }

    [Theory]
    [InlineData(InstallMode.Install, "Install")]
    [InlineData(InstallMode.Update, "Update")]
    [InlineData(InstallMode.Repair, "Repair")]
    public void Forward_ShouldMatchInstallMode_WhenStepIsLastBeforeProgress(InstallMode mode, string expected)
    {
        WizardActionLabels.Forward(Steps, 2, mode, installCompleted: false).Must().Be(expected);
    }

    [Fact]
    public void Forward_ShouldReturnFinish_WhenProgressHasCompleted()
    {
        WizardActionLabels.Forward(Steps, 3, InstallMode.Install, installCompleted: true).Must().Be("Finish");
    }

    [Fact]
    public void Forward_ShouldReturnClose_WhenStepIsFinishPage()
    {
        WizardActionLabels.Forward(Steps, 4, InstallMode.Install, installCompleted: true).Must().Be("Close");
    }
}
