---
title: "Install a background service"
---

Package an executable designed to run under the target platform's service manager. Choose system or user scope, give the service a stable name and specify the OS predicate.

## Linux example

```yaml
services:
  - name: com.example.agent
    require: os.isLinux
    scope: user
    executable: "{AppDir}/agent"
    start: false
    restart: on-failure
```

Place the executable at payload/agent and ensure it is executable on the target. Test the service under a user systemd session. For Windows and macOS, use the appropriate service definition in the [services reference](/PolyInstall/reference/services/).

[Download the complete Linux example](/PolyInstall/examples/service.yaml).
