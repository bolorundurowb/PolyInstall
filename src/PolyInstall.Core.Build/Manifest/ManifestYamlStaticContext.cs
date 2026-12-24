using PolyInstall.Manifest;
using YamlDotNet.Serialization;

namespace PolyInstall.Core.Build.Manifest;

[YamlStaticContext]
[YamlSerializable(typeof(ManifestYaml.YamlManifestDto))]
[YamlSerializable(typeof(ManifestMetadata))]
[YamlSerializable(typeof(BuildConfiguration))]
[YamlSerializable(typeof(PortableZipOptions))]
[YamlSerializable(typeof(WindowsBuildOptions))]
[YamlSerializable(typeof(LinuxBuildOptions))]
[YamlSerializable(typeof(MacOsBuildOptions))]
[YamlSerializable(typeof(SigningBuildOptions))]
[YamlSerializable(typeof(WindowsSigningOptions))]
[YamlSerializable(typeof(LinuxSigningOptions))]
[YamlSerializable(typeof(MacOsSigningOptions))]
[YamlSerializable(typeof(UiConfiguration))]
[YamlSerializable(typeof(UiAssetEntry))]
[YamlSerializable(typeof(WizardStep))]
[YamlSerializable(typeof(FilesEntry))]
[YamlSerializable(typeof(FileAssociation))]
[YamlSerializable(typeof(ServiceDefinition))]
[YamlSerializable(typeof(TasksConfiguration))]
[YamlSerializable(typeof(InstallTask))]
[YamlSerializable(typeof(FeatureDefinition))]
[YamlSerializable(typeof(PayloadFeatureIndex))]
public sealed partial class ManifestYamlStaticContext : StaticContext
{
}
