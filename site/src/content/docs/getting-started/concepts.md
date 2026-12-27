---
title: "Understand the manifest"
---

PolyInstall combines your ready-to-distribute files, a YAML manifest and a pre-built installer stub. At build time the CLI creates an installer for each target. At install time the stub copies files and runs the configured installation tasks.

## Build host and target

The host runs the CLI. The target runs the resulting installer. Download the corresponding target stubs when building for a different platform. Your application files must also suit that target.

## Manifest structure

*   metadata identifies your application and version.
*   build controls targets, compression and output.
*   files describes payload sources and filters.
*   ui controls the installer experience.
*   features, services, file\_associations and tasks add optional behaviour.

Continue with the [manifest reference](/PolyInstall/reference/manifest/) or customise your installer.

## From payload to installed application

```text
Build machine                       Target machine

Payload files + manifest
           |
     polyinstall build
           |
     matching stub
           |
      installer file ----------> Run installer
                                      |
                               application files
                               installation state
```

The installer includes the runtime it needs. Your application may have its own prerequisites, which you should bundle or document separately.
