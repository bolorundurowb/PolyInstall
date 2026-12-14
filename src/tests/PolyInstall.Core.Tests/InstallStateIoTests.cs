using System.Text.Json;
using PolyInstall.Install;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class InstallStateIoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WriteInstallMetadata_ShouldRestorePreviousManifest_WhenWritingStateFails(bool previouslyInstalled)
    {
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var original = TestHelpers.Manifest("Example", "1.0.0", "machine");
            if (previouslyInstalled)
                InstallStateIo.WriteEmbeddedManifest(installRoot, original);
            Directory.CreateDirectory(InstallStatePaths.InstallStatePath(installRoot));
            var update = TestHelpers.Manifest("Example", "2.0.0");

            var error = Record.Exception(() => InstallStateIo.WriteInstallMetadata(installRoot, update, new InstallStateDocument()));

            (error is IOException or UnauthorizedAccessException).Must().BeTrue();
            File.Exists(InstallStatePaths.EmbeddedManifestPath(installRoot)).Must().Be(previouslyInstalled);
            if (previouslyInstalled)
            {
                var manifest = InstallStateIo.ReadEmbeddedManifest(installRoot);
                manifest.Metadata.Version.Must().Be("1.0.0");
                InstallScopeHelper.IsMachineInstall(manifest).Must().BeTrue();
            }
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void WriteState_WithSelectedFeatures_RoundTrips()
    {
        var state = new InstallStateDocument
        {
            ProductId = "{AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE}",
            DisplayName = "Test",
            DisplayVersion = "2.0",
            InstallLocation = @"C:\Apps\Test",
            InstallScope = "user",
            RegistryUninstallKeyRelative = "key",
            SelectedFeatures = ["samples", "simulator"],
        };
        var installRoot = Path.Combine(Path.GetTempPath(), "polyinstall-state-features-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(installRoot);
        try
        {
            InstallStateIo.WriteState(installRoot, state);
            var json = File.ReadAllText(InstallStatePaths.InstallStatePath(installRoot));
            json.Must().Contain("selected_features");

            var read = InstallStateIo.ReadState(installRoot);
            read.SelectedFeatures.Must().BeEquivalentTo(["samples", "simulator"]);
        }
        finally
        {
            try { Directory.Delete(installRoot, true); } catch { }
        }
    }

    [Fact]
    public void WriteState_ThenReadState_PreservesDocument()
    {
        var state = new InstallStateDocument
        {
            ProductId = "{AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE}",
            DisplayName = "Test",
            DisplayVersion = "2.0",
            Publisher = "Pub",
            InstallLocation = @"C:\Apps\Test",
            InstallScope = "user",
            RegistryUninstallKeyRelative = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE}",
        };
        var installRoot = Path.Combine(Path.GetTempPath(), "polyinstall-state-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(installRoot);
        try
        {
            InstallStateIo.WriteState(installRoot, state);
            var path = InstallStatePaths.InstallStatePath(installRoot);
            File.Exists(path).Must().BeTrue();
            var json = File.ReadAllText(path);
            json.Must().Contain("registry_uninstall_key_relative");

            var read = InstallStateIo.ReadState(installRoot);
            read.DisplayName.Must().Be("Test");
            read.InstallScope.Must().Be("user");
        }
        finally
        {
            try { Directory.Delete(installRoot, true); } catch { }
        }
    }

    [Fact]
    public void WriteEmbeddedManifest_WithJsonElementParameters_RoundTrips()
    {
        var installRoot = Path.Combine(Path.GetTempPath(), "polyinstall-manifest-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(installRoot);
        try
        {
            var manifest = new InstallManifest
            {
                Metadata = new ManifestMetadata { Name = "Test", Version = "1.0.0" },
                Build = new BuildConfiguration { Targets = ["windows-x64"] },
                Tasks = new TasksConfiguration
                {
                    PostInstall =
                    [
                        new InstallTask
                        {
                            Action = "create_shortcut",
                            Parameters = new Dictionary<string, object?>
                            {
                                ["target_path"] = "app.exe",
                                ["name"] = "app",
                                ["location"] = "desktop",
                            },
                        },
                    ],
                },
            };

            InstallStateIo.WriteEmbeddedManifest(installRoot, manifest);
            var read = InstallStateIo.ReadEmbeddedManifest(installRoot);

            read.Metadata.Name.Must().Be("Test");
            read.Tasks.Must().NotBeNull();
            var postInstall = read.Tasks!.PostInstall!;
            postInstall.Must().HaveCount(1);
            var task = postInstall[0];
            task.Action.Must().Be("create_shortcut");
            task.Parameters.Must().NotBeNull();
            task.Parameters!.Must().ContainKey("target_path");
        }
        finally
        {
            try { Directory.Delete(installRoot, true); } catch { }
        }
    }

    [Fact]
    public void WriteEmbeddedManifest_WithJsonElementParameters_SerializesCorrectly()
    {
        var installRoot = Path.Combine(Path.GetTempPath(), "polyinstall-manifest-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(installRoot);
        try
        {
            var manifest = new InstallManifest
            {
                Metadata = new ManifestMetadata { Name = "Test", Version = "1.0.0" },
                Build = new BuildConfiguration { Targets = ["windows-x64"] },
                Tasks = new TasksConfiguration
                {
                    PostInstall =
                    [
                        new InstallTask
                        {
                            Action = "create_shortcut",
                            Parameters = new Dictionary<string, object?>
                            {
                                ["target_path"] = "app.exe",
                                ["name"] = "app",
                                ["location"] = "desktop",
                            },
                        },
                    ],
                },
            };

            InstallStateIo.WriteEmbeddedManifest(installRoot, manifest);
            var path = InstallStatePaths.EmbeddedManifestPath(installRoot);
            var json = File.ReadAllText(path);

            json.Must().Contain("\"action\": \"create_shortcut\"");
            json.Must().Contain("\"target_path\"");
            json.Must().Contain("\"name\"");
            json.Must().Contain("\"location\"");
        }
        finally
        {
            try { Directory.Delete(installRoot, true); } catch { }
        }
    }

    [Fact]
    public void WriteEmbeddedManifest_ShouldPreserveNestedTaskParameters_WhenDeserializedFromJson()
    {
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            const string manifestJson = """
                {
                  "metadata": { "name": "NestedApp", "version": "1.2.3" },
                  "build": { "targets": ["windows-x64"] },
                  "tasks": {
                    "post_install": [
                      {
                        "action": "run_command",
                        "parameters": {
                          "command": "tool.exe",
                          "args": ["--flag", "value", 42, true, null],
                          "env": {
                            "MODE": "production",
                            "NESTED": { "depth": 2, "items": ["a", "b"] }
                          },
                          "optional": null
                        }
                      }
                    ]
                  }
                }
                """;

            var manifest = JsonSerializer.Deserialize(manifestJson, InstallJsonContext.Default.InstallManifest);
            Xunit.Assert.NotNull(manifest);

            InstallStateIo.WriteEmbeddedManifest(installRoot, manifest);
            var read = InstallStateIo.ReadEmbeddedManifest(installRoot);

            Xunit.Assert.NotNull(read.Tasks?.PostInstall);
            var task = read.Tasks.PostInstall[0];
            task.Action.Must().Be("run_command");
            Xunit.Assert.NotNull(task.Parameters);

            var args = (JsonElement)task.Parameters["args"]!;
            args.ValueKind.Must().Be(JsonValueKind.Array);
            args.GetArrayLength().Must().Be(5);
            args[0].GetString().Must().Be("--flag");
            args[2].GetInt32().Must().Be(42);
            args[3].GetBoolean().Must().BeTrue();
            args[4].ValueKind.Must().Be(JsonValueKind.Null);

            var env = (JsonElement)task.Parameters["env"]!;
            env.GetProperty("MODE").GetString().Must().Be("production");
            var nested = env.GetProperty("NESTED");
            nested.GetProperty("depth").GetInt32().Must().Be(2);
            nested.GetProperty("items")[1].GetString().Must().Be("b");
            task.Parameters["optional"].Must().BeNull();
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }

    [Fact]
    public void ReadState_ShouldPreserveExistingInstallStateDocument_WhenDeserializedFromDisk()
    {
        var installRoot = TestHelpers.NewTempDir();
        try
        {
            var statePath = InstallStatePaths.InstallStatePath(installRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
            File.WriteAllText(statePath, """
                {
                  "product_id": "{11111111-2222-3333-4444-555555555555}",
                  "display_name": "ExistingApp",
                  "display_version": "1.0.0",
                  "install_location": "{AppDir}",
                  "install_scope": "user",
                  "selected_features": ["core", "cli"],
                  "payload_files": ["app.exe", "config/default.json"],
                  "registered_services": [
                    { "name": "existing-svc", "scope": "user" }
                  ],
                  "environment_variables": [
                    { "name": "EXISTING_HOME", "scope": "user", "previous_value": null }
                  ]
                }
                """);

            var state = InstallStateIo.ReadState(installRoot);
            state.DisplayName.Must().Be("ExistingApp");
            state.SelectedFeatures.Must().BeEquivalentTo(["core", "cli"]);
            state.PayloadFiles.Must().BeEquivalentTo(["app.exe", "config/default.json"]);
            var services = state.RegisteredServices;
            Xunit.Assert.NotNull(services);
            services.Must().HaveCount(1);
            services[0].Name.Must().Be("existing-svc");

            var envVars = state.EnvironmentVariables;
            Xunit.Assert.NotNull(envVars);
            envVars.Must().HaveCount(1);
            envVars[0].Name.Must().Be("EXISTING_HOME");

            InstallStateIo.WriteState(installRoot, state);
            var roundTripped = InstallStateIo.ReadState(installRoot);
            roundTripped.DisplayVersion.Must().Be("1.0.0");
            Xunit.Assert.NotNull(roundTripped.RegisteredServices);
            roundTripped.RegisteredServices[0].Name.Must().Be("existing-svc");
        }
        finally
        {
            TestHelpers.TryDeleteDirectory(installRoot);
        }
    }
}
