---
title: "File associations"
---

## file\_associations entries

Top-level `file_associations` entries register document extensions after installation. They are easier to maintain than platform-specific registry or desktop-database tasks, and they can be gated by optional features in the same way as file groups and tasks.

| Option | Type | What it does | Best practice |
| --- | --- | --- | --- |
| `extension` | string | Document extension to register. | Include the leading dot, for example `.cstudio`. |
| `description` | string | User-facing file type description. | Use a readable name such as `Contoso Studio project`. |
| `prog_id` | string or null | Stable programmatic identifier for the association. | Set an explicit value such as `ContosoStudio.Project.1` for shipped apps. |
| `icon` | string or null | Icon file for the associated document type. | Include the icon in your payload and reference it with `{AppDir}` or a relative path. |
| `command` | string | Command used when the OS opens a matching file. | Quote both the executable path and `%1`, for example `"{AppDir}\App.exe" "%1"`. |
| `mime_type` | string or null | Linux MIME type. | Optional on Linux. If omitted, PolyInstall derives `application/x-<extension>`. |
| `bundle_path` | string or null | macOS app bundle to update for document support. | Required for macOS associations, for example `{AppDir}/Contoso.app`. |
| `features` | array or null | Optional feature ids that gate the association. | Use only when the associated executable or plugin is optional. |

```yaml
file_associations:
  - extension: ".cstudio"
    description: "Contoso Studio project"
    prog_id: "ContosoStudio.Project.1"
    icon: "{AppDir}\\branding\\contoso.ico"
    command: '"{AppDir}\\ContosoStudio.exe" "%1"'
```
