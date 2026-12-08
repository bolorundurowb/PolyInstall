using System.Security.Cryptography;
using System.Text;
using PolyInstall.Pal;

namespace PolyInstall.Install;

internal sealed class EnvironmentVariableJournal(
    IEnvironmentVariablePal? pal,
    IReadOnlyCollection<InstalledEnvironmentVariable>? previous,
    bool machineInstall,
    bool previousMachineInstall = false) : IDisposable
{
    private readonly Dictionary<(string Name, string Scope), InstalledEnvironmentVariable> installed = [];
    private readonly List<(string Name, string Scope, EnvironmentVariableValue? Before, EnvironmentVariableValue? After)> changes = [];

    private static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && !name.Equals("Path", StringComparison.OrdinalIgnoreCase)
        && !name.Any(c => c == '=' || char.IsControl(c));

    internal static bool IsMachineScope(string? scope) =>
        string.Equals(scope, "machine", StringComparison.OrdinalIgnoreCase);

    private static bool IsValidScope(string? scope, bool machineInstall) =>
        string.Equals(scope, "user", StringComparison.OrdinalIgnoreCase)
        || (machineInstall && IsMachineScope(scope));

    public void Set(string name, string scope, string value)
    {
        if (!IsValidName(name) || !IsValidScope(scope, machineInstall) || value.Contains('\0'))
            throw new InvalidOperationException("Invalid environment variable name, value or scope. Use add_to_path for PATH and set install_scope to machine for machine variables.");
        if (pal is null)
            throw new PlatformNotSupportedException("Environment variable tasks are supported only on Windows.");

        var key = (name.ToUpperInvariant(), scope.ToLowerInvariant());
        var current = pal.Read(name, scope);
        var prior = installed.GetValueOrDefault(key) ?? previous?.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(entry.Scope, scope, StringComparison.OrdinalIgnoreCase));
        var beforeInstall = prior is not null && OwnsCurrentValue(prior, current) ? prior.PreviousValue : current;
        var desired = new EnvironmentVariableValue(value);
        if (current != desired)
            Write(name, scope, current, desired);

        installed[key] = new InstalledEnvironmentVariable(name, key.Item2, Hash(value), beforeInstall);
    }

    public List<InstalledEnvironmentVariable>? Finish()
    {
        foreach (var entry in previous ?? [])
        {
            if (entry is null || !IsValidName(entry.Name) || !IsValidScope(entry.Scope, machineInstall || previousMachineInstall)
                || entry.PreviousValue is { } saved && (saved.Text is null || saved.Text.Contains('\0'))
                || installed.ContainsKey((entry.Name.ToUpperInvariant(), entry.Scope.ToLowerInvariant()))
                || pal is null)
                continue;

            var current = pal.Read(entry.Name, entry.Scope);
            if (OwnsCurrentValue(entry, current) && current != entry.PreviousValue)
                Write(entry.Name, entry.Scope, current, entry.PreviousValue);
        }

        return installed.Count == 0 ? null : installed.Values.ToList();
    }

    public void Commit() => changes.Clear();

    public void Dispose()
    {
        if (pal is null)
            return;

        for (var i = changes.Count - 1; i >= 0; i--)
        {
            var (name, scope, before, after) = changes[i];
            if (pal.Read(name, scope) == after)
                pal.Write(name, scope, before);
        }
    }

    private void Write(string name, string scope, EnvironmentVariableValue? current, EnvironmentVariableValue? desired)
    {
        changes.Add((name, scope, current, desired));
        pal?.Write(name, scope, desired);
    }

    private static bool OwnsCurrentValue(InstalledEnvironmentVariable entry, EnvironmentVariableValue? current) =>
        current is { Expandable: false } && string.Equals(entry.InstalledValueHash, Hash(current.Text), StringComparison.Ordinal);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
