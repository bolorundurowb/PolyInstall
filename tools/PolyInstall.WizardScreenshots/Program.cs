using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PolyInstall.Core.Build.Manifest;
using PolyInstall.Hosting;
using PolyInstall.Manifest;
using PolyInstall.Pal;
using PolyInstall.UI;

namespace PolyInstall.WizardScreenshots;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var options = ScreenshotOptions.Parse(args);
        Directory.CreateDirectory(options.OutputDirectory);

        var extractRoot = PrepareExtractRoot(options);
        var installDirectory = Path.Combine(Path.GetTempPath(), "SampleApp-screenshot");
        try
        {
            var manifest = LoadManifest(options, extractRoot);
            InstallBootstrap.Init(manifest, extractRoot, new DefaultPolyInstallPal());

            BuildAvaloniaApp().SetupWithoutStarting();
            ApplyTheme(manifest.Ui.Theme);

            CaptureWizard(options, installDirectory);
            return 0;
        }
        finally
        {
            TryDelete(extractRoot);
            TryDelete(installDirectory);
        }
    }

    private static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static void ApplyTheme(string theme)
    {
        Application.Current!.RequestedThemeVariant = theme.Trim().ToLowerInvariant() switch
        {
            "dark" => Avalonia.Styling.ThemeVariant.Dark,
            "system" => Avalonia.Styling.ThemeVariant.Default,
            _ => Avalonia.Styling.ThemeVariant.Light,
        };
    }

    private static InstallManifest LoadManifest(ScreenshotOptions options, string extractRoot)
    {
        var yaml = File.ReadAllText(options.ManifestPath);
        var manifest = ManifestYaml.Parse(yaml);
        manifest.Build.Windows ??= new WindowsBuildOptions();
        manifest.Build.Windows.RegisterArp = false;
        manifest.Ui.Theme = options.Theme;

        if (options.IncludeEula)
        {
            var licencePath = Path.Combine(extractRoot, "licence.txt");
            File.WriteAllText(
                licencePath,
                "SampleApp licence\n\n"
                + "Permission is granted to install and use SampleApp.\n"
                + "This last line must remain fully visible in the licence view.\n");
            var steps = manifest.Ui.WizardSteps.Count > 0
                ? [..manifest.Ui.WizardSteps]
                : DefaultSteps();
            steps.Insert(1, new WizardStep { Type = "eula", Title = "Licence", Source = "licence.txt" });
            manifest.Ui.WizardSteps = steps;
        }

        if (!string.IsNullOrWhiteSpace(options.LogoPath))
            manifest.Ui.LogoPath = options.LogoPath;

        return manifest;
    }

    private static List<WizardStep> DefaultSteps() =>
    [
        new() { Type = "welcome", Title = "Welcome" },
        new() { Type = "destination", Title = "Install location" },
        new() { Type = "progress", Title = "Installing" },
        new() { Type = "finish", Title = "Complete" },
    ];

    private static string PrepareExtractRoot(ScreenshotOptions options)
    {
        var extractRoot = Path.Combine(Path.GetTempPath(), "polyinstall-screenshot-payload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extractRoot);
        CopyDirectory(options.PayloadDirectory, extractRoot);
        if (!string.IsNullOrWhiteSpace(options.LogoPath))
        {
            var source = Path.IsPathRooted(options.LogoPath)
                ? options.LogoPath
                : Path.Combine(options.BaseDirectory, options.LogoPath);
            if (File.Exists(source))
            {
                var destination = Path.Combine(extractRoot, options.LogoPath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(source, destination, overwrite: true);
            }
        }

        return extractRoot;
    }

    private static void CaptureWizard(ScreenshotOptions options, string installDirectory)
    {
        var window = new MainWindow
        {
            Title = InstallBootstrap.Manifest.Metadata.Name + " Setup",
            Width = options.Width,
            Height = options.Height,
        };
        window.Show();
        Pump();
        Save(window, options, "01-welcome");

        Click(window, "CancelButton");
        Pump();
        var cancelDialog = FindDialog(window, "Cancel setup");
        if (cancelDialog is not null)
        {
            Save(cancelDialog, options, "02-cancel-dialog");
            ClickDialogButton(cancelDialog, "No");
            Pump();
        }

        Click(window, "NextButton");
        Pump();

        if (options.IncludeEula)
        {
            Save(window, options, "03-licence");
            TryAcceptLicence(window);
            Pump();
            Save(window, options, "04-licence-accepted");
            Click(window, "NextButton");
            Pump();
        }

        var destinationBox = FindDescendant<TextBox>(window);
        if (destinationBox is not null)
        {
            destinationBox.Text = options.LongDestination
                ? Path.Combine(installDirectory, "a-very-long-folder-name-that-should-wrap-in-the-destination-field", "SampleApp")
                : installDirectory;
        }

        Save(window, options, options.IncludeEula ? "05-destination" : "03-destination");

        if (options.CaptureEmptyDestination)
        {
            if (destinationBox is not null)
                destinationBox.Text = "   ";
            Click(window, "NextButton");
            Pump();
            Save(window, options, "03b-destination-empty");
            if (destinationBox is not null)
                destinationBox.Text = installDirectory;
        }

        Click(window, "NextButton");
        Pump();
        Save(window, options, options.IncludeEula ? "06-features" : "04-features");

        Click(window, "NextButton");
        WaitForInstall(window);
        Save(window, options, options.IncludeEula ? "07-progress-or-finish" : "05-progress-or-finish");

        var next = RequireButton(window, "NextButton");
        if (next.IsVisible && next.IsEnabled && !string.Equals(next.Content as string, "Close", StringComparison.Ordinal))
        {
            Click(window, "NextButton");
            Pump();
        }

        Save(window, options, options.IncludeEula ? "08-finish" : "06-finish");
        window.Close();
    }

    private static void TryAcceptLicence(Window window)
    {
        var accept = FindDescendant<CheckBox>(window);
        if (accept is not null)
            accept.IsChecked = true;
    }

    private static void WaitForInstall(Window window)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            Pump();
            var next = window.FindControl<Button>("NextButton");
            var title = window.FindControl<TextBlock>("StepTitle")?.Text ?? "";
            if (next is { IsEnabled: true, IsVisible: true }
                && (title.Contains("Complete", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("Done", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(next.Content as string, "Finish", StringComparison.Ordinal)
                    || string.Equals(next.Content as string, "Close", StringComparison.Ordinal)
                    || string.Equals(next.Content as string, "Next", StringComparison.Ordinal)))
            {
                if (title.Contains("Installing", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(next.Content as string, "Next", StringComparison.Ordinal)
                    && !next.IsEnabled)
                {
                    Thread.Sleep(50);
                    continue;
                }

                if (next.IsEnabled)
                    return;
            }

            Thread.Sleep(50);
        }

        throw new TimeoutException("The wizard install did not finish in time for a screenshot.");
    }

    private static Window? FindDialog(Window owner, string title)
    {
        foreach (var owned in owner.OwnedWindows)
        {
            if (string.Equals(owned.Title, title, StringComparison.Ordinal))
                return owned;
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var window in desktop.Windows)
            {
                if (!ReferenceEquals(window, owner) && string.Equals(window.Title, title, StringComparison.Ordinal))
                    return window;
            }
        }

        return null;
    }

    private static void Click(Window window, string name)
    {
        var button = RequireButton(window, name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void ClickDialogButton(Window dialog, string content)
    {
        var button = dialog.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => string.Equals(b.Content as string, content, StringComparison.Ordinal));
        if (button is null)
            throw new InvalidOperationException($"Dialog button '{content}' was not found.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static Button RequireButton(Window window, string name) =>
        window.FindControl<Button>(name)
        ?? throw new InvalidOperationException($"Button '{name}' was not found.");

    private static T? FindDescendant<T>(Visual root) where T : Visual =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault();

    private static void Save(TopLevel window, ScreenshotOptions options, string name)
    {
        Pump();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Pump();
        using var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException($"Headless capture produced no frame for '{name}'.");
        var path = Path.Combine(options.OutputDirectory, name + ".png");
        frame.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine(path);
    }

    private static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void CopyDirectory(string source, string destination)
    {
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, directory);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Best-effort cleanup of screenshot temp folders.
        }
    }
}

internal sealed class ScreenshotOptions
{
    public required string ManifestPath { get; init; }
    public required string BaseDirectory { get; init; }
    public required string PayloadDirectory { get; init; }
    public required string OutputDirectory { get; init; }
    public string Theme { get; init; } = "light";
    public string? LogoPath { get; init; }
    public bool IncludeEula { get; init; }
    public bool CaptureEmptyDestination { get; init; }
    public bool LongDestination { get; init; }
    public double Width { get; init; } = 560;
    public double Height { get; init; } = 420;

    public static ScreenshotOptions Parse(string[] args)
    {
        var repoRoot = FindRepoRoot();
        var manifest = Path.Combine(repoRoot, "examples", "polyinstall.sample.yaml");
        var baseDirectory = Path.Combine(repoRoot, "examples");
        var payload = Path.Combine(repoRoot, "examples", "sample-payload");
        var output = Path.Combine(repoRoot, "docs", "screenshots");
        var theme = "light";
        string? logo = null;
        var includeEula = false;
        var emptyDestination = false;
        var longDestination = false;
        var width = 560d;
        var height = 420d;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--manifest":
                    manifest = Path.GetFullPath(args[++i]);
                    break;
                case "--base":
                    baseDirectory = Path.GetFullPath(args[++i]);
                    break;
                case "--payload":
                    payload = Path.GetFullPath(args[++i]);
                    break;
                case "--out":
                    output = Path.GetFullPath(args[++i]);
                    break;
                case "--theme":
                    theme = args[++i];
                    break;
                case "--logo":
                    logo = args[++i];
                    break;
                case "--eula":
                    includeEula = true;
                    break;
                case "--empty-destination":
                    emptyDestination = true;
                    break;
                case "--long-destination":
                    longDestination = true;
                    break;
                case "--width":
                    width = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "--height":
                    height = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                default:
                    throw new ArgumentException($"Unknown argument '{args[i]}'.");
            }
        }

        return new ScreenshotOptions
        {
            ManifestPath = manifest,
            BaseDirectory = baseDirectory,
            PayloadDirectory = payload,
            OutputDirectory = output,
            Theme = theme,
            LogoPath = logo,
            IncludeEula = includeEula,
            CaptureEmptyDestination = emptyDestination,
            LongDestination = longDestination,
            Width = width,
            Height = height,
        };
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "examples", "polyinstall.sample.yaml")))
                return directory.FullName;
            directory = directory.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
