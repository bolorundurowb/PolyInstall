using PolyInstall.Hosting;
using PolyInstall.Install;
using PolyInstall.Manifest;
using PolyInstall.Pal;

namespace PolyInstall.Core.Tests;

[Collection("Sequential")]
public class FeatureInstallFlowTests : IDisposable
{
    private readonly InstallManifest? _priorManifest;
    private readonly string? _priorInstallDirectory;
    private readonly HashSet<string> _priorSelectedFeatures;
    private readonly ExistingInstallInfo? _priorExistingInstall;
    private readonly InstallMode _priorMode;

    public FeatureInstallFlowTests()
    {
        // Snapshot static InstallBootstrap state so we can restore after each test
        // and avoid bleeding into PalImplementationTests / TaskEngineTests.
        _priorManifest = SafeGet(() => InstallBootstrap.Manifest);
        _priorInstallDirectory = InstallBootstrap.InstallDirectory;
        _priorSelectedFeatures = new HashSet<string>(InstallBootstrap.SelectedFeatures, StringComparer.OrdinalIgnoreCase);
        _priorExistingInstall = InstallBootstrap.ExistingInstall;
        _priorMode = InstallBootstrap.SelectedInstallMode;
    }

    public void Dispose()
    {
        InstallBootstrap.InstallDirectory = _priorInstallDirectory;
        InstallBootstrap.ExistingInstall = _priorExistingInstall;
        InstallBootstrap.SelectedInstallMode = _priorMode;
        InstallBootstrap.SelectedFeatures = _priorSelectedFeatures;
    }

    private static T? SafeGet<T>(Func<T> getter) where T : class
    {
        try { return getter(); } catch { return null; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Run_ShouldReportMissingPrerequisite_WhenCheckFails(bool abort)
    {
        var source = TestHelpers.NewTempDir();
        var destination = TestHelpers.NewTempDir();
        try
        {
            CheckPrerequisiteInstall(source, destination, abort);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(source);
            TestHelpers.TryDeleteDirectory(destination);
        }
    }

    private static void CheckPrerequisiteInstall(string source, string destination, bool abort)
    {
        File.WriteAllText(Path.Combine(source, "core.txt"), "payload");
        var manifest = BuildManifestWithFeatures();
        manifest.Tasks = new TasksConfiguration
        {
            PreInstall = [CheckFile("{AppDir}/missing", "Install the prerequisite.", abort ? "abort" : "warn")],
            PostInstall =
            [
                CheckFile("{AppDir}/core.txt", "The copied file should exist.", "warn"),
                CheckFile("{AppDir}/missing", "An unselected feature should skip this check.", "warn", ["feat-b"]),
            ],
        };
        var pal = new TestPal(destination);
        InstallBootstrap.Init(manifest, source, pal);
        InstallBootstrap.SelectedFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "feat-a" };
        var progress = new List<string>();
        var options = new InstallOperationOptions
        {
            Manifest = manifest,
            ExtractRoot = source,
            Destination = destination,
            Pal = pal,
            Progress = progress.Add,
        };

        var copiedFile = Path.Combine(destination, "core.txt");
        if (abort)
        {
            Action install = () => InstallCoordinator.Run(options);
            install.Throws<InvalidOperationException>().WithMessageContaining("Install the prerequisite.");
            File.Exists(copiedFile).Must().BeFalse();
            return;
        }

        var result = InstallCoordinator.Run(options);
        File.Exists(copiedFile).Must().BeTrue();
        result.Warnings.Must().BeEquivalentTo(["Install the prerequisite."]);
        progress.Where(entry => entry.StartsWith("Warning:", StringComparison.Ordinal)).Must()
            .BeEquivalentTo(["Warning: Install the prerequisite."]);
    }

    private static InstallTask CheckFile(string path, string message, string onFailure, List<string>? features = null) => new()
    {
        Action = "check_prerequisite",
        Features = features,
        Parameters = new() { ["path"] = path, ["message"] = message, ["on_failure"] = onFailure },
    };

    [Fact]
    public void InstallCoordinator_Run_CopiesOnlySelectedFeatureFiles_AndPersistsSelection()
    {
        var manifest = BuildManifestWithFeatures();
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            // payload layout: core + feat-a + feat-b
            File.WriteAllText(Path.Combine(sourceRoot, "core.txt"), "core");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "a"));
            File.WriteAllText(Path.Combine(sourceRoot, "a", "a.txt"), "a");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "b"));
            File.WriteAllText(Path.Combine(sourceRoot, "b", "b.txt"), "feat-b");

            InstallBootstrap.Init(manifest, sourceRoot, new TestPal(installRoot));
            InstallBootstrap.SelectedFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "feat-a" };

            var result = InstallCoordinator.Run(new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = new TestPal(installRoot),
            });

            File.Exists(Path.Combine(installRoot, "core.txt")).Must().BeTrue();
            File.Exists(Path.Combine(installRoot, "a", "a.txt")).Must().BeTrue();
            File.Exists(Path.Combine(installRoot, "b", "b.txt")).Must().BeFalse();

            result.State.SelectedFeatures.Must().BeEquivalentTo(["feat-a"]);
            result.State.PayloadFiles.Must().BeEquivalentTo(["core.txt", "a/a.txt"]);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void Run_ShouldRestoreExistingFiles_WhenFreshInstallIsCancelledAfterCopy()
    {
        var manifest = BuildManifestWithFeatures();
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        using var cancellation = new CancellationTokenSource();
        try
        {
            var existingCore = Path.Combine(installRoot, "core.txt");
            var existingOptional = Path.Combine(installRoot, "b", "b.txt");
            File.WriteAllText(existingCore, "original core");
            Directory.CreateDirectory(Path.GetDirectoryName(existingOptional) ?? installRoot);
            File.WriteAllText(existingOptional, "original optional");
            File.WriteAllText(Path.Combine(sourceRoot, "core.txt"), "replacement");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "b"));
            File.WriteAllText(Path.Combine(sourceRoot, "b", "b.txt"), "optional payload");

            var pal = new TestPal(installRoot);
            InstallBootstrap.Init(manifest, sourceRoot, pal);
            InstallBootstrap.SelectedFeatures = [];
            Action run = () => InstallCoordinator.Run(new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = pal,
                CancellationToken = cancellation.Token,
                Progress = message =>
                {
                    if (message == "Copy file: core.txt")
                        cancellation.Cancel();
                },
            });

            run.Throws<OperationCanceledException>();
            File.ReadAllText(existingCore).Must().Be("original core");
            File.ReadAllText(existingOptional).Must().Be("original optional");
            Directory.EnumerateFiles(installRoot, "*", SearchOption.AllDirectories).Count().Must().Be(2);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void InstallCoordinator_Update_DeselectingFeature_PrunesPreviousFiles()
    {
        var manifest = BuildManifestWithFeatures();
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(sourceRoot, "core.txt"), "core-v2");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "a"));
            File.WriteAllText(Path.Combine(sourceRoot, "a", "a.txt"), "a-v2");
            Directory.CreateDirectory(Path.Combine(sourceRoot, "b"));
            File.WriteAllText(Path.Combine(sourceRoot, "b", "b.txt"), "b-v2");

            // Seed install state simulating a v1 install that picked feat-a AND feat-b.
            Directory.CreateDirectory(Path.Combine(installRoot, "a"));
            Directory.CreateDirectory(Path.Combine(installRoot, "b"));
            File.WriteAllText(Path.Combine(installRoot, "core.txt"), "core-v1");
            File.WriteAllText(Path.Combine(installRoot, "a", "a.txt"), "a-v1");
            File.WriteAllText(Path.Combine(installRoot, "b", "b.txt"), "b-v1");

            var previousManifest = BuildManifestWithFeatures();
            previousManifest.Metadata.Version = "1.0.0";
            var previousState = TestHelpers.StateFor(previousManifest, installRoot, "1.0.0",
                ["core.txt", "a/a.txt", "b/b.txt"]);
            previousState.SelectedFeatures = ["feat-a", "feat-b"];
            InstallStateIo.WriteState(installRoot, previousState);
            var existing = InstalledProductLocator.TryReadFromInstallDirectory(manifest, installRoot);

            InstallBootstrap.Init(manifest, sourceRoot, new TestPal(installRoot), existing);
            // Caller deselects feat-b on update.
            InstallBootstrap.SelectedFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "feat-a" };

            var result = InstallCoordinator.Run(new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = new TestPal(installRoot),
                ExistingInstall = existing,
            });

            result.Mode.Must().Be(InstallMode.Update);
            File.ReadAllText(Path.Combine(installRoot, "a", "a.txt")).Must().Be("a-v2");
            File.Exists(Path.Combine(installRoot, "b", "b.txt")).Must().BeFalse();
            File.Exists(Path.Combine(installRoot, "core.txt")).Must().BeTrue();
            result.State.SelectedFeatures.Must().BeEquivalentTo(["feat-a"]);
            result.State.PayloadFiles.Must().BeEquivalentTo(["core.txt", "a/a.txt"]);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void Bootstrap_Init_SeedsSelectedFeaturesFromExistingState()
    {
        var manifest = BuildManifestWithFeatures();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var state = TestHelpers.StateFor(manifest, installRoot, "0.9.0");
            state.SelectedFeatures = ["feat-b"];
            InstallStateIo.WriteState(installRoot, state);
            var existing = InstalledProductLocator.TryReadFromInstallDirectory(manifest, installRoot);

            InstallBootstrap.Init(manifest, installRoot, new TestPal(installRoot), existing);

            InstallBootstrap.SelectedFeatures.Must().BeEquivalentTo(["feat-b"]);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void Bootstrap_Init_SeedsDefaultSelectedOnFreshInstall()
    {
        var manifest = BuildManifestWithFeatures();
        InstallBootstrap.Init(manifest, Path.GetTempPath(), new TestPal(Path.GetTempPath()));

        // feat-a is default_selected=true, feat-b is default_selected=false.
        InstallBootstrap.SelectedFeatures.Must().BeEquivalentTo(["feat-a"]);
    }

    [Theory]
    [InlineData(false, false, false, "user")]
    [InlineData(true, false, false, "user")]
    [InlineData(true, true, false, "user")]
    [InlineData(true, false, true, "user")]
    [InlineData(true, false, false, "machine")]
    public void Run_ShouldRevertManagedVariable_WhenUninstallingOrDeselectingFeature(
        bool hadPreviousValue, bool editedAfterRepair, bool deselectFeature, string scope)
    {
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var manifest = BuildManifestWithFeatures();
            manifest.Build.Windows = new WindowsBuildOptions { InstallScope = scope, RegisterArp = false };
            var environment = new TestEnvironmentVariablePal();
            var pal = new TestPal(installRoot) { EnvironmentVariables = environment };
            var previous = hadPreviousValue ? new EnvironmentVariableValue("%USERPROFILE%\\tool", Expandable: true) : null;
            environment.Write("SAMPLE_HOME", scope, previous);
            manifest.Tasks = new TasksConfiguration
            {
                PreInstall = [SetEnvironmentVariable("SAMPLE_HOME", "initial", "feat-a", scope)],
                PostInstall =
                [
                    SetEnvironmentVariable("sample_home", "{AppDir}", "feat-a", scope),
                    SetEnvironmentVariable("SKIPPED", "unused", "feat-b"),
                ],
            };

            InstallBootstrap.Init(manifest, sourceRoot, pal);
            var options = new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = pal,
            };

            InstallCoordinator.Run(options);
            InstallCoordinator.Run(options).Mode.Must().Be(InstallMode.Repair);
            environment.Read("SAMPLE_HOME", scope).Must().Be(new EnvironmentVariableValue(installRoot));
            (environment.Read("SKIPPED", "user") is null).Must().BeTrue();

            var state = InstallStateIo.ReadState(installRoot);
            state.EnvironmentVariables.Must().HaveCount(1);
            var external = new EnvironmentVariableValue("changed externally");
            if (editedAfterRepair)
                environment.Write("SAMPLE_HOME", scope, external);

            if (deselectFeature)
            {
                InstallBootstrap.SelectedFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "feat-b" };
                InstallCoordinator.Run(options);
                Equals(environment.Read("SAMPLE_HOME", scope), previous).Must().BeTrue();
                state = InstallStateIo.ReadState(installRoot);
            }

            UninstallCoordinator.Run(state, InstallStateIo.ReadEmbeddedManifest(installRoot), pal,
                Path.Combine(sourceRoot, "uninstall"), installRoot);

            Equals(environment.Read("SAMPLE_HOME", scope), editedAfterRepair ? external : previous).Must().BeTrue();
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void Run_ShouldRestorePreInstallVariable_WhenFileCopyIsCancelled()
    {
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        using var cancellation = new CancellationTokenSource();
        try
        {
            var manifest = BuildManifestWithFeatures();
            manifest.Tasks = new TasksConfiguration { PreInstall = [SetEnvironmentVariable("SAMPLE_HOME", "{AppDir}", "feat-a")] };
            var environment = new TestEnvironmentVariablePal();
            var pal = new TestPal(installRoot) { EnvironmentVariables = environment };
            var previous = new EnvironmentVariableValue("original");
            environment.Write("SAMPLE_HOME", "user", previous);
            InstallBootstrap.Init(manifest, sourceRoot, pal);
            File.WriteAllText(Path.Combine(sourceRoot, "core.txt"), "payload");

            Action run = () => InstallCoordinator.Run(new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = pal,
                CancellationToken = cancellation.Token,
                Progress = message =>
                {
                    if (message == "Copy file: core.txt")
                        cancellation.Cancel();
                },
            });

            run.Throws<OperationCanceledException>();
            environment.Read("SAMPLE_HOME", "user").Must().Be(previous);
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Theory]
    [InlineData("machine", "Could not verify")]
    [InlineData("user", "Windows account that installed")]
    public void Run_ShouldPreserveEnvironmentAndMetadata_WhenRollbackCannotBeTrusted(string scope, string message)
    {
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var manifest = BuildManifestWithFeatures();
            manifest.Build.Windows = new WindowsBuildOptions { InstallScope = scope, RegisterArp = false };
            manifest.Tasks = new TasksConfiguration { PostInstall = [SetEnvironmentVariable("SAMPLE_HOME", "{AppDir}", "feat-a", scope)] };
            var environment = new TestEnvironmentVariablePal();
            var pal = new TestPal(installRoot) { EnvironmentVariables = environment };
            InstallBootstrap.Init(manifest, sourceRoot, pal);
            var options = new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = pal,
            };
            InstallCoordinator.Run(options);

            var state = InstallStateIo.ReadState(installRoot);
            if (scope == "machine" && state.EnvironmentVariables is [var entry])
            {
                state.EnvironmentVariables = [entry with { PreviousValue = new EnvironmentVariableValue("unverified") }];
                InstallStateIo.WriteState(installRoot, state);
            }
            else
            {
                environment.CurrentUserId = "different-user";
            }

            Action repair = () => InstallCoordinator.Run(options);
            repair.Throws<InvalidOperationException>().WithMessageContaining(message);
            Action uninstall = () => UninstallCoordinator.Run(state, manifest, pal, Path.Combine(sourceRoot, "uninstall"), installRoot);
            uninstall.Throws<InvalidOperationException>().WithMessageContaining(message);
            File.Exists(InstallStatePaths.InstallStatePath(installRoot)).Must().BeTrue();
            environment.Read("SAMPLE_HOME", scope).Must().Be(new EnvironmentVariableValue(installRoot));
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void Run_ShouldRestoreRegistryOwnership_WhenWritingInstallStateFails()
    {
        var sourceRoot = TestHelpers.NewTempDir();
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var manifest = BuildManifestWithFeatures();
            manifest.Tasks = new TasksConfiguration { PostInstall = [SetEnvironmentVariable("SAMPLE_HOME", "{AppDir}", "feat-a")] };
            var environment = new TestEnvironmentVariablePal();
            var pal = new TestPal(installRoot) { EnvironmentVariables = environment };
            var previous = new EnvironmentVariableValue("original");
            environment.Write("SAMPLE_HOME", "user", previous);
            InstallBootstrap.Init(manifest, sourceRoot, pal);
            Directory.CreateDirectory(InstallStatePaths.InstallStatePath(installRoot));

            var error = Record.Exception(() => InstallCoordinator.Run(new InstallOperationOptions
            {
                Manifest = manifest,
                ExtractRoot = sourceRoot,
                Destination = installRoot,
                Pal = pal,
            }));

            (error is IOException or UnauthorizedAccessException).Must().BeTrue();
            environment.Read("SAMPLE_HOME", "user").Must().Be(previous);
            var installationId = EnvironmentVariableJournal.GetInstallationId(manifest, installRoot);
            (environment.ReadOwnershipHash(installationId, "user") is null).Must().BeTrue();
            File.Exists(InstallStatePaths.EmbeddedManifestPath(installRoot)).Must().BeFalse();
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(sourceRoot);
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    private static InstallTask SetEnvironmentVariable(string name, string value, string feature, string scope = "user") => new()
    {
        Action = "set_environment_variable",
        Features = [feature],
        Parameters = new Dictionary<string, object?> { ["name"] = name, ["value"] = value, ["scope"] = scope },
    };

    private static InstallManifest BuildManifestWithFeatures()
    {
        return new InstallManifest
        {
            Metadata = new ManifestMetadata { Name = "SampleApp", Version = "2.0.0", Publisher = "Example" },
            Build = new BuildConfiguration
            {
                Targets = ["windows-x64"],
                Windows = new WindowsBuildOptions { InstallScope = "user", RegisterArp = false },
            },
            Features =
            [
                new FeatureDefinition { Id = "feat-a", Name = "Feature A", DefaultSelected = true },
                new FeatureDefinition { Id = "feat-b", Name = "Feature B", DefaultSelected = false },
            ],
            FeatureIndex = new PayloadFeatureIndex
            {
                CoreFiles = ["core.txt"],
                FeatureFiles =
                {
                    ["feat-a"] = ["a/a.txt"],
                    ["feat-b"] = ["b/b.txt"],
                },
            },
        };
    }

    private sealed class TestPal(string appDir) : IPolyInstallPal
    {
        public string AppDir { get; } = appDir;
        public string ProgramFiles => System.IO.Path.GetTempPath();
        public string LocalAppData => System.IO.Path.GetTempPath();
        public string UserHome => System.IO.Path.GetTempPath();
        public string Desktop => System.IO.Path.GetTempPath();
        public IShortcutPal Shortcuts { get; } = new NoOpShortcutPal();
        public IRegistryPal? Registry => null;
        public IDesktopEntryPal? DesktopEntries => null;
        public IFilePermissionsPal? FilePermissions => null;
        public IPathPal? Path => null;
        public IEnvironmentVariablePal? EnvironmentVariables { get; init; }
        public IFileAssociationPal? FileAssociations => null;
        public IServiceManagerPal? Services => null;
        public IProcessManagerPal Processes { get; } = new NoOpProcessManagerPal();
        public IElevationPal Elevation { get; } = new NoOpElevationPal();
    }

    private sealed class TestEnvironmentVariablePal : IEnvironmentVariablePal
    {
        private readonly Dictionary<(string Name, string Scope), EnvironmentVariableValue?> values = [];
        private readonly Dictionary<(string InstallationId, string Scope, string? UserId), string?> ownershipHashes = [];

        public string CurrentUserId { get; set; } = "installing-user";

        public EnvironmentVariableValue? Read(string name, string scope) =>
            values.GetValueOrDefault((name.ToUpperInvariant(), scope.ToUpperInvariant()));

        public void Write(string name, string scope, EnvironmentVariableValue? value) =>
            values[(name.ToUpperInvariant(), scope.ToUpperInvariant())] = value;

        public string? ReadOwnershipHash(string installationId, string scope) =>
            ownershipHashes.GetValueOrDefault((installationId, scope, scope == "user" ? CurrentUserId : null));

        public void WriteOwnershipHash(string installationId, string scope, string? hash) =>
            ownershipHashes[(installationId, scope, scope == "user" ? CurrentUserId : null)] = hash;
    }

    private sealed class NoOpShortcutPal : IShortcutPal
    {
        public void CreateFileShortcut(string targetPath, string shortcutPath, string? description, string? iconPath)
        {
        }
    }
}
