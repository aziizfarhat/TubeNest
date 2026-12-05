# Scripts

All scripts read the product version from `Directory.Build.props`; none hardcodes the version.
Generated output goes to git-ignored `artifacts/`.

## Build and publish

- `publish.ps1` — publishes one or all four self-contained Release targets, strips PDBs, stages
  `README.md`/`LICENSE`/notices, adds the Linux desktop assets and the macOS raw-build note,
  writes the archives and `SHA256SUMS`.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 -RuntimeIdentifier win-x64
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 -RuntimeIdentifier win-x64,linux-x64
  ```

  Outputs: `artifacts/publish/<rid>/`, `artifacts/releases/TubeNest-<version>-<rid>.zip`
  (`.tar.gz` for Linux) and `artifacts/releases/SHA256SUMS`.

- `publish.sh` — the Bash equivalent. On macOS it assembles a real `TubeNest.app`; on other
  hosts it keeps the raw macOS publish folder and writes `README-macOS.txt`.

  ```bash
  ./scripts/publish.sh
  ./scripts/publish.sh --rid linux-x64
  ./scripts/publish.sh --rid osx-arm64 --output /tmp/tubenest-artifacts
  ```

- `smoke-test.ps1` — launches the published Windows build with an isolated temporary
  `TUBENEST_DATA_DIR`, checks that it stays alive, matches the startup log line, extracts the
  executable icon and confirms the notices are present. It never opens the real
  `%APPDATA%\TubeNest` profile. Visual checks of the real window remain the owner's job.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/smoke-test.ps1
  ```

- `build-macos-app.sh` — assembles `TubeNest.app` from an `osx-x64` or `osx-arm64` publish folder.
  Run it on macOS; it uses `sips`/`iconutil` for the native `.icns` and `codesign` for an ad-hoc
  signature. `--no-sign` skips signing. It does not notarize.

  ```bash
  ./scripts/build-macos-app.sh \
    --publish-dir artifacts/publish/osx-arm64 \
    --output artifacts/macos
  ```

  The version defaults to the value read from `Directory.Build.props`.

- `build-installer.ps1` — optional Inno Setup 6 wrapper for the Windows installer. The portable
  ZIP is the primary method. The script finds `ISCC.exe` on PATH, in the standard install folders
  or through the Inno Setup uninstall registry, stages `LICENSE`, `README.md` and the notices
  into the publish folder, and writes
  `artifacts/releases/TubeNest-<version>-win-x64-setup.exe`. It then regenerates
  `artifacts/releases/SHA256SUMS` so the installer is included. Use `-SkipPublish` to reuse an
  existing `artifacts/publish/win-x64` folder, or `-NoChecksums` to leave `SHA256SUMS` alone.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -SkipPublish
  ```

  The installer is per-user by default (`PrivilegesRequired=lowest`), offers an elevation option,
  creates a Start Menu shortcut, offers an unchecked desktop shortcut, shows the full `LICENSE`,
  and never deletes `%APPDATA%\TubeNest`. The silent install/upgrade/uninstall path is verified;
  the wizard's visual layout and an elevated all-users install are not.

## Icons and notices

- `Generate-AppIcon.ps1` — regenerates `src/TubeNest/Assets/logo.ico` (16/32/48/256 px,
  PNG-compressed entries) from `logo.png`. The generated `.ico` is committed.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-AppIcon.ps1
  ```

- `Generate-PlatformIcons.ps1` — regenerates the Linux hicolor PNG set (16–512 px) under
  `packaging/linux/icons` and the macOS `packaging/macos/TubeNest.icns` from `logo.png`.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-PlatformIcons.ps1
  ```

- `Generate-ThirdPartyNotices.ps1` — regenerates `THIRD-PARTY-NOTICES.txt` from the direct and
  transitive NuGet dependency graph, including declared licenses.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-ThirdPartyNotices.ps1
  ```

## Translation review

- `export-translation-review.ps1` — writes one CSV per catalog under the git-ignored
  `artifacts/i18n-review/` folder. Columns are `Key`, `English`, `Translation`, `Context`
  and `Status`. Status is `Machine-assisted - awaiting native review` for translated values,
  `Unchanged from English - verify it is intentional` for allow-listed terms,
  `Not applicable - this language only uses the CLDR other form` for the unused Japanese,
  Simplified Chinese and Korean plural slots, and `Missing - translate before review` for any
  other empty value. The script never marks a catalog as reviewed. The L3 catalogs use polite
  Japanese です/ます, concise neutral Simplified Chinese and polite Korean 합니다/하세요체.

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/export-translation-review.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/export-translation-review.ps1 -Language de,ru
  ```

  **Importing corrections:** edit the reviewed text into
  `src/TubeNest/Resources/Languages/<code>.json` (keep keys and `{0}` placeholders unchanged),
  run `dotnet test TubeNest.sln -c Debug` so the localization audits re-check parity, plurals,
  brand names and mixed scripts, then re-run this script so the CSV matches the corrected catalog.
  Only after that merge should a catalog be described as reviewed.

## Release workflow

`.github/workflows/release.yml` is not a local script. It runs on `v*` tags and manual dispatch,
builds the four targets on native runners, uploads the archives, regenerates `SHA256SUMS`, checks
the tag against `Directory.Build.props` and creates a **draft** GitHub Release. It does not sign
or publish automatically.
