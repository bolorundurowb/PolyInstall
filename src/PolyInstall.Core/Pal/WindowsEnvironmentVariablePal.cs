using System.Runtime.Versioning;
using Microsoft.Win32;

namespace PolyInstall.Pal;

[SupportedOSPlatform("windows")]
internal sealed class WindowsEnvironmentVariablePal : IEnvironmentVariablePal
{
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

    private static RegistryKey? OpenKey(string scope, bool writable) =>
        scope.Equals("machine", StringComparison.OrdinalIgnoreCase)
            ? Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", writable)
            : writable
                ? Registry.CurrentUser.CreateSubKey("Environment")
                : Registry.CurrentUser.OpenSubKey("Environment");
}
