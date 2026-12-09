using PolyInstall.Hosting;

namespace PolyInstall.Pal;

public sealed class DefaultPolyInstallPal : IPolyInstallPal
{
    public DefaultPolyInstallPal()
    {
        UserHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(LocalAppData))
            LocalAppData = UserHome;
        Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        ProgramFiles = OperatingSystem.IsWindows()
            ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            : OperatingSystem.IsMacOS()
                ? "/Applications"
                : "/usr/local";
        Shortcuts = new DefaultShortcutPal();
        Registry = OperatingSystem.IsWindows() ? new WindowsRegistryPal() : null;
        EnvironmentVariables = OperatingSystem.IsWindows()
            ? new WindowsEnvironmentVariablePal()
            : OperatingSystem.IsLinux()
                ? new PosixEnvironmentVariablePal(UserHome, "/etc/profile.d", preferZsh: false, Environment.GetEnvironmentVariable("SHELL"))
                : OperatingSystem.IsMacOS()
                    ? new PosixEnvironmentVariablePal(UserHome, null, preferZsh: true, Environment.GetEnvironmentVariable("SHELL"))
                    : null;
        DesktopEntries = OperatingSystem.IsLinux() ? new LinuxDesktopEntryPal() : null;
        FilePermissions = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() ? new PosixFilePermissionsPal() : null;
        FileAssociations = OperatingSystem.IsWindows()
            ? new WindowsFileAssociationPal()
            : OperatingSystem.IsLinux()
                ? new LinuxFileAssociationPal()
                : OperatingSystem.IsMacOS()
                    ? new MacOsFileAssociationPal()
                    : null;
        Services = OperatingSystem.IsWindows()
            ? new WindowsServiceManagerPal()
            : OperatingSystem.IsLinux()
                ? new LinuxSystemdServiceManagerPal()
                : OperatingSystem.IsMacOS()
                    ? new MacOsLaunchdServiceManagerPal()
                    : null;
        Path = new PathPal();
        Processes = new ProcessManagerPal();
        Elevation = OperatingSystem.IsWindows()
#pragma warning disable CA1416 // Guarded by OperatingSystem.IsWindows()
            ? new WindowsElevationPal()
#pragma warning restore CA1416
            : new PosixElevationPal();
    }

    public string AppDir => InstallBootstrap.InstallDirectory ?? InstallBootstrap.ExtractRoot;
    public string ProgramFiles { get; }
    public string LocalAppData { get; }
    public string UserHome { get; }
    public string Desktop { get; }
    public IShortcutPal Shortcuts { get; }
    public IRegistryPal? Registry { get; }
    public IEnvironmentVariablePal? EnvironmentVariables { get; }
    public IDesktopEntryPal? DesktopEntries { get; }
    public IFilePermissionsPal? FilePermissions { get; }
    public IFileAssociationPal? FileAssociations { get; }
    public IPathPal? Path { get; }
    public IServiceManagerPal? Services { get; }
    public IProcessManagerPal Processes { get; }
    public IElevationPal Elevation { get; }
}
