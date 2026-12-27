using System.Buffers.Binary;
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

    [Fact]
    public async Task RunAsync_ShouldReportDistinctDmgNames_WhenBuildingTwoVersions()
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("targets: [windows-x64, linux-x64]", "targets: [osx-arm64]", StringComparison.Ordinal)
            .Replace("  windows:\n    register_arp: true", "  macos:\n    package: dmg", StringComparison.Ordinal);
        WriteStub("osx-arm64", "PolyInstall.Runtime.Silent");
        foreach (var version in new[] { "1.2.3", "1.2.4" })
        {
            File.WriteAllText(manifestPath, yaml.Replace("1.2.3", version, StringComparison.Ordinal));
            var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null,
                CancellationToken.None, new MacOsSigningRunner(false, false), (installer, dmg, _) =>
                {
                    File.Copy(installer, dmg);
                    return dmg;
                });
            var artifact = report.Artifacts.Single(a => a.Type == "dmg");
            Path.GetFileName(artifact.Path).Must().Be($"Sample-{version}-osx-arm64.dmg");
        }
        Directory.GetFiles(Path.Combine(root.FullName, "dist"), "*.dmg").Length.Must().Be(2);
    }

    [Fact]
    public async Task RunAsync_ShouldPackagePrebuiltApp_WhenDirectDmgRequested()
    {
        var manifestPath = Path.Combine(root.FullName, "polyinstall.yaml");
        File.WriteAllText(manifestPath, """
            metadata:
              name: Launch
              version: 1.2.3
              publisher: Example
            build:
              targets: [osx-arm64]
              output_name: "{name}-{version}-{target}"
              macos:
                package: dmg
                app_bundle: Launch.app
            """);
        var app = Directory.CreateDirectory(Path.Combine(root.FullName, "Launch.app"));
        var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null,
            CancellationToken.None, new MacOsSigningRunner(false, false), (source, output, volume) =>
            {
                source.Must().Be(app.FullName);
                volume.Must().Be("Launch");
                File.WriteAllText(output, "image");
                return output;
            });
        var artifact = report.Artifacts.Single();
        artifact.Type.Must().Be("dmg");
        Path.GetFileName(artifact.Path).Must().Be("Launch-1.2.3-osx-arm64.dmg");
    }

    [Fact]
    public async Task RunAsync_ShouldSignAndNotariseDirectDmg_WhenMacOsSigningIsConfigured()
    {
        var manifestPath = Path.Combine(root.FullName, "polyinstall.yaml");
        File.WriteAllText(manifestPath, """
            metadata:
              name: Launch
              version: 1.2.3
              publisher: Example
            build:
              targets: [osx-arm64]
              output_name: "{name}-{version}-{target}"
              macos:
                package: dmg
                app_bundle: Launch.app
              signing:
                macos:
                  identity: "Developer ID Application: Example"
                  timestamp: false
                  notarization_profile: polyinstall-notary
            """);
        Directory.CreateDirectory(Path.Combine(root.FullName, "Launch.app"));
        var runner = new RecordingDmgSigningRunner();
        var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null,
            CancellationToken.None, runner, (_, output, _) =>
            {
                File.WriteAllText(output, "image");
                return output;
            });

        report.Artifacts.Single().Type.Must().Be("dmg");
        runner.Descriptions.SequenceEqual(
            ["Signing macOS DMG", "Notarizing macOS DMG", "Stapling macOS notarization ticket"]).Must().BeTrue();
        runner.DmgPaths.Must().HaveCount(3);
        runner.DmgPaths.All(path => path.EndsWith("Launch-1.2.3-osx-arm64.dmg", StringComparison.Ordinal)).Must().BeTrue();
    }

    [Theory]
    [InlineData("only")]
    [InlineData("alongside")]
    public async Task RunAsync_ShouldPackagePortablePublishDirectory_WhenRequested(string mode)
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("targets: [windows-x64, linux-x64]", "targets: [windows-x64]", StringComparison.Ordinal)
            .Replace("  windows:", $"  portable_zip:\n    source_dir: publish\n    mode: {mode}\n  windows:", StringComparison.Ordinal);
        var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
        var runtime = Directory.CreateDirectory(Path.Combine(publish.FullName, "runtime"));
        File.WriteAllText(Path.Combine(publish.FullName, "Sample.exe"), "executable");
        File.WriteAllText(Path.Combine(runtime.FullName, "library.dll"), "runtime");
        if (mode == "alongside")
        {
            WriteStub("win-x64", "PolyInstall.Runtime.Silent.exe");
            File.WriteAllText(Path.Combine(root.FullName, "stubs", "win-x64", "PolyInstall.Uninstall.exe"), "uninstaller");
        }
        else
            yaml = yaml[..yaml.IndexOf("files:", StringComparison.Ordinal)];

        File.WriteAllText(manifestPath, yaml);
        var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None);
        report.Artifacts.Count.Must().Be(mode == "only" ? 1 : 2);
        var artifact = report.Artifacts.Single(a => a.Type == "portable-zip");
        Path.GetFileName(artifact.Path).Must().Be("Sample-1.2.3-windows-x64-portable.zip");
        artifact.Size.Must().Be(new FileInfo(artifact.Path).Length);
        var extracted = Path.Combine(root.FullName, "extracted");
        ZipFile.ExtractToDirectory(artifact.Path, extracted);
        File.ReadAllText(Path.Combine(extracted, "Sample.exe")).Must().Be("executable");
        File.ReadAllText(Path.Combine(extracted, "runtime", "library.dll")).Must().Be("runtime");
    }

    [Fact]
    public async Task RunAsync_ShouldPackagePortableZipPerTarget_WhenSourceDirContainsTargetPlaceholder()
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("  windows:", "  portable_zip:\n    source_dir: publish/{target}\n    mode: only\n  windows:", StringComparison.Ordinal);
        yaml = yaml[..yaml.IndexOf("files:", StringComparison.Ordinal)];
        foreach (var target in new[] { "windows-x64", "linux-x64" })
        {
            var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish", target));
            File.WriteAllText(Path.Combine(publish.FullName, "Sample.bin"), target);
        }

        File.WriteAllText(manifestPath, yaml);
        var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None);
        report.Artifacts.Count.Must().Be(2);
        foreach (var artifact in report.Artifacts)
        {
            artifact.Type.Must().Be("portable-zip");
            Path.GetFileName(artifact.Path).Must().Be($"Sample-1.2.3-{artifact.Target}-portable.zip");
            var extracted = Path.Combine(root.FullName, "extracted-" + artifact.Target);
            ZipFile.ExtractToDirectory(artifact.Path, extracted);
            File.ReadAllText(Path.Combine(extracted, "Sample.bin")).Must().Be(artifact.Target);
        }
    }

    [Fact]
    public async Task RunAsync_ShouldHonourOutputName_WhenPackagingPortableZip()
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("targets: [windows-x64, linux-x64]", "targets: [windows-x64]", StringComparison.Ordinal)
            .Replace("output_name: \"{name}-{version}-{target}\"", "output_name: \"{name}-custom-{target}\"", StringComparison.Ordinal)
            .Replace("  windows:", "  portable_zip:\n    source_dir: publish\n    mode: only\n  windows:", StringComparison.Ordinal);
        yaml = yaml[..yaml.IndexOf("files:", StringComparison.Ordinal)];
        var publish = Directory.CreateDirectory(Path.Combine(root.FullName, "publish"));
        File.WriteAllText(Path.Combine(publish.FullName, "Sample.exe"), "executable");
        File.WriteAllText(manifestPath, yaml);

        var report = await InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None);
        Path.GetFileName(report.Artifacts.Single().Path).Must().Be("Sample-custom-windows-x64-portable.zip");
    }

    [Fact]
    public async Task RunAsync_ShouldRemovePartialPortableZips_WhenALaterTargetFails()
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("targets: [windows-x64, linux-x64]", "targets: [windows-x64, osx-arm64]", StringComparison.Ordinal)
            .Replace("  windows:", "  portable_zip:\n    source_dir: publish/{target}\n    mode: only\n  windows:", StringComparison.Ordinal);
        yaml = yaml[..yaml.IndexOf("files:", StringComparison.Ordinal)];
        var windows = Directory.CreateDirectory(Path.Combine(root.FullName, "publish", "windows-x64"));
        File.WriteAllText(Path.Combine(windows.FullName, "Sample.exe"), "win");
        Directory.CreateDirectory(Path.Combine(root.FullName, "publish", "osx-arm64", "Sample.app"));
        File.WriteAllText(manifestPath, yaml);

        var build = () => InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None);
        if (OperatingSystem.IsMacOS())
        {
            var report = await build();
            report.Artifacts.Count.Must().Be(2);
        }
        else
        {
            await build.ThrowsAsync<InvalidOperationException>();
            File.Exists(Path.Combine(root.FullName, "dist", "Sample-1.2.3-windows-x64-portable.zip")).Must().BeFalse();
        }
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RunAsync_ShouldPublishOnlyVerifiedMacOsInstaller_WhenSigningRequested(bool usesJit, bool failsVerification)
    {
        var manifestPath = WriteManifest();
        var yaml = File.ReadAllText(manifestPath).ReplaceLineEndings("\n")
            .Replace("targets: [windows-x64, linux-x64]", "targets: [osx-arm64]", StringComparison.Ordinal)
            .Replace("  windows:\n    register_arp: true", "  signing:\n    macos:\n      identity: '-'\n      timestamp: false\n      codesign_path: custom-codesign", StringComparison.Ordinal);
        File.WriteAllText(manifestPath, yaml);
        WriteStub("osx-arm64", "PolyInstall.Runtime.Silent");
        var stubPath = Path.Combine(root.FullName, "stubs", "osx-arm64", "PolyInstall.Runtime.Silent");
        var stub = File.ReadAllBytes(stubPath);
        BinaryPrimitives.WriteUInt32LittleEndian(stub, 0xfeedfacf);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(4), 0x0100000c);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(16), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(20), 72);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(32), 0x19);
        BinaryPrimitives.WriteUInt32LittleEndian(stub.AsSpan(36), 72);
        "__LINKEDIT"u8.CopyTo(stub.AsSpan(40));
        BinaryPrimitives.WriteUInt64LittleEndian(stub.AsSpan(72), 128);
        BinaryPrimitives.WriteUInt64LittleEndian(stub.AsSpan(80), (ulong)stub.Length - 128);
        if (usesJit)
        {
            BinaryPrimitives.WriteInt64LittleEndian(stub.AsSpan(256), 512);
            Convert.FromHexString("8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae")
                .CopyTo(stub, 264);
        }
        File.WriteAllBytes(stubPath, stub);
        var runner = new MacOsSigningRunner(usesJit, failsVerification);
        var outputPath = Path.Combine(root.FullName, "dist", "Sample-1.2.3-osx-arm64");
        var build = () => InstallerBuildPipeline.RunAsync(manifestPath, root.FullName, null, CancellationToken.None, runner);

        if (failsVerification)
        {
            (await build.ThrowsAsync<InvalidOperationException>()).WithMessageContaining("Signature verification failed");
            File.Exists(outputPath).Must().BeFalse();
        }
        else
        {
            await build();
            File.Exists(outputPath).Must().BeTrue();
            var (manifest, payload) = InstallBundleReader.ReadFromSeekableFile(outputPath);
            using var archive = new ZipArchive(new MemoryStream(InstallBundleReader.DecompressPayload(manifest, payload)));
            using var reader = new StreamReader(archive.Entries.Single().Open());
            reader.ReadToEnd().Must().Be("application");
        }

        runner.Commands.SequenceEqual(["--remove-signature", "--force", "--verify"]).Must().BeTrue();
        Directory.Exists(runner.StagingDirectory).Must().BeFalse();
        File.ReadAllBytes(stubPath).SequenceEqual(stub).Must().BeTrue();
    }

    private sealed class RecordingDmgSigningRunner : ISigningProcessRunner
    {
        public List<string> Descriptions { get; } = [];
        public List<string> DmgPaths { get; } = [];

        public Task RunAsync(SigningCommand command, CancellationToken ct)
        {
            Descriptions.Add(command.Description);
            DmgPaths.Add(command.Arguments.Single(argument => argument.EndsWith(".dmg", StringComparison.Ordinal)));
            return Task.CompletedTask;
        }
    }

    private sealed class MacOsSigningRunner(bool usesJit, bool failsVerification) : ISigningProcessRunner
    {
        public List<string> Commands { get; } = [];
        public string? StagingDirectory { get; private set; }

        public Task RunAsync(SigningCommand command, CancellationToken ct)
        {
            command.FileName.Must().Be("custom-codesign");
            var path = command.Arguments[^1];
            StagingDirectory = Path.GetDirectoryName(path);
            Commands.Add(command.Arguments[0]);
            if (command.Arguments[0] == "--force")
            {
                var args = command.Arguments.ToList();
                args.Contains("--entitlements").Must().Be(usesJit);
                if (usesJit)
                    File.ReadAllText(args[args.IndexOf("--entitlements") + 1]).Must().Contain("com.apple.security.cs.allow-jit");
                using var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite);
                var bytes = new byte[8];
                stream.Position = 80;
                stream.ReadExactly(bytes);
                BinaryPrimitives.ReadUInt64LittleEndian(bytes).Must().Be((ulong)stream.Length - 128);
                stream.Seek(0, SeekOrigin.End);
                stream.Write("simulated signature"u8);
            }
            if (command.Arguments[0] == "--verify")
            {
                command.Arguments[1].Must().Be("--strict");
                if (failsVerification)
                    throw new InvalidOperationException("Signature verification failed");
            }
            return Task.CompletedTask;
        }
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
