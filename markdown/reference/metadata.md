---
title: "Application metadata"
---

## metadata

`metadata` describes the product you are packaging. These values appear in generated filenames, installer text, and platform integration such as Windows Add/Remove Programs.

| Option | Type | What to put here | Example |
| --- | --- | --- | --- |
| `metadata.name` | string | The human-readable product name. PolyInstall also uses it when deriving output filenames. | `Contoso Studio` |
| `metadata.version` | string | The version you are shipping. Semantic versions are easiest to reason about during updates. | `1.2.0` |
| `metadata.id` | string or null | A stable identifier that must not change between releases of the same product. It drives update detection, the Add/Remove Programs key, and uninstall safety checks. When omitted, identity comes from `name` plus `publisher`. See [Install lifecycle](/PolyInstall/lifecycle/install-update-uninstall/). | `com.contoso.studio` |
| `metadata.publisher` | string or null | The company, person, or project that publishes the app. Shown in Add/Remove Programs. | `Contoso Ltd` |
