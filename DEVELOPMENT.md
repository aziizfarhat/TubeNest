# Development status — TubeNest

Last updated: 2026-11-23 · Version: 0.1.0 · **Current phase: 2 complete, awaiting Phase 3 approval**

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
dotnet test  TubeNest.sln                    ->  110 passed, 0 failed, 0 skipped
dotnet build TubeNest.sln -c Release         ->  0 warnings, 0 errors
dotnet test  TubeNest.sln -c Release         ->  104 passed (the 6 seed-only tests are compiled out)
```

Verified manually on Windows 10/11 (win-x64): the app launches, renders the grid and list
views in light and dark themes, and reflects navigation, counts and selection correctly.
Language switching is covered by headless UI tests (the header and sidebar labels update live).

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

## Phase 3 — Persistence (PENDING)

Not started. Planned: JSON persistence of the library and settings, autosave, corruption
recovery and migration of the in-memory store to a file-backed store behind the same
`ChannelLibrary` surface.

## Known issues and limitations

| Item | Notes |
|---|---|
| Library is in memory only | Deliberate: JSON persistence is Phase 3. |
| Sample channels in Debug builds | 16 fictional channels from `DevSeedData`, announced by a "Sample data" badge. Release builds start empty. |
| Settings are not persisted | Language/theme reset to defaults on restart. JSON persistence is Phase 3. |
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
6. **No speculative code.** Accent customization, persistence and services for later phases are
   not stubbed; they will be added when their phase starts.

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

## Next steps

1. Wait for approval to start Phase 3.
2. Phase 3: JSON persistence for the library and app settings, autosave and corruption recovery.
3. Phase 4: category management, custom categories, sidebar search and sorting.
