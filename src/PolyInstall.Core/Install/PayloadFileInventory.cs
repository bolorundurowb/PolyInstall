namespace PolyInstall.Install;

public static class PayloadFileInventory
{
    public static List<string> Enumerate(string payloadRoot)
    {
        if (!Directory.Exists(payloadRoot))
            return [];

        return Directory.EnumerateFiles(payloadRoot, "*", SearchOption.AllDirectories)
            .Select(path => NormalizeRelativePath(Path.GetRelativePath(payloadRoot, path)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void DeleteFilesMissingFromNewPayload(
        string installRoot,
        IEnumerable<string>? previousPayloadFiles,
        IReadOnlySet<string> newPayloadFiles,
        Action<string>? onFileDeleted = null)
    {
        if (previousPayloadFiles is null)
            return;

        foreach (var previousFile in previousPayloadFiles)
        {
            var relativePath = previousFile.Replace('\\', '/');
            if (newPayloadFiles.Contains(relativePath))
                continue;
            if (IsGeneratedInstallArtifact(relativePath))
                continue;

            var fullPath = SafeCombineUnderRoot(installRoot, relativePath);
            if (fullPath is null || !File.Exists(fullPath))
                continue;

            File.Delete(fullPath);
            onFileDeleted?.Invoke(relativePath);
            TryDeleteEmptyParentDirectories(installRoot, Path.GetDirectoryName(fullPath));
        }
    }

    public static string NormalizeRelativePath(string relativePath) =>
        relativePath.Replace('\\', '/').TrimStart('/');

    private static bool IsGeneratedInstallArtifact(string relativePath) =>
        relativePath.Equals($"{InstallStatePaths.PolyDirName}/{InstallStatePaths.InstallStateFileName}", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals($"{InstallStatePaths.PolyDirName}/{InstallStatePaths.EmbeddedManifestFileName}", StringComparison.OrdinalIgnoreCase)
        || relativePath.Equals(InstallStatePaths.UninstallExeFileName, StringComparison.OrdinalIgnoreCase);

    internal static string? SafeCombineUnderRoot(string root, string relativePath)
    {
        var segments = relativePath.Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."
            || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            return null;

        var path = Path.GetFullPath(root);
        if (IsReparsePoint(path))
            return null;

        foreach (var segment in segments)
        {
            path = Path.Combine(path, segment);
            if (IsReparsePoint(path))
                return null;
        }

        return path;
    }

    internal static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    internal static void TryDeleteEmptyParentDirectories(string installRoot, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return;

        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installRoot));
        var current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var rootPrefix = Path.EndsInDirectorySeparator(fullRoot) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
        while (current.StartsWith(rootPrefix, StringComparison.Ordinal))
        {
            PartialInstallCleanup.TryDeleteEmptyDirectory(current);
            current = Path.GetDirectoryName(current) ?? "";
        }
    }
}
