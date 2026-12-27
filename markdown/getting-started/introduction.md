---
title: "What is PolyInstall?"
---

Whether you maintain an open-source project, distribute desktop software or deploy internal tools, PolyInstall helps you give users a consistent installation experience. Keep your packaging configuration alongside your application's source code and build installers as part of your release workflow.

## Package your own application

Distribute Go or Rust binaries, Python or Node.js applications, Electron apps, scripts and assets. Include the files your users need in a ready-to-distribute payload folder.

## Make setup straightforward

Offer a graphical wizard with your branding, a licence agreement, destination selection, optional components and installation progress.

## Automate releases

Validate your manifest, build for multiple target platforms with the matching stubs, and integrate builds into your [GitHub Actions workflow](/PolyInstall/automation/github-actions/).

## Integrate with the operating system

Set up shortcuts, file associations, environment variables, PATH entries, prerequisite checks and background services. Scope platform-specific tasks to the systems that support them.

## Manage updates and uninstall

Support updates and repairs, and track installed files so uninstall can preserve unrelated files in the installation directory. Explore the [install lifecycle](/PolyInstall/lifecycle/install-update-uninstall/).

## Keep downloads compact

Compress the payload with Brotli or GZip and choose the smaller [silent installer](/PolyInstall/experience/silent/) for unattended deployments.

## From application folder to installer

1.  [Download PolyInstall](/PolyInstall/getting-started/installation/) for your build machine and get stubs for any additional targets.
2.  Put your ready-to-distribute application files in a folder.
3.  [Create a YAML manifest](/PolyInstall/getting-started/quick-start/) describing your application, files, targets and installation steps.
4.  Run `polyinstall validate` and `polyinstall build`, then test the resulting installers on their target systems.
5.  Publish your installers with your application release.

**Choose your distribution format** Build Windows EXE installers, self-extracting Linux and macOS executables, optional AppImages on Linux, DMGs on macOS, or portable ZIPs from a publish directory. A pre-built macOS `.app` can also be packaged directly into a DMG. See [prerequisites](/PolyInstall/getting-started/installation/) for packaging tools and [advanced usage](/PolyInstall/building/targets/) for signing and customisation.

This guide covers PolyInstall `3.2.0`. See the [release notes](/PolyInstall/resources/releases/) for changes and the [architecture guide](https://github.com/bolorundurowb/PolyInstall/blob/master/ARCHITECTURE.md) for details of how PolyInstall works.

## How PolyInstall compares with InstallShield and NSIS

PolyInstall is designed for projects that target more than one OS. Use one YAML manifest for any combination of Windows, Linux and macOS. Share file rules and optional features, scope tasks to the operating systems that support them, and build self-contained installers with a wizard or in silent mode.

*   **Windows packaging and deployment.** PolyInstall produces a self-extracting Windows executable. Choose InstallShield if your deployment requires MSI, MSIX or Windows Installer patches (MSP). InstallShield also offers prerequisite installation and, in the Premier edition, Suite/Advanced UI projects that chain multiple installers. PolyInstall’s built-in prerequisite checks look for files or commands and can warn or stop setup.
*   **Installer size and customisation.** NSIS is a strong fit for small Windows downloads and custom installation logic. Its documentation gives about 34 KB of installer overhead with default options, before payload and optional plug-ins. PolyInstall bundles a self-contained runtime. Its wizard also includes Avalonia, so choose the silent build if you can dispense with the wizard. PolyInstall offers predefined wizard steps and manifest tasks. NSIS gives you a scripting language, plug-ins, custom wizard pages and multilingual installers.
*   **Build hosts and target systems.** InstallShield and NSIS target Windows installations. NSIS can also compile Windows installers on POSIX hosts. PolyInstall can cross-build raw installers with the corresponding stubs, but AppImage packaging needs Linux with `mksquashfs`, DMG packaging needs macOS with `hdiutil`, and a macOS portable ZIP also needs a macOS host. On Linux and macOS, users uninstall with the original installer. Windows can register an uninstaller in Add/Remove Programs. [PolyInstall prerequisites](/PolyInstall/getting-started/installation/) · [Install lifecycle](/PolyInstall/lifecycle/install-update-uninstall/)
