namespace PolyInstall.Install;

public static class DirectoryCopy
{
    public static void CopyRecursive(
        string sourceDir,
        string destDir,
        CancellationToken ct = default,
        Action<string>? onFileCopied = null)
        => CopyRecursive(sourceDir, destDir, Path.GetFullPath(sourceDir), allowedRelativePaths: null, ct, onFileCopied, journal: null);

    /// <summary>
    /// Copies files from <paramref name="sourceDir"/> to <paramref name="destDir"/>, skipping files
    /// whose forward-slash relative path (relative to <paramref name="sourceDir"/>) is not present in
    /// <paramref name="allowedRelativePaths"/>. Pass a set built from
    /// <see cref="PayloadFileInventory.NormalizeRelativePath(string)"/> paths.
    /// </summary>
    public static void CopyRecursive(
        string sourceDir,
        string destDir,
        IReadOnlySet<string> allowedRelativePaths,
        CancellationToken ct = default,
        Action<string>? onFileCopied = null)
        => CopyRecursive(sourceDir, destDir, allowedRelativePaths, ct, onFileCopied, journal: null);

    internal static void CopyRecursive(
        string sourceDir,
        string destDir,
        IReadOnlySet<string> allowedRelativePaths,
        CancellationToken ct,
        Action<string>? onFileCopied,
        InstallCopyJournal? journal)
        => CopyRecursive(sourceDir, destDir, Path.GetFullPath(sourceDir), allowedRelativePaths, ct, onFileCopied, journal);

    private static void CopyRecursive(
        string sourceDir,
        string destDir,
        string sourceRoot,
        IReadOnlySet<string>? allowedRelativePaths,
        CancellationToken ct,
        Action<string>? onFileCopied,
        InstallCopyJournal? journal)
    {
        if (journal is null)
            Directory.CreateDirectory(destDir);
        else
            journal.PrepareDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(file);
            if (allowedRelativePaths is not null)
            {
                var rel = PayloadFileInventory.NormalizeRelativePath(Path.GetRelativePath(sourceRoot, file));
                if (!allowedRelativePaths.Contains(rel))
                    continue;
            }
            var destination = Path.Combine(destDir, name);
            if (journal is null)
                File.Copy(file, destination, overwrite: true);
            else
                journal.Copy(file, destination);
            onFileCopied?.Invoke(Path.GetRelativePath(sourceRoot, file));
        }

        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetFileName(dir);
            CopyRecursive(dir, Path.Combine(destDir, name), sourceRoot, allowedRelativePaths, ct, onFileCopied, journal);
        }
    }
}
