---
title: "Installer UI options"
---

## ui

`ui` controls the install wizard the user sees. It is about presentation and flow, not which files are packaged. File selection happens in [`files`](/PolyInstall/reference/files/#files-entries).

| Option | Type | What it does | Beginner guidance |
| --- | --- | --- | --- |
| `ui.mode` | string | `wizard` (default) builds with the Avalonia wizard stub. `silent` builds with the UI-less stub, considerably smaller than the wizard stub, which always runs unattended. | Use `silent` for agents, servers, and automated deployment. See [Silent installs](/PolyInstall/experience/silent/). Unknown values fail with `PI144`. |
| `ui.theme` | string | Controls the visual theme of the installer wizard. Defaults to `system`. | `system` follows the user's OS preference. `light` and `dark` force one mode. |
| `ui.logo_path` | string or null | Optional path to a logo that overrides the packaged application branding shown in the wizard header. Raster images (PNG, JPEG, and so on) are used as-is. An SVG is rendered to a PNG at its intrinsic size when you build, added to the payload beside the SVG, and `logo_path` is rewritten to point at it. | Include the logo in your payload through [`files`](/PolyInstall/reference/files/#files-entries) (an SVG may also sit under `--base`). Give SVGs an explicit `width`/`height` or `viewBox`, and do not ship a PNG with the same name beside the SVG. |
| `ui.assets` | array or null | Optional named assets with `id` and `path`, resolved from the extracted payload. | Useful for packaging icons and branding. AppImage packaging can use the first PNG asset as the application icon. |
| `ui.wizard_steps` | array | Ordered pages shown by the installer wizard. | Include a `progress` step. Without it, the normal file-copy phase is not part of the wizard flow. When the list is empty, the wizard uses welcome → destination → progress → finish. |
