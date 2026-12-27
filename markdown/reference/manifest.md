---
title: "Manifest overview"
---

PolyInstall manifests are YAML documents that validate against the published schema at `https://bolorundurowb.github.io/PolyInstall/schema/v1.json`. Think of a manifest as the recipe for your installer: it names the product, chooses where output files go, describes the installer screens, selects the files to copy, and optionally runs setup tasks.

**Recommended schema header** Add this comment to the top of a manifest to enable YAML language server completion and validation.

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
```

See the [generated schema field index](/PolyInstall/reference/schema-fields/) for structural types, defaults and schema requirements. Use the detailed pages for semantic constraints and practical guidance.

## Start small

For a first installer, set [`metadata`](/PolyInstall/reference/metadata/#metadata), [`build`](/PolyInstall/reference/build/#build), [`ui`](/PolyInstall/reference/ui/#ui), and [`files`](/PolyInstall/reference/files/#files-entries). Leave [`tasks`](/PolyInstall/reference/tasks/#tasks) empty until you need shortcuts, registry values, desktop entries, or permissions.

## Use schema keys

Manifest keys use snake\_case. Let your editor load the published schema so typos such as `outputDir` instead of `output_dir` are visible while you write the manifest.

## Paths are relative

Most file paths are resolved from `--base` or from the extracted payload. If a file is not found, check the command's `--base` value before changing the manifest.

**Validation model** The published schema catches field names and basic shapes in YAML-aware editors. The `validate` and `build` commands both run schema checks and semantic validation after YAML parsing and environment substitution. Semantic rules cover target names, compression, relative file source directories, non-empty includes, `ui.mode`, wizard step order, feature references, task parameters and platform predicates, service names and restart policies, machine-scope PATH and registry rules, and signing combinations. Diagnostics are collected across both stages in one run and printed as rustc-style `error[PIxxx]` or `warning[PIxxx]` blocks with paths, YAML carets when available, help notes, and a final count. See [diagnostic codes](/PolyInstall/reference/diagnostics/).

## Root object

The root object groups product metadata, build settings, UI flow, payload selection, optional integrations, and lifecycle behaviour. Use these links when you see a field in a sample manifest and want to understand what it controls.

| Option | Type | What it holds | Beginner guidance |
| --- | --- | --- | --- |
| [`metadata`](/PolyInstall/reference/metadata/#metadata) | object | Product identity used by output naming, UI labels, registry metadata, and user-facing installer text. | Always set `name` and `version`. Add `id` once you need stable updates/uninstall identity. |
| [`build`](/PolyInstall/reference/build/#build) | object | Controls output location, compression, target platforms, stubs, and platform-specific packaging. | Start with one target, then add more targets after the first installer works. |
| [`ui`](/PolyInstall/reference/ui/#ui) | object | Configures the wizard theme, branding assets, and ordered installer pages. | Include `welcome`, `destination`, `progress`, and `finish` for a normal install wizard. |
| [`files`](/PolyInstall/reference/files/#files-entries) | array | Defines one or more payload file groups using source directories and glob patterns. | This is what actually gets copied to the user's install folder. Start with `"**/*"`. |
| [`file_associations`](/PolyInstall/reference/file-associations/#file_associations-entries) | array or null | Registers document extensions with the installed app after files are copied. | Use for open-with behaviour. Prefer this over ad hoc registry tasks for normal file associations. |
| [`tasks`](/PolyInstall/reference/tasks/#tasks) | object or null | Optional lifecycle actions that run before or after install and uninstall phases. | Use only when copying files is not enough, for example creating a desktop shortcut. |
| [`features`](/PolyInstall/reference/features/#features-entries) | array or null | Optional user-selectable feature list used by `files`, `tasks`, `file_associations`, and `services`. | Add a `features` wizard step when users should choose optional components. |
| [`services`](/PolyInstall/reference/services/#services-entries) | array or null | Optional background service or daemon registrations. | Always include an OS `require` predicate so each service uses the right platform manager. |


