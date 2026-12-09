using PolyInstall.Install;
using PolyInstall.Pal;

namespace PolyInstall.Core.Tests;

public sealed class PosixEnvironmentVariablePalTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();

    [Fact]
    public void Set_ShouldKeepOneLiteralExportPerName_WhenRepairingAndRemovingTasks()
    {
        var profile = Path.Combine(directory.FullName, ".profile");
        const string original = "# User settings\r\nexport SAMPLE_HOME='manual'\r\n";
        File.WriteAllText(profile, original);
        var pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: false);
        const string value = "it's $HOME `literal` \\ here";
        List<InstalledEnvironmentVariable>? records;
        using (var install = new EnvironmentVariableJournal(pal, null, false, installationId: "test"))
        {
            install.Set("SAMPLE_HOME", "user", value);
            install.Set("sample_home", "user", "");
            records = install.Finish();
            install.Commit();
        }

        var installed = File.ReadAllText(profile);
        installed.Must().Be(original + "export SAMPLE_HOME='it'\"'\"'s $HOME `literal` \\ here' # PolyInstall\r\n"
            + "export sample_home='' # PolyInstall\r\n");
        pal.Read("SAMPLE_HOME", "user").Must().Be(new EnvironmentVariableValue(value));

        // A shell change must not redirect repair or cleanup.
        var preferred = Path.Combine(directory.FullName, ".bashrc");
        File.WriteAllText(preferred, "# New profile\n");
        pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: false, shell: "/bin/bash");
        using (var repair = new EnvironmentVariableJournal(pal, records, false, installationId: "test"))
        {
            repair.ValidateOwnership();
            repair.Set("SAMPLE_HOME", "user", value);
            repair.Set("sample_home", "user", "");
            records = repair.Finish();
            repair.Commit();
        }
        File.ReadAllText(profile).Must().Be(installed);

        using var uninstall = new EnvironmentVariableJournal(pal, records, false, installationId: "test");
        uninstall.ValidateOwnership();
        uninstall.Finish();
        uninstall.Commit();
        File.ReadAllText(profile).Must().Be(original);
        File.ReadAllText(preferred).Must().Be("# New profile\n");
    }

    [Fact]
    public void Finish_ShouldPreserveEditedExport_WhenRemovingTask()
    {
        var profile = Path.Combine(directory.FullName, ".zshrc");
        var pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: true);
        List<InstalledEnvironmentVariable>? records;
        using (var install = new EnvironmentVariableJournal(pal, null, false, installationId: "test"))
        {
            install.Set("SAMPLE_HOME", "user", "original");
            records = install.Finish();
            install.Commit();
        }

        const string edited = "export SAMPLE_HOME='changed' # PolyInstall\n";
        File.WriteAllText(profile, edited);
        using var uninstall = new EnvironmentVariableJournal(pal, records, false, installationId: "test");
        uninstall.ValidateOwnership();
        uninstall.Finish();
        uninstall.Commit();
        File.ReadAllText(profile).Must().Be(edited);
    }

    [Fact]
    public void Write_ShouldRemoveOnlyManagedFragment_WhenClearingMachineVariable()
    {
        var profileDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, "profile.d"));
        var other = Path.Combine(profileDirectory.FullName, "other.sh");
        File.WriteAllText(other, "# Local configuration\n");
        var pal = new PosixEnvironmentVariablePal(directory.FullName, profileDirectory.FullName, preferZsh: false);
        pal.Write("SAMPLE_HOME", "machine", new EnvironmentVariableValue("/opt/sample"));
        pal.Read("SAMPLE_HOME", "machine").Must().Be(new EnvironmentVariableValue("/opt/sample"));
        profileDirectory.GetFiles("*.sh").Length.Must().Be(2);

        pal.Write("SAMPLE_HOME", "machine", null);
        profileDirectory.GetFiles("*.sh").Select(file => file.FullName).Must().BeEquivalentTo([other]);
    }

    [Fact]
    public void Set_ShouldRejectAnotherInstallation_WhenVariableAlreadyHasAnOwner()
    {
        var pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: false);
        using (var first = new EnvironmentVariableJournal(pal, null, false, installationId: "first"))
        {
            first.Set("SAMPLE_HOME", "user", "/opt/sample");
            first.Finish();
            first.Commit();
        }

        using var second = new EnvironmentVariableJournal(pal, null, false, installationId: "second");
        Action set = () => second.Set("SAMPLE_HOME", "user", "/opt/sample");
        set.Throws<InvalidOperationException>().WithMessageContaining("another installation");
        pal.Read("SAMPLE_HOME", "user").Must().Be(new EnvironmentVariableValue("/opt/sample"));
    }

    [Fact]
    public void Set_ShouldRejectConcurrentProfileEdit_WhenAnotherInstallerHoldsTheLock()
    {
        var pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: false);
        using var first = new EnvironmentVariableJournal(pal, null, false, installationId: "first");
        first.Set("FIRST_HOME", "user", "/opt/first");

        using var second = new EnvironmentVariableJournal(pal, null, false, installationId: "second");
        Action set = () => second.Set("SECOND_HOME", "user", "/opt/second");
        set.Throws<IOException>().WithMessageContaining("Could not lock");
    }

    [Fact]
    public void Write_ShouldChooseZshProfile_WhenBashProfileAlsoExists()
    {
        var bash = Path.Combine(directory.FullName, ".bashrc");
        File.WriteAllText(bash, "# Existing Bash profile\n");
        var pal = new PosixEnvironmentVariablePal(directory.FullName, null, preferZsh: true, shell: "/bin/zsh");
        pal.Write("SAMPLE_HOME", "user", new EnvironmentVariableValue("/opt/sample"));
        File.ReadAllText(bash).Must().Be("# Existing Bash profile\n");
        File.ReadAllText(Path.Combine(directory.FullName, ".zshrc")).Must()
            .Be("export SAMPLE_HOME='/opt/sample' # PolyInstall\n");
    }

    public void Dispose() => directory.Delete(recursive: true);
}
