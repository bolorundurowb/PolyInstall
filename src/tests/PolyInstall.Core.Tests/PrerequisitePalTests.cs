using PolyInstall.Pal;

namespace PolyInstall.Core.Tests;

public sealed class PrerequisitePalTests
{
    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("./sample")]
    [InlineData("sample --version")]
    public void CommandExists_ShouldRejectInput_WhenNameIsNotABareCommand(string command)
    {
        Action check = () => PrerequisitePal.CommandExists(command);
        check.Throws<InvalidOperationException>().WithMessageContaining("bare executable name");
    }

    [Fact]
    public void CommandExists_ShouldReturnFalse_WhenPathIsEmpty()
    {
        PrerequisitePal.CommandExists("sample", searchPath: "").Must().BeFalse();
    }

    [Fact]
    public void FileExists_ShouldRejectRelativePathsAndTraversal_WhenCheckingExistingFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(directory.FullName, "sample");
            File.WriteAllText(file, "");
            var traversingPath = Path.Combine(directory.FullName, "..", directory.Name, "sample");

            PrerequisitePal.FileExists(file).Must().BeTrue();
            PrerequisitePal.FileExists(traversingPath).Must().BeFalse();
            PrerequisitePal.FileExists("sample").Must().BeFalse();
            PrerequisitePal.FileExists(directory.FullName).Must().BeFalse();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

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

            var searchPath = string.Join(Path.PathSeparator, "relative", directory.FullName);
            PrerequisitePal.CommandExists("sample", searchPath, ";invalid;.EXE").Must().BeTrue();
            var executableName = Path.GetFileName(candidate);
            PrerequisitePal.CommandExists(executableName, searchPath, ".EXE").Must().BeTrue();
            PrerequisitePal.CommandExists("missing", directory.FullName, ".EXE").Must().BeFalse();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
