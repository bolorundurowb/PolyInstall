using System.Text;
using System.Text.Json;
using PolyInstall.Build;
using PolyInstall.Cli.Validation;
using PolyInstall.Core.Build.Globbing;
using PolyInstall.Core.Build.Manifest;
using PolyInstall.Core.Build.Validation;
using PolyInstall.Install;
using PolyInstall.Manifest;
using PolyInstall.Payload;

namespace PolyInstall.Cli.Build;

/// <summary>
/// Builds self-extracting installers by appending manifest + compressed payload to a pre-published
/// PolyInstall.Runtime stub binary. Windows installers with Add/Remove Programs registration enabled also embed
/// <c>PolyInstall.Uninstall.exe</c> under <c>.polyinstall/tools/</c> so the installer can copy it to
/// <c>Uninstall.exe</c>.
/// </summary>
public static class InstallerBuildPipeline
{
    public static Task<BuildOutputManifest> RunAsync(
        string manifestPath,
        string baseDirectory,
        string? stubsRoot,
        CancellationToken ct) => RunAsync(manifestPath, baseDirectory, stubsRoot, ct, new SigningToolRunner());

    internal static async Task<BuildOutputManifest> RunAsync(
        string manifestPath, string baseDirectory, string? stubsRoot, CancellationToken ct, ISigningProcessRunner signingRunner, Func<string, string, string, string>? createDmg = null)
    {
        var buildTempPaths = new List<string>();
        try
        {
            return await RunCoreAsync(manifestPath, baseDirectory, stubsRoot, buildTempPaths, ct, signingRunner, createDmg ?? DmgPackager.Create);
        }
        finally
        {
            foreach (var path in buildTempPaths)
                TryDelete(path);
        }
    }

    private static async Task<BuildOutputManifest> RunCoreAsync(
        string manifestPath,
        string baseDirectory,
        string? stubsRoot,
        List<string> buildTempPaths,
        CancellationToken ct,
        ISigningProcessRunner signingRunner, Func<string, string, string, string> createDmg)
    {
        baseDirectory = Path.GetFullPath(baseDirectory);
        manifestPath = Path.GetFullPath(manifestPath);
        BuildLog.Info($"Building from manifest {manifestPath}");
        BuildLog.Info($"Base directory: {baseDirectory}");
        if (!string.IsNullOrWhiteSpace(stubsRoot))
            BuildLog.VerboseLine($"Stubs directory (explicit): {Path.GetFullPath(stubsRoot)}");

        BuildLog.Info("Reading and parsing manifest…");
        var yaml = await File.ReadAllTextAsync(manifestPath, ct);
        var manifest = ManifestYaml.Parse(yaml);
        BuildLog.Info("Applying environment variable substitution…");
        manifest = EnvironmentSubstitution.ApplyToManifest(manifest);
        BuildLog.VerboseLine($"Product: {manifest.Metadata.Name} v{manifest.Metadata.Version}");

        var schemaPath = Path.Combine(AppContext.BaseDirectory, "schema", "v1.json");
        if (!File.Exists(schemaPath))
            schemaPath = Path.Combine(FindRepoSchema(), "v1.json");
        BuildLog.Info($"Validating manifest against schema ({schemaPath})…");
        var json = JsonSerializer.Serialize(manifest, InstallJsonContext.Default.InstallManifest);
        var diagnostics = ManifestJsonValidator.ValidateResult(json, schemaPath).Diagnostics
            .Concat(ManifestSemanticValidator.ValidateResult(manifest).Diagnostics);
        var prepared = ManifestDiagnosticPipeline.Prepare(diagnostics, yaml);
        var errors = prepared.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        foreach (var warning in prepared.Where(d => d.Severity == DiagnosticSeverity.Warning))
            BuildLog.Info($"warning[{warning.Code}]: {warning.Message}");
        if (errors.Count > 0)
            throw new InvalidOperationException(DiagnosticFormatter.Format(errors, manifestPath, yaml));
        BuildLog.Info("Manifest schema and semantic validation passed.");

        var portableArtifacts = new List<BuildArtifact>();
        if (manifest.Build.PortableZip is { } portable)
        {
            try
            {
                foreach (var target in manifest.Build.Targets)
                {
                    ct.ThrowIfCancellationRequested();
                    var source = Path.GetFullPath(Path.Combine(baseDirectory,
                        portable.SourceDir.Replace("{target}", target, StringComparison.Ordinal)));
                    if (!IsWithinDirectory(baseDirectory, source))
                        throw new InvalidOperationException($"Portable ZIP source path escapes the build base: {portable.SourceDir}");
                    var outputDirectory = Path.GetFullPath(Path.Combine(baseDirectory, manifest.Build.OutputDir));
                    var destination = Path.Combine(outputDirectory, ResolvePortableZipName(manifest, target));
                    await PortableZipPackager.CreateAsync(source, destination, target, ct);
                    portableArtifacts.Add(new BuildArtifact(target, RidMapping.ToDotNetRid(target),
                        "portable-zip", destination, new FileInfo(destination).Length));
                }
            }
            catch
            {
                foreach (var artifact in portableArtifacts)
                    TryDelete(artifact.Path);
                throw;
            }

            if (portable.Mode == "only")
                return new BuildOutputManifest(manifest.Metadata.Name, manifest.Metadata.Version, portableArtifacts);
        }

        if (manifest.Build.Macos?.AppBundle is { } appBundle)
        {
            ct.ThrowIfCancellationRequested();
            var target = manifest.Build.Targets.Single();
            var source = Path.GetFullPath(Path.Combine(baseDirectory, appBundle));
            if (!IsWithinDirectory(baseDirectory, source))
                throw new InvalidOperationException($"App bundle path escapes the build base: {appBundle}");
            if (!Directory.Exists(source))
                throw new DirectoryNotFoundException($"App bundle directory not found: {source}");
            var outputDirectory = Path.GetFullPath(Path.Combine(baseDirectory, manifest.Build.OutputDir));
            Directory.CreateDirectory(outputDirectory);
            var dmgPath = createDmg(source, Path.Combine(outputDirectory, ResolveOutputName(manifest, target, ".dmg")), manifest.Metadata.Name);
            if (manifest.Build.Signing?.Macos is { } signing)
                await InstallerSigner.SignMacOsDmgAsync(dmgPath, signing, ct, signingRunner);
            portableArtifacts.Add(new BuildArtifact(target, RidMapping.ToDotNetRid(target), "dmg", dmgPath, new FileInfo(dmgPath).Length));
            return new BuildOutputManifest(manifest.Metadata.Name, manifest.Metadata.Version, portableArtifacts);
        }

        BuildLog.Info("Collecting files from manifest entries…");
        var baseFiles = new List<(string EntryName, string FullPath)>();
        var featureIndex = manifest.Features is { Count: > 0 } ? new PayloadFeatureIndex() : null;
        var seenCore = new HashSet<string>(StringComparer.Ordinal);
        var seenPerFeature = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in manifest.Files)
        {
            var globs = GlobResolver.Collect(baseDirectory, entry.SourceDir, entry.Include, entry.Exclude);
            var excludeList = entry.Exclude is { } ex ? string.Join(", ", ex) : "(none)";
            var entryFeatures = entry.Features is { Count: > 0 } ? entry.Features : null;
            var featuresLabel = entryFeatures is null ? "(core)" : string.Join(",", entryFeatures);
            BuildLog.VerboseLine(
                $"  {entry.SourceDir}: {globs.Count} file(s) (include: {string.Join(", ", entry.Include)}; exclude: {excludeList}; features: {featuresLabel})");
            foreach (var g in globs)
            {
                baseFiles.Add((g.RelativePath, g.FullPath));
                if (featureIndex is null)
                    continue;
                if (entryFeatures is null)
                {
                    if (seenCore.Add(g.RelativePath))
                        featureIndex.CoreFiles.Add(g.RelativePath);
                }
                else
                {
                    foreach (var featureId in entryFeatures)
                    {
                        if (!seenPerFeature.TryGetValue(featureId, out var set))
                            seenPerFeature[featureId] = set = new HashSet<string>(StringComparer.Ordinal);
                        if (!featureIndex.FeatureFiles.TryGetValue(featureId, out var list))
                            featureIndex.FeatureFiles[featureId] = list = [];
                        if (set.Add(g.RelativePath))
                            list.Add(g.RelativePath);
                    }
                }
            }
        }

        if (baseFiles.Count == 0)
            throw new InvalidOperationException("No files matched manifest files entries; nothing to pack.");

        RasterizeSvgLogo(manifest, baseDirectory, baseFiles, featureIndex, buildTempPaths);

        if (featureIndex is not null)
        {
            featureIndex.CoreFiles.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (var list in featureIndex.FeatureFiles.Values)
                list.Sort(StringComparer.OrdinalIgnoreCase);
            manifest.FeatureIndex = featureIndex;
            BuildLog.Info(
                $"Payload feature index: {featureIndex.CoreFiles.Count} core file(s), " +
                $"{featureIndex.FeatureFiles.Count} feature group(s) " +
                $"[{string.Join(", ", featureIndex.FeatureFiles.Select(kv => $"{kv.Key}={kv.Value.Count}"))}].");
        }

        BuildLog.Info($"Collected {baseFiles.Count} file(s) for the payload.");

        var compression = PayloadArchive.ParseCompression(manifest.Build.Compression);
        BuildLog.Info($"Payload compression: {compression}");

        var outDir = Path.GetFullPath(Path.Combine(baseDirectory, manifest.Build.OutputDir));
        Directory.CreateDirectory(outDir);
        BuildLog.Info($"Output directory: {outDir}");

        var stubRoot = ResolveStubRoot(baseDirectory, stubsRoot);
        BuildLog.Info($"Stubs root: {stubRoot}");
        BuildLog.Info($"Build targets: {string.Join(", ", manifest.Build.Targets)}");

        var artifacts = portableArtifacts;

        foreach (var target in manifest.Build.Targets)
        {
            ct.ThrowIfCancellationRequested();
            BuildLog.Info($"--- Target: {target} ---");
            manifest.Build.InstallerTarget = target;
            var rid = RidMapping.ToDotNetRid(target);
            BuildLog.VerboseLine($"  .NET RID: {rid}");
            var stubPath = ResolveStubPath(manifest, stubRoot, rid);
            if (!File.Exists(stubPath))
            {
                var project = manifest.Ui.IsSilent ? "PolyInstall.Runtime.Silent" : "PolyInstall.Runtime";
                throw new FileNotFoundException(
                    $"Stub binary not found for target '{target}' (RID {rid}): {stubPath}. " +
                    $"Publish {project} for this RID into stubs/{rid}/, for example:{Environment.NewLine}" +
                    $"  dotnet publish src/{project}/{project}.csproj -c Release -r {rid} " +
                    $"--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o stubs/{rid}");
            }

            StubPublishValidator.ValidateRuntimeStub(stubPath, silent: manifest.Ui.IsSilent);
            var stubSize = new FileInfo(stubPath).Length;
            BuildLog.Info($"Using runtime stub: {stubPath} ({BuildLog.FormatBytes(stubSize)})");

            var isWinTarget = rid.StartsWith("win-", StringComparison.OrdinalIgnoreCase);
            var ext = isWinTarget ? ".exe" : "";
            var sanitizedProductName = SanitizeProductName(manifest.Metadata.Name);
            var outName = ResolveOutputName(manifest, target, ext);
            var outPath = Path.Combine(outDir, outName);
            var macOsSigning = target.StartsWith("osx-", StringComparison.OrdinalIgnoreCase)
                ? manifest.Build.Signing?.Macos
                : null;
            var manifestJson = SerializeRuntimeManifest(manifest);
            var targetFiles = new List<(string EntryName, string FullPath)>(baseFiles);
            var temporaryPaths = new List<string>();
            DirectoryInfo? signingDirectory = null;
            try
            {
                await AddTargetSpecificFilesAsync(targetFiles, manifest, stubRoot, rid, temporaryPaths, ct);
                BuildLog.Info($"Packing {targetFiles.Count} file(s) into zip payload…");
                var compressedPayloadPath = Path.Combine(Path.GetTempPath(), "polyinstall-payload-" + Guid.NewGuid().ToString("n") + ".bin");
                temporaryPaths.Add(compressedPayloadPath);
                var compressedPayloadLength = await Task.Run(
                    () => PayloadArchive.PackAndCompressToFile(targetFiles, compression, compressedPayloadPath, ct),
                    ct);
                BuildLog.Info($"Compressed payload: {BuildLog.FormatBytes(compressedPayloadLength)}");

                BuildLog.Info($"Writing installer: {outPath}");
                var writePath = outPath;
                if (macOsSigning is not null)
                {
                    signingDirectory = Directory.CreateTempSubdirectory("polyinstall-sign-");
                    writePath = Path.Combine(signingDirectory.FullName, Path.GetFileName(outPath));
                    File.Copy(stubPath, writePath);
                    await InstallerSigner.RemoveMacOsExecutableSignatureAsync(writePath, macOsSigning, ct, signingRunner);
                }

                var usesJit = false;
                await using (var payloadFs = File.OpenRead(compressedPayloadPath))
                await using (var outFs = macOsSigning is null
                                 ? File.Create(writePath)
                                 : File.Open(writePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    if (macOsSigning is null)
                    {
                        await using var stubFs = File.OpenRead(stubPath);
                        await stubFs.CopyToAsync(outFs, ct);
                    }

                    var stubLength = outFs.Length;
                    usesJit = macOsSigning is not null && MacOsMachO.UsesJit(outFs, ct);
                    outFs.Position = stubLength;
                    var mBytes = Encoding.UTF8.GetBytes(manifestJson);
                    await outFs.WriteAsync(mBytes, ct);
                    await payloadFs.CopyToAsync(outFs, ct);
                    InstallPayloadTrailer.WriteFooter(outFs, mBytes.Length, compressedPayloadLength);
                    if (macOsSigning is not null)
                        MacOsMachO.ExtendLinkEdit(outFs, stubLength);
                }

                if (macOsSigning is not null)
                {
                    BuildLog.Info("Signing macOS installer executable…");
                    await InstallerSigner.SignMacOsInstallerAsync(writePath, macOsSigning, usesJit, ct, signingRunner);
                    await InstallerSigner.VerifyMacOsExecutableAsync(writePath, macOsSigning, ct, signingRunner);
                    File.Move(writePath, outPath, overwrite: true);
                    BuildLog.Info("Signed and verified macOS installer executable.");
                }

                var totalSize = new FileInfo(outPath).Length;
                BuildLog.Info($"Built {outPath} ({BuildLog.FormatBytes(totalSize)})");

                if (isWinTarget && manifest.Build.Signing?.Windows is { } windowsSigning)
                {
                    BuildLog.Info("Signing Windows installer…");
                    await InstallerSigner.SignWindowsAsync(outPath, windowsSigning, ct);
                    BuildLog.Info("Signed Windows installer.");
                }

                var finalInstallerSize = new FileInfo(outPath).Length;
                artifacts.Add(new BuildArtifact(target, rid, "installer", outPath, finalInstallerSize));

                if (target.StartsWith("linux-", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(manifest.Build.Linux?.Package, "appimage", StringComparison.OrdinalIgnoreCase))
                {
                    BuildLog.Info("Packaging AppImage…");
                    var appImagePath = await AppImagePackager.CreateAsync(outPath, manifest, target, sanitizedProductName, outDir, baseDirectory, ct);
                    var appImageSize = new FileInfo(appImagePath).Length;
                    artifacts.Add(new BuildArtifact(target, rid, "appimage", appImagePath, appImageSize));
                }

                if (target.StartsWith("osx-", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(manifest.Build.Macos?.Package, "dmg", StringComparison.OrdinalIgnoreCase))
                {
                    var dmgOut = Path.Combine(outDir, ResolveOutputName(manifest, target, ".dmg"));
                    BuildLog.Info($"Packaging DMG: {dmgOut}");
                    var dmgPath = createDmg(outPath, dmgOut, manifest.Metadata.Name);
                    if (manifest.Build.Signing?.Macos is { } macOsDmgSigning)
                    {
                        BuildLog.Info("Signing macOS DMG…");
                        await InstallerSigner.SignMacOsDmgAsync(dmgPath, macOsDmgSigning, ct, signingRunner);
                        BuildLog.Info("Signed macOS DMG.");
                    }
                    var dmgSize = new FileInfo(dmgPath).Length;
                    artifacts.Add(new BuildArtifact(target, rid, "dmg", dmgPath, dmgSize));
                }
            }
            finally
            {
                foreach (var path in temporaryPaths)
                    TryDelete(path);
                signingDirectory?.Delete(recursive: true);
            }
        }

        BuildLog.Info("Build finished.");
        return new BuildOutputManifest(manifest.Metadata.Name, manifest.Metadata.Version, artifacts);
    }

    /// <summary>
    /// The runtime stub only decodes raster logos. When <c>ui.logo_path</c> points at an SVG, render it to PNG, add the
    /// PNG to the payload as a core file and rewrite <c>logo_path</c> to the PNG entry.
    /// </summary>
    internal static string SerializeRuntimeManifest(InstallManifest manifest)
    {
        var signing = manifest.Build.Signing;
        var portable = manifest.Build.PortableZip;
        var macos = manifest.Build.Macos;
        var appBundle = macos?.AppBundle;
        manifest.Build.Signing = null;
        manifest.Build.PortableZip = null;
        if (macos is not null)
            macos.AppBundle = null;
        try
        {
            return JsonSerializer.Serialize(manifest, InstallJsonContext.Default.InstallManifest);
        }
        finally
        {
            manifest.Build.Signing = signing;
            manifest.Build.PortableZip = portable;
            if (macos is not null)
                macos.AppBundle = appBundle;
        }
    }

    internal static void RasterizeSvgLogo(
        InstallManifest manifest,
        string baseDirectory,
        List<(string EntryName, string FullPath)> baseFiles,
        PayloadFeatureIndex? featureIndex,
        List<string> temporaryPaths)
    {
        var logoPath = manifest.Ui.LogoPath?.Trim();
        if (!LogoRasterizer.IsSvg(logoPath))
            return;

        var logoEntry = logoPath!.Replace('\\', '/').TrimStart('/');
        var pngEntry = LogoRasterizer.ToPngPath(logoEntry);

        var sourcePath = baseFiles
            .Where(f => string.Equals(f.EntryName.Replace('\\', '/'), logoEntry, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.FullPath)
            .FirstOrDefault();
        if (sourcePath is null)
        {
            var candidate = Path.GetFullPath(Path.Combine(baseDirectory, logoEntry.Replace('/', Path.DirectorySeparatorChar)));
            if (File.Exists(candidate))
                sourcePath = candidate;
        }

        if (sourcePath is null)
        {
            throw new InvalidOperationException(
                $"ui.logo_path '{logoPath}' was not found in the payload files or under '{baseDirectory}'.");
        }

        if (baseFiles.Any(f => string.Equals(f.EntryName.Replace('\\', '/'), pngEntry, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Cannot convert SVG logo '{logoPath}': payload already contains '{pngEntry}'. Rename one of them.");
        }

        BuildLog.Info($"Converting SVG logo '{logoPath}' to PNG…");
        var tempDir = Path.Combine(Path.GetTempPath(), "polyinstall-logo-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(tempDir);
        temporaryPaths.Add(tempDir);
        var pngPath = Path.Combine(tempDir, Path.GetFileName(pngEntry));
        LogoRasterizer.RasterizeToPng(sourcePath, pngPath);

        baseFiles.Add((pngEntry, pngPath));
        featureIndex?.CoreFiles.Add(pngEntry);
        manifest.Ui.LogoPath = pngEntry;
        BuildLog.VerboseLine($"  logo_path rewritten to '{pngEntry}'");
    }

    /// <summary>
    /// Resolves the stubs root: explicit <paramref name="stubsRoot"/> wins; otherwise a <c>stubs</c> directory next to
    /// the CLI (<see cref="AppContext.BaseDirectory"/>) if present (official release zips); otherwise <c>&lt;base&gt;/stubs</c>.
    /// </summary>
    private static string ResolveStubRoot(string baseDirectory, string? stubsRoot)
    {
        if (!string.IsNullOrWhiteSpace(stubsRoot))
            return Path.GetFullPath(stubsRoot);

        var cliAdjacent = Path.Combine(AppContext.BaseDirectory, "stubs");
        if (Directory.Exists(cliAdjacent))
        {
            BuildLog.VerboseLine($"Using stubs directory next to CLI: {cliAdjacent}");
            return Path.GetFullPath(cliAdjacent);
        }

        var baseStubs = Path.GetFullPath(Path.Combine(baseDirectory, "stubs"));
        BuildLog.VerboseLine($"Using stubs under base directory: {baseStubs}");
        return baseStubs;
    }

    private static string ResolveStubPath(InstallManifest manifest, string stubRoot, string dotnetRid)
    {
        if (!string.IsNullOrWhiteSpace(manifest.Build.StubPath))
        {
            var p = manifest.Build.StubPath.Replace("{rid}", dotnetRid, StringComparison.OrdinalIgnoreCase);
            var resolved = Path.GetFullPath(p);
            BuildLog.Info(
                $"Using build.stub_path override (ui.mode={manifest.Ui.Mode}): {resolved}");
            return resolved;
        }

        var isWinTarget = dotnetRid.StartsWith("win-", StringComparison.OrdinalIgnoreCase);
        var ext = isWinTarget ? ".exe" : "";
        var stubName = manifest.Ui.IsSilent ? "PolyInstall.Runtime.Silent" : "PolyInstall.Runtime";
        return Path.GetFullPath(Path.Combine(stubRoot, dotnetRid, $"{stubName}{ext}"));
    }

    private static async Task AddTargetSpecificFilesAsync(
        List<(string EntryName, string FullPath)> files,
        InstallManifest manifest,
        string stubRoot,
        string dotnetRid,
        List<string> temporaryPaths,
        CancellationToken ct)
    {
        if (!dotnetRid.StartsWith("win-", StringComparison.OrdinalIgnoreCase))
            return;
        if (!(manifest.Build.Windows?.RegisterArp ?? true))
            return;

        var uninstallStubPath = ResolveUninstallStubPath(stubRoot, dotnetRid);
        if (!File.Exists(uninstallStubPath))
        {
            throw new FileNotFoundException(
                $"Uninstall stub binary not found for RID {dotnetRid}: {uninstallStubPath}. Publish PolyInstall.Uninstall for this RID into stubs/{dotnetRid}/.");
        }

        var payloadSourcePath = uninstallStubPath;
        if (manifest.Build.Signing?.Windows is { } signing)
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "polyinstall-sign-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(tempDir);
            temporaryPaths.Add(tempDir);
            payloadSourcePath = Path.Combine(tempDir, Path.GetFileName(uninstallStubPath));
            File.Copy(uninstallStubPath, payloadSourcePath, overwrite: true);
            BuildLog.Info("Signing Windows uninstall stub before embedding…");
            await InstallerSigner.SignWindowsAsync(payloadSourcePath, signing, ct);
            BuildLog.Info("Signed Windows uninstall stub.");
        }

        var payloadEntry = $"{InstallStatePaths.PolyDirName}/{InstallStatePaths.ToolsDirName}/{InstallStatePaths.UninstallPayloadFileName}";
        if (files.Any(f => string.Equals(f.EntryName, payloadEntry, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Payload already contains reserved path '{payloadEntry}'.");

        files.Add((payloadEntry, payloadSourcePath));
        BuildLog.Info($"Added Windows uninstall stub to payload: {payloadEntry}");
        BuildLog.VerboseLine($"  Source: {payloadSourcePath}");
    }

    private static string ResolveUninstallStubPath(string stubRoot, string dotnetRid)
    {
        const string uninstallExe = "PolyInstall.Uninstall.exe";
        return Path.GetFullPath(Path.Combine(stubRoot, dotnetRid, uninstallExe));
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            else if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // best-effort cleanup
        }
    }

    private static string FindRepoSchema()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "schema", "v1.json");
            if (File.Exists(candidate))
                return Path.GetDirectoryName(candidate)!;
            dir = dir.Parent;
        }
        return Path.Combine(Directory.GetCurrentDirectory(), "schema");
    }

    private static string ResolveOutputName(InstallManifest manifest, string target, string extension)
    {
        var pattern = manifest.Build.OutputName;
        if (!string.IsNullOrWhiteSpace(pattern))
        {
            var resolved = pattern!
                .Replace("{name}", manifest.Metadata.Name, StringComparison.OrdinalIgnoreCase)
                .Replace("{version}", manifest.Metadata.Version, StringComparison.OrdinalIgnoreCase)
                .Replace("{target}", target, StringComparison.OrdinalIgnoreCase);
            var sanitized = string.Join("_", resolved.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
            if (string.IsNullOrEmpty(sanitized))
                sanitized = "setup";
            if (!sanitized.EndsWith(extension, StringComparison.OrdinalIgnoreCase) && extension.Length > 0)
                sanitized += extension;
            return sanitized;
        }

        var safeName = SanitizeProductName(manifest.Metadata.Name);
        return $"{safeName}-{target}{extension}";
    }

    private static string ResolvePortableZipName(InstallManifest manifest, string target)
    {
        if (!string.IsNullOrWhiteSpace(manifest.Build.OutputName))
        {
            var resolved = ResolveOutputName(manifest, target, "");
            if (resolved.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                resolved = resolved[..^4];
            else if (resolved.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                resolved = resolved[..^4];
            return resolved + "-portable.zip";
        }

        return SanitizeProductName($"{manifest.Metadata.Name}-{manifest.Metadata.Version}-{target}-portable") + ".zip";
    }

    private static bool IsWithinDirectory(string directory, string path)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var root = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(path);
        return full.StartsWith(root, comparison)
            || string.Equals(
                full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar),
                comparison);
    }

    private static string SanitizeProductName(string name)
    {
        var safeName = string.Join("_", name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        return string.IsNullOrEmpty(safeName) ? "setup" : safeName;
    }

}
