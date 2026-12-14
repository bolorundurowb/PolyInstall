using System.Text.Json.Serialization;

namespace PolyInstall.Cli.Build;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    WriteIndented = true)]
[JsonSerializable(typeof(BuildOutputManifest))]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
}
