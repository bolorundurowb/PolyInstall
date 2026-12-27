---
title: Build your first installer
description: Package a small payload, validate the manifest and run the result.
---


This tutorial packages a single text file. You need PolyInstall installed and the installer stub matching your target platform.

## 1. Prepare the payload


**Windows**

```powershell
New-Item -ItemType Directory -Force payload
Set-Content payload/hello.txt 'Hello from PolyInstall'
```


**Linux / macOS**

```bash
mkdir -p payload
printf 'Hello from PolyInstall\n' > payload/hello.txt
```




## 2. Create the manifest

Save this as `polyinstall.yaml` alongside the payload directory. [Download the example](/PolyInstall/examples/hello.yaml).

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
metadata:
  name: HelloPoly
  version: 1.0.0
  publisher: Example Ltd
build:
  output_dir: dist
  targets: [windows-x64]
files:
  - source_dir: payload
    include: ["**/*"]
```

Change the target to `linux-x64` on Linux or `osx-arm64` on Apple Silicon macOS. For other architectures, see [build targets](/PolyInstall/reference/build/).

Your project should now look like this.

```text
hello/
  polyinstall.yaml
  payload/
    hello.txt
```

The default installer uses a graphical wizard. The manifest specifies the application name, version, output directory and which files to install.

## 3. Validate and build

Run from the project directory.

```bash
polyinstall validate polyinstall.yaml --base .
polyinstall build polyinstall.yaml --base .
```

If the CLI is outside your PATH, use its full executable path. Validation checks the manifest before the build. The installer is written to `dist/`.

## 4. Test the installation

Run the installer on the matching target operating system.


**Windows**

```powershell
Start-Process .\dist\HelloPoly-windows-x64.exe -Wait
```


**Linux / macOS**

```bash
chmod +x dist/HelloPoly-linux-x64
./dist/HelloPoly-linux-x64
```




Choose a test installation directory in the wizard. After installation finishes, check that the directory contains `hello.txt` and that it contains the text you created. Use [uninstall](/PolyInstall/lifecycle/install-update-uninstall/#uninstall) to remove the test installation.

## Next steps

[Understand the manifest](/PolyInstall/getting-started/concepts/), then [customise the wizard](/PolyInstall/experience/wizard/) or add [optional features](/PolyInstall/reference/features/).
