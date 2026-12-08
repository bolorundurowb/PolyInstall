using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;

namespace PolyInstall.Pal;

[SupportedOSPlatform("windows")]
internal sealed class WindowsEnvironmentVariablePal : IEnvironmentVariablePal
{
    private const string OwnershipKey = @"SOFTWARE\PolyInstall\EnvironmentOwnership";

    public string CurrentUserId
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User?.Value ?? throw new InvalidOperationException("Could not identify the Windows account.");
        }
    }

    public EnvironmentVariableValue? Read(string name, string scope)
    {
        using var key = OpenKey(scope, writable: false);
        var value = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null)
            return null;
        if (value is not string text)
            throw new InvalidOperationException($"Environment variable '{name}' has an unsupported registry value type.");

        return new EnvironmentVariableValue(text, key?.GetValueKind(name) == RegistryValueKind.ExpandString);
    }

    public void Write(string name, string scope, EnvironmentVariableValue? value)
    {
        using var key = OpenKey(scope, writable: true);
        if (value is null)
            key?.DeleteValue(name, throwOnMissingValue: false);
        else if (key is not null)
            key.SetValue(name, value.Text, value.Expandable ? RegistryValueKind.ExpandString : RegistryValueKind.String);
        else
            throw new InvalidOperationException("Could not open the Windows environment registry key.");

        NativeMethods.NotifyEnvironmentChange();
    }

    public string? ReadOwnershipHash(string installationId, string scope)
    {
        using var root = OpenOwnershipRoot(scope);
        using var key = root.OpenSubKey(OwnershipKey);
        return key?.GetValue(installationId) as string;
    }

    public void WriteOwnershipHash(string installationId, string scope, string? hash)
    {
        using var root = OpenOwnershipRoot(scope);
        if (hash is null)
        {
            using var existing = root.OpenSubKey(OwnershipKey, writable: true);
            existing?.DeleteValue(installationId, throwOnMissingValue: false);
            return;
        }

        // HKLM\SOFTWARE gives machine ownership records a separate, administrator-controlled trust boundary.
        using var key = root.CreateSubKey(OwnershipKey);
        key.SetValue(installationId, hash, RegistryValueKind.String);
    }

    private static RegistryKey OpenOwnershipRoot(string scope) =>
        RegistryKey.OpenBaseKey(
            scope.Equals("machine", StringComparison.OrdinalIgnoreCase) ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
            RegistryView.Registry64);

    private static RegistryKey? OpenKey(string scope, bool writable) =>
        scope.Equals("machine", StringComparison.OrdinalIgnoreCase)
            ? Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", writable)
            : writable
                ? Registry.CurrentUser.CreateSubKey("Environment")
                : Registry.CurrentUser.OpenSubKey("Environment");
}
