# TubeNest — Quality assurance (Phase 9b, Phase 10 and data safety)

Last updated: 2026-12-06 · Version: 0.2.1

This document records what is tested, what is deliberately not tested, how the application
behaves when the environment fails, and the measurements taken on the synthetic large library.
It covers the Phase 9a audit, the Phase 9b accessibility and CI pass, and the Phase 10 packaging
checks.

## Test suite

| Configuration | Result |
|---|---|
| `dotnet build TubeNest.sln --no-incremental` | 0 warnings, 0 errors |
| `dotnet test TubeNest.sln` (Debug) | **1519 passed, 0 failed, 0 skipped** |
| `dotnet build TubeNest.sln -c Release --no-incremental` | 0 warnings, 0 errors |
| `dotnet test TubeNest.sln -c Release` | **1512 passed, 0 failed, 0 skipped** (the 7 seed-only tests are compiled out) |

Every test runs against temporary directories. No test reads or writes the real user profile,
depends on the system clock, or reaches the network; the YouTube API and avatar downloader are
replaced by deterministic fakes.

## Packaging checks (Phase 10)

| Check | Result |
|---|---|
| Version flow from `Directory.Build.props` to assembly, file, manifest, About and archives | `AppInfoTests` and the smoke test pass |
| All four self-contained Release publishes | Succeeded on Windows for `win-x64`, `linux-x64`, `osx-x64`, `osx-arm64` |
| Archive contents | `README.md`, `LICENSE` and notices in every archive; Linux also has `.desktop`, icons and `install.sh`; macOS has `README-macOS.txt`; ZIP entries use `/` separators (verified, with a guard in `publish.ps1`) |
| `SHA256SUMS` | Generated and matches the four archives plus the Windows installer |
| Windows runtime smoke test | Process alive; startup log matches `0.2.1`; icon 32×32; notices present |
| macOS `Info.plist` | Bundle id, version `0.2.1`, minimum macOS `15.0`, executable and icon checked by assembling `osx-arm64` with `--no-sign` on Windows; not launched |
| Windows installer | Inno Setup 6.7.3 built the setup executable with `ProductVersion` `0.2.1`; silent temp install of `0.2.0`, upgrade to `0.2.1`, isolated smoke test, silent uninstall, shortcut/registry cleanup, unchanged real `%APPDATA%\TubeNest`, then a default per-user `0.2.1` install |
| Release-only content | No `DevSeedData`, `Sample data`, `sampleBadge` or `PseudoLocalization` test code in the Release or published assemblies; no `secrets.json` in publish output. (The three-letter `qps` code is not used as a scan token because it collides with random bytes in the embedded logo images.) |
| Secrets scan | No API-key or private-key patterns in published application files; only obvious test fixtures appear in the test assembly |
| Linux runtime and `install.sh` | **Not verified** |
| macOS `.app` launch, signing and Gatekeeper | **Not verified** (structure and `Info.plist` checked on Windows) |
| Installer wizard visuals, SmartScreen and elevated install | **Not verified** (silent per-user path is verified) |
| Release workflow on GitHub | **Not run** (YAML parsed locally) |

See [ACCEPTANCE.md](ACCEPTANCE.md) for the full criterion-by-criterion evidence.

## Coverage by area

| Area | Primary test files | Gaps found in the audit | Status |
|---|---|---|---|
| YouTube URL parsing | `YouTubeUrlParserTests.cs` | None. Handles, `/c/`, `/user/`, `/channel/`, bad schemes, whitespace and malformed IDs are covered. | Complete |
| Duplicate detection | `ChannelDuplicateTests.cs`, `ChannelManagerYouTubeTests.cs` | No end-to-end duplicate assertion after a restart. The import flow covers duplicate strategies instead. | Complete for Phase 8 semantics |
| Category localization fallback | `LocalizationTests.cs`, `LocalizationFormatTests.cs`, `CategoryCatalogTests.cs` | None. Missing translation keys fall back to English, then to the key. | Complete |
| L2 language catalogs | `LocalizationAuditTests.cs`, `PluralBoundaryTests.cs`, `CultureSortingTests.cs`, `TextNormalizationTests.cs`, `LanguageRegistryTests.cs`, `RealLanguageLayoutTests.cs` | None outstanding for pass L2. The six catalogs have exact key/placeholder parity, CLDR boundary coverage, culture-aware A-Z order, search folding and real-catalog layout at default/minimum size. Native review is **not** claimed; `scripts/export-translation-review.ps1` produces the review CSV. | Machine-assisted, awaiting native review |
| L3 CJK catalogs (Japanese, Simplified Chinese, Korean) | `LocalizationAuditTests.cs`, `LocalizationTests.cs`, `LanguageRegistryTests.cs`, `TextNormalizationTests.cs`, `CultureSortingTests.cs`, `RealLanguageLayoutTests.cs`, `CjkFontCoverageTests.cs`, `ImeCompositionTests.cs` | None outstanding in the automated suite. Each catalog has 409 keys (the English set minus the ten unused non-`Other` plural variants), identical placeholders, script-specific audits, full-width search folding, CJK layout at default/minimum size, live font-chain switching and Skia glyph coverage on Windows. Native IME behaviour, real glyph rendering on Linux/macOS and native review remain manual; neither is claimed. | Machine-assisted, awaiting native review |
| Category management | `CategoryManagerTests.cs`, `CategoryValidatorTests.cs`, `CategoryCatalogTests.cs`, `CategoryStoreTests.cs`, `CategoryDialogViewModelTests.cs` | Deletion with channel reassignment was only unit-tested. Added restart-persisted coverage in `IntegrationFlowTests`. | Complete |
| JSON serialization / deserialization | `JsonFileStoreTests.cs`, `ChannelStoreTests.cs`, `CategoryStoreTests.cs`, `SettingsStoreTests.cs`, `SecretsStoreTests.cs` | None. Round-trips, enum names, schema versions and defaults are covered. | Complete |
| JSON corruption recovery | `JsonFileStoreTests.cs`, `ChannelStoreTests.cs`, `CategoryStoreTests.cs` | None. Invalid JSON is copied to a timestamped `.bak` before recovery; partially broken channel documents keep the readable entries. | Complete |
| Channel persistence | `ChannelLibraryPersistenceTests.cs`, `ChannelStoreTests.cs`, `StartupPersistenceTests.cs`, `IntegrationFlowTests.cs` | Startup with a missing, empty and unwritable data folder was not covered. Added three cases to `StartupPersistenceTests`. | Complete |
| Import / export | `LibraryArchiveExportTests.cs`, `LibraryArchiveImportTests.cs`, `LibraryArchiveValidationTests.cs`, `LibraryBackupAndRollbackTests.cs`, `LibraryImportSafetyTests.cs`, `LibraryTransferViewModelTests.cs` | A full export → clean-profile import round-trip through the composition root was missing. Added to `IntegrationFlowTests`. | Complete |
| Image path handling | `AvatarCacheTests.cs`, `AvatarCleanupTests.cs`, `AvatarDownloaderTests.cs` | Corrupted and vanished avatars now fall back to the letter placeholder through the lazy provider; covered indirectly by `PerformanceTests` and `ChannelViewModelTests`. | Complete |
| Sorting / filtering | `ChannelOrderingTests.cs`, `ChannelRankingTests.cs`, `ChannelSearchTests.cs`, `CategoryFilterTests.cs`, `CategorySortingTests.cs`, `ChannelOrganizationTests.cs` | None. Search normalization, category and favorites filters and contextual category sort are covered. | Complete |
| Custom order persistence | `ChannelRankingTests.cs`, `ChannelRankMigrationTests.cs`, `ChannelOrganizationTests.cs` | Reorder → restart was missing. Added to `IntegrationFlowTests` (add, edit, reorder, restart). | Complete |
| Virtualized presentation | `ShellTests.cs`, `PerformanceTests.cs` | Grid and list previously realized the whole library. Replaced by flattened, virtualized rows. | Complete |
| Single instance | `SingleInstanceGuardTests.cs` | New guard: held lock, stale marker, unavailable folder. | Complete |
| Global error dialog | `UnexpectedErrorViewModelTests.cs` | New: localization, redaction, copy feedback. | Complete |
| Log rotation and redaction | `AppLogTests.cs` | New: bounded rotation, save failures, API status only. | Complete |
| UI-thread guard | `UiThreadDiagnosticsTests.cs` | New: off-thread observable mutations throw when the probe is enabled. | Complete |

### Required integration flows (`IntegrationFlowTests.cs`)

1. Add two channels, edit one, reorder them, restart, export the archive, import it into a clean
   profile, restart again — names, notes, category and order are identical in both profiles.
2. Refresh metadata from a mocked API through `MainWindowViewModel.RefreshMetadataAsync`; the
   confirmation callback runs exactly once, the metadata is applied and survives a restart while
   user-owned notes are untouched.
3. Delete a category with channel reassignment; the category is gone and the channel points at
   the reassignment target after a restart.

## Robustness matrix

| Condition | Behaviour | Verified by |
|---|---|---|
| Disk full / quota exceeded | The save task records the failure, writes a one-line `Save failed (IOException)` entry and raises the normal banner; the in-memory library stays usable. | `AppLogTests`, `ChannelLibraryPersistenceTests` |
| Permission denied / read-only data folder | Startup succeeds read-only. Persistence reports failures without crashing; the single-instance guard starts without a lock. | `StartupPersistenceTests`, `SingleInstanceGuardTests` |
| Data folder missing | Defaults are used and no file is created until the first real change. | `StartupPersistenceTests` |
| Data folder empty | Built-in categories and default settings are used; nothing is written at startup. | `StartupPersistenceTests` |
| Path too long / unsupported path | `AvatarCache.Resolve` returns `null`, so the placeholder is shown; stores surface the failure as a save error. | `AvatarCacheTests`, `JsonFileStoreTests` |
| Locked file during save | The atomic temp-file replace fails cleanly and is reported; the previous file remains intact. | `JsonFileStoreTests`, `ChannelStoreTests` |
| File exists but cannot be read at startup | After three short retries the store reports `Failed`, a best-effort `.bak` copy is made, the main window is replaced by the blocking recovery screen and nothing is written until Retry succeeds. | `DataSafetyTests`, `StartupPersistenceTests` |
| Save failure (disk full, read-only, denied) | The change stays in memory, `LastError` and `HasUnsavedChanges` are set, the persistent banner offers Retry, and closing offers Retry or Quit anyway. | `DataSafetyTests`, `ChannelLibraryPersistenceTests`, `SettingsServiceTests`, `CategoryManagerTests` |
| Recovered or failed channel/category load | The library starts empty, never from Debug sample data; a recovered file shows a non-blocking notice. | `DataSafetyTests`, `ChannelLibraryFactoryTests` |
| Recovered or failed settings/secrets load | Defaults are used in memory, the original file is preserved and a non-blocking notice is shown. | `DataSafetyTests`, `StartupPersistenceTests` |
| Failed channel write before an avatar change | The new in-memory value is kept for retry, but the old avatar file is only deleted after a successful write. | `DataSafetyTests` |
| Unexpected background exception | The task is observed, the exception is logged without data or secrets and a localized error notification is raised. | `DataSafetyTests` |
| Corrupted JSON | Copied to `*.invalid-json-*.bak`, then recovered; readable channel entries survive. | `JsonFileStoreTests`, `ChannelStoreTests` |
| Vanished / corrupted avatar | Lazy decode catches the I/O/format error and falls back to the initial letter. | `AvaloniaAvatarImageProvider`, `ChannelViewModelTests` |
| Offline / DNS failure | Typed `NetworkFailure`; a localized message is shown and only `network failure` is logged. | `YouTubeServiceTests`, `AppLogTests` |
| API quota exceeded | Typed `QuotaExceeded`; localized message; only the status code is logged. | `YouTubeServiceTests`, `AppLogTests` |
| Second launch | A localized notice is shown; the second process never builds the composition root or touches the profile. | `SingleInstanceGuardTests` |
| Unexpected UI-thread exception | Logged, marked handled, one non-modal localized dialog with scrubbed details; the app stays alive. | `UnexpectedErrorViewModelTests` |

### Logging rules

- `tubenest.log` rotates at 512 KiB and keeps at most three rotated files.
- Failed saves log the exception type and message only.
- Failed API calls log the reason and HTTP status only — never the request URL, query string or key.
- Expected user-input rejections stay one-line warnings without stack traces.
- Library, settings and archive contents are never written to the log.

## Data safety regression scenarios (2026-12-06)

These scenarios were added after an external review of silent data loss. Each scenario names the
automated suite that covers it, or the code review used where the behaviour is not observable
without a real window or a filesystem fault injector.

1. **Unreadable channels file blocks startup.** Lock `channels.json`, build the composition root:
   the report is `Failed`, persistence is not activated and the original bytes are unchanged after
   an attempted library change.
2. **Unreadable categories file blocks startup.** Same contract for `categories.json`.
3. **Retry re-reads every file.** `StorageRecoveryWindow` retry rebuilds the composition root; the
   main window only appears after a successful load. Quit leaves the files untouched. *(Reviewed in
   `App.axaml.cs`; the headless suite does not open the recovery window.)*
4. **Recovered file is not sample data.** A corrupted channels or categories file starts empty and
   shows a notice; the Debug sample library is only used for `Missing`/`Unknown`.
5. **Settings and secrets never overwrite a failed file.** In-memory defaults are used; changing a
   setting flags unsaved changes without writing. *(Settings are automated; the separate secrets
   store is a mechanical mirror reviewed in `SecretsStore.cs`.)*
6. **Save failure stays visible.** A throwing store leaves `LastError` and `HasUnsavedChanges`
   set; the shell banner appears and Retry clears both after the store recovers.
7. **Close warning.** Closing with unsaved changes opens the localized Retry / Quit anyway dialog;
   Quit anyway is the only path that closes with pending writes. *(Reviewed in
   `MainWindow.axaml.cs`; the headless suite does not close a real window.)*
8. **Deep snapshot.** Mutating a channel immediately after a change does not alter the queued
   snapshot; the saved name and description are the values at enqueue time.
9. **Write ordering.** Rapid changes produce one ordered save per snapshot in the default mode;
   coalescing mode keeps the first in-flight write and the newest pending state.
10. **Cancellation.** Cancelling the caller's wait does not cancel the queued write.
11. **Failed update keeps the avatar.** A failed channel update returns `SaveFailed` and the
    previous avatar file still exists.
12. **Flush before move.** `JsonFileStore` and `LibraryArchiveExporter` flush to disk before the
    replacing move; verified by code review because the stream flush is not observable through
    the public API without a filesystem fault injector.

## Performance measurements

Synthetic dataset generated by `SyntheticLibrary` (test assembly only; never shipped):

- 2,000 channels, 44 categories.
- Measurement machine: Windows, .NET 10 Debug build, headless Avalonia.

| Measurement | Result | Threshold |
|---|---|---|
| Build view model + rows | ~39 ms | < 5 s |
| Search (`Channel 199`) | ~6 ms | < 2 s |
| Sort by name descending | ~52 ms | < 2 s |
| Grid rows for 2,000 channels | 667 | — |
| Realized grid cards | 12 | < 500 |
| Realized list rows | 9 | < 500 |
| Avatar decode requests (initial view) | 12 | < 500 |
| Channel drop preview (2,000 channels) | 16 rebuilds, ~101 ms | — |

Conclusions:

- Flattening groups into virtualizable rows fixed the grid/list realization cost; only the
  visible slice is created.
- Avatars are decoded lazily at 96 px and kept in a 256-image LRU cache, so a large library does
  not decode full-resolution images or hold an unbounded number of bitmaps.
- Build, search and sort are linear and comfortably below the thresholds. No speculative rewrite
  was needed.

Save behaviour was also reviewed. Library, settings and category writes run off the UI thread on
one shared `SerializedSaveQueue<T>`. The normal service paths preserve every snapshot in order;
the queue also supports an optional coalescing mode for callers that only need the newest state.
Pending writes are flushed on shutdown, and a failed write stays visible through
`LastError`/`HasUnsavedChanges` instead of disappearing. A time-based debounce was evaluated but
not added: the real workload consists of discrete user actions (each producing one write), the
queue already prevents overlapping I/O, and a debounce would risk losing the last change unless
every exit path flushed. The main add/edit/reorder/category flows are also exercised with the
UI-thread guard enabled.

## Dependency audit

`dotnet list package --vulnerable --include-transitive` — **no vulnerable packages**.

`dotnet list package --outdated` — newer versions are available (Avalonia 12.2.1, DI 11.0.0,
test SDK 18.12.0, xunit 4.0.4, runner 4.0.2). They are intentionally pinned: the current set is
the verified combination for the headless test host and the window-chrome seam. Upgrading is a
separate, testable change, not part of Phase 9a.

Unused packages, resources and dead strings were reviewed; the localization audit test keeps
code key references and all twelve catalogs in sync.

## Accessibility and CI (Phase 9b)

| Guarantee | How it is verified |
|---|---|
| Keyboard operation of every shell action | `KeyboardAccessibilityTests.cs` drives real headless key events: Ctrl+F, Ctrl+N, Esc, Enter, Space, Delete, Menu/Shift+F10 and arrow navigation in both views. |
| Move up / Move down without a mouse | Same file: the commands reorder only in the Personalized sort and are disabled when no reorderable neighbour exists. |
| Dialog focus contract | Editors focus their first field; destructive confirmations focus Cancel with `IsDefault`; closing restores focus to the invoker. |
| Accessible names | `AccessibilityTests.cs` walks the visual tree of the shell and six dialogs and fails when a visible icon-only `Button` has no `AutomationProperties.Name`. Cards, rows and category entries are checked for channel, category, favorite state and live counts, including after a language change. |
| Live regions | The notification banner and validation/error texts expose `AutomationProperties.LiveSetting`. |
| Contrast | `ThemeContrastTests.cs` checks text on every surface in both themes at 4.5:1, semantic and on-accent pairs, the focus ring and every curated/sample accent at 3:1. |
| Non-color cues | Selection, drop targets and focus use border thickness as well as color; favorites use filled/outline shapes; notifications add success/warning/error glyphs. |
| Minimum size and long text | `LayoutRefinementTests.cs` checks the 900×640 window, minimum 24 px targets and a 300-character channel name; `RealLanguageLayoutTests.cs` repeats the shell and dialog layout checks in all twelve languages, including unbroken CJK strings. |
| Cross-platform build and test | `.github/workflows/ci.yml` builds and tests Release on Windows, Ubuntu and (main/manual only) macOS. |

The decorative `BorderSubtleColor` / `BorderStrongColor` tokens are the only documented contrast
exception: they draw passive separators and never indicate state by themselves. The focus ring and
all state borders are checked at 3:1.

CI proves compilation and the headless suite only. It does not open a real window, measure DPI
scaling, or verify screen-reader output through a platform accessibility bridge.

## Known limitations

- DPI scaling (100/125/150/200%) is a manual check; headless tests measure logical pixels only.
- Screen-reader live-region announcements depend on the platform accessibility bridge and were
  not verified with a real screen reader.
- Linux and macOS compile and pass the headless suite in CI but remain **runtime-unverified** on
  real hardware; see [PLATFORMS.md](PLATFORMS.md).
- The single-instance notice does not focus the first window; focusing would require a
  cross-process message channel that is not justified yet.
