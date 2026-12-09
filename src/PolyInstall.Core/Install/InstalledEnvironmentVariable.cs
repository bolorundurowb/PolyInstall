using PolyInstall.Pal;

namespace PolyInstall.Install;

public sealed record InstalledEnvironmentVariable(
    string Name,
    string Scope,
    string InstalledValueHash,
    EnvironmentVariableValue? PreviousValue,
    string? UserId = null);
