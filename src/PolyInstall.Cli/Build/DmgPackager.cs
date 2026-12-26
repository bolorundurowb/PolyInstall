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
            Run("/usr/bin/ditto", bundleMachOPath, destination);
            Directory.CreateSymbolicLink(Path.Combine(stage.FullName, "Applications"), "/Applications");
            Run("hdiutil", "create", "-volname", volumeLabel, "-srcfolder", stage.FullName,
                "-format", "UDZO", "-ov", outputDmgPath);
            Run("hdiutil", "verify", outputDmgPath);
            return outputDmgPath;
        }
        finally
        {
            TryDelete(stage.FullName);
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
        if (!process.WaitForExit(milliseconds: 300_000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process exited between the timeout and the kill attempt.
            }

            process.WaitForExit();
            throw new InvalidOperationException($"{tool} timed out after 5 minutes.");
        }

        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{tool} failed ({process.ExitCode}): {error.GetAwaiter().GetResult()}\n{output.GetAwaiter().GetResult()}");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Best-effort cleanup so a delete failure cannot hide the packaging error.
        }
    }
}
