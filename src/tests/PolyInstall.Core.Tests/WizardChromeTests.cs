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

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    [InlineData(-1, 5)]
    [InlineData(5, 5)]
    public void StepCaption_ShouldThrow_WhenStepPositionIsInvalid(int stepIndex, int stepCount)
    {
        ((Action)(() => WizardChrome.StepCaption(stepIndex, stepCount))).Throws<ArgumentOutOfRangeException>();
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
    public void ShowCancel_ShouldHideCancel_WhenInstallHasCompletedOrCancelIsDisabled()
    {
        WizardChrome.ShowCancel(installRan: false, cancelEnabled: true).Must().BeTrue();
        WizardChrome.ShowCancel(installRan: true, cancelEnabled: false).Must().BeFalse();
        WizardChrome.ShowCancel(installRan: false, cancelEnabled: false).Must().BeFalse();
        WizardChrome.ShowCancel(installRan: true, cancelEnabled: true).Must().BeFalse();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ShowNext_ShouldReflectInstallProgress_WhenWizardUpdatesActions(bool installInProgress, bool expected)
    {
        WizardChrome.ShowNext(installInProgress).Must().Be(expected);
    }

    [Fact]
    public void IsFinish_ShouldDetectLastStep_WhenWizardReachesTheEnd()
    {
        List<WizardStep> steps = [new() { Type = "welcome" }, new() { Type = "finish" }];
        WizardChrome.IsFinish(steps, 1).Must().BeTrue();
        WizardChrome.IsFinish(steps, 0).Must().BeFalse();
    }

    [Fact]
    public void IsFinish_ShouldReturnFalse_WhenWizardHasNoSteps()
    {
        WizardChrome.IsFinish([], 0).Must().BeFalse();
    }
}
