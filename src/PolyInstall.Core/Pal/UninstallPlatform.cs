using System.Diagnostics;
using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Pal;

internal static class UninstallPlatform
{
    public static bool SupportsInstallerUninstall => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    public static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string CurrentServicePlatform =>
        OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";

    public static bool HasWindowsUninstallHost(InstallManifest manifest) =>
        OperatingSystem.IsWindows() && (manifest.Build.Windows?.RegisterArp ?? true);

    public static void UnregisterWindowsInstall(InstallStateDocument state)
    {
        if (OperatingSystem.IsWindows())
            WindowsArpRegistration.Unregister(state);
    }

    public static void ScheduleWindowsHostRemoval(string installRoot)
    {
        const string script = """
            $file = $env:POLYINSTALL_UNINSTALL_HOST
            $root = [IO.Path]::GetDirectoryName($file)
            for ($attempt = 0; $attempt -lt 15; $attempt++) {
                try {
                    if (![IO.Directory]::Exists($root)) { exit 0 }
                    if ([IO.File]::GetAttributes($root) -band [IO.FileAttributes]::ReparsePoint) { exit 1 }
                    [IO.File]::Delete($file)
                    break
                } catch { Start-Sleep -Seconds 1 }
            }
            try { [IO.Directory]::Delete($root) } catch [IO.IOException] {}
            """;
        var process = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        process.ArgumentList.Add("-NoProfile");
        process.ArgumentList.Add("-NonInteractive");
        process.ArgumentList.Add("-Command");
        process.ArgumentList.Add(script);
        process.Environment["POLYINSTALL_UNINSTALL_HOST"] = InstallStatePaths.UninstallExePath(installRoot);
        using var cleanup = Process.Start(process);
    }
}
