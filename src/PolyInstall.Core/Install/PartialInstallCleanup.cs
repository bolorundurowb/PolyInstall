namespace PolyInstall.Install;

public static class PartialInstallCleanup
{
    public static void Run(string installDirectory, string extractRoot, bool createdInstallDirectory)
    {
        if (createdInstallDirectory)
            TryDeleteEmptyDirectory(installDirectory);
    }

    internal static void TryDeleteEmptyDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
                Directory.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
