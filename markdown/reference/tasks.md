---
title: "Lifecycle tasks"
---

## tasks

Lifecycle task arrays are optional. Install tasks run around file copy. Uninstall tasks run while installed files are still present, but only `file_association` is accepted there; services, PATH entries, top-level associations, and the Add/Remove Programs entry are cleaned up automatically. A complete novice can ignore `tasks` until the installer needs to change the system outside the install folder. Tasks run in manifest order and are skipped when their `require` predicate is false or their features are not selected.

| Option | When it runs | Common use |
| --- | --- | --- |
| `tasks.pre_install` | After the running-app check and before files are copied. | Write registry values or settings that must exist before files land. |
| `tasks.post_install` | After files have been copied to the install directory, before services and top-level associations are registered. | Create shortcuts, write registry values, create desktop entries, set permissions, or add to PATH. |
| `tasks.pre_uninstall` | At the start of uninstall, before associations, services, PATH entries, and files are removed. | `file_association` only: unregister an association that was created by a task. |
| `tasks.post_uninstall` | Immediately after `pre_uninstall`, still before anything else is removed. | `file_association` only. Despite the name, it does not run after files are deleted. |
