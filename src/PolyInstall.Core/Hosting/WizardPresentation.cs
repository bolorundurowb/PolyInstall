using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Hosting;

/// <summary>
/// User-facing wizard copy and progress-log filtering.
/// </summary>
public static class WizardPresentation
{
    public static string Welcome(InstallManifest manifest, ExistingInstallInfo? existing, InstallMode mode)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var name = manifest.Metadata.Name;
        var version = manifest.Metadata.Version;
        if (existing is null)
        {
            return $"This wizard will install {name} {version} on this computer.\n\n"
                   + "Select Next to choose an installation folder and continue.";
        }

        if (mode == InstallMode.Repair)
        {
            return $"{name} {version} is already installed.\n\n"
                   + "Setup will repair the existing installation in this folder:\n"
                   + existing.InstallLocation;
        }

        return $"Setup will update {name} from {existing.DisplayVersion} to {version}.\n\n"
               + "The existing installation is in this folder:\n"
               + existing.InstallLocation;
    }

    public static bool IsInternalLogEntry(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return false;

        var normalised = entry.Replace('\\', '/');
        return normalised.Contains(".polyinstall/", StringComparison.OrdinalIgnoreCase);
    }

    public static string StatusLine(string entry) =>
        IsInternalLogEntry(entry) ? "Copying application files…" : entry;
}
