---
title: "Complete examples"
---

## Downloadable manifests

Each example is a complete manifest. Create the indicated input directories, download the YAML file as polyinstall.yaml and run:

```bash
polyinstall validate polyinstall.yaml --base .
polyinstall build polyinstall.yaml --base .
```

### Command-line application

Put a ready-to-distribute command-line executable in payload/. The installer adds its directory to the user PATH. [Download YAML](/PolyInstall/examples/cli.yaml).

### Cross-platform desktop application

Supply payload files suitable for every selected target and download all three stubs. [Download YAML](/PolyInstall/examples/desktop.yaml).

### Portable ZIP

Put your portable application in payload/. Produces a ZIP without requiring installer stubs. [Download YAML](/PolyInstall/examples/portable.yaml).

### Linux background service

Place your executable Linux agent in payload/agent. Test on a Linux machine with a user systemd session. [Download YAML](/PolyInstall/examples/service.yaml).

### macOS application bundle

Supply a pre-built MacApp.app bundle in Release/. Build on macOS with hdiutil. [Download YAML](/PolyInstall/examples/macos-dmg.yaml).

### Unattended deployment

Place application files in payload/. Run the installer using --install-dir and check its exit code. [Download YAML](/PolyInstall/examples/unattended.yaml).

### Optional documentation

Place hello.txt and docs/readme.txt under payload/. Select or clear Documentation in the wizard. [Download YAML](/PolyInstall/examples/features.yaml).

For multi-platform automation, follow the [GitHub Actions workflow](/PolyInstall/automation/github-actions/).

## Complete multi-platform manifest

[Download the advanced manifest](/PolyInstall/examples/advanced.yaml). This is a comprehensive configuration reference: select the matching target and native packaging/signing options for each build host, and supply your application files, certificates and keychain.

This manifest demonstrates advanced build options, glob filtering, environment substitution, branding, optional features, a feature-gated background service, and OS-gated tasks. The application itself can be written in anything; `ContosoStudio` here stands for whatever executable your payload ships.

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
metadata:
  name: Contoso Studio
  version: "${APP_VERSION:-1.0.0}"
  id: com.contoso.studio
  publisher: Contoso Ltd

build:
  output_dir: dist
  output_name: "{name}-{version}-{target}"
  compression: brotli
  targets:
    - windows-x64
    - linux-x64
    - osx-arm64
  windows:
    # user scope defaults under LocalAppData (no elevation)
    install_scope: user
    register_arp: true
  linux:
    package: appimage
  macos:
    package: dmg
  signing:
    windows:
      certificate_path: "${WINDOWS_CERT_PATH}"
      certificate_password_env: WINDOWS_CERT_PASSWORD
      timestamp_url: "http://timestamp.digicert.com"
    macos:
      identity: "Developer ID Application: Contoso Ltd"
      keychain: "${MACOS_KEYCHAIN_PATH}"
      notarization_profile: "polyinstall-notary"

ui:
  mode: wizard            # default; use "silent" for a UI-less installer
  theme: system
  logo_path: "branding/contoso-logo.svg"   # converted to PNG at build time
  wizard_steps:
    - type: welcome
      title: Welcome to Contoso Studio
    - type: eula
      title: Licence agreement
      source: "legal/LICENCE.txt"
    - type: destination
      title: Choose where to install
      default_path: "{LocalAppData}/Contoso Studio"
    - type: features
      title: Choose components
    - type: progress
      title: Installing
      # omit show_logs or set true to keep the scrolling detail log
    - type: finish
      title: Ready to launch

features:
  - id: samples
    name: Sample projects
    description: Example projects to explore Contoso Studio.
    default_selected: true
  - id: sync_agent
    name: Background sync agent
    description: Keeps projects in sync while Contoso Studio is closed.
    default_selected: false

files:
  - source_dir: app
    include:
      - "**/*"
    exclude:
      - "**/*.pdb"
      - "**/*.map"
      - "**/tmp/**"
  - source_dir: packaging
    include:
      - "branding/**"
      - "legal/**"
  - source_dir: samples
    include:
      - "**/*"
    features: [samples]

services:
  - name: com.contoso.studio.sync
    require: os.isLinux
    scope: user
    description: "Contoso Studio sync agent"
    executable: "{AppDir}/contoso-sync"
    arguments: ["--watch"]
    working_directory: "{AppDir}"
    restart: on-failure
    start: true
    features: [sync_agent]

file_associations:
  - extension: ".cstudio"
    description: "Contoso Studio project"
    prog_id: "ContosoStudio.Project.1"
    icon: "{AppDir}\\branding\\contoso.ico"
    command: '"{AppDir}\\ContosoStudio.exe" "%1"'
    mime_type: "application/x-contoso-studio"
    bundle_path: "{AppDir}/Contoso Studio.app"

tasks:
  pre_install:
    - require: os.isWindows
      action: write_registry
      parameters:
        key_path: "HKCU\\Software\\Contoso\\Studio"
        value_name: InstallStarted
        value: "true"
        value_kind: string
  post_install:
    - require: os.isWindows
      action: create_shortcut
      parameters:
        target_path: "{AppDir}\\ContosoStudio.exe"
        name: "Contoso Studio"
        location: desktop
        description: "Launch Contoso Studio"
        icon_path: "{AppDir}\\branding\\contoso.ico"
    - require: os.isWindows
      action: add_to_path
      parameters:
        path: "{AppDir}"
        scope: user
    - action: set_environment_variable
      parameters:
        name: CONTOSO_STUDIO_HOME
        value: "{AppDir}"
        scope: user
    - require: os.isLinux
      action: create_desktop_entry
      parameters:
        file_name: "contoso-studio.desktop"
        name: "Contoso Studio"
        exec: "{AppDir}/ContosoStudio"
        icon: "{AppDir}/branding/contoso.png"
        comment: "Launch Contoso Studio"
    - require: os.isUnix
      action: set_permissions
      parameters:
        path: "{AppDir}/ContosoStudio"
        mode: 755
  # Uninstall phases accept only file_association, which unregisters the association.
  # Uninstall automatically cleans up files, services, PATH entries, managed
  # environment variables, top-level file associations and the Add/Remove Programs entry.
  pre_uninstall: []
```

**Uninstall phases are not install phases** `create_shortcut`, `write_registry`, `create_desktop_entry`, `set_permissions`, `add_to_path`, `set_environment_variable` and `check_prerequisite` are not valid in `pre_uninstall` or `post_uninstall`. `polyinstall validate` reports `PI204`. Only `file_association` is valid there. Uninstall automatically cleans up files, services, PATH entries, managed environment variables and associations.
