namespace PolyInstall.Pal;

internal static class PrerequisitePal
{
    internal static bool FileExists(string path) =>
        Path.IsPathFullyQualified(path)
        && !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("..", StringComparer.Ordinal)
        && File.Exists(path);

    internal static bool CommandExists(string command, string? searchPath = null, string? pathExtensions = null)
    {
        if (command is "" or "." or ".."
            || !command.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-' or '+'))
            throw new InvalidOperationException("A prerequisite command must be a bare executable name.");

        searchPath ??= Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(searchPath))
            return false;

        if (OperatingSystem.IsWindows())
        {
            pathExtensions ??= Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
            var suffixes = pathExtensions.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(extension => extension.Length > 1 && extension[0] == '.' && extension[1..].All(char.IsAsciiLetterOrDigit))
                .ToArray();
            var extension = Path.GetExtension(command);
            foreach (var segment in searchPath.Split(Path.PathSeparator))
            {
                var directory = segment.Trim('"');
                if (!Path.IsPathFullyQualified(directory))
                    continue;
                if (suffixes.Contains(extension, StringComparer.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(directory, command)))
                    return true;
                if (suffixes.Any(suffix => File.Exists(Path.Combine(directory, command + suffix))))
                    return true;
            }
            return false;
        }

        foreach (var directory in searchPath.Split(Path.PathSeparator))
        {
            if (!Path.IsPathFullyQualified(directory))
                continue;
            var candidate = Path.Combine(directory, command);
            if (!File.Exists(candidate))
                continue;
            try
            {
                if ((File.GetUnixFileMode(candidate) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0)
                    return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The candidate may have disappeared or become inaccessible since discovery.
            }
        }
        return false;
    }
}
