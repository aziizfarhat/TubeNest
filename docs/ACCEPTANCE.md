# Acceptance criteria — TubeNest 0.2.1

Last updated: 2026-12-06 · Version: 0.2.1 · Status: **data-safety patch release prepared; release not tagged, pushed or published**

This document checks the 0.2.1 acceptance criteria from the master prompt against the repository.
The master prompt lists **23 semicolon-separated criteria**. To make each one independently
checkable, five composite items were split into separate rows, giving **28 rows**:

| Master-prompt item | Rows here | Split |
|---|---|---|
| 11 — channel drag-and-drop in both views and between categories | 11, 12 | both views / between categories |
| 13 — search, filters, favorites and sorting | 14, 15, 16, 17 | one row per capability |
| 14 — light/dark/system themes and accent customization | 18, 19 | themes / accent |

All other items map one-to-one. The original 23 items are covered without omission or addition.

**Status legend**

- **Met** — implemented and verified by automated tests and/or a recorded manual check.
- **Met, with caveat** — implemented, but part of the claim depends on an optional service or an
  unverified platform.
- **Unverified** — implemented or packaged but not exercised in the required environment.

## Verification environment

| Item | Value |
|---|---|
| Date | 2026-12-06 |
| Host | Windows 11 x64, .NET SDK 10.0.401 |
| Debug build | `dotnet build TubeNest.sln --no-incremental` — **0 warnings, 0 errors** |
| Debug tests | `dotnet test TubeNest.sln` - **1519 passed, 0 failed, 0 skipped** |
| Release build | `dotnet build TubeNest.sln -c Release --no-incremental` — **0 warnings, 0 errors** |
| Release tests | `dotnet test TubeNest.sln -c Release` - **1512 passed, 0 failed, 0 skipped** |
| Publish | All four RIDs published from Windows; archives and `SHA256SUMS` produced |
| Windows smoke test | Process stayed alive, startup log contained `TubeNest 0.2.1 starting`, icon 32×32, notices present |

The 7-test difference between Debug and Release is expected: Debug-only seed tests are compiled
out of Release. No test is skipped in either configuration.

## The 28 checks

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | App named **TubeNest** showing version **0.2.1** | **Met** | `Directory.Build.props` defines `$(Version)` once; `Infrastructure/AppInfo.cs` reads it; sidebar and About show `v0.2.1`; `AppInfoTests.cs`, `AboutViewModelTests.cs`; the Windows smoke test matches the startup log against the MSBuild version. |
| 2 | C# + Avalonia + clean MVVM | **Met** | `src/TubeNest/TubeNest.csproj` (`net10.0`, Avalonia 12.1.6), `App.axaml`, `ViewModels/`, `Views/`, a single composition root in `Infrastructure/CompositionRoot.cs`; no service locator outside the documented localization host. Build is warning-free. |
| 3 | English default, French and Arabic available; L2 adds Italian, German, Spanish, Brazilian Portuguese, Russian and Ukrainian; L3 adds Japanese, Simplified Chinese and Korean | **Met, with caveat** | `Resources/Languages/` holds twelve catalogs: `en`, `fr`, `ar`, `it`, `de`, `es`, `pt-BR`, `ru`, `uk`, `ja`, `zh-CN` and `ko`. English has 419 keys; the three CJK catalogs have 409 because CLDR selects only `other` for their counted strings. `LanguageRegistry.cs` declares direction, plural rule, native name and a font fallback chain; `PluralRules.cs` implements CLDR categories; `LocalizationAuditTests.cs` checks key/placeholder parity, per-language plural completeness, non-empty values, the untranslated allow-list, mixed scripts adapted to CJK and brand names; `PluralBoundaryTests.cs`, `CultureSortingTests.cs`, `TextNormalizationTests.cs` and `ImeCompositionTests.cs` cover the L2/L3 behaviour; `LocalizationTests.cs`, `LanguageRegistryTests.cs` and `ShellTests.cs` prove live switching, fallback (including the deliberate Traditional Chinese fallback to English) and region resolution; `RtlLayoutTests.cs`, `RealLanguageLayoutTests.cs` and `CjkFontCoverageTests.cs` prove live mirroring, drop parity, minimum-size layouts and Windows glyph coverage. The nine catalogs added in passes L2 and L3 are machine-assisted and awaiting native review; this is stated in the README and the review CSV. |
| 4 | 18 translated built-in categories | **Met (exceeded)** | The original master prompt asked for 18; the app now has **35** built-ins with names in all twelve shipped languages plus all 66 icon labels in every catalog. `BuiltInCategoriesTests.cs` asserts 35, unique IDs and the L2/L3 names; the localization audit covers the rest. |
| 5 | Custom categories with mandatory BaseName and BaseName fallback | **Met** | `Models/Category.cs`, `Services/Categories/CategoryValidator.cs`, `CategoryCatalog.cs`; `CategoryValidatorTests.cs`, `CategoryCatalogTests.cs`, `CategoryDialogViewModelTests.cs`, `CategoryTests.cs` cover validation, translation lookup and fallback to BaseName. |
| 6 | Automatic add with API and manual add always possible | **Met, with caveat** | Manual add is the default path and needs no key (`ChannelDialogViewModelTests.cs`, `ChannelManagerTests.cs`). Automatic lookup is tested with a fake API (`ChannelManagerYouTubeTests.cs`, `ChannelEditorYouTubeTests.cs`, `YouTubeServiceTests.cs`). The API path requires the user's own key; it degrades to manual add when absent. |
| 7 | Metadata and avatars retrieved when the API works | **Met, with caveat** | `ChannelManagerYouTubeTests.cs`, `ChannelRefreshTests.cs`, `AvatarDownloaderTests.cs`; metadata refresh previews changes and preserves user notes/category. Requires a valid API key; without one the manual fields and local avatar remain available. |
| 8 | Channel editing | **Met** | `ChannelDialogViewModelTests.cs`, `ChannelManagerTests.cs`, `IntegrationFlowTests.cs`; name, URL, handle, category, description, notes and local avatar are editable. |
| 9 | Duplicate detection | **Met** | `ChannelDuplicateTests.cs`, `ChannelManagerYouTubeTests.cs`; channel ID first, normalized URL second, with a localized duplicate message. |
| 10 | Working grid and list views | **Met** | `Views/` grid and list templates share the shell view model; `ShellTests.cs`, `PerformanceTests.cs`, `ChannelViewModelTests.cs` cover switching, virtualization, selection and empty states. |
| 11 | Channel drag-and-drop in both views | **Met** | `ChannelDragDropTests.cs`, `ChannelDragPayloadTests.cs`, `ChannelDropGeometryTests.cs`, `ChannelDropLayoutTests.cs`, `ChannelDropPreviewTests.cs`; grid and list use the same private payload and insertion slot. `KeyboardAccessibilityTests.cs` covers the no-mouse equivalent. |
| 12 | Channel drag-and-drop between categories | **Met** | `ChannelDragDropTests.cs`, `ChannelOrganizationTests.cs`, `IntegrationFlowTests.cs`; dropping on a sidebar category moves one channel or a whole selection, in any sort, and persists after restart. |
| 13 | Category reordering | **Met** | `CategorySortingTests.cs`, `CategoryManagerTests.cs`, `IntegrationFlowTests.cs`; drag reordering and the Personalized sort are persisted in `categories.json`. |
| 14 | Search | **Met** | `ChannelSearchTests.cs`, `CategoryFilterTests.cs`; instant, case- and accent-insensitive search over name, handle, description and notes, with a clearable box and keyboard shortcut. |
| 15 | Filters | **Met** | `CategoryFilterTests.cs`, `ChannelOrganizationTests.cs`, `MainWindowViewModelTests.cs`; All, Favorites, each category, Uncategorized and the live sidebar category filter. |
| 16 | Favorites | **Met** | `ChannelManagerTests.cs`, `ChannelOrganizationTests.cs`, `ShellTests.cs`; favorite toggle, favorite filter, filled/outline state and group action. |
| 17 | Sorting | **Met** | `ChannelOrderingTests.cs`, `ChannelRankingTests.cs`, `CategorySortingTests.cs`; Personalized, Name A–Z, Name Z–A, Newest and Oldest, with one personalized rank preserved across temporary sorts. |
| 18 | Light / dark / system themes | **Met** | `ThemeServiceTests.cs`, `ThemeContrastTests.cs`, `SettingsViewModelTests.cs`; theme resources in `Resources/Themes/`, instant application, persisted choice. |
| 19 | Accent customization | **Met** | `AccentServiceTests.cs`, `AccentTests.cs`, `AccentApplierTests.cs`, `ThemeContrastTests.cs`; eight presets plus a custom `#RRGGBB` value, applied instantly with readable on-accent text. |
| 20 | JSON autosave surviving restarts | **Met** | `ChannelLibraryPersistenceTests.cs`, `StartupPersistenceTests.cs`, `IntegrationFlowTests.cs`, `JsonFileStoreTests.cs`; atomic writes, serialized saves, shutdown flush, corruption recovery, restart round-trip. |
| 21 | Local avatar cache | **Met** | `AvatarCacheTests.cs`, `AvatarCleanupTests.cs`, `AvatarDownloaderTests.cs`; validated local images, 5 MB limit, safe names, lazy decode, bounded cache, placeholder fallback and export inclusion. |
| 22 | Full ZIP export/import | **Met** | `LibraryArchiveExportTests.cs`, `LibraryArchiveImportTests.cs`, `LibraryArchiveValidationTests.cs`, `LibraryBackupAndRollbackTests.cs`, `LibraryImportSafetyTests.cs`, `LibraryTransferViewModelTests.cs`, `IntegrationFlowTests.cs`; preview, validation, merge/replace, duplicates, automatic backup and report. |
| 23 | API credentials excluded from exports and backups | **Met** | `LibraryArchiveExportTests.cs`, `LibraryBackupAndRollbackTests.cs`, `SecretsStoreTests.cs`, `IntegrationFlowTests.cs`; `secrets.json` is never read by the archive writer, and the restricted settings file contains no key. |
| 24 | Offline operation for local data | **Met** | `ChannelManagerTests.cs`, `ChannelDialogViewModelTests.cs`, `StartupPersistenceTests.cs`; the library opens, searches, edits, reorders, exports and imports with no network. `YouTubeServiceTests.cs` covers typed network failures without crashing. |
| 25 | None of the excluded features | **Met** | A repository search for `TrayIcon`, `NotifyIcon`, `LastVisited`, `ViewingHistory`, `Reminder`, `BackgroundMonitor`, `OAuth` and `Login` in `src/` returns no matches. The data models contain no history or last-visited fields, and the app has no background monitor, tray icon or Google login. |
| 26 | Publish configs for all four targets | **Met, with caveat** | Four `.pubxml` profiles, `scripts/publish.ps1`, `scripts/publish.sh`, and `.github/workflows/release.yml`. All four RIDs published successfully on Windows. Only the Windows build was launched; Linux and macOS runtime behavior is unverified. |
| 27 | Tests pass with no known blocking errors | **Met** | 1519 Debug / 1512 Release passed, 0 failed, 0 skipped; builds have 0 warnings and 0 errors. Known limitations are documented in [DEVELOPMENT.md](../DEVELOPMENT.md#known-issues-and-limitations); none blocks 0.2.1. |
| 28 | Platform support documented honestly | **Met** | [PLATFORMS.md](PLATFORMS.md), the README platform table and the DEVELOPMENT known-issues list state Windows as manually verified and Linux/macOS as build-only and unverified. Packaging and signing limits are explicit. |

## Packaging verification

### Produced on 2026-12-06

| Archive | Size | SHA-256 |
|---|---|---|
| `TubeNest-0.2.1-win-x64.zip` | 47.9 MiB | `57c5db4c334aa4ee9ad0bd5c298da157714e4d067a065d963b580f17ab6d15a4` |
| `TubeNest-0.2.1-linux-x64.tar.gz` | 46.1 MiB | `79f035402154bee51d6d4e304fc67c62b00fdc552e607e7f31e8f65ecac0d8e5` |
| `TubeNest-0.2.1-osx-x64.zip` | 47.7 MiB | `f4d8cccf698c1f5681e88d18fe5a2b6d8baab59b8bc7faa671d34163aae52389` |
| `TubeNest-0.2.1-osx-arm64.zip` | 45.6 MiB | `43f6f9e439cf1c529bb37b98b34487e2d295c97eca8b3f0599ff50b682ba16b2` |
| `TubeNest-0.2.1-win-x64-setup.exe` | 36.3 MiB | `30ba65290baec5ac91c23a1010ec5b2f8040d50a703e3fad01619489c26a06ec` |

`artifacts/releases/SHA256SUMS` contains the same five hashes. The archives are git-ignored and
were not committed. `artifacts/releases` contains only the `0.2.1` set; the earlier `0.2.0`
archives were removed before this publish.

Every ZIP entry name uses a forward slash (`/`), the separator the format requires. `publish.ps1`
writes the entries explicitly and rejects an archive that contains a backslash, so macOS and Linux
extraction keeps the `TubeNest-0.2.1-<rid>` folder structure instead of flattening it.

### Windows x64 — verified

- All four RIDs were published with `scripts/publish.ps1`; the `win-x64` archive was then
  smoke-tested.
- `scripts/smoke-test.ps1` launched the published executable with an isolated
  `TUBENEST_DATA_DIR`, confirmed the process stayed alive, found the startup line
  `TubeNest 0.2.1 starting (PID …)`, extracted a 32×32 application icon, and found
  `THIRD-PARTY-NOTICES.txt`.
- The real desktop window, visual layout and DPI scaling remain the owner's manual check. The
  smoke test deliberately does not claim to replace it.

### Linux x64 — build only

- Cross-published successfully on Windows; the `tar.gz` contains the executable, `README.md`,
  `LICENSE`, `THIRD-PARTY-NOTICES.txt`, `tubenest.desktop`, `install.sh` and hicolor icons from
  16 to 512 px. The archive contents were listed and checked after publishing.
- The executable bit is lost when the archive is built on Windows, so the README documents
  `chmod +x TubeNest install.sh`.
- Not launched on a Linux desktop; `install.sh` and the `.desktop` entry are unverified.

### macOS x64 / ARM64 — build only

- Both RIDs cross-published successfully. On Windows the archives are raw publish folders plus
  `README-macOS.txt`; they are not `.app` bundles.
- `scripts/build-macos-app.sh --no-sign` was run with Git Bash on Windows against the `0.2.1`
  `osx-arm64` publish folder to validate the assembly logic. The resulting bundle contained
  `Info.plist` (bundle id `io.github.aziizfarhat.tubenest`, version `0.2.1`, minimum macOS `15.0`,
  executable `TubeNest`, icon `TubeNest.icns`), the runtime, `README.md`, `LICENSE` and the notices.
- The native `sips`/`iconutil` icon generation, ad-hoc signing and Gatekeeper behavior require a
  Mac and remain unverified. Notarization and Developer ID signing are documented future work.
- An external reviewer built, tested and started the project on Apple silicon with SDK 10.0.401.
  The report is recorded exactly in [PLATFORMS.md](PLATFORMS.md): 1501/1501 tests passed on a
  revision from before the data-safety tests. It is not a full manual QA pass.

### Optional Windows installer — verified silently

`packaging/windows/TubeNest.iss` and `scripts/build-installer.ps1` were compiled with Inno Setup
6.7.3 into `TubeNest-0.2.1-win-x64-setup.exe`. The installer is per-user by default, offers an
elevation option, creates a Start Menu shortcut and an unchecked desktop shortcut, shows the full
`LICENSE`, registers an uninstaller and never deletes `%APPDATA%\TubeNest`. Its `ProductVersion`
metadata is `0.2.1`.

The silent test installed `0.2.0` into a temporary folder, installed `0.2.1` over it, verified the
executable version changed from `0.2.0.0` to `0.2.1.0`, smoke-tested the upgraded installation
with an isolated `TUBENEST_DATA_DIR`, uninstalled silently, and checked that the executable,
Start Menu shortcut and uninstall registry entry were removed. The real `%APPDATA%\TubeNest`
profile was byte-for-byte unchanged throughout. `0.2.1` was then installed at the default
per-user `%LOCALAPPDATA%\Programs\TubeNest` path; the profile stayed unchanged.

The portable ZIP remains the primary method. The wizard's visual layout, SmartScreen on a fresh
machine and an elevated all-users install were not verified.

## What remains unverified

These items are intentionally not claimed as verified:

1. Launching TubeNest on a real Linux desktop, including Wayland/X11 input and `xdg-open`.
2. Running `install.sh`, the `.desktop` entry and the hicolor icons on Linux.
3. Launching `TubeNest.app` on a Mac, native `.icns` generation, ad-hoc signing and Gatekeeper.
4. The installer wizard's visual layout, SmartScreen on a fresh machine and an elevated
   all-users install. The silent install/upgrade/uninstall path is verified.
5. Executing the GitHub release workflow on GitHub and creating a real draft release.
6. DPI scaling at 100/125/150/200%, real screen-reader announcements and native menu behavior.
7. Code signing (Authenticode) and notarization; neither is configured.
8. Visual inspection of the real desktop window and refreshed screenshots; the headless test
   host cannot capture a window.
9. Native review of the nine machine-assisted catalogs added in passes L2 and L3.

## How to re-run the checks

```powershell
# build and tests
dotnet build TubeNest.sln --no-incremental
dotnet test  TubeNest.sln
dotnet build TubeNest.sln -c Release --no-incremental
dotnet test  TubeNest.sln -c Release

# publish all four targets and write SHA256SUMS
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1

# isolated Windows runtime smoke test
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/smoke-test.ps1
```

```bash
# Linux/macOS publish
./scripts/publish.sh
./scripts/publish.sh --rid linux-x64

# macOS .app assembly (on a Mac)
./scripts/build-macos-app.sh --publish-dir artifacts/publish/osx-arm64 --output artifacts/macos
```

No command in this document tags a release or uploads an artifact. Publishing a release remains a
separate, explicit owner decision.
