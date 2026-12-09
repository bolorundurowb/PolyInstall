using PolyInstall.Pal;

namespace PolyInstall.Core.Tests;

public sealed class PrerequisitePalTests
{
    [Fact]
    public void CommandExists_ShouldFindExecutableWithoutRunningIt_WhenOnPath()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var candidate = Path.Combine(directory.FullName, OperatingSystem.IsWindows() ? "sample.exe" : "sample");
            File.WriteAllText(candidate, "This file cannot run as a program.");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(candidate, UnixFileMode.UserRead | UnixFileMode.UserWrite);

            PrerequisitePal.CommandExists("sample", directory.FullName, ".EXE").Must().Be(OperatingSystem.IsWindows());

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(candidate, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            PrerequisitePal.CommandExists("sample", directory.FullName, ".EXE").Must().BeTrue();
            PrerequisitePal.CommandExists("missing", directory.FullName, ".EXE").Must().BeFalse();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
