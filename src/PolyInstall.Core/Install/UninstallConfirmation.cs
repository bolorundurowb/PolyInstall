namespace PolyInstall.Install;

/// <summary>
/// Copy and default action for the Windows uninstall confirmation prompt.
/// </summary>
public static class UninstallConfirmation
{
    public static string Caption(string displayName) =>
        string.IsNullOrWhiteSpace(displayName) ? "Uninstall" : displayName.Trim();

    public static string Message(string displayName)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "this application" : displayName.Trim();
        return $"Are you sure you want to remove {name} from this computer?";
    }
}
