namespace PolyInstall.Hosting;

/// <summary>
/// Validates the destination path entered on the wizard destination step.
/// </summary>
public static class WizardDestination
{
    public const string EmptyMessage = "Enter an installation folder to continue.";
    public const string InvalidMessage = "The installation folder is not a valid path.";

    public static bool TryValidate(string? destination, out string error)
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            error = EmptyMessage;
            return false;
        }

        var trimmed = destination.Trim();
        if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            error = InvalidMessage;
            return false;
        }

        try
        {
            _ = Path.GetFullPath(trimmed.Replace('/', Path.DirectorySeparatorChar));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = InvalidMessage;
            return false;
        }

        error = "";
        return true;
    }
}
