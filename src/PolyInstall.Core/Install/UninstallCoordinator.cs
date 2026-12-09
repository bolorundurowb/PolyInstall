using PolyInstall.Hosting;
using PolyInstall.Manifest;
using PolyInstall.Pal;

namespace PolyInstall.Install;

public static class UninstallCoordinator
{
    /// <summary>
    /// Runs uninstall tasks, removes registrations and owned files, and removes the install root if empty.
    /// </summary>
    public static void Run(
        InstallStateDocument state,
        InstallManifest manifest,
        IPolyInstallPal pal,
        string runningExePath,
        string? expectedInstallRoot = null)
    {
        var installRoot = ValidateAndResolveInstallRoot(state, manifest, expectedInstallRoot);
        using var environmentVariables = new EnvironmentVariableJournal(
            pal.EnvironmentVariables, state.EnvironmentVariables, InstallScopeHelper.IsMachineInstall(manifest),
            installationId: EnvironmentVariableJournal.GetInstallationId(manifest, installRoot));
        environmentVariables.ValidateOwnership();

        InstallBootstrap.Init(manifest, installRoot, pal);
        InstallBootstrap.InstallDirectory = installRoot;

        var installedFeatures = ResolveInstalledFeatures(manifest, state);
        InstallBootstrap.SelectedFeatures = new HashSet<string>(installedFeatures, StringComparer.OrdinalIgnoreCase);

        TaskEngine.RunPhase(manifest.Tasks?.PreUninstall, pal, installedFeatures, isUninstall: true);
        TaskEngine.RunPhase(manifest.Tasks?.PostUninstall, pal, installedFeatures, isUninstall: true);

        if (manifest.FileAssociations is { Count: > 0 } && pal.FileAssociations is not null)
        {
            foreach (var assoc in manifest.FileAssociations)
            {
                if (!FeatureFilter.IsActive(assoc.Features, installedFeatures))
                    continue;
                var info = InstallCoordinator.MapToFileAssociationInfo(assoc, pal);
                pal.FileAssociations.Unregister(info);
            }
        }

        RemoveRegisteredServices(state.RegisteredServices, pal);

        environmentVariables.Finish();

        if (state.AddedToPath is { Count: > 0 } && pal.Path is not null)
        {
            var scope = state.InstallScope.Equals("machine", StringComparison.OrdinalIgnoreCase)
                ? "machine"
                : "user";
            foreach (var pathEntry in state.AddedToPath)
                pal.Path.RemoveFromPath(pathEntry, scope);
        }

        var removesWindowsHost = UninstallPlatform.HasWindowsUninstallHost(manifest);
        if (removesWindowsHost)
            UninstallPlatform.UnregisterWindowsInstall(state);

        var scheduleHostRemoval = RemoveOwnedFiles(installRoot, state.PayloadFiles, runningExePath, removesWindowsHost);
        environmentVariables.Commit();
        if (scheduleHostRemoval)
            UninstallPlatform.ScheduleWindowsHostRemoval(installRoot);
        else
            PartialInstallCleanup.TryDeleteEmptyDirectory(installRoot);
    }

    private static string ValidateAndResolveInstallRoot(
        InstallStateDocument state,
        InstallManifest manifest,
        string? expectedInstallRoot)
    {
        if (string.IsNullOrWhiteSpace(state.InstallLocation))
            throw new InvalidOperationException("Install state does not contain an install location.");

        var installRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(state.InstallLocation));

        if (!string.IsNullOrWhiteSpace(expectedInstallRoot)
            && !SamePath(installRoot, expectedInstallRoot))
        {
            throw new InvalidOperationException(
                "Install state location does not match the requested install directory.");
        }

        var expectedProductId = ProductIdHelper.StableProductGuidString(manifest.Metadata);
        if (!state.ProductId.Equals(expectedProductId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Install state product id does not match the embedded manifest.");
        }

        if (IsDangerousInstallRoot(installRoot) || PayloadFileInventory.IsReparsePoint(installRoot))
        {
            throw new InvalidOperationException(
                $"Refusing to uninstall from unsafe install root: {installRoot}");
        }

        return installRoot;
    }

    private static bool SamePath(string left, string right)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(left))
                .Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), UninstallPlatform.PathComparison);
        }
        catch
        {
            return left.Equals(right, UninstallPlatform.PathComparison);
        }
    }

    private static bool IsDangerousInstallRoot(string installRoot)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installRoot));
        var volumeRoot = Path.TrimEndingDirectorySeparator(Path.GetPathRoot(root) ?? "");
        if (!string.IsNullOrEmpty(volumeRoot)
            && root.Equals(volumeRoot, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return DangerousRoots()
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)))
            .Any(path => root.Equals(path, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> DangerousRoots()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.System);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    }

    /// <summary>
    /// Resolves which features were installed. Prefers state.SelectedFeatures (recorded by
    /// the installer). Falls back to all manifest features for legacy installs that pre-date
    /// feature support so uninstall remains complete and backward compatible.
    /// </summary>
    private static IReadOnlySet<string> ResolveInstalledFeatures(InstallManifest manifest, InstallStateDocument state)
    {
        if (state.SelectedFeatures is { Count: > 0 } recorded)
            return new HashSet<string>(recorded, StringComparer.OrdinalIgnoreCase);

        var fallback = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (manifest.Features is { Count: > 0 } features)
        {
            foreach (var feat in features)
            {
                if (!string.IsNullOrWhiteSpace(feat.Id))
                    fallback.Add(feat.Id);
            }
        }
        return fallback;
    }

    private static void RemoveRegisteredServices(IReadOnlyCollection<RegisteredServiceInfo>? services, IPolyInstallPal pal)
    {
        if (services is not { Count: > 0 })
            return;
        if (pal.Services is null)
            throw new PlatformNotSupportedException("Service management is not supported on this platform.");

        var platform = UninstallPlatform.CurrentServicePlatform;
        foreach (var service in services)
        {
            if (!service.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase))
                continue;

            pal.Services.Remove(service);
        }
    }

    internal static bool RemoveOwnedFiles(
        string installRoot,
        IEnumerable<string>? payloadFiles,
        string runningExePath,
        bool ownsWindowsHost)
    {
        var runningPath = Path.GetFullPath(runningExePath);
        foreach (var relativePath in payloadFiles ?? [])
            RemoveOwnedFile(installRoot, relativePath.Replace('\\', '/'), runningPath);

        if (ownsWindowsHost)
        {
            RemoveOwnedFile(installRoot, $"{InstallStatePaths.PolyDirName}/{InstallStatePaths.ToolsDirName}/{InstallStatePaths.UninstallPayloadFileName}", runningPath);
            RemoveOwnedFile(installRoot, InstallStatePaths.UninstallExeFileName, runningPath);
        }

        RemoveOwnedFile(installRoot, $"{InstallStatePaths.PolyDirName}/{InstallStatePaths.EmbeddedManifestFileName}", runningPath);
        RemoveOwnedFile(installRoot, $"{InstallStatePaths.PolyDirName}/{InstallStatePaths.InstallStateFileName}", runningPath);

        return ownsWindowsHost && SamePath(runningPath, InstallStatePaths.UninstallExePath(installRoot));
    }

    private static void RemoveOwnedFile(string installRoot, string relativePath, string runningPath)
    {
        var path = PayloadFileInventory.SafeCombineUnderRoot(installRoot, relativePath);
        if (path is null || SamePath(path, runningPath) || !File.Exists(path))
            return;

        File.Delete(path);
        PayloadFileInventory.TryDeleteEmptyParentDirectories(installRoot, Path.GetDirectoryName(path));
    }
}
