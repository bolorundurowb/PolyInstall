---
title: "Optional features"
---

## features entries

`features` declares optional components. Anything without a `features` list — files, tasks, file associations, services — is core and always installed. Anything with a list is installed when at least one of its feature ids is selected. Omitting the top-level `features` block means everything is core, exactly as in manifests written before features existed.

| Option | Type | What it does | Guidance |
| --- | --- | --- | --- |
| `id` | string | Unique identifier referenced by `features: [...]` elsewhere and by `--features` on silent installs. | Lowercase snake\_case, such as `sync_agent`. Ids must be non-empty and unique (`PI110`, `PI111`). |
| `name` | string | Label shown next to the checkbox on the features step. | Short and user-facing. |
| `description` | string or null | Supporting text shown with the feature. | One sentence on what the user gets. |
| `default_selected` | boolean | Whether the feature is pre-selected on a fresh install. Defaults to `true`. | Set `false` for large or specialist extras. On update, the previously installed selection wins. |

```yaml
features:
  - id: docs
    name: Documentation
    description: Install the offline documentation.
    default_selected: true

files:
  - source_dir: app          # core: always installed
    include: ["**/*"]
  - source_dir: docs
    include: ["**/*"]
    features: [docs]         # installed only when "docs" is selected
```

Referencing an id that is not declared fails with `PI112`; referencing features when no top-level list exists fails with `PI113`. The build records which payload files belong to which feature, so updates add and remove feature files correctly when the selection changes.
