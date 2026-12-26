using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Hosting;

/// <summary>
/// Chooses the wizard forward-button label for the current step and install mode.
/// </summary>
public static class WizardActionLabels
{
    public static string Forward(
        IReadOnlyList<WizardStep> steps,
        int stepIndex,
        InstallMode mode,
        bool installCompleted)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
            throw new ArgumentException("At least one wizard step is required.", nameof(steps));
        if (stepIndex < 0 || stepIndex >= steps.Count)
            throw new ArgumentOutOfRangeException(nameof(stepIndex));

        if (stepIndex == steps.Count - 1)
            return "Close";

        var type = steps[stepIndex].Type.Trim();
        if (type.Equals("eula", StringComparison.OrdinalIgnoreCase))
            return "I accept";

        if (type.Equals("progress", StringComparison.OrdinalIgnoreCase) && installCompleted)
            return "Finish";

        if (IsCommitStep(steps, stepIndex))
        {
            return mode switch
            {
                InstallMode.Update => "Update",
                InstallMode.Repair => "Repair",
                _ => "Install",
            };
        }

        return "Next";
    }

    public static bool IsFinishPage(IReadOnlyList<WizardStep> steps, int stepIndex) =>
        steps.Count > 0 && stepIndex == steps.Count - 1;

    private static bool IsCommitStep(IReadOnlyList<WizardStep> steps, int stepIndex) =>
        stepIndex + 1 < steps.Count
        && steps[stepIndex + 1].Type.Trim().Equals("progress", StringComparison.OrdinalIgnoreCase);
}
