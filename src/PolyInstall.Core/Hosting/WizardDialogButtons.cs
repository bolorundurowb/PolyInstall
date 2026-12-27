namespace PolyInstall.Hosting;

/// <summary>
/// Visual and keyboard roles for wizard confirmation dialogs.
/// </summary>
public static class WizardDialogButtons
{
    public static bool IsPrimary(string option, string defaultChoice) =>
        string.Equals(option, defaultChoice, StringComparison.Ordinal);

    public static bool IsCancelChoice(string option, string defaultChoice) =>
        IsPrimary(option, defaultChoice)
        || option is "No" or "Cancel" or "Close";

    public static bool IsQuiet(string option) =>
        option is "Yes" or "Cancel";
}
