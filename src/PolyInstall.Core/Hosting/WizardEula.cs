namespace PolyInstall.Hosting;

/// <summary>
/// User-facing licence-step messages and acceptance rules.
/// </summary>
public static class WizardEula
{
    public const string MissingSourceMessage = "No licence file is configured for this installer.";
    public const string MissingFileMessage = "The licence file could not be loaded. Setup cannot continue until the licence is available.";
    public const string AcceptanceRequiredMessage = "Accept the licence terms to continue.";

    public static string ResolvePath(string extractRoot, string source)
    {
        ArgumentNullException.ThrowIfNull(extractRoot);
        ArgumentNullException.ThrowIfNull(source);
        return Path.IsPathRooted(source)
            ? source
            : Path.Combine(extractRoot, source.Replace('/', Path.DirectorySeparatorChar));
    }

    public static bool CanAdvance(bool licenceLoaded, bool accepted) =>
        licenceLoaded && accepted;
}
