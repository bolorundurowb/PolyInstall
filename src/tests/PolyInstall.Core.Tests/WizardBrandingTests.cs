using PolyInstall.Hosting;
using PolyInstall.Manifest;

namespace PolyInstall.Core.Tests;

public class WizardBrandingTests
{
    [Fact]
    public void ResolveLogoFile_ShouldPreferConfiguredLogoPath_WhenTheFileExists()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var configured = Path.Combine(root.FullName, "custom.png");
            File.WriteAllBytes(configured, [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(root.FullName, "logo.png"), [4, 5, 6]);
            var manifest = new InstallManifest { Ui = new UiConfiguration { LogoPath = "custom.png" } };

            WizardBranding.ResolveLogoFile(manifest, root.FullName).Must().Be(configured);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ResolveLogoFile_ShouldUseWellKnownPayloadLogo_WhenLogoPathIsMissing()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var logo = Path.Combine(root.FullName, "logo.png");
            File.WriteAllBytes(logo, [1, 2, 3]);
            var manifest = new InstallManifest();

            WizardBranding.ResolveLogoFile(manifest, root.FullName).Must().Be(logo);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ResolveLogoFile_ShouldUseShortcutIcon_WhenLogoPathIsMissing()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var icon = Path.Combine(root.FullName, "app.png");
            File.WriteAllBytes(icon, [1, 2, 3]);
            var manifest = new InstallManifest
            {
                Tasks = new TasksConfiguration
                {
                    PostInstall =
                    [
                        new InstallTask
                        {
                            Action = "create_shortcut",
                            Parameters = new Dictionary<string, object?> { ["icon_path"] = "app.png" },
                        },
                    ],
                },
            };

            WizardBranding.ResolveLogoFile(manifest, root.FullName).Must().Be(icon);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ResolveLogoFile_ShouldReturnNull_WhenNoProductBrandingIsAvailable()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            WizardBranding.ResolveLogoFile(new InstallManifest(), root.FullName).Must().BeNull();
        }
        finally
        {
            root.Delete(true);
        }
    }
}
