using PolyInstall.Hosting;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class WizardChromeTests
{
    [Fact]
    public void StepCaption_ShouldUseOneBasedIndex_WhenWizardHasMultipleSteps()
    {
        WizardChrome.StepCaption(1, 5).Must().Be("Step 2 of 5");
    }

    [Fact]
    public void ShowBack_ShouldHideBack_WhenOnTheFirstStepOrInstallHasStarted()
    {
        WizardChrome.ShowBack(0, installRan: false, installInProgress: false).Must().BeFalse();
        WizardChrome.ShowBack(1, installRan: false, installInProgress: false).Must().BeTrue();
        WizardChrome.ShowBack(1, installRan: true, installInProgress: false).Must().BeFalse();
        WizardChrome.ShowBack(1, installRan: false, installInProgress: true).Must().BeFalse();
    }

    [Fact]
    public void ShowCancel_ShouldHideCancel_WhenInstallHasCompleted()
    {
        WizardChrome.ShowCancel(installRan: false, cancelEnabled: true).Must().BeTrue();
        WizardChrome.ShowCancel(installRan: true, cancelEnabled: false).Must().BeFalse();
    }

    [Fact]
    public void IsFinish_ShouldDetectLastStep_WhenWizardReachesTheEnd()
    {
        List<WizardStep> steps = [new() { Type = "welcome" }, new() { Type = "finish" }];
        WizardChrome.IsFinish(steps, 1).Must().BeTrue();
        WizardChrome.IsFinish(steps, 0).Must().BeFalse();
    }
}
