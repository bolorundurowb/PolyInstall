namespace PolyInstall.Install;

internal sealed class InstallCopyJournal(Action<string>? progress) : IDisposable
{
    private readonly List<string> _createdDirectories = [];
    private readonly List<(string Path, string? Backup)> _writes = [];
    private bool _committed;

    public void PrepareDirectory(string path)
    {
        if (Directory.Exists(path))
            return;

        Directory.CreateDirectory(path);
        _createdDirectories.Add(path);
    }

    public void Copy(string source, string destination)
    {
        var directory = Path.GetDirectoryName(destination) ?? ".";
        var staged = Path.Combine(directory, Path.GetRandomFileName());
        string? backup = null;
        try
        {
            File.Copy(source, staged);
            if (File.Exists(destination))
            {
                backup = Path.Combine(directory, Path.GetRandomFileName());
                File.Replace(staged, destination, backup);
            }
            else
            {
                File.Move(staged, destination);
            }

            _writes.Add((destination, backup));
        }
        finally
        {
            File.Delete(staged);
        }
    }

    public void Commit() => _committed = true;

    public void Dispose()
    {
        for (var index = _writes.Count - 1; index >= 0; index--)
        {
            var (path, backup) = _writes[index];
            try
            {
                if (_committed)
                {
                    if (backup is not null)
                        File.Delete(backup);
                }
                else if (backup is null)
                {
                    File.Delete(path);
                }
                else
                {
                    File.Move(backup, path, overwrite: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                progress?.Invoke($"Could not clean up '{path}': {ex.Message}");
            }
        }

        if (_committed)
            return;

        for (var index = _createdDirectories.Count - 1; index >= 0; index--)
            PartialInstallCleanup.TryDeleteEmptyDirectory(_createdDirectories[index]);
    }
}
