---
title: "Run lifecycle tasks"
---

Use `tasks.pre_install` and `tasks.post_install` to configure the system around payload extraction. Use `require` to gate tasks by OS and `features` to gate them by selected components.

See [task actions](/PolyInstall/reference/task-actions/#task-action-parameters) for PATH, environment variables, permissions, registry entries and prerequisites, and [services](/PolyInstall/reference/services/#services-entries) for background processes.
