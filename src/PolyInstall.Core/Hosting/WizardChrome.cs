using PolyInstall.Manifest;

namespace PolyInstall.Hosting;

/// <summary>
/// Wizard chrome state: step position and which footer actions can be used.
/// </summary>
public static class WizardChrome
{
    public static string StepCaption(int stepIndex, int stepCount)
    {
        if (stepCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepCount));
        if (stepIndex < 0 || stepIndex >= stepCount)
            throw new ArgumentOutOfRangeException(nameof(stepIndex));
        return $"Step {stepIndex + 1} of {stepCount}";
    }

    public static bool ShowBack(int stepIndex, bool installRan, bool installInProgress) =>
        stepIndex > 0 && !installRan && !installInProgress;

    public static bool ShowCancel(bool installRan, bool cancelEnabled) =>
        !installRan && cancelEnabled;

    public static bool ShowNext(bool installInProgress) =>
        !installInProgress;

    public static bool IsFinish(IReadOnlyList<WizardStep> steps, int stepIndex) =>
        steps.Count > 0 && stepIndex == steps.Count - 1;
}
