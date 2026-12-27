using PolyInstall.Hosting;

namespace PolyInstall.Core.Tests;

public class WizardDialogButtonsTests
{
    [Fact]
    public void IsPrimary_ShouldMatchDefaultChoice_WhenConfirmingCancel()
    {
        WizardDialogButtons.IsPrimary("No", "No").Must().BeTrue();
        WizardDialogButtons.IsPrimary("Yes", "No").Must().BeFalse();
    }

    [Fact]
    public void IsCancelChoice_ShouldTreatSafeChoiceAsCancel_WhenDialogCanBeDismissed()
    {
        WizardDialogButtons.IsCancelChoice("No", "No").Must().BeTrue();
        WizardDialogButtons.IsCancelChoice("Cancel", "Cancel").Must().BeTrue();
        WizardDialogButtons.IsCancelChoice("Yes", "No").Must().BeFalse();
    }

    [Fact]
    public void IsQuiet_ShouldMarkDestructiveConfirmations_WhenOptionRemovesOrCancels()
    {
        WizardDialogButtons.IsQuiet("Yes").Must().BeTrue();
        WizardDialogButtons.IsQuiet("Cancel").Must().BeTrue();
        WizardDialogButtons.IsQuiet("No").Must().BeFalse();
        WizardDialogButtons.IsQuiet("Close applications and continue").Must().BeFalse();
    }
}
