namespace PolyInstall.Pal;

public interface IEnvironmentVariablePal
{
    EnvironmentVariableValue? Read(string name, string scope);
    void Write(string name, string scope, EnvironmentVariableValue? value);
}

public sealed record EnvironmentVariableValue(string Text, bool Expandable = false);
