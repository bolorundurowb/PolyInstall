using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using PolyInstall.Manifest;
using InstallJsonContext = PolyInstall.Manifest.InstallJsonContext;

namespace PolyInstall.Install;

public static class InstallStateIo
{
    public static void WriteEmbeddedManifest(string installRoot, InstallManifest manifest)
    {
        WriteAtomically(installRoot, InstallStatePaths.EmbeddedManifestFileName, manifest, InstallJsonContext.Default.InstallManifest);
    }

    public static void WriteState(string installRoot, InstallStateDocument state)
    {
        WriteAtomically(installRoot, InstallStatePaths.InstallStateFileName, state, InstallJsonContext.Default.InstallStateDocument);
    }

    private static void WriteAtomically<T>(string installRoot, string fileName, T value, JsonTypeInfo<T> typeInfo)
    {
        var directory = InstallStatePaths.PolyDir(installRoot);
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, Path.GetRandomFileName());
        var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream)
            {
                JsonSerializer.Serialize(stream, value, typeInfo);
                stream.Flush(flushToDisk: true);
            }

            var destinationPath = Path.Combine(directory, fileName);
            if (File.Exists(destinationPath))
                File.Replace(temporaryPath, destinationPath, destinationBackupFileName: null);
            else
                File.Move(temporaryPath, destinationPath);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    public static InstallStateDocument ReadState(string installRoot)
    {
        var path = InstallStatePaths.InstallStatePath(installRoot);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize(json, InstallJsonContext.Default.InstallStateDocument)
               ?? throw new InvalidOperationException("Invalid install-state.json.");
    }

    public static InstallManifest ReadEmbeddedManifest(string installRoot)
    {
        var path = InstallStatePaths.EmbeddedManifestPath(installRoot);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize(json, InstallJsonContext.Default.InstallManifest)
               ?? throw new InvalidOperationException("Invalid embedded-manifest.json.");
    }
}
