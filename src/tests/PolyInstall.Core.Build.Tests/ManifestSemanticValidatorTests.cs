using PolyInstall.Core.Build.Validation;
using PolyInstall.Manifest;
using Assert = Xunit.Assert;

namespace PolyInstall.Core.Build.Tests;

public class ManifestSemanticValidatorTests
{
    [Theory]
    [InlineData("pre_install", "clang", null, "Install Clang.", null, null)]
    [InlineData("pre_install", null, "{AppDir}/tool", "Install the tool.", "abort", null)]
    [InlineData("post_install", null, "/usr/bin/clang", "Install Clang.", "warn", null)]
    [InlineData("pre_install", "clang --version", null, "Install Clang.", null, "PI210")]
    [InlineData("pre_install", "clang", "/usr/bin/clang", "Install Clang.", null, "PI210")]
    [InlineData("pre_install", null, "{AppDir}/../tool", "Install Clang.", null, "PI210")]
    [InlineData("pre_install", "clang", null, "", null, "PI211")]
    [InlineData("post_install", "clang", null, "Install Clang.", "abort", "PI212")]
    [InlineData("pre_uninstall", "clang", null, "Install Clang.", null, "PI204")]
    [InlineData("pre_install", null, null, "Install Clang.", null, "PI210")]
    [InlineData("pre_install", "", null, "Install Clang.", null, "PI210")]
    [InlineData("pre_install", "..", null, "Install Clang.", null, "PI210")]
    [InlineData("pre_install", null, "", "Install Clang.", null, "PI210")]
    [InlineData("pre_install", null, "bin/clang", "Install Clang.", null, "PI210")]
    [InlineData("pre_install", null, "{UserHome}\\bin\\clang", "Install Clang.", null, null)]
    [InlineData("pre_install", null, "C:\\LLVM\\bin\\clang.exe", "Install Clang.", null, null)]
    [InlineData("pre_install", null, "\\\\server\\tools\\clang.exe", "Install Clang.", null, null)]
    [InlineData("pre_install", "clang", null, "First line\nSecond line", null, "PI211")]
    [InlineData("pre_install", "clang", null, "Install Clang.", "ignore", "PI212")]
    public void ValidateResult_ShouldValidatePrerequisite_WhenManifestDeclaresCheck(
        string phase, string? command, string? path, string message, string? onFailure, string? diagnostic)
    {
        var manifest = CreateBaseManifest("user");
        var parameters = new Dictionary<string, object?> { ["message"] = message };
        if (command is not null)
            parameters.Add("command", command);
        if (path is not null)
            parameters.Add("path", path);
        if (onFailure is not null)
            parameters.Add("on_failure", onFailure);
        var task = new InstallTask { Action = "check_prerequisite", Parameters = parameters };
        manifest.Tasks = phase switch
        {
            "pre_install" => new TasksConfiguration { PreInstall = [task] },
            "post_install" => new TasksConfiguration { PostInstall = [task] },
            _ => new TasksConfiguration { PreUninstall = [task] },
        };

        var result = ManifestSemanticValidator.ValidateResult(EnvironmentSubstitution.ApplyToManifest(manifest));
        result.Diagnostics.Select(entry => entry.Code).Must().BeEquivalentTo(diagnostic is null ? [] : [diagnostic]);
    }

    [Theory]
    [InlineData("os.isWindows", "SAMPLE_HOME", "{AppDir}", null, "user", false, null)]
    [InlineData("os.is_windows", "SAMPLE_HOME", "", "machine", "machine", false, null)]
    [InlineData(null, "SAMPLE_HOME", "{AppDir}", null, "user", false, null)]
    [InlineData("os.isUnix", "SAMPLE_HOME", "{AppDir}", null, "user", false, null)]
    [InlineData("os.isMacOS", "SAMPLE_HOME", "{AppDir}", "user", "user", false, null)]
    [InlineData("os.is_linux", "SAMPLE_HOME", "{AppDir}", "machine", "machine", false, null)]
    [InlineData("os.isMacOS", "SAMPLE_HOME", "{AppDir}", "machine", "machine", false, "PI205")]
    [InlineData(null, "SAMPLE_HOME", "{AppDir}", "machine", "machine", false, "PI205")]
    [InlineData("os.isLinux", "sample-home", "{AppDir}", null, "user", false, "PI206")]
    [InlineData("os.isLinux", "SAMPLE_HOME", "first\nsecond", null, "user", false, "PI207")]
    [InlineData("os.isWindows", "Path", "{AppDir}", null, "user", false, "PI206")]
    [InlineData("os.isWindows", "INVALID=NAME", "{AppDir}", null, "user", false, "PI206")]
    [InlineData("os.isWindows", "SAMPLE_HOME", null, null, "user", false, "PI207")]
    [InlineData("os.isWindows", "SAMPLE_HOME", "{AppDir}", "system", "user", false, "PI208")]
    [InlineData("os.isWindows", "SAMPLE_HOME", "{AppDir}", "machine", "user", false, "PI209")]
    [InlineData("os.isWindows", "SAMPLE_HOME", "{AppDir}", "user", "user", true, "PI204")]
    public void ValidateResult_ShouldValidateEnvironmentVariableTask_WhenManifestDeclaresAction(
        string? require, string name, string? value, string? scope, string installScope, bool uninstall, string? diagnostic)
    {
        var manifest = CreateBaseManifest(installScope);
        var task = new InstallTask
        {
            Action = "set_environment_variable",
            Require = require,
            Parameters = new Dictionary<string, object?> { ["name"] = name, ["value"] = value, ["scope"] = scope },
        };
        manifest.Tasks = uninstall
            ? new TasksConfiguration { PreUninstall = [task] }
            : new TasksConfiguration { PostInstall = [task] };

        foreach (var input in new[] { manifest, EnvironmentSubstitution.ApplyToManifest(manifest) })
        {
            var result = ManifestSemanticValidator.ValidateResult(input);
            result.IsValid.Must().Be(diagnostic is null);
            result.Diagnostics.Select(d => d.Code).Must().BeEquivalentTo(diagnostic is null ? [] : [diagnostic]);
        }
    }

    [Fact]
    public void Validate_UserScopeWithHklmRegistry_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "write_registry",
                    Require = "os.isWindows",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["key_path"] = @"HKLM\Software\MyApp",
                        ["value_name"] = "",
                        ["value"] = "test",
                        ["value_kind"] = "string",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("HKLM");
        ex.Message.Must().Contain("install_scope is 'user'");
    }

    [Fact]
    public void Validate_UserScopeWithHkcuRegistry_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "write_registry",
                    Require = "os.isWindows",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["key_path"] = @"HKCU\Software\MyApp",
                        ["value_name"] = "",
                        ["value"] = "test",
                        ["value_kind"] = "string",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_RegistryWithUnsupportedRoot_Throws()
    {
        var manifest = CreateBaseManifest("machine");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "write_registry",
                    Require = "os.isWindows",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["key_path"] = @"HKCR\.myext",
                        ["value"] = "test",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("unsupported registry root");
    }

    [Fact]
    public void Validate_RegistryWithInvalidKeyPath_Throws()
    {
        var manifest = CreateBaseManifest("machine");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "write_registry",
                    Require = "os.isWindows",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["key_path"] = "SoftwareMyApp",
                        ["value"] = "test",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("ROOT\\SubKey");
    }

    [Fact]
    public void Validate_RegistryWithoutOsPredicate_Throws()
    {
        var manifest = CreateBaseManifest("machine");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "write_registry",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["key_path"] = @"HKCU\Software\MyApp",
                        ["value"] = "test",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("Windows-only");
        ex.Message.Must().Contain("require");
    }

    [Fact]
    public void Validate_ShortcutWithOldShortcutPath_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "create_shortcut",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["target_path"] = "app.exe",
                        ["shortcut_path"] = "{Desktop}/app.lnk",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("no longer accepts 'shortcut_path'");
    }

    [Fact]
    public void Validate_ShortcutMissingName_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "create_shortcut",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["target_path"] = "app.exe",
                        ["location"] = "desktop",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("requires parameter 'name'");
    }

    [Fact]
    public void Validate_ShortcutMissingLocation_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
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
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("requires parameter 'location'");
    }

    [Fact]
    public void Validate_ShortcutInvalidLocation_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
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
                        ["location"] = "taskbar",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("'location' must be 'start_menu' or 'desktop'");
    }

    [Fact]
    public void Validate_ShortcutWithSubfolderTraversal_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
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
                        ["location"] = "start_menu",
                        ["subfolder"] = "../..",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("subfolder' must be a simple relative name");
    }

    [Fact]
    public void Validate_ShortcutStartMenu_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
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
                        ["location"] = "start_menu",
                        ["subfolder"] = "MyVendor",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_ShortcutDesktop_Passes()
    {
        var manifest = CreateBaseManifest("machine");
        manifest.Tasks = new TasksConfiguration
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
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_ShortcutMissingTargetPath_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "create_shortcut",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["name"] = "app",
                        ["location"] = "desktop",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("requires parameter 'target_path'");
    }

    [Fact]
    public void Validate_NoTasks_Passes()
    {
        var manifest = CreateBaseManifest("user");
        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_EmptyFiles_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Files = [];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("files must contain at least one entry");
    }

    [Fact]
    public void Validate_EmptyTargets_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = [];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.targets must contain at least one target");
    }

    [Fact]
    public void Validate_UnknownTargetToken_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["win64"];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("unknown token 'win64'");
    }

    [Fact]
    public void Validate_InvalidCompression_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Compression = "zip";

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.compression must be 'brotli' or 'gzip'");
    }

    [Fact]
    public void Validate_OmittedSigning_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing.Must().BeNull();

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_WindowsSigningWithCertificatePath_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions
            {
                CertificatePath = "certs/app.pfx",
                CertificatePasswordEnv = "WINDOWS_CERT_PASSWORD",
            },
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_WindowsSigningWithoutIdentity_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions(),
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.signing.windows requires one signing identity source");
    }

    [Fact]
    public void Validate_WindowsSigningWithPlaintextPassword_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions
            {
                CertificatePath = "certs/app.pfx",
                CertificatePassword = "secret",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("plaintext secret");
        ex.Message.Must().Contain("certificate_password_env");
    }

    [Fact]
    public void Validate_WindowsSigningWithMultipleIdentitySources_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions
            {
                CertificatePath = "certs/app.pfx",
                CertificateThumbprint = "abcdef",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("must specify only one signing identity source");
    }

    [Fact]
    public void Validate_WindowsSigningWithoutWindowsTarget_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions
            {
                CertificateSubject = "Example Corp",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.signing.windows is configured");
        ex.Message.Must().Contain("does not contain a Windows target");
    }

    [Fact]
    public void Validate_WindowsSigningWithInvalidStoreLocationAndDigest_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Windows = new WindowsSigningOptions
            {
                CertificateThumbprint = "abcdef",
                StoreLocation = "machine",
                FileDigestAlgorithm = "md5",
                TimestampDigestAlgorithm = "md5",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("store_location must be 'current_user' or 'local_machine'");
        ex.Message.Must().Contain("file_digest_algorithm");
        ex.Message.Must().Contain("timestamp_digest_algorithm");
    }

    [Fact]
    public void Validate_LinuxSigningWhenConfigured_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["linux-x64"];
        manifest.Build.Signing = new SigningBuildOptions
        {
            Linux = new LinuxSigningOptions(),
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.signing.linux is not supported");
    }

    [Fact]
    public void Validate_MacOsSigningWithIdentityAndDmgNotarization_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.Build.Macos = new MacOsBuildOptions { Package = "dmg" };
        manifest.Build.Signing = new SigningBuildOptions
        {
            Macos = new MacOsSigningOptions
            {
                Identity = "Developer ID Application: Example",
                NotarizationProfile = "polyinstall-notary",
            },
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_MacOsSigningWithoutIdentity_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.Build.Signing = new SigningBuildOptions
        {
            Macos = new MacOsSigningOptions(),
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.signing.macos.identity is required");
    }

    [Fact]
    public void ValidateResult_ShouldAcceptPortableZip_WhenSourceDirIsRelative()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.PortableZip = new PortableZipOptions { SourceDir = "publish/{target}", Mode = "alongside" };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeTrue();
    }

    [Theory]
    [InlineData("zip", "publish", "PI115")]
    [InlineData("alongside", "../publish", "PI116")]
    [InlineData("only", "/tmp/publish", "PI116")]
    [InlineData("only", "", "PI116")]
    public void ValidateResult_ShouldEmitPortableZipDiagnostic_WhenConfigurationIsInvalid(
        string mode, string sourceDir, string code)
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.PortableZip = new PortableZipOptions { SourceDir = sourceDir, Mode = mode };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.Diagnostics.Any(d => d.Code == code).Must().BeTrue();
    }

    [Fact]
    public void ValidateResult_ShouldEmitPI117_WhenMultiplePortableZipTargetsOmitTargetPlaceholder()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["windows-x64", "linux-x64"];
        manifest.Build.PortableZip = new PortableZipOptions { SourceDir = "publish", Mode = "alongside" };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.Diagnostics.Any(d => d.Code == "PI117").Must().BeTrue();
    }

    [Fact]
    public void ValidateResult_ShouldAllowEmptyFiles_WhenPortableZipModeIsOnly()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Files = [];
        manifest.Build.PortableZip = new PortableZipOptions { SourceDir = "publish", Mode = "only" };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeTrue();
    }

    [Fact]
    public void Validate_MacOsSigningWithoutMacOsTarget_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Signing = new SigningBuildOptions
        {
            Macos = new MacOsSigningOptions
            {
                Identity = "Developer ID Application: Example",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("build.signing.macos is configured");
        ex.Message.Must().Contain("does not contain a macOS target");
    }

    [Fact]
    public void ValidateResult_ShouldAcceptDirectAppBundle_WhenDmgAndSingleMacOsTargetAreSet()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.Build.Macos = new MacOsBuildOptions { Package = "dmg", AppBundle = "Release/MyApp.app" };
        manifest.Files = [];

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeTrue();
    }

    [Theory]
    [InlineData("Release/MyApp.app", "none", "osx-arm64")]
    [InlineData("../MyApp.app", "dmg", "osx-arm64")]
    [InlineData("/tmp/MyApp.app", "dmg", "osx-arm64")]
    [InlineData("Release/MyApp", "dmg", "osx-arm64")]
    [InlineData("Release/MyApp.app", "dmg", "windows-x64")]
    public void ValidateResult_ShouldEmitPI114_WhenDirectAppBundleIsInvalid(
        string appBundle, string package, string target)
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = [target];
        manifest.Build.Macos = new MacOsBuildOptions { Package = package, AppBundle = appBundle };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.Diagnostics.Any(d => d.Code == "PI114").Must().BeTrue();
    }

    [Fact]
    public void ValidateResult_ShouldEmitPI114_WhenDirectAppBundleHasMultipleTargets()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64", "osx-x64"];
        manifest.Build.Macos = new MacOsBuildOptions { Package = "dmg", AppBundle = "Release/MyApp.app" };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.Diagnostics.Any(d => d.Code == "PI114").Must().BeTrue();
    }

    [Fact]
    public void Validate_MacOsNotarizationWithoutDmgPackage_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.Build.Signing = new SigningBuildOptions
        {
            Macos = new MacOsSigningOptions
            {
                Identity = "Developer ID Application: Example",
                NotarizationProfile = "polyinstall-notary",
            },
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("notarization_profile requires build.macos.package: dmg");
    }

    [Fact]
    public void Validate_FilesAbsoluteSourceDir_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Files =
        [
            new FilesEntry { SourceDir = Path.GetTempPath(), Include = ["*.txt"] },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("files[0].source_dir must be a relative path");
    }

    [Fact]
    public void Validate_FilesSourceDirWithTraversal_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Files =
        [
            new FilesEntry { SourceDir = "../..", Include = ["*.txt"] },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("files[0].source_dir must not contain '..'");
    }

    [Fact]
    public void Validate_WizardProgressWithoutDestination_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.WizardSteps =
        [
            new WizardStep { Type = "welcome" },
            new WizardStep { Type = "progress" },
            new WizardStep { Type = "finish" },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("'progress' step but no 'destination' step");
    }

    [Fact]
    public void Validate_WizardDestinationAfterProgress_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.WizardSteps =
        [
            new WizardStep { Type = "welcome" },
            new WizardStep { Type = "progress" },
            new WizardStep { Type = "destination" },
            new WizardStep { Type = "finish" },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("'destination' after 'progress'");
    }

    [Fact]
    public void Validate_WizardDestinationBeforeProgress_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.WizardSteps =
        [
            new WizardStep { Type = "welcome" },
            new WizardStep { Type = "destination" },
            new WizardStep { Type = "progress" },
            new WizardStep { Type = "finish" },
        ];

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_ShouldThrow_WhenUiModeIsUnknown()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.Mode = "headless";

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("ui.mode");
        ex.Message.Must().Contain("headless");
    }

    [Fact]
    public void ValidateResult_ShouldEmitPI144_WhenUiModeIsUnknown()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.Mode = "headless";
        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeFalse();
        result.Diagnostics.Any(d => d.Code == "PI144").Must().BeTrue();
    }

    [Fact]
    public void ValidateResult_ShouldEmitPI145Warning_WhenSilentModeHasEulaStep()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.Mode = "silent";
        manifest.Ui.WizardSteps =
        [
            new WizardStep { Type = "eula", Source = "eula.txt" },
            new WizardStep { Type = "destination" },
            new WizardStep { Type = "progress" },
        ];

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeTrue();
        result.Diagnostics.Must().HaveCount(1);
        result.Diagnostics[0].Code.Must().Be("PI145");
        result.Diagnostics[0].Severity.Must().Be(DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Validate_ShouldPass_WhenUiModeIsSilent()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Ui.Mode = "silent";
        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_DesktopEntryWithoutOsPredicate_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "create_desktop_entry",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["file_name"] = "app.desktop",
                        ["name"] = "App",
                        ["exec"] = "app",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("Linux-only");
    }

    [Fact]
    public void Validate_SetPermissionsWithoutOsPredicate_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "set_permissions",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["path"] = "app",
                        ["mode"] = 755,
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("Linux/macOS-only");
    }

    [Fact]
    public void Validate_SetPermissionsWithOctalMode_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "set_permissions",
                    Require = "os.isUnix",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["path"] = "{AppDir}/app",
                        ["mode"] = "0755",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_SetPermissionsWithDecimalDigit_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "set_permissions",
                    Require = "os.isUnix",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["path"] = "{AppDir}/app",
                        ["mode"] = 759,
                    },
                },
            ],
        };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeFalse();
        result.Diagnostics.Select(d => d.Code).Must().Contain("PI203");
    }

    [Fact]
    public void Validate_InstallOnlyActionInUninstallPhase_ReportsPi204()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PreUninstall =
            [
                new InstallTask
                {
                    Action = "create_shortcut",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["target_path"] = "{AppDir}/app",
                        ["name"] = "App",
                        ["location"] = "desktop",
                    },
                },
            ],
        };

        var result = ManifestSemanticValidator.ValidateResult(manifest);
        result.IsValid.Must().BeFalse();
        result.Diagnostics.Must().HaveCount(1);
        result.Diagnostics[0].Code.Must().Be("PI204");
    }

    [Fact]
    public void Validate_FileAssociationInUninstallPhase_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostUninstall =
            [
                new InstallTask
                {
                    Action = "file_association",
                    Require = "os.isWindows",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["extension"] = ".app",
                        ["description"] = "App file",
                        ["command"] = "\"{AppDir}\\app.exe\" \"%1\"",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_AddToPathUserScope_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "add_to_path",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["scope"] = "user",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_AddToPathMachineScopeWithMachineInstall_Passes()
    {
        var manifest = CreateBaseManifest("machine");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "add_to_path",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["scope"] = "machine",
                    },
                },
            ],
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_AddToPathMachineScopeWithUserInstall_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "add_to_path",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["scope"] = "machine",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("add_to_path");
        ex.Message.Must().Contain("machine");
        ex.Message.Must().Contain("install_scope");
    }

    [Fact]
    public void Validate_AddToPathInvalidScope_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall =
            [
                new InstallTask
                {
                    Action = "add_to_path",
                    Parameters = new Dictionary<string, object?>
                    {
                        ["scope"] = "global",
                    },
                },
            ],
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("'scope' must be 'user' or 'machine'");
    }

    [Fact]
    public void Validate_FileAssociationWithoutOsPredicate_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", ".oef" },
                        { "description", "OEF File" },
                        { "command", "\"app.exe\" \"%1\"" }
                    }
                }
            ]
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("requires an OS predicate");
    }

    [Fact]
    public void Validate_FileAssociationMissingParameters_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_windows",
                    Parameters = []
                }
            ]
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("requires parameter 'extension'");
    }

    [Fact]
    public void Validate_FileAssociationInvalidExtension_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_windows",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", "oef" },
                        { "description", "OEF File" },
                        { "command", "\"app.exe\" \"%1\"" }
                    }
                }
            ]
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("must start with a dot");
    }

    [Fact]
    public void Validate_FileAssociationValid_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_windows",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", ".oef" },
                        { "description", "OEF File" },
                        { "command", "\"app.exe\" \"%1\"" }
                    }
                }
            ]
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_FileAssociationLinux_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_linux",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", ".oef" },
                        { "description", "OEF File" },
                        { "command", "app %1" }
                    }
                }
            ]
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_FileAssociationMacOSWithoutBundlePath_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_macos",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", ".oef" },
                        { "description", "OEF File" },
                        { "command", "open %1" }
                    }
                }
            ]
        };

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("bundle_path");
    }

    [Fact]
    public void Validate_FileAssociationMacOSWithBundlePath_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Tasks = new TasksConfiguration
        {
            PostInstall = [
                new()
                {
                    Action = "file_association",
                    Require = "os.is_macos",
                    Parameters = new Dictionary<string, object?>
                    {
                        { "extension", ".oef" },
                        { "description", "OEF File" },
                        { "command", "open %1" },
                        { "bundle_path", "/Applications/MyApp.app" }
                    }
                }
            ]
        };

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_ServiceWithoutOsPredicate_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Services =
        [
            new ServiceDefinition
            {
                Name = "com.example.app",
                Executable = "{AppDir}/app",
                Scope = "user",
            },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("services require an OS predicate");
    }

    [Fact]
    public void Validate_WindowsUserService_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Services =
        [
            new ServiceDefinition
            {
                Name = "ExampleService",
                Require = "os.isWindows",
                Executable = "{AppDir}\\app.exe",
                Scope = "user",
            },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("Windows services support only scope 'system'");
    }

    [Fact]
    public void Validate_MacOsServiceWithUnsupportedRestart_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Services =
        [
            new ServiceDefinition
            {
                Name = "com.example.app",
                Require = "os.isMacOS",
                Executable = "{AppDir}/app",
                Scope = "user",
                Restart = "on-success",
            },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("cannot be mapped to launchd");
    }

    [Fact]
    public void Validate_LinuxUserService_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Services =
        [
            new ServiceDefinition
            {
                Name = "com.example.app",
                Require = "os.isLinux",
                Executable = "{AppDir}/app",
                Scope = "user",
                Restart = "on-failure",
            },
        ];

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_MacOsUserService_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Services =
        [
            new ServiceDefinition
            {
                Name = "com.example.app",
                Require = "os.isMacOS",
                Executable = "{AppDir}/app",
                Scope = "user",
                Restart = "always",
            },
        ];

        ManifestSemanticValidator.Validate(manifest);
    }

    [Fact]
    public void Validate_EmptyMetadata_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Metadata.Name = "";
        manifest.Metadata.Version = "";

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("metadata.name");
        ex.Message.Must().Contain("metadata.version");
    }

    [Fact]
    public void Validate_TopLevelFileAssociationWithoutDotExtension_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.FileAssociations =
        [
            new FileAssociation
            {
                Extension = "oef",
                Description = "OEF File",
                Command = "\"app.exe\" \"%1\"",
            },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("file_associations[0].extension");
        ex.Message.Must().Contain("must start with a dot");
    }

    [Fact]
    public void Validate_TopLevelMacOsFileAssociationWithoutBundlePath_Throws()
    {
        var manifest = CreateBaseManifest("user");
        manifest.Build.Targets = ["osx-arm64"];
        manifest.FileAssociations =
        [
            new FileAssociation
            {
                Extension = ".oef",
                Description = "OEF File",
                Command = "open %1",
            },
        ];

        var ex = Assert.Throws<InvalidOperationException>(() => ManifestSemanticValidator.Validate(manifest));
        ex.Message.Must().Contain("file_associations[0].bundle_path");
    }

    [Fact]
    public void Validate_TopLevelFileAssociationValid_Passes()
    {
        var manifest = CreateBaseManifest("user");
        manifest.FileAssociations =
        [
            new FileAssociation
            {
                Extension = ".oef",
                Description = "OEF File",
                Command = "\"app.exe\" \"%1\"",
            },
        ];

        ManifestSemanticValidator.Validate(manifest);
    }

    private static InstallManifest CreateBaseManifest(string installScope)
    {
        return new InstallManifest
        {
            Metadata = new ManifestMetadata { Name = "Test", Version = "1.0.0" },
            Build = new BuildConfiguration
            {
                Targets = ["windows-x64"],
                Windows = new WindowsBuildOptions { InstallScope = installScope },
            },
            Ui = new UiConfiguration { WizardSteps = [] },
            Files = [new FilesEntry { SourceDir = ".", Include = ["*.txt"] }],
        };
    }
}
