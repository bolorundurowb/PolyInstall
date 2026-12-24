using System.Diagnostics;

namespace PolyInstall.Cli.Build;

public static class DmgPackager
{
    public static string Create(string bundleMachOPath, string outputDmgPath, string volumeLabel)
    {
        if (!OperatingSystem.IsMacOS())
            throw new InvalidOperationException("DMG packaging requires macOS with hdiutil. Build on a Mac host or macOS CI agent.");

        var stage = Directory.CreateTempSubdirectory("polyinstall-dmg-");
        try
        {
            var name = Path.GetFileName(bundleMachOPath);
            var destination = Path.Combine(stage.FullName, name);
            Run("ditto", bundleMachOPath, destination);
            Directory.CreateSymbolicLink(Path.Combine(stage.FullName, "Applications"), "/Applications");
            Run("hdiutil", "create", "-volname", volumeLabel, "-srcfolder", stage.FullName,
                "-format", "UDZO", "-ov", outputDmgPath);
            Run("hdiutil", "verify", outputDmgPath);
            return outputDmgPath;
        }
        finally
        {
            stage.Delete(recursive: true);
        }
    }

    private static void Run(string tool, params string[] arguments)
    {
        var info = new ProcessStartInfo(tool)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {tool}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{tool} failed ({process.ExitCode}): {error.GetAwaiter().GetResult()}\n{output.GetAwaiter().GetResult()}");
    }
}
