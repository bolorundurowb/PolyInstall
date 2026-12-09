using System.Security.Cryptography;
using System.Text;

namespace PolyInstall.Pal;

internal sealed class PosixEnvironmentVariablePal(string home, string? machineProfileDirectory, bool preferZsh, string? shell = null) : IEnvironmentVariablePal
{
    private const string Marker = " # PolyInstall";

    public string CurrentUserId => Environment.UserName;
    public bool NamesAreCaseSensitive => true;

    public IDisposable LockScope(string scope)
    {
        var directory = IsMachine(scope) ? MachineDirectory() : home;
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, ".polyinstall-env.lock");
        RejectLink(path);
        var options = new FileStreamOptions
        {
            Mode = FileMode.OpenOrCreate,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            return new FileStream(path, options);
        }
        catch (IOException ex)
        {
            throw new IOException("Could not lock the environment settings. Retry after other setup or uninstall processes finish.", ex);
        }
    }

    public EnvironmentVariableValue? Read(string name, string scope)
    {
        var prefix = ExportPrefix(name);
        var (_, contents) = FindFile(prefix, scope);
        foreach (var line in contents.Split('\n'))
        {
            if (ReadExport(line.TrimEnd('\r'), prefix) is { } value)
                return new EnvironmentVariableValue(value);
        }

        return null;
    }

    public void Write(string name, string scope, EnvironmentVariableValue? value)
    {
        var prefix = ExportPrefix(name);
        if (value is { } entry && (entry.Expandable || entry.Text.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0))
            throw new InvalidOperationException("Use a single-line value for a shell environment variable.");

        var (path, contents) = FindFile(prefix, scope);
        var export = value is null ? null : prefix + Quote(value.Text) + Marker;
        if (IsMachine(scope))
        {
            if (contents.Length > 0 && ReadExport(contents.TrimEnd('\n'), prefix) is null)
                throw new InvalidOperationException($"The environment variable profile fragment '{path}' was modified.");

            if (export is null)
                File.Delete(path);
            else
                ReplaceFile(path, export + "\n");
            return;
        }

        var offset = 0;
        foreach (var line in contents.Split('\n'))
        {
            if (ReadExport(line.TrimEnd('\r'), prefix) is not null)
            {
                var end = Math.Min(offset + line.Length + 1, contents.Length);
                var newline = line.EndsWith('\r') ? "\r\n" : end == offset + line.Length ? "" : "\n";
                ReplaceFile(path, contents[..offset] + (export is null ? "" : export + newline) + contents[end..]);
                return;
            }
            offset += line.Length + 1;
        }

        if (export is not null)
        {
            var newline = contents.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var separator = contents.Length == 0 || contents.EndsWith('\n') ? "" : newline;
            ReplaceFile(path, contents + separator + export + newline);
        }
    }

    public string? ReadOwnershipHash(string installationId, string scope)
    {
        var path = OwnershipPath(installationId, scope);
        return File.Exists(path) ? ReadFile(path) : null;
    }

    public void WriteOwnershipHash(string installationId, string scope, string? hash)
    {
        var path = OwnershipPath(installationId, scope);
        if (hash is null)
        {
            RejectLink(path);
            File.Delete(path);
        }
        else
        {
            ReplaceFile(path, hash, privateFile: true);
        }
    }

    private (string Path, string Contents) FindFile(string prefix, string scope)
    {
        if (IsMachine(scope))
        {
            var path = Path.Combine(MachineDirectory(), $"polyinstall-{FileKey(prefix)}.sh");
            return (path, ReadFile(path));
        }

        var profile = Path.GetFileName(shell) switch
        {
            "zsh" => Path.Combine(home, ".zshrc"),
            "bash" => Path.Combine(home, ".bashrc"),
            "sh" or "dash" or "ksh" => Path.Combine(home, ".profile"),
            _ when preferZsh => Path.Combine(home, ".zshrc"),
            _ => PosixPathPal.FindShellProfile(home),
        };
        var contents = ReadFile(profile);
        if (HasExport(contents, prefix))
            return (profile, contents);

        foreach (var name in new[] { ".bashrc", ".zshrc", ".profile" })
        {
            var candidate = Path.Combine(home, name);
            if (candidate == profile || new FileInfo(candidate).LinkTarget is not null)
                continue;
            var other = ReadFile(candidate);
            if (HasExport(other, prefix))
                return (candidate, other);
        }
        return (profile, contents);
    }

    private static bool HasExport(string contents, string prefix) =>
        contents.Split('\n').Any(line => ReadExport(line.TrimEnd('\r'), prefix) is not null);

    internal static bool IsShellName(string name) =>
        name.Length > 0 && (char.IsAsciiLetter(name[0]) || name[0] == '_')
        && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');

    private static string ExportPrefix(string name) => IsShellName(name)
        ? $"export {name}="
        : throw new InvalidOperationException("Use a shell variable name containing ASCII letters, digits and underscores, starting with a letter or underscore.");

    private static string Quote(string value) => "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    private static string? ReadExport(string line, string prefix)
    {
        if (!line.StartsWith(prefix, StringComparison.Ordinal) || !line.EndsWith(Marker, StringComparison.Ordinal)
            || line.Length <= prefix.Length + Marker.Length + 1)
            return null;

        var literal = line[prefix.Length..^Marker.Length];
        var value = literal[1..^1].Replace("'\"'\"'", "'", StringComparison.Ordinal);
        return Quote(value) == literal ? value : null;
    }

    private string OwnershipPath(string installationId, string scope) =>
        Path.Combine(IsMachine(scope) ? MachineDirectory() : home, $".polyinstall-env-{FileKey(installationId)}");

    private string MachineDirectory() => machineProfileDirectory
        ?? throw new PlatformNotSupportedException("Machine environment variables are supported on Windows and Linux. Use user scope on macOS.");

    private static bool IsMachine(string scope) => scope.Equals("machine", StringComparison.OrdinalIgnoreCase);

    private static string FileKey(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static string ReadFile(string path)
    {
        RejectLink(path);
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    private static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null)
            throw new IOException($"Cannot manage environment variables through the symbolic link '{path}'.");
    }

    private static void ReplaceFile(string path, string contents, bool privateFile = false)
    {
        RejectLink(path);
        var directory = Path.GetDirectoryName(path) ?? throw new InvalidOperationException("Missing profile directory.");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".polyinstall-{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        using var stream = new FileStream(temporary, options);
        try
        {
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                writer.Write(contents);

            if (!OperatingSystem.IsWindows() && !privateFile)
            {
                var mode = File.Exists(path) ? File.GetUnixFileMode(path)
                    : UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
                File.SetUnixFileMode(temporary, mode);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
