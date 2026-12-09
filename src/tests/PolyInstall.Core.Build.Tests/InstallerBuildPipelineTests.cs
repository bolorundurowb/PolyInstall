using System.IO.Compression;
using System.Text.Json;
using PolyInstall.Cli.Build;
using PolyInstall.Payload;

namespace PolyInstall.Core.Build.Tests;

public sealed class InstallerBuildPipelineTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();

    [Fact]
    public void Build_ShouldWriteManifestAndTargetSpecificPayloads_WhenInvokedThroughCli()
    {
        var manifestPath = WriteManifest("""
            features:
              - id: docs
                name: Documentation
            """, """
              - source_dir: optional
                include: [guide.txt]
                features: [docs]
            """);
        Directory.CreateDirectory(Path.Combine(root.FullName, "optional"));
        File.WriteAllText(Path.Combine(root.FullName, "optional", "guide.txt"), "guide");
        var stubRoot = Path.Combine(root.FullName, "stubs");
        WriteStub("win-x64", "PolyInstall.Runtime.Silent.exe");
        WriteStub("linux-x64", "PolyInstall.Runtime.Silent");
        File.WriteAllText(Path.Combine(stubRoot, "win-x64", "PolyInstall.Uninstall.exe"), "uninstall fixture");
        var outputManifest = Path.Combine(root.FullName, "artifacts.json");

        var (exitCode, output, error) = InvokeCli("build", manifestPath, "--base", root.FullName,
            "--stubs", stubRoot, "-v", "--json", "--output-manifest", outputManifest);

        exitCode.Must().Be(0);
        error.Must().Be("");
        File.ReadAllText(outputManifest).Must().Be(output.TrimEnd());
        using var report = JsonDocument.Parse(output);
        var artifacts = report.RootElement.GetProperty("artifacts").EnumerateArray().ToArray();
        artifacts.Length.Must().Be(2);
        VerifyBundle(artifacts[0], "windows-x64", "win-x64", ".exe", includesUninstaller: true);
        VerifyBundle(artifacts[1], "linux-x64", "linux-x64", "", includesUninstaller: false);
    }

    [Theory]
    [InlineData("missing-payload", "No files matched")]
    [InlineData("missing-stub", "Stub binary not found")]
    [InlineData("sidecar", "multi-file publish")]
    [InlineData("small-stub", "too small")]
    [InlineData("missing-uninstaller", "Uninstall stub binary not found")]
    [InlineData("reserved-payload", "reserved path")]
    public async Task RunAsync_ShouldRejectIncompleteInputs_WhenBuildingAnInstaller(string scenario, string diagnostic)
    {
        var manifestPath = WriteManifest();
        var windowsStub = Path.Combine(root.FullName, "stubs", "win-x64");
        if (scenario == "missing-payload")
            File.Delete(Path.Combine(root.FullName, "payload", "main.txt"));
        if (scenario is not ("missing-payload" or "missing-stub"))
            WriteStub("win-x64", "PolyInstall.Runtime.Silent.exe", scenario == "small-stub" ? 1 : 2 * 1024 * 1024);
        if (scenario == "sidecar")
            File.WriteAllText(Path.Combine(windowsStub, "PolyInstall.Runtime.Silent.dll"), "");
        if (scenario == "reserved-payload")
        {
            File.WriteAllText(Path.Combine(windowsStub, "PolyInstall.Uninstall.exe"), "uninstall fixture");
            var reserved = Directory.CreateDirectory(Path.Combine(root.FullName, "payload", ".polyinstall", "tools"));
            File.WriteAllText(Path.Combine(reserved.FullName, "PolyInstall.Uninstall.exe"), "reserved entry");
        }

        Func<Task> build = () => InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None);
        if (scenario is "missing-stub" or "missing-uninstaller")
            (await build.ThrowsAsync<FileNotFoundException>()).WithMessageContaining(diagnostic);
        else
            (await build.ThrowsAsync<InvalidOperationException>()).WithMessageContaining(diagnostic);
        File.Exists(Path.Combine(root.FullName, "dist", "Sample-1.2.3-windows-x64.exe")).Must().BeFalse();
    }

    [Fact]
    public void Validate_ShouldReportManifestDiagnostics_WhenPrerequisiteIsInvalid()
    {
        var valid = WriteManifest();
        InvokeCli("validate", valid).ExitCode.Must().Be(0);
        var invalid = Path.Combine(root.FullName, "invalid.yaml");
        File.WriteAllText(invalid, File.ReadAllText(valid).Replace("command: clang", "command: clang --version", StringComparison.Ordinal));
        var result = InvokeCli("validate", invalid);
        result.ExitCode.Must().Be(1);
        result.Error.Must().Contain("PI210");
    }

    [Theory]
    [InlineData("", 1, "polyinstall build")]
    [InlineData("--version", 0, ".")]
    [InlineData("--help", 0, "polyinstall validate")]
    [InlineData("validate", 1, "polyinstall validate")]
    [InlineData("validate --help", 0, "polyinstall validate")]
    [InlineData("unknown manifest.yaml", 1, "polyinstall build")]
    [InlineData("validate manifest.yaml --unknown", 1, "Unknown option")]
    [InlineData("validate absent.yaml", 1, "absent.yaml")]
    public void Main_ShouldReportExpectedExitStatus_WhenParsingArguments(string arguments, int exitCode, string message)
    {
        var result = InvokeCli(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        result.ExitCode.Must().Be(exitCode);
        (result.Output + result.Error).Must().Contain(message);
    }

    private string WriteManifest(string features = "", string optionalFiles = "")
    {
        Directory.CreateDirectory(Path.Combine(root.FullName, "payload"));
        File.WriteAllText(Path.Combine(root.FullName, "payload", "main.txt"), "application");
        var manifestPath = Path.Combine(root.FullName, "polyinstall.yaml");
        File.WriteAllText(manifestPath, $$"""
            metadata:
              name: Sample
              version: 1.2.3
              publisher: Example
            build:
              targets: [windows-x64, linux-x64]
              output_name: "{name}-{version}-{target}"
              windows:
                register_arp: true
            ui:
              mode: silent
            {{features}}
            files:
              - source_dir: payload
                include: ["**/*"]
            {{optionalFiles}}
            tasks:
              pre_install:
                - action: check_prerequisite
                  parameters:
                    command: clang
                    message: "Install Clang before compiling."
            """);
        return manifestPath;
    }

    private void WriteStub(string rid, string name, int size = 2 * 1024 * 1024)
    {
        var directory = Directory.CreateDirectory(Path.Combine(root.FullName, "stubs", rid));
        using var stream = File.Create(Path.Combine(directory.FullName, name));
        stream.SetLength(size);
    }

    private static void VerifyBundle(JsonElement artifact, string target, string rid, string extension, bool includesUninstaller)
    {
        artifact.GetProperty("target").GetString().Must().Be(target);
        artifact.GetProperty("rid").GetString().Must().Be(rid);
        artifact.GetProperty("type").GetString().Must().Be("installer");
        var path = artifact.GetProperty("path").GetString() ?? throw new InvalidOperationException("Artifact path is missing.");
        Path.GetFileName(path).Must().Be($"Sample-1.2.3-{target}{extension}");
        artifact.GetProperty("size").GetInt64().Must().Be(new FileInfo(path).Length);

        var (manifest, payload) = InstallBundleReader.ReadFromSeekableFile(path);
        manifest.Build.InstallerTarget.Must().Be(target);
        manifest.Tasks?.PreInstall?.Single().Action.Must().Be("check_prerequisite");
        manifest.FeatureIndex?.CoreFiles.Must().BeEquivalentTo(["main.txt"]);
        manifest.FeatureIndex?.FeatureFiles["docs"].Must().BeEquivalentTo(["guide.txt"]);
        using var archive = new ZipArchive(new MemoryStream(InstallBundleReader.DecompressPayload(manifest, payload)));
        archive.Entries.Any(entry => entry.FullName == "main.txt").Must().BeTrue();
        archive.Entries.Any(entry => entry.FullName == "guide.txt").Must().BeTrue();
        archive.Entries.Any(entry => entry.FullName == ".polyinstall/tools/PolyInstall.Uninstall.exe").Must().Be(includesUninstaller);
    }

    private static (int ExitCode, string Output, string Error) InvokeCli(params string[] arguments)
    {
        var previousOut = Console.Out;
        var previousError = Console.Error;
        var previousQuiet = BuildLog.Quiet;
        var previousVerbose = BuildLog.Verbose;
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        try
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            var entry = typeof(InstallerBuildPipeline).Assembly.EntryPoint
                ?? throw new InvalidOperationException("CLI entry point is missing.");
            var exitCode = (int)(entry.Invoke(null, [arguments])
                ?? throw new InvalidOperationException("CLI did not return an exit code."));
            return (exitCode, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            BuildLog.Quiet = previousQuiet;
            BuildLog.Verbose = previousVerbose;
            Console.SetOut(previousOut);
            Console.SetError(previousError);
        }
    }

    public void Dispose() => root.Delete(recursive: true);
}
