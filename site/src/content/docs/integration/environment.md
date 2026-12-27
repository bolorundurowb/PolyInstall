---
title: "Configure PATH and environment variables"
---

Use a post-install task to make your command-line application discoverable in a new shell.

```yaml
tasks:
  post_install:
    - action: add_to_path
      parameters:
        path: "{AppDir}"
        scope: user
    - action: set_environment_variable
      parameters:
        name: EXAMPLE_HOME
        value: "{AppDir}"
        scope: user
```

Open a new shell after installation to read the updated environment. Machine scope requires appropriate privileges and is platform-specific. See [compatibility](/PolyInstall/reference/compatibility/) and [task parameters](/PolyInstall/reference/task-actions/).

The installer records managed PATH and environment entries for removal during uninstall. [Download the CLI example](/PolyInstall/examples/cli.yaml).
