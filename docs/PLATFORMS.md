# Platform support — TubeNest

Last updated: 2026-12-06 · Version: 0.2.1

TubeNest targets `net10.0` with Avalonia 12.1.6 and uses only cross-platform .NET APIs outside a
single, guarded Windows title-bar helper. This document states what has actually been verified,
not what is expected to work.

## Verification matrix

| Platform | Build | Automated tests | Real window run | Packaging |
|---|---|---|---|---|
| Windows 10/11 x64 | Verified locally | Verified locally (Debug and Release) | **Verified manually** | Portable ZIP verified; smoke test passed; Inno Setup installer built and silently tested |
| Linux x64 | Verified locally (cross-publish) and in CI | Headless suite in CI | **Not verified** | `tar.gz`, `.desktop`, hicolor icons and `install.sh` built; installation not run |
| macOS x64 (Intel) | Verified locally (cross-publish) and in CI | Headless suite in CI | **Not verified** | Raw ZIP cross-published; `.app` assembly script tested for structure only; not launched |
| macOS ARM64 (Apple silicon) | **Verified by external reviewer** (SDK 10.0.401) | **1501/1501 passed** (external reviewer, before the data-safety tests) | **Launched**; no full manual QA | Not verified |

“CI build only” means the GitHub Actions workflow restores, builds Release and runs the headless
Avalonia test suite. It does **not** open a GUI: the runner has no desktop session and the tests
never create a native window. The workflow has not yet been exercised on GitHub.

## Distribution status

### Windows x64 — primary supported platform

- **Primary:** `TubeNest-0.2.1-win-x64.zip` (portable, self-contained, no installer or .NET
  installation required).
- **Optional:** `TubeNest-0.2.1-win-x64-setup.exe`, built by Inno Setup 6.7.3 from
  `packaging/windows/TubeNest.iss` and `scripts/build-installer.ps1`. It is per-user by
  default with an elevation option, creates a Start Menu shortcut and an unchecked desktop
  shortcut, shows the full license, and never deletes `%APPDATA%\TubeNest`. The silent
  install/upgrade/uninstall path was verified; the wizard's visual layout and an elevated
  all-users install were not.
- **Signing:** the published build is unsigned. SmartScreen may warn on first launch; the README
  documents verification with `SHA256SUMS` and the **More info → Run anyway** path. Authenticode
  signing is not configured.
- **Verified:** publish succeeded; `scripts/smoke-test.ps1` confirmed the process stayed alive,
  wrote `TubeNest 0.2.1 starting`, exposed a 32×32 icon and shipped the third-party notices.
  Visual checks of the real window remain the owner's manual check.

### Linux x64 — build-only, unverified

- **Primary:** `TubeNest-0.2.1-linux-x64.tar.gz` containing the self-contained build, `README.md`,
  `LICENSE`, `THIRD-PARTY-NOTICES.txt`, `tubenest.desktop`, `install.sh` and hicolor icons
  from 16 to 512 px.
- **Install:** extract, `chmod +x TubeNest install.sh`, then run `./TubeNest` or `./install.sh`.
  The installer is per-user (no `sudo`): `~/.local/opt/tubenest`, `~/.local/share/applications`
  and `~/.local/share/icons/hicolor`.
- **Not verified:** the application has not been launched on a real Linux desktop; the `.desktop`
  entry, icon cache update and `install.sh` have not been run. AppImage and `.deb` are future
  work.
- **Known risk:** archives built on Windows lose the executable bit, so the README and the
  installer script document `chmod +x`. Wayland vs X11 input, drag and drop, and `xdg-open` are
  untested.

### macOS x64 / ARM64 — the app and tests run; the `.app` bundle is unverified

- **Cross-published archives:** the Windows-produced zips are raw publish folders, not `.app`
  bundles, and contain `README-macOS.txt` saying so.
- **Real bundle:** on a Mac, run `scripts/build-macos-app.sh` against a raw publish folder. It
  writes `Info.plist`, the runtime, README, LICENSE, notices and `TubeNest.icns`, and ad-hoc signs the
  bundle with `codesign --force --deep --sign -` unless `--no-sign` is passed. The release
  workflow is configured to build this bundle on `macos-15-intel` and `macos-15`.
- **Minimum OS:** `15.0`, the minimum supported by the pinned .NET 10 runtime
  ([.NET 10 supported OS](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)).
  macOS 14 is out of support.
- **Signing:** ad-hoc only. There is no Developer ID signature, no hardened runtime and no
  notarization. Gatekeeper may require **System Settings → Privacy & Security → Open Anyway**.
- **Not verified:** the assembled `.app` bundle has not been launched. An external reviewer
  started the built application from a source build, but did not run `build-macos-app.sh`,
  `sips`/`iconutil`, the ad-hoc signature or Gatekeeper. The bundle structure and `Info.plist`
  values were verified on Windows with a `--no-sign` assembly.

### External macOS Apple silicon review (2026-12-06)

An external reviewer built and ran the project on Apple silicon with .NET SDK 10.0.401 and
reported:

- the build succeeded;
- **1501 of 1501 tests passed** (a revision from before the data-safety regression tests);
- the application started.

This is **not** a full manual QA pass. Window rendering, DPI scaling, accessibility output,
Gatekeeper/notarization, Linux and the .app assembly script were not exercised by that review.
Treat macOS as "builds, tests and starts" only, and Linux as still unverified at runtime.

## What is intentionally platform-specific

| Concern | Implementation | Guard |
|---|---|---|
| Themed title bar and dark native frame | `Services/Platform/WindowsWindowChrome.cs` (`DwmSetWindowAttribute`) | P/Invoke is confined to this one class and only called by `WindowChrome.IsEnabled`, which uses `NullWindowChrome` on other systems. |
| Browser launch | `ExternalLauncher.LaunchUriAsync` uses Avalonia's `ILauncher`, then `Process.Start(UseShellExecute)` | All exceptions are caught and reported as `false`; the app never crashes when no browser exists. |
| Open data/log folder | `ExternalLauncher.OpenDirectoryAsync` uses Avalonia's launcher, then the documented shell command: `explorer.exe`, `open`, or `xdg-open` | Missing commands are caught (`Win32Exception`, `IOException`, `InvalidOperationException`) and reported as `false`. |
| Per-user data folder | `Persistence/AppDataPaths.cs` uses `Environment.SpecialFolder.ApplicationData` | Maps to `%APPDATA%`, `$XDG_CONFIG_HOME`/`~/.config`, and `~/Library/Application Support`. Debug builds use `TubeNest-Dev`; Release uses `TubeNest`. `TUBENEST_DATA_DIR` overrides both when set. |
| Single instance | `Infrastructure/SingleInstanceGuard.cs` uses an exclusive lock file | `FileStream` sharing semantics are identical on Windows, Linux and macOS; the OS releases the handle on exit, so a crash does not leave a permanent lock. |
| File path identity | `Persistence/JsonFileStore.cs` normalizes the lock key on Windows **and macOS** | Both default file systems are case-insensitive; Linux stays case-sensitive so distinct files never share a write gate. |
| File names inside archives and avatars | Avatar files are generated names; archive entry lookup is case-insensitive | User-supplied file names are never reused, so invalid characters and path traversal cannot escape the target folder. `LibraryArchiveReader` rejects case-only entry duplicates even on Linux. |
| Fonts | Inter is bundled through `Avalonia.Fonts.Inter` (`WithInterFont()`). `AppFontFallback` publishes a live `ContentFontFamily` chain with the existing UI font first, then the language chain from `LanguageRegistry`: Japanese uses Yu Gothic UI / Meiryo UI / Noto Sans CJK JP / Hiragino Sans; Simplified Chinese uses Microsoft YaHei UI / Noto Sans CJK SC / PingFang SC; Korean uses Malgun Gothic / Noto Sans CJK KR / Apple SD Gothic Neo. Arabic, Cyrillic and generic Noto fallbacks close the list. | Latin UI text needs no system font. Windows and macOS supply the CJK families; Linux needs `fonts-noto-cjk` (Debian/Ubuntu package; equivalent packages exist on other distributions) plus `fonts-noto-core` and `fonts-noto-arabic`. No large font is bundled. `CjkFontCoverageTests` resolves the chain through Skia on Windows and fails if any catalog character lacks a glyph; the actual rendered glyphs remain a manual owner check on every platform. |
| Globalization (ICU) | `InvariantGlobalization` is not enabled; `LocalizedFormat` uses the active catalog culture | Linux needs ICU (normally pulled in by the .NET runtime, package `libicu`). Without ICU, CLDR plurals, culture-aware sorting and Arabic date/number formatting degrade to invariant behavior. |
| Writing direction | `AppDirection` applies `FlowDirection` per window and on live language change; controls inherit it | Direction is an app-level decision, not read from the OS locale. Arabic mirrors the sidebar, toolbar, grids, dialogs and drag/drop feedback, and swaps Left/Right navigation; drop geometry itself stays in Avalonia's layout coordinate space, which the framework mirrors only when it renders. The Windows title bar keeps dragging, double-click maximize and Snap Layouts. |
| Custom title bar in RTL | `WindowChrome.axaml` draws the client-area strip with framework `WindowDrawnDecorations` roles; the window direction is inherited | Windows keeps the native caption roles (drag, Snap Layouts, system menu, accessibility). Linux and macOS use `NullWindowChrome` and native decorations, so their caption placement is entirely OS-controlled. The headless host does not instantiate `WindowDrawnDecorations`, so RTL caption placement remains an owner visual check; the framework roles are unchanged, so button behaviour is not. |
| Line endings | `.gitattributes` normalizes text files and forces LF for `*.sh` and `*.desktop` | Source files build the same on all three systems, and Unix scripts keep LF. |
| Theme and accent | Runtime theme dictionaries plus a token applier | No registry, no OS theme API on non-Windows; the "System" choice follows Avalonia's detected theme. |
| Icons | Windows `.ico`, Linux hicolor PNGs, macOS `.icns` | All are generated from `logo.png` by `scripts/Generate-AppIcon.ps1` and `scripts/Generate-PlatformIcons.ps1`. |

## Manual checks still required per platform

Before declaring a new platform supported, verify:

1. Launch the packaged app in a real desktop session; open and close every dialog.
2. Check light, dark and system themes, plus one custom accent in each.
3. Resize to the 900×640 minimum and at 100/125/150/200% DPI; check the toolbar reflow, card grid
   and sidebar footer.
4. Drag a channel card and a category; check the drop indicator and persisted order after restart.
5. Use the keyboard only: `Ctrl+F`, `Ctrl+N`, arrows, `Space`, `Enter`, `Menu`/`Shift+F10`,
   `Delete`, `Esc`; confirm the focus ring is visible and focus returns after dialogs.
6. Add a channel with a local avatar; export the library, import it, and restore a backup.
7. Select Arabic and confirm the whole window mirrors: sidebar on the right, grid fills from the
   right, dialogs and menus are mirrored, Left/Right follow visual order, and a dragged card lands
   on the previewed ghost. Check that Arabic joins correctly and that CJK/Cyrillic text is not
   rendered as empty boxes.
8. Select Japanese, Simplified Chinese and Korean in turn. Confirm the UI switches live without a
   restart, kana/Han/Hangul render with the documented family, buttons and tabs do not clip the
   taller CJK line box, and a long unbroken CJK channel or category name wraps or ellipsizes
   instead of widening the window. Reopen the app and confirm the saved language and font chain
   are restored.
9. With a real Japanese, Chinese or Korean IME active, type into channel search, category search,
   the add/edit channel fields, the API key field and the category picker. Confirm the composition
   string appears, the list does not filter on it, Enter commits the characters without loss, and
   Escape cancels only the composition.
10. Open a channel in the default browser and open the data folder from About.
11. Start a second instance and confirm the single-instance notice appears.
12. Check the application icon, window icon and native title bar.
13. On Linux, run `install.sh`, confirm the menu entry and icons, then uninstall by removing the
    documented folders.
14. On macOS, confirm Gatekeeper behavior, the Dock icon and the ad-hoc signature.

## Known platform risks

- **Linux:** Wayland vs X11 input and drag-and-drop can differ; the folder fallback assumes
  `xdg-open` is installed. Case-sensitive file systems are handled conservatively. The tar.gz
  built on Windows loses the executable bit.
- **macOS:** `macos-latest` runners are ARM64 at the time of writing, so the CI build is not an
  x64 test. The context-menu key is rarely present on Apple keyboards; `Shift+F10` is the
  documented alternative. The app is ad-hoc signed and not notarized. The release workflow uses
  `macos-15-intel` for `osx-x64` and `macos-15` for `osx-arm64`, but it has not run yet.
- **All platforms:** screen-reader output and DPI scaling are not exercised by the headless suite.
- **Windows:** the build and the installer are unsigned; SmartScreen may warn. The installer's
  silent install, upgrade and uninstall paths are verified; its wizard visuals, SmartScreen on a
  fresh machine and an elevated all-users install are not.
- **Publish artefacts:** CI builds and tests but intentionally does not publish. Publishing is
  done by `scripts/publish.ps1`, `scripts/publish.sh` or the tag-driven release workflow.
