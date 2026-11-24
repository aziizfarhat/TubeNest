# Development status — TubeNest

Last updated: 2026-11-24 · Version: 0.1.0 · **Current phase: 3 complete, awaiting Phase 4 approval**

## Environment

| Item | Value |
|---|---|
| .NET SDK | 10.0.401 (LTS). SDKs 8.0.101 / 8.0.427 also installed |
| Target framework | `net10.0` |
| Avalonia | 12.1.6 (stable, verified to support `net8.0` and `net10.0`) |
| UI test host | Avalonia.Headless.XUnit 12.1.6 (xUnit v3 3.2.2) |
| MVVM | CommunityToolkit.Mvvm 8.4.2 |
| DI | Microsoft.Extensions.DependencyInjection 10.0.15 |
| Git | repository initialized on `main` |

**.NET 8 was rejected** as a target: its LTS support ended on 2026-11-10. .NET 10 is the
current LTS (support until 2028-11).

## Build and test results

```
dotnet build TubeNest.sln --no-incremental   ->  0 warnings, 0 errors
dotnet test  TubeNest.sln                    ->  177 passed, 0 failed, 0 skipped
dotnet build TubeNest.sln -c Release         ->  0 warnings, 0 errors
dotnet test  TubeNest.sln -c Release         ->  170 passed (the 7 seed-only tests are compiled out)
```

Verified manually on Windows 10/11 (win-x64): the app launches, renders the grid and list
views in light and dark themes, and reflects navigation, counts and selection correctly.
Language switching is covered by headless UI tests (the header and sidebar labels update live).
Persistence is covered by tests that use only temporary directories; no test writes to the real
user profile.

## Phase 1 — Foundation (DONE)

- [x] Environment inspected; .NET SDK and Avalonia versions verified and pinned
- [x] Git repository, `.gitignore`, `global.json`, `Directory.Build.props`
- [x] `TubeNest.sln` with `src/TubeNest` and `tests/TubeNest.Tests`
- [x] Avalonia app (`net10.0`) with the real v12 template structure
- [x] MVVM base (`ObservableObject` via CommunityToolkit)
- [x] Single composition root with validated DI container
- [x] Localization infrastructure: embedded JSON catalogs, fallback chain, observable strings
- [x] `{loc:Tr Key}` markup extension for XAML, updates live on language change
- [x] Theme infrastructure: semantic color tokens for Light/Dark, centralized typography styles
- [x] App shell with working language and theme selectors
- [x] Test project with unit tests and headless Avalonia UI tests
- [x] Documentation: README, ARCHITECTURE, AGENTS, this file

## Phase 2 — Main interface (DONE)

- [x] Models for the library: `Channel`, `ChannelMetadata`, `Category`
- [x] In-memory `ChannelLibrary` (`ObservableCollection`) with a single-reset `Replace`
- [x] 18 built-in categories with stable IDs, English/French names and sort order
- [x] `CategoryCatalog` for ID-based lookup (the 19th sidebar entry is the virtual *Uncategorized*)
- [x] Debug-only `DevSeedData`: 16 fictional channels, never compiled into release builds
- [x] Sidebar: All Channels, Favorites, every category and Uncategorized, each with a live count
- [x] Sidebar navigation filters the channel set and updates the header and empty state
- [x] Toolbar: search, add channel, grid/list switch and sort
- [x] Grid view and list view fed by the **same** `VisibleChannels` collection
- [x] Single-click selection shared by both views (double-click opening is Phase 5)
- [x] Empty states for the whole library, favorites and categories, all localized
- [x] Channel context menu prepared but disabled until the actions exist
- [x] Settings moved to a modal dialog (language and theme apply instantly)
- [x] Section headers, count pills, cards, rows and segmented switch styled from theme tokens
- [x] 79 new tests (110 total): view models, services, seed data and headless shell tests

### Deliberately disabled in this phase

Everything whose real logic belongs to a later phase is visible but disabled, with a localized
tooltip explaining when it will work — there are no buttons that silently do nothing.

| Control | Tooltip key | Real phase |
|---|---|---|
| Search box | `Tooltip.Search` | 4 (search/filter) |
| Add channel | `Tooltip.AddChannel` | 5 (YouTube integration / manual add) |
| Sort | `Tooltip.Sort` | 4 (organisation) |
| Add category | `Tooltip.AddCategory` | 4 (category management) |
| Channel context menu | `Channel.ActionsUnavailable` | 5–6 |

## Phase 3 — Persistence (DONE)

- [x] `AppSettings` model: language, theme, accent color, default view and card size
- [x] `settings.json`, `channels.json` and a separate `secrets.json`, each with `schemaVersion`
- [x] `JsonFileStore`: temporary file + replacing move, UTF-8 without BOM, one lock per file
- [x] Ordered autosave queues, so rapid changes are written in order and the last one wins
- [x] Settings restored at startup (language, theme, accent color, default view, card size)
- [x] Channel library loaded at startup and saved on every change
- [x] Corrupted or invalid JSON is copied to a timestamped `.bak` file, then recovered
- [x] Per-field sanitization (invalid enums and accent colors fall back independently)
- [x] Newer `schemaVersion` is backed up and never silently interpreted as current data
- [x] Channels keep referencing built-in categories by stable ID; Uncategorized stays `null`
- [x] API key reserved in `secrets.json`, never in `settings.json`
- [x] Data folder resolved with cross-platform .NET APIs; Debug builds use `TubeNest-Dev`
- [x] Development sample data is never written at startup
- [x] 67 new tests (177 total): JSON stores, corruption recovery, safe writes, restart restore,
      concurrent writes, schema handling, settings service and channel autosave

### Data folder

| Build | Folder | Seed data |
|---|---|---|
| Release | `<ApplicationData>/TubeNest` (for example `%APPDATA%\TubeNest`) | none |
| Debug | `<ApplicationData>/TubeNest-Dev` | 16 fictional channels, in memory only |

Startup never writes the sample library: `ChannelLibraryPersistence` is activated only after the
initial load, so a file appears only when the user actually changes something. Even then, Debug
builds write to `TubeNest-Dev`, never to the real `TubeNest` folder.

## Known issues and limitations

| Item | Notes |
|---|---|
| No channel editing yet | Persistence is ready, but adding/removing channels through the UI arrives in Phase 5. Tests exercise autosave directly. |
| Sample channels in Debug builds | 16 fictional channels from `DevSeedData`, announced by a "Sample data" badge. They live in memory and are stored only in `TubeNest-Dev` if the library changes. Release builds start empty. |
| Custom categories not persisted yet | Built-in categories are application data with stable IDs; `categories.json` arrives with category management in Phase 4. |
| Writes are serialized per process | Concurrent writes from one app instance are ordered. Running two TubeNest instances on the same profile is not supported. |
| Backup files accumulate | Each unreadable file is preserved as `<name>.<reason>-<timestamp>-<guid>.bak`; nothing deletes old backups automatically yet. |
| Native window title bar follows the OS | When the app theme is forced independently of the system, the title bar may not match. Theme polish is Phase 7, without Windows-only APIs in shared code. |
| Sidebar category list scrolls | At the minimum window height (640 px) the 19 entries do not all fit; the list scrolls instead of compressing. A sidebar search arrives with Phase 4. |
| Linux and macOS untested | Documented as *unverified*. No publish profiles yet (Phase 10). |

## Architecture decisions (Phase 1)

1. **`.sln` instead of `.slnx`.** .NET 10 defaults to the new `.slnx`, but the classic solution
   file is more widely supported by tooling; it is generated explicitly with `--format sln`.
2. **Localization via observable string objects.** Each key resolves to a `LocalizedString`
   (`ObservableObject`). The `{loc:Tr}` extension binds to its `Value`, so switching language
   updates every bound element in place. No view recreation, no restart, no indexer-notification
   tricks.
3. **One deliberate static: `LocalizationHost`.** Markup extensions cannot receive constructor
   injection. The composition root publishes the localization service exactly once, and nothing
   else in the app uses service location. This is documented in `docs/ARCHITECTURE.md`.
4. **Theme colors as semantic tokens.** Views reference `TextPrimaryBrush`, `SurfaceBrush`,
   `AccentBrush`, etc. Color literals exist only inside `Tokens.axaml` theme dictionaries.
   `IThemeApplier` abstracts the Avalonia call so `ThemeService` is unit-testable.
5. **Tests boot the real app.** Headless tests configure the actual `App`, so styles, resources
   and the localization markup extension are exercised exactly as in production.
6. **No speculative code.** Accent customization and services for later phases were not stubbed;
   they are added when their phase starts (persistence arrived in Phase 3).

## Architecture decisions (Phase 2)

1. **`ChannelLibrary` is the only mutable source.** It is an `ObservableCollection<Channel>` with
   a `Replace` method that raises one reset instead of N add events. Phase 3 only changes what
   feeds it; the view models keep listening to the same surface.
2. **One `ChannelViewModel` per channel, shared by both views.** Grid and list bind to the same
   `VisibleChannels` collection, so selection, filtering and future drag-and-drop cannot diverge.
   Switching view mode only toggles which presentation is visible.
3. **Categories are referenced by stable ID.** `Channel.CategoryId` never contains a display
   name, so translating or renaming a category cannot corrupt channel data. Category names are
   resolved at display time; custom categories (Phase 4) slot into the same catalog.
4. **Uncategorized is a filter, not a category.** It is a navigation entry with a `null`
   category ID, so no synthetic category row has to be persisted or exported.
5. **Development data is compiled out of release builds.** `DevSeedData` is wrapped in
   `#if DEBUG`; `CompositionRoot` reports `UsesDevelopmentSeed`, which shows a localized
   "Sample data" badge. A release build therefore shows the real empty state.
6. **Future actions are disabled, not hidden.** Every control whose logic belongs to Phases 4–6
   is visible with `IsEnabled="False"` and a localized tooltip, so the shell communicates the
   plan without pretending to work.
7. **Settings live in a modal dialog.** The sidebar is reserved for navigation. Language and
   theme still apply immediately and are covered by tests.

## Architecture decisions (Phase 3)

1. **A separate development data folder.** Debug builds use `TubeNest-Dev`; release builds use
   `TubeNest`. This is resolved through `Environment.SpecialFolder.ApplicationData`, with
   `LocalApplicationData` as a fallback, so there are no Windows-only paths in shared code.
   The seed library is loaded in memory and never written at startup.
2. **Settings are a record, persisted as strings.** `AppSettings` is immutable, so the UI can
   read a snapshot without locking. Each field is stored as text and sanitized independently:
   one bad value falls back without discarding the rest of the file.
3. **Autosave is an ordered background queue.** `SettingsService` and
   `ChannelLibraryPersistence` chain writes instead of blocking the UI thread. Rapid changes
   therefore reach the disk in order, and the last value wins. `FlushAsync` lets shutdown wait
   for the queue.
4. **Safe writes everywhere.** Every file is written to a temporary file in the same folder,
   flushed, then moved over the target. A per-path semaphore serializes concurrent writes, and
   the temporary file is removed if anything fails.
5. **Recovery before failure.** Invalid JSON and newer schema versions are copied to a `.bak`
   file before falling back. Channel entries are repaired individually (missing IDs, duplicate
   IDs, whitespace, reconstructable URLs), so one damaged entry does not discard the library.
6. **Secrets are a separate file.** `secrets.json` exists from this phase so the YouTube API key
   has a home that is never mixed with preferences, exported or shown in settings. No API UI
   uses it yet.
7. **Persistence is activated after loading.** The library persistence subscribes only after the
   startup load, which makes "opening the app must not rewrite the file" a structural guarantee
   rather than a convention.

## Next steps

1. Wait for approval to start Phase 4.
2. Phase 4: category management, custom categories (with `categories.json`), sidebar search and sorting.
3. Phase 5: YouTube integration and channel creation/editing.
