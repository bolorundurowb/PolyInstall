param(
    [Parameter(Mandatory)] [string] $Cli,
    [Parameter(Mandatory)] [string] $Stubs
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$cliPath = (Resolve-Path -LiteralPath $Cli).Path
$stubsRoot = (Resolve-Path -LiteralPath $Stubs).Path
$work = [IO.Directory]::CreateTempSubdirectory('polyinstall-uninstall-')
$name = 'PolyInstallSmoke-' + [guid]::NewGuid().ToString('N')
$uninstallRoot = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$windowsTarget = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') {
    'windows-arm64'
} else {
    'windows-x64'
}

# Send the Yes command to the confirmation dialog owned by the uninstaller.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class SmokeUninstallDialog
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr dialog, int item);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public static bool Accept(uint processId, string caption)
    {
        IntPtr dialog = IntPtr.Zero;
        while ((dialog = FindWindowEx(IntPtr.Zero, dialog, "#32770", caption)) != IntPtr.Zero)
        {
            GetWindowThreadProcessId(dialog, out uint owner);
            if (owner != processId)
                continue;

            const int yes = 6;
            const uint command = 0x0111;
            IntPtr button = GetDlgItem(dialog, yes);
            return button != IntPtr.Zero && PostMessage(dialog, command, new IntPtr(yes), button);
        }
        return false;
    }
}
'@

try {
    $payload = New-Item -ItemType Directory -Path (Join-Path $work.FullName 'payload')
    $serviceSource = Join-Path $work.FullName 'ServiceFixture.cs'
    @'
using System.ServiceProcess;

public sealed class ServiceFixture : ServiceBase
{
    public static void Main(string[] args)
    {
        using (var service = new ServiceFixture { ServiceName = args[0] })
            Run(service);
    }
}
'@ | Set-Content -LiteralPath $serviceSource
    $framework = @(
        (Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'),
        (Join-Path $env:windir 'Microsoft.NET/FrameworkArm64/v4.0.30319'),
        (Join-Path $env:windir 'Microsoft.NET/Framework/v4.0.30319')
    ) | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'csc.exe') } | Select-Object -First 1
    if (-not $framework) {
        throw 'Could not find csc.exe to compile the Windows service smoke fixture.'
    }
    $compiler = Join-Path $framework 'csc.exe'
    $serviceAssembly = Join-Path $framework 'System.ServiceProcess.dll'
    $serviceExecutable = Join-Path $payload.FullName 'service-fixture.exe'
    & $compiler /nologo /target:exe "/out:$serviceExecutable" "/reference:$serviceAssembly" $serviceSource
    Set-Content -LiteralPath (Join-Path $payload.FullName 'hello.txt') 'PolyInstall smoke'
    $manifestPath = Join-Path $work.FullName 'smoke.yaml'
    @"
metadata:
  name: $name
  version: 1.0.0
  publisher: PolyInstall
build:
  output_dir: dist
  targets: [$windowsTarget]
  windows:
    install_scope: user
    register_arp: true
ui:
  mode: silent
  wizard_steps:
    - type: destination
      default_path: "{LocalAppData}/$name"
    - type: progress
files:
  - source_dir: payload
    include: ["**/*"]
services:
  - name: $name
    require: os.isWindows
    scope: system
    enabled: true
    start: true
    executable: "{AppDir}/service-fixture.exe"
    arguments: [$name]
"@ | Set-Content -LiteralPath $manifestPath
    & $cliPath build $manifestPath --base $work.FullName --stubs $stubsRoot
    $installer = Join-Path $work.FullName "dist/$name-$windowsTarget.exe"

    foreach ($entryPoint in 'interactive', 'quiet') {
        $installDir = Join-Path $work.FullName "install $entryPoint"
        & $installer --install-dir $installDir
        $statePath = Join-Path $installDir '.polyinstall/install-state.json'
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        $key = Join-Path $uninstallRoot $state.product_id
        $registration = Get-ItemProperty -LiteralPath $key
        $helper = Join-Path $installDir 'Uninstall.exe'
        if ($registration.UninstallString -cne ('"{0}" --uninstall' -f $helper) -or
            $registration.QuietUninstallString -cne ('"{0}" --uninstall --quiet' -f $helper)) {
            throw 'Unexpected Add/Remove Programs command.'
        }
        $service = Get-Service -Name $name
        try {
            $service.WaitForStatus('Running', [TimeSpan]::FromSeconds(15))
        } finally {
            $service.Dispose()
        }
        $userFile = Join-Path $installDir 'keep-me.txt'
        Set-Content -LiteralPath $userFile 'User file'

        $startInfo = [Diagnostics.ProcessStartInfo]::new($helper)
        $startInfo.UseShellExecute = $false
        $startInfo.ArgumentList.Add('--uninstall')
        if ($entryPoint -eq 'quiet') { $startInfo.ArgumentList.Add('--quiet') }
        $process = [Diagnostics.Process]::Start($startInfo)
        try {
            if ($entryPoint -eq 'interactive') {
                $timer = [Diagnostics.Stopwatch]::StartNew()
                do {
                    if ($process.HasExited -or $timer.Elapsed.TotalSeconds -ge 20) {
                        throw 'The uninstall confirmation dialog did not appear.'
                    }
                    Start-Sleep -Milliseconds 200
                } until ([SmokeUninstallDialog]::Accept($process.Id, $name))
            }
            if (!$process.WaitForExit(30000) -or $process.ExitCode -ne 0) {
                throw "Windows uninstall failed via the $entryPoint command."
            }
        } finally {
            if (!$process.HasExited) { $process.Kill() }
            $process.Dispose()
        }

        $timer = [Diagnostics.Stopwatch]::StartNew()
        while ((Test-Path -LiteralPath $helper) -and $timer.Elapsed.TotalSeconds -lt 20) {
            Start-Sleep -Milliseconds 250
        }
        $timer = [Diagnostics.Stopwatch]::StartNew()
        while ((Get-Service -Name $name -ErrorAction SilentlyContinue) -and $timer.Elapsed.TotalSeconds -lt 10) {
            Start-Sleep -Milliseconds 250
        }
        if (Get-Service -Name $name -ErrorAction SilentlyContinue) {
            throw "The $entryPoint command left the service registered."
        }
        if (Test-Path -LiteralPath $key) {
            throw "The $entryPoint command left the Add/Remove Programs registration."
        }
        $remaining = @(Get-ChildItem -LiteralPath $installDir -Force)
        if ($remaining.Count -ne 1 -or $remaining[0].FullName -cne $userFile -or
            (Get-Content -LiteralPath $userFile -Raw).Trim() -cne 'User file') {
            throw "The $entryPoint command did not remove the installed files and preserve the user file."
        }
        Write-Host "Windows $entryPoint uninstall removed the service, registration and installed files."
    }
} finally {
    if (Get-Service -Name $name -ErrorAction SilentlyContinue) {
        Stop-Service -Name $name -ErrorAction SilentlyContinue
        Remove-Service -Name $name
    }
    Get-ChildItem -LiteralPath $uninstallRoot -ErrorAction SilentlyContinue |
        Where-Object { $_.GetValue('DisplayName') -ceq $name } | Remove-Item
}
