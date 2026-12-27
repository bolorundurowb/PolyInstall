# UI screenshots

Pull requests that change the wizard or other installer UI must include screenshots of the affected screens.

Capture those screenshots with the Avalonia headless platform. Do not rely on a live desktop session.

```bash
dotnet run --project tools/PolyInstall.WizardScreenshots -c Release -- --out docs/screenshots/<change>
```

Useful options:

- `--eula` inserts a licence step
- `--logo assets/polyinstall-icon.png` supplies a product logo
- `--empty-destination` captures destination validation
- `--long-destination` uses a long install path
- `--theme light|dark|system`
- `--width` and `--height` set the window size

Store the PNG files under `docs/screenshots/` and attach them to the pull request.
