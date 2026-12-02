# Platform support — TubeNest

Last updated: 2026-12-02 · Version: 0.1.0

TubeNest targets `net10.0` with Avalonia 12.1.6 and uses only cross-platform .NET APIs outside a
single, guarded Windows title-bar helper. This document states what has actually been verified,
not what is expected to work.

## Verification matrix

| Platform | Build | Automated tests | Real window run | Notes |
|---|---|---|---|---|
| Windows 10/11 x64 | Verified locally | Verified locally (Debug and Release) | **Verified manually** | Full UI, theming, dialogs, drag and drop, file pickers, browser and Explorer launch. |
| Linux x64 | CI build only (workflow added, first run pending) | Headless suite in CI (workflow added, first run pending) | **Not verified** | X11/Wayland session, system theme integration and file manager launch remain untested. |
| macOS (CI runner arch) | CI build only (workflow added, first run pending) | Headless suite in CI (workflow added, first run pending) | **Not verified** | Native title bar, menu-key behaviour, Gatekeeper and notarisation remain untested. |

"CI build only" means the GitHub Actions workflow is configured to run a Release restore, build
and the headless Avalonia test suite. The workflow has not executed yet (it runs on the first
push), and it does **not** open a GUI: the runner has no desktop session and the tests never
create a native window.

## What is intentionally platform-specific

| Concern | Implementation | Guard |
|---|---|---|
| Themed title bar and dark native frame | `Services/Platform/WindowsWindowChrome.cs` (`DwmSetWindowAttribute`) | P/Invoke is confined to this one class and only called by `WindowChrome.IsEnabled`, which uses `NullWindowChrome` on other systems. |
| Browser launch | `ExternalLauncher.LaunchUriAsync` uses Avalonia's `ILauncher`, then `Process.Start(UseShellExecute)` | All exceptions are caught and reported as `false`; the app never crashes when no browser exists. |
| Open data/log folder | `ExternalLauncher.OpenDirectoryAsync` uses Avalonia's launcher, then the documented shell command: `explorer.exe`, `open`, or `xdg-open` | Missing commands are caught (`Win32Exception`, `IOException`, `InvalidOperationException`) and reported as `false`. |
| Per-user data folder | `Persistence/AppDataPaths.cs` uses `Environment.SpecialFolder.ApplicationData` | Maps to `%APPDATA%`, `$XDG_CONFIG_HOME`/`~/.config`, and `~/Library/Application Support`. Debug builds use `TubeNest-Dev`; Release uses `TubeNest`. |
| Single instance | `Infrastructure/SingleInstanceGuard.cs` uses an exclusive lock file | `FileStream` sharing semantics are identical on Windows, Linux and macOS; the OS releases the handle on exit, so a crash does not leave a permanent lock. |
| File path identity | `Persistence/JsonFileStore.cs` normalizes the lock key on Windows **and macOS** | Both default file systems are case-insensitive; Linux stays case-sensitive so distinct files never share a write gate. |
| File names inside archives and avatars | Avatar files are generated names; archive entry lookup is case-insensitive | User-supplied file names are never reused, so invalid characters and path traversal cannot escape the target folder. `LibraryArchiveReader` rejects case-only entry duplicates even on Linux. |
| Fonts | Inter is bundled through `Avalonia.Fonts.Inter` (`WithInterFont()`) | Missing glyphs fall back through the platform font stack; no system font is required for Latin UI text. |
| Line endings | `.gitattributes` normalizes text files | Source files build the same on all three systems. |
| Theme and accent | Runtime theme dictionaries plus a token applier | No registry, no OS theme API on non-Windows; the "System" choice follows Avalonia's detected theme. |

## Manual checks still required per platform

Before declaring a new platform supported, verify:

1. Launch the app in a real desktop session; open and close every dialog.
2. Check light, dark and system themes, plus one custom accent in each.
3. Resize to the 900×640 minimum and at 100/125/150/200% DPI; check the toolbar reflow, card grid
   and sidebar footer.
4. Drag a channel card and a category; check the drop indicator and persisted order after restart.
5. Use the keyboard only: `Ctrl+F`, `Ctrl+N`, arrows, `Space`, `Enter`, `Menu`/`Shift+F10`,
   `Delete`, `Esc`; confirm the focus ring is visible and focus returns after dialogs.
6. Add a channel with a local avatar; export the library, import it, and restore a backup.
7. Open a channel in the default browser and open the data folder from About.
8. Start a second instance and confirm the single-instance notice appears.
9. Check the application icon, window icon and native title bar.

## Known platform risks

- **Linux:** Wayland vs X11 input and drag-and-drop can differ; the folder fallback assumes
  `xdg-open` is installed. Case-sensitive file systems are handled conservatively.
- **macOS:** `macos-latest` runners are ARM64 at the time of writing, so the CI build is not an
  x64 test. The context-menu key is rarely present on Apple keyboards; `Shift+F10` is the
  documented alternative. Packaging, signing and notarisation are out of scope until Phase 10.
- **All platforms:** screen-reader output and DPI scaling are not exercised by the headless suite.
- **No publish profiles yet:** Phase 10 adds them. CI intentionally does not publish artefacts.
