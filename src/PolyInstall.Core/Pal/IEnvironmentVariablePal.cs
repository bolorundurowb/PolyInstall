namespace PolyInstall.Pal;

public interface IEnvironmentVariablePal
{
    string CurrentUserId { get; }
    bool NamesAreCaseSensitive => false;
    IDisposable? LockScope(string scope) => null;
    EnvironmentVariableValue? Read(string name, string scope);
    void Write(string name, string scope, EnvironmentVariableValue? value);
    string? ReadOwnershipHash(string installationId, string scope);
    void WriteOwnershipHash(string installationId, string scope, string? hash);
}

public sealed record EnvironmentVariableValue(string Text, bool Expandable = false);
