using System.Diagnostics;
using PolyInstall.Cli.Build;

namespace PolyInstall.Core.Build.Tests;

public sealed class DmgPackagerTests
{
    [Fact]
    public void Create_ShouldPreserveSignedAppAndApplicationsLink_WhenRunningOnMacOs()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        var root = Directory.CreateTempSubdirectory();
        var mount = Directory.CreateDirectory(Path.Combine(root.FullName, "mount"));
        var mounted = false;
        try
        {
            var app = Path.Combine(root.FullName, "Sample.app");
            var macos = Directory.CreateDirectory(Path.Combine(app, "Contents", "MacOS"));
            var resources = Directory.CreateDirectory(Path.Combine(app, "Contents", "Resources"));
            File.Copy("/usr/bin/true", Path.Combine(macos.FullName, "Sample"));
            File.SetUnixFileMode(Path.Combine(macos.FullName, "Sample"),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(Path.Combine(resources.FullName, "data.txt"), "data");
            File.CreateSymbolicLink(Path.Combine(resources.FullName, "link.txt"), "data.txt");
            File.WriteAllText(Path.Combine(app, "Contents", "Info.plist"), """
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                <plist version="1.0"><dict>
                <key>CFBundleExecutable</key><string>Sample</string>
                <key>CFBundleIdentifier</key><string>com.example.sample</string>
                <key>CFBundlePackageType</key><string>APPL</string>
                </dict></plist>
                """);
            Run("codesign", "--force", "--sign", "-", app);
            var image = DmgPackager.Create(app, Path.Combine(root.FullName, "Sample.dmg"), "Sample");
            Run("hdiutil", "attach", "-readonly", "-nobrowse", "-mountpoint", mount.FullName, image);
            mounted = true;
            var installedApp = Path.Combine(mount.FullName, "Sample.app");
            Run("codesign", "--verify", "--strict", installedApp);
            new DirectoryInfo(Path.Combine(mount.FullName, "Applications")).LinkTarget.Must().Be("/Applications");
            new FileInfo(Path.Combine(installedApp, "Contents", "Resources", "link.txt")).LinkTarget.Must().Be("data.txt");
            File.ReadAllText(Path.Combine(installedApp, "Contents", "Resources", "data.txt")).Must().Be("data");
            File.GetUnixFileMode(Path.Combine(installedApp, "Contents", "MacOS", "Sample"))
                .HasFlag(UnixFileMode.UserExecute).Must().BeTrue();
        }
        finally
        {
            if (mounted)
                Run("hdiutil", "detach", mount.FullName);
            root.Delete(true);
        }
    }

    private static void Run(string executable, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException(executable);
        process.WaitForExit();
        process.ExitCode.Must().Be(0);
    }
}
