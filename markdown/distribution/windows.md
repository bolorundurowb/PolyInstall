---
title: "Build a Windows installer"
---

Select a Windows target and choose whether the installation is per-user or machine-wide. The default Windows installer registers an uninstall entry in Apps & Features.

```yaml
build:
  output_dir: dist
  targets: [windows-x64]
  windows:
    install_scope: user
    register_arp: true
```

Build using the Windows stub and test on a corresponding Windows machine. For machine installs, the installer may request elevation. See [signing](/PolyInstall/distribution/signing/) and [uninstall behaviour](/PolyInstall/lifecycle/install-update-uninstall/).
