---
title: "Let users choose optional components"
---

Optional features let users select extra payload files, integrations and services during installation.

## Add a feature

Give each optional component a stable ID and use that ID in the file entries. Files without a feature reference are core files.

```yaml
features:
  - id: docs
    name: Documentation
    default_selected: true
files:
  - source_dir: payload
    include: ["hello.txt"]
  - source_dir: payload
    include: ["docs/**/*"]
    features: [docs]
```

## Offer a selection screen

For wizard installers, include a features step after destination and before progress. In silent mode use the --features option to choose components.

[Download the complete example](/PolyInstall/examples/features.yaml). Create payload/hello.txt and payload/docs/readme.txt, validate and build, then test installing with and without the optional files. See the [feature reference](/PolyInstall/reference/features/).
