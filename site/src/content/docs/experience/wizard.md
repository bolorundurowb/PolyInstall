---
title: "Customise your installer wizard"
---

Set `ui.mode: wizard` (the default) for graphical setup. Configure `ui.theme`, `ui.logo_path` and `ui.wizard_steps`. Raster logos are used as-is and SVG logos are converted to PNG at build time.

Choose a destination, optionally add a licence or features step, then include progress and finish steps. See [wizard step reference](/PolyInstall/reference/wizard-steps/#wizard_steps-entries).

## Wizard preview

![PolyInstall installer welcome screen](/PolyInstall/assets/wizard-welcome.png)

![Optional component selection screen](/PolyInstall/assets/wizard-features.png)

## Optional components

Add feature definitions and a features step, then gate specific file rules by feature ID. [Download the complete example](/PolyInstall/examples/features.yaml) and follow the [feature reference](/PolyInstall/reference/features/).

## Licence acceptance

Add an eula step with a source path to a licence file included in the payload. The user must explicitly accept before continuing. For silent installations, pass --accept-eula.

## Branding and themes

The logo path is relative to the extracted payload. Use light, dark or system for the theme and see the [UI reference](/PolyInstall/reference/ui/) for all available settings.

