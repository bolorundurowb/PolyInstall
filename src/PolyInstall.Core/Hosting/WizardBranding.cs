using PolyInstall.Manifest;

namespace PolyInstall.Hosting;

/// <summary>
/// Resolves a product logo from the manifest or extracted payload.
/// </summary>
public static class WizardBranding
{
    private static readonly string[] RasterExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];
    private static readonly string[] WellKnownRelativePaths =
    [
        "logo.png",
        "icon.png",
        "branding/logo.png",
        "branding/icon.png",
        "assets/logo.png",
        "assets/icon.png",
    ];

    public static string? ResolveLogoFile(InstallManifest manifest, string extractRoot)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(extractRoot);

        var configured = TryResolveExisting(extractRoot, manifest.Ui.LogoPath);
        if (configured is not null)
            return configured;

        foreach (var candidate in EnumerateManifestIconCandidates(manifest))
        {
            var resolved = TryResolveExisting(extractRoot, candidate);
            if (resolved is not null)
                return resolved;
        }

        foreach (var relative in WellKnownRelativePaths)
        {
            var resolved = TryResolveExisting(extractRoot, relative);
            if (resolved is not null)
                return resolved;
        }

        return null;
    }

    private static IEnumerable<string> EnumerateManifestIconCandidates(InstallManifest manifest)
    {
        foreach (var task in EnumerateTasks(manifest))
        {
            if (task.Parameters is null)
                continue;
            if (task.Parameters.TryGetValue("icon_path", out var iconPath) && iconPath is string shortcutIcon)
                yield return shortcutIcon;
            if (task.Parameters.TryGetValue("icon", out var desktopIcon) && desktopIcon is string entryIcon)
                yield return entryIcon;
        }

        if (manifest.FileAssociations is null)
            yield break;

        foreach (var association in manifest.FileAssociations)
        {
            if (!string.IsNullOrWhiteSpace(association.Icon))
                yield return association.Icon;
        }
    }

    private static IEnumerable<InstallTask> EnumerateTasks(InstallManifest manifest)
    {
        if (manifest.Tasks?.PreInstall is { } pre)
        {
            foreach (var task in pre)
                yield return task;
        }

        if (manifest.Tasks?.PostInstall is { } post)
        {
            foreach (var task in post)
                yield return task;
        }
    }

    private static string? TryResolveExisting(string extractRoot, string? configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath) || !IsRasterImage(configuredPath))
            return null;

        try
        {
            var full = Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(extractRoot, configuredPath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(full) ? full : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static bool IsRasterImage(string path)
    {
        var extension = Path.GetExtension(path);
        return RasterExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
}
