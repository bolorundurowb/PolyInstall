using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PolyInstall.Manifest;
using PolyInstall.Pal;

namespace PolyInstall.Install;

internal sealed class EnvironmentVariableJournal(
    IEnvironmentVariablePal? pal,
    IReadOnlyCollection<InstalledEnvironmentVariable>? previous,
    bool machineInstall,
    bool previousMachineInstall = false,
    string? installationId = null) : IDisposable
{
    private readonly Dictionary<(string Name, string Scope), InstalledEnvironmentVariable> installed = [];
    private readonly List<(string Name, string Scope, EnvironmentVariableValue? Before, EnvironmentVariableValue? After)> changes = [];
    private readonly List<(string Key, string Scope, string? Before, string? After)> ownershipChanges = [];
    private readonly Dictionary<string, IDisposable?> scopeLocks = new(StringComparer.OrdinalIgnoreCase);

    public static string GetInstallationId(InstallManifest manifest, string installDirectory) =>
        Hash(ProductIdHelper.StableProductGuidString(manifest.Metadata) + "\0"
            + Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory)).ToUpperInvariant());

    public void ValidateOwnership()
    {
        if (pal is null || installationId is null || previous is not { Count: > 0 })
            return;

        foreach (var group in previous.GroupBy(entry => entry?.Scope, StringComparer.OrdinalIgnoreCase))
        {
            var scope = group.Key;
            if (scope is null || !IsValidScope(scope, machineInstall || previousMachineInstall))
                throw new InvalidOperationException("The environment variable install state has an invalid scope.");

            LockScope(scope);
            if (!IsMachineScope(scope) && group.Any(entry => entry.UserId != pal.CurrentUserId))
                throw new InvalidOperationException("Run setup or uninstall as the account that installed the user environment variables.");

            if (!string.Equals(pal.ReadOwnershipHash(installationId, scope), OwnershipHash(group), StringComparison.Ordinal))
                throw new InvalidOperationException("Could not verify the environment variable install state against the platform ownership record.");
        }
    }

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
            throw new PlatformNotSupportedException("This platform does not support managed environment variables.");

        var key = GetKey(name, scope);
        LockScope(scope);
        var current = pal.Read(name, scope);
        var prior = installed.GetValueOrDefault(key) ?? previous?.FirstOrDefault(entry =>
            entry is not null && IsValidName(entry.Name) && IsValidScope(entry.Scope, true)
            && GetKey(entry.Name, entry.Scope) == key);
        Claim(key, prior is not null, current is not null);
        var beforeInstall = prior is not null && OwnsCurrentValue(prior, current) ? prior.PreviousValue : current;
        var desired = new EnvironmentVariableValue(value);
        if (current != desired)
            Write(name, scope, current, desired);

        installed[key] = new InstalledEnvironmentVariable(
            name, key.Item2, Hash(value), beforeInstall, IsMachineScope(scope) ? null : pal.CurrentUserId);
    }

    public List<InstalledEnvironmentVariable>? Finish()
    {
        foreach (var entry in previous ?? [])
        {
            if (entry is null || !IsValidName(entry.Name) || !IsValidScope(entry.Scope, machineInstall || previousMachineInstall)
                || entry.PreviousValue is { } saved && (saved.Text is null || saved.Text.Contains('\0'))
                || installed.ContainsKey(GetKey(entry.Name, entry.Scope))
                || pal is null)
                continue;

            LockScope(entry.Scope);
            var key = ClaimKey(GetKey(entry.Name, entry.Scope).Name);
            var owner = pal.ReadOwnershipHash(key, entry.Scope);
            if (owner is not null && owner != installationId)
                continue;

            var current = pal.Read(entry.Name, entry.Scope);
            if (OwnsCurrentValue(entry, current) && current != entry.PreviousValue)
                Write(entry.Name, entry.Scope, current, entry.PreviousValue);
            if (owner is not null)
                WriteOwnership(key, entry.Scope, owner, null);
        }

        var records = installed.Count == 0 ? null : installed.Values.ToList();
        UpdateOwnershipHash("user", records);
        UpdateOwnershipHash("machine", records);
        return records;
    }

    private void UpdateOwnershipHash(string scope, List<InstalledEnvironmentVariable>? records)
    {
        if (pal is null || installationId is null)
            return;

        var after = records?.Where(entry => entry.Scope == scope).ToArray();
        if (after is not { Length: > 0 }
            && previous?.Any(entry => string.Equals(entry?.Scope, scope, StringComparison.OrdinalIgnoreCase)) != true)
            return;

        var before = pal.ReadOwnershipHash(installationId, scope);
        var hash = after is { Length: > 0 } ? OwnershipHash(after) : null;
        if (string.Equals(before, hash, StringComparison.Ordinal))
            return;

        WriteOwnership(installationId, scope, before, hash);
    }

    private void Claim((string Name, string Scope) variable, bool hasPriorRecord, bool hasCurrentValue)
    {
        if (pal is null || installationId is null)
            return;
        var key = ClaimKey(variable.Name);
        var owner = pal.ReadOwnershipHash(key, variable.Scope);
        if (owner == installationId)
            return;
        if (owner is not null)
            throw new InvalidOperationException($"Environment variable '{variable.Name}' is managed by another installation.");

        // Windows installations made before per-variable claims may still own this value.
        if (!hasPriorRecord && hasCurrentValue && pal.NamesAreCaseSensitive)
            throw new InvalidOperationException($"Environment variable '{variable.Name}' already has a managed shell export.");

        WriteOwnership(key, variable.Scope, null, installationId);
    }

    private static string ClaimKey(string name) => "claim-" + Hash(name);

    private void WriteOwnership(string key, string scope, string? before, string? after)
    {
        ownershipChanges.Add((key, scope, before, after));
        pal?.WriteOwnershipHash(key, scope, after);
    }

    private void LockScope(string scope)
    {
        if (!scopeLocks.ContainsKey(scope))
            scopeLocks.Add(scope, pal?.LockScope(scope));
    }

    public void Commit()
    {
        changes.Clear();
        ownershipChanges.Clear();
    }

    public void Dispose()
    {
        if (pal is null)
            return;

        try
        {
            for (var i = changes.Count - 1; i >= 0; i--)
            {
                var (name, scope, before, after) = changes[i];
                if (pal.Read(name, scope) == after)
                    pal.Write(name, scope, before);
            }

            for (var i = ownershipChanges.Count - 1; i >= 0; i--)
            {
                var (key, scope, before, after) = ownershipChanges[i];
                if (string.Equals(pal.ReadOwnershipHash(key, scope), after, StringComparison.Ordinal))
                    pal.WriteOwnershipHash(key, scope, before);
            }
        }
        finally
        {
            foreach (var scopeLock in scopeLocks.Values)
                scopeLock?.Dispose();
        }
    }

    private void Write(string name, string scope, EnvironmentVariableValue? current, EnvironmentVariableValue? desired)
    {
        changes.Add((name, scope, current, desired));
        pal?.Write(name, scope, desired);
    }

    private (string Name, string Scope) GetKey(string name, string scope) =>
        (pal?.NamesAreCaseSensitive == true ? name : name.ToUpperInvariant(), scope.ToLowerInvariant());

    private static bool OwnsCurrentValue(InstalledEnvironmentVariable entry, EnvironmentVariableValue? current) =>
        current is { Expandable: false } && string.Equals(entry.InstalledValueHash, Hash(current.Text), StringComparison.Ordinal);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private string OwnershipHash(IEnumerable<InstalledEnvironmentVariable> values) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            values.OrderBy(entry => entry.Name, pal?.NamesAreCaseSensitive == true ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase).ToArray(),
            InstallJsonContext.Default.InstalledEnvironmentVariableArray)));
}
