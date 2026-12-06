# Development status — TubeNest

Last updated: 2026-12-06 · Version: 0.2.1 · **Current phase: 0.2.1 data-safety patch release prepared; release not tagged, pushed or published**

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
dotnet build TubeNest.sln --no-incremental          ->  0 warnings, 0 errors
dotnet test  TubeNest.sln                           ->  1519 passed, 0 failed, 0 skipped
dotnet build TubeNest.sln -c Release --no-incremental ->  0 warnings, 0 errors
dotnet test  TubeNest.sln -c Release                ->  1512 passed, 0 failed, 0 skipped
```

The 7-test difference is expected: Debug-only seed tests are compiled out of Release. No test is
skipped in either configuration. These numbers were re-run on 2026-12-06 after the data-safety
pass (18 new tests). The same suite covers Pass L3 (Japanese,
Simplified Chinese and Korean catalogs, CJK plural handling, live per-language font fallback,
Skia glyph coverage, width folding, CJK sorting/layout and IME tests), the globe-marked first
Settings section, Pass L2, the L1 language pass, the RTL drag-and-drop coordinate fix, the
sample-badge removal, the icon RTL policy and the blank-icon template fix described below.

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
- [x] 35 built-in categories with stable IDs, English/French names and sort order (20 at Phase 2;
       Pass A appends 15 more)
- [x] `CategoryCatalog` for ID-based lookup (the final sidebar entry is the virtual *Uncategorized*)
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
| Search box | `Tooltip.Search` | later (search/filter) |
| Sort | `Tooltip.Sort` | later (organisation) |

The "Add channel" button and the channel context menu became active in Phase 5a; "Add category"
became active in Phase 4. Metadata refresh became active inside the channel menu in Phase 5b.

## Phase 3 — Persistence (DONE)

- [x] `AppSettings` model: language, theme, accent color, default view and card size
- [x] `settings.json`, `channels.json` and a separate `secrets.json`, each with `schemaVersion`
- [x] `JsonFileStore`: temporary file + replacing move, UTF-8 without BOM, one lock per file
- [x] Ordered autosave queues, later unified into one tested `SerializedSaveQueue<T>`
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

## Phase 4 — Categories (DONE)

- [x] `categories.json` with `schemaVersion`, one interleaved `categoryOrder` list and the custom
      categories (name, optional translations, icon, color)
- [x] Built-in and custom categories share one order; built-ins keep stable IDs and localized names
- [x] Custom categories: create, rename, change icon/color, optional translations, delete
- [x] Base name is mandatory (trimmed, ≤ 60 characters, unique case- and accent-insensitively);
      translations are optional and fall back to the base name. Names are compared with the same
      `ChannelSearch.Normalize` fold as search.
- [x] Displayed names follow the active language live, including while the editor is open
- [x] Delete asks where the channels go (Uncategorized or another category) and never deletes a
      channel; reassignment and deletion are queued as one consistent save
- [x] Add/Edit/Delete category dialogs, fully localized, with icon picker, palette and custom color
- [x] Drag-and-drop reorder in the sidebar with a clear drop indicator and a movement threshold;
      All Channels, Favorites and Uncategorized are not reorderable
- [x] Corrupted or inconsistent files are backed up and repaired: unknown/duplicate order IDs and
      unusable custom entries are dropped; channels pointing at a missing category become
      Uncategorized (with an `inconsistent-references` backup)
- [x] Category actions for later phases stay visible but disabled with tooltips
- [x] 79 new tests (256 total): validation, normalization, localization fallback, CRUD with channel
      reassignment, ordering persistence, catalog repair, file store recovery, startup restore and
      headless dialog/sidebar tests

### Category data model

`categories.json` stores only what the user can change; built-in names stay in the language
catalogs.

```json
{
  "schemaVersion": 1,
  "categoryOrder": ["custom-...", "gaming", "science"],
  "customCategories": [
    { "id": "custom-...", "baseName": "Photography", "icon": "tag", "color": "#112233",
      "translations": { "fr": "Photographie" } }
  ]
}
```

- Custom IDs are `custom-<guid>` and never change on rename, so channels keep their reference.
- `CategoryCatalogFactory` merges the stored order with the built-in set. Built-ins missing from a
  stored file are inserted right after the last built-in already present, so a new application
  version can add built-ins without disturbing the user's existing entries; unmentioned custom
  categories are appended at the end. The result reports whether a repair happened (so the
  original file can be backed up).
- `CategoryManager` owns validation, reordering, deletion/reassignment and an ordered save queue;
  write failures are exposed through `LastError` instead of surfacing on the UI thread.

## Phase 5a — Manual channel management (DONE)

- [x] Pure `YouTubeUrlParser`: `youtube.com/@handle`, `/channel/UC…`, `/user/…` and `/c/…`, with or
      without scheme, on `youtube.com`, `www.`, `m.` and `music.` hosts
- [x] Video, Shorts, live, embed, `youtu.be` and playlist links are refused with a specific,
      localized reason; non-YouTube hosts and unsafe schemes are refused before any I/O
- [x] Normalized URLs (host/scheme/case, query, fragment, trailing tab) for duplicate detection;
      the `UC…` channel ID is preferred when the URL provides one
- [x] Add and Edit dialog: name (required), URL (required and validated), category, handle,
      description, personal notes and an optional local avatar
- [x] Duplicate detection by channel ID first, then normalized URL, with a localized message
- [x] Delete with a confirmation dialog that names the channel; deleting removes the cached avatar
      but never touches YouTube
- [x] Change category and toggle favorite from the channel context menu
- [x] Open on YouTube only for http/https YouTube URLs, through `TopLevel.Launcher` with a
      `Process.Start` fallback; Copy URL uses the clipboard. Both are guarded against platform
      failures and never crash the shell
- [x] Avatar cache: images are validated by magic bytes (PNG, JPEG, GIF, BMP, WebP), limited to
      5 MB, copied under a generated 32-hex name, and stored relative to the data folder
- [x] Avatar paths are re-validated on read and delete, so a tampered `channels.json` cannot make
      the app read or delete files outside `avatars/`
- [x] API metadata and user values stay separate: editing a channel never writes `Metadata`, and
      changing the URL clears stale metadata that belonged to the previous channel
- [x] Development sample channels are read-only and never counted as duplicates; every write path
      filters them out, so they cannot reach `channels.json`
- [x] 177 new tests (433 total): parser variants including malicious input, avatar validation and
      path traversal, manager CRUD/duplicates/metadata separation, store round-trips, dialog view
      models, headless dialogs and context-menu wiring
- [x] No network access and no API key are required in this phase

### Phase 5a fix pass (2026-11-28)

- [x] Opening a channel: single click still selects; double-clicking a card or row opens the
      channel through the same guarded launcher. A visible "Open on YouTube" button on every card
      and row opens it with one click.
- [x] Every card and row has a three-dot button that opens the same menu as right-click. Cards,
      rows and buttons all instantiate `ChannelActionsMenu`, whose single definition lives in
      `ChannelActionsMenuDefinition`; the button never selects, drags or opens the channel.
      (Avalonia 12.1.6 rejects `x:Shared`, so the shared definition is a code factory.)
- [x] The favorite menu item uses `FavoriteActionLabel`, switching between "Add to favorites" and
      "Remove from favorites" in English and French. The card/row star updates immediately because
      a favorite toggle reloads the shared channel items.
- [x] Duplicate adds now show "This channel already exists: \"<name>\"." next to the URL field,
      using `ChannelSaveResult.ExistingChannelName`. Regression tests cover scheme, `www.`, `m.`,
      trailing slash, query string, `/videos`, `/featured`, `/about`, `/streams`, `/playlists`,
      `/shorts` and `@handle` case differences.
- [x] The editor keeps its fixed footer and adds a validation banner outside the `ScrollViewer`
      (below the title, above the form). The same message appears inline under the failing field;
      a rejected save scrolls to and focuses the first invalid field; editing that field clears
      both messages; the scroll content reserves space for the scrollbar.
- [x] The add/edit and change-category dialogs share a searchable `CategoryPicker`: typing filters
      localized names (case- and accent-insensitive), Uncategorized and custom categories are
      included, and arrows, Enter and Escape work.
- [x] 65 new tests (498 total, 491 Release): URL variant duplicates, field-targeted errors and
      messages, banner placement/visibility/focus, category filtering and the picker, shared menu
      structure, favorite labels/indicators, double-click and button opening.

### Deliberately deferred to Phase 6 and later

| Capability | State | Phase |
|---|---|---|
| Search, filters and sorting; drag-and-drop channel order | Search, filters, sorting and drag-and-drop are done | 6a / 6b |
| Import/export, publishing profiles | Not present | later |

## Phase 5b — YouTube Data API integration (DONE)

- [x] Optional API key in Settings, masked in the field, stored **only** in `secrets.json`; never
      written to `settings.json`, logs, exports or error messages
- [x] "Test connection" performs one cheap `channels.list` call on a well-known channel and reports
      working / invalid key / API not enabled / quota / network / timeout without leaking the key
- [x] `YouTubeService` behind `IYouTubeService`, with `HttpClient` injected through a factory so no
      test needs the network or a real key; 15 s per-call timeout and cancellation throughout
- [x] Resolution strategy: `/channel/UC…` → `channels.list?id`; `@handle` →
      `channels.list?forHandle`; `/user/…`, `/c/…` and bare legacy names try `forHandle`, then
      `forUsername`, then `search.list`, stopping at the first verified match. The dialog shows a
      quota warning whenever the chain may reach `search.list` (100 calls/day, separate bucket).
- [x] `ChannelMetadata` holds the channel ID, name, handle, description, avatar URL, canonical URL
      and retrieval time; adding only fills empty fields, while an explicit refresh imports the live
      name, description, handle and ID without touching notes, category, favorite, order or URL
- [x] Add dialog: with a key configured, "Look up" fetches metadata, shows a preview (avatar name,
      handle, URL, description) and passes it to the manager on save. Manual add still works with
      no key, offline, on quota exhaustion, or when the URL cannot be resolved
- [x] Avatar download: HTTPS only, magic-byte validated, `AvatarCache.MaxBytes` limit, 15 s timeout,
      stored as `avatars/remote-<hash>.<ext>` (SHA-256 of the URL, first 16 hex chars); the cached
      file is reused offline and a placeholder is shown when no image is available
- [x] Refresh metadata from the channel context menu and the toolbar: imports the live name,
      description, handle, channel ID and avatar, keeps user-owned fields and user-chosen avatars,
      shows a loading state, a self-dismissing success banner, and a warning when only part of the
      metadata is available; sample channels are refused
- [x] Duplicate detection also uses the real `ChannelId` returned by the API, so an `@handle` add
      can match an existing `/channel/UC…` entry
- [x] Localized errors for invalid key, API not enabled, quota exceeded, network failure, channel
      not found, unsupported URL and timeout; a test asserts the key never appears in any message
- [x] 96 new tests (594 total, 587 Release): parser-to-API strategy, response parsing
      (valid/empty/malformed), every error type, key redaction, refresh import and preservation of
      user-owned fields, avatar cache and duplicate detection by API ID. All HTTP is mocked.

### YouTube API facts (verified 2026-12-02)

| Fact | Verified behaviour |
|---|---|
| `channels.list` cost | 1 quota unit; exactly one filter parameter (`id`, `forHandle` or `forUsername`) is accepted per call |
| `forHandle` format | Accepts the handle with or without a leading `@`; values are percent-encoded before sending so Unicode handles survive |
| `search.list` cost | 100 calls/day in a **separate** search bucket; each call costs 1, and paging costs another call |
| Legacy name resolution | No dedicated endpoint exists; TubeNest tries `forHandle`, then `forUsername`, then `search.list`, and accepts a search hit only when the returned handle or custom URL matches the request (case- and accent-insensitive) |
| Diacritics fallback | If `forHandle` fails for an accented name, TubeNest retries once with combining marks stripped but still verifies the original name before accepting the result; a different channel is never added silently |
| Avatar thumbnails | Served over HTTPS from `yt3.ggpht.com` / `yt3.googleusercontent.com` |
| Invalid key | HTTP 400 `INVALID_ARGUMENT`, `details[0].reason = API_KEY_INVALID` |
| Missing key | HTTP 403 `PERMISSION_DENIED`, `details[0].reason = ACCESS_DENIED` |
| Quota exhaustion | HTTP 403 `quotaExceeded` (legacy `errors[].reason`) |
| API not enabled | HTTP 403 `SERVICE_DISABLED` / `accessNotConfigured` |

Error classification reads both the legacy `errors[].reason` array and the newer
`details[].reason` array, so Google-side response changes degrade to
`UnexpectedResponse` instead of crashing.

## Phase 6a — Search, filters and sorting (DONE)

- [x] Instant search over the display name, user or API handle, description and personal notes;
      case- and accent-insensitive (diacritics and `œ`/`æ`/`ø`/`ß` folded), several words combined
      with AND, whitespace collapsed
- [x] Search always combines with the active navigation filter (All Channels, Favorites, a category
      or Uncategorized); an inline clear button appears while a query is active
- [x] A distinct "No channels match" empty state with its own clear action, separate from the empty
      library, favorites and category messages
- [x] Sort menu: Personalized, Name A–Z, Name Z–A, Handle A–Z, Handle Z–A, Newest first,
      Oldest first and Category; every label localized in English and French
- [x] Missing handles are always last in both handle directions; ties fall back to the custom rank
      and then the stable channel id, so repeated sorts never flicker
- [x] The category sort groups channels into sections in sidebar order, Uncategorized last, and
      sorts the channels inside each section by name A–Z; a channel that references a removed
      category keeps its own section instead of disappearing
- [x] Grid and list views render the same groups; section headers are hidden for every non-category
      sort, so both presentations stay identical
- [x] One global personalized rank (`Channel.SortOrder`) shared by every view; a view shows the
      subset that matches its filter. Name, handle, date and category sorts are read-only
      projections and never rewrite the rank, so returning to Personalized restores the manual order
- [x] The selected sort and the grid/list choice are persisted in `settings.json` and restored at
      startup without writing during construction
- [x] The category sort is only offered in All Channels and Favorites; navigating to a single
      category or Uncategorized falls back to Personalized and persists that fallback
- [x] Channel schema version 2: duplicate or negative personalized ranks in a version 1 file are
      normalized on load into the order the user sees, distinct ranks and gaps are preserved, and
      the next save writes version 2. Startup never writes a repair by itself
- [x] Drag-and-drop reordering was deliberately deferred from 6a and delivered in Phase 6b; the
      Personalized menu item now points at the drag gesture, and other sorts explain why reordering
      is unavailable
- [x] 61 new tests (655 total, 648 Release): every sort option including missing handles, accents,
      case and deterministic ties; rank immutability; search across all fields and filter
      combinations; no-results and clear behavior; category sections and inner ordering; version 1
      rank migration and schema 2 save; sort persistence and restore; headless search, sort menu and
      section-header tests in both presentations

## Metadata refresh with confirmed overwrite (DONE)

- [x] An explicit refresh makes exactly one API call first and computes, in memory, which of the
      name, description, handle and channel ID would change. Nothing is written, downloaded or
      announced during this preview step.
- [x] When an existing non-empty value would be replaced with a different value, a localized
      dialog lists each affected field as current value → new value, shortens long descriptions at
      a word boundary, and offers Confirm and Cancel. Cancel changes nothing: no write, no avatar
      download, no success message. With no confirmation handler wired, the refresh is cancelled
      rather than applied silently.
- [x] When nothing would be overwritten — identical values, only empty fields being filled, or an
      avatar-only change — the refresh applies directly without a dialog.
- [x] On Confirm, the apply step reuses the preview metadata (no second API call), imports the live
      values and a replaceable avatar, persists one snapshot, rebuilds the channel view models and
      only then announces success. Success auto-dismisses after four seconds; a partial API result
      or a failed avatar download keeps the persistent localized warning, and API failures keep
      their localized errors.
- [x] Notes, category, favorite, sort order, URL and a user-chosen avatar stay untouched. Debug
      sample channels are still rejected before any API call.
- [x] A "Don't ask again" option was deliberately skipped: it would need a new persisted setting and
      a Settings reset path, which is beyond this change.
- [x] 10 new tests (672 total, 665 Release): preview without writes/downloads, exact changed-field
      list, identical and empty-field cases, one API call per path, confirmation cancel/absent and
      confirm persistence, shortened values, and a headless dialog test for the change list and both
      close choices.

## Phase 6b — Drag-and-drop ordering (DONE)

- [x] Grid cards and list rows are drag sources and drop targets. A press arms a candidate drag
      only for a real channel; the drag starts after 6 px of pointer travel, so a single click still
      selects and a double click still opens. The three-dot menu and the Open button never start a
      drag.
- [x] Card-to-card reorder is available only in the Personalized sort. Every other sort rejects the
      drop and dims the reorder grip, with the localized tooltip "Switch to Personalized sort to
      reorder. You can still drop the channel on a sidebar category."
- [x] One global custom rank remains the source of truth. A drop inside a filtered view permutes only
      the visible real channels and writes them back into their original global slots, so hidden
      channels keep their relative order; the result is renumbered densely `0..n-1`.
- [x] Dropping a channel on a sidebar category moves it there in any sort and works for custom,
      built-in and Uncategorized ("Uncategorized" clears the category). All Channels and Favorites
      are never drop targets. Sidebar counts update immediately because the manager raises `Changed`.
- [x] Dropping inside a category view never changes the category; only the sidebar targets do that.
- [x] Feedback: a 2 px accent line above/below the target card or row, the dragged card/row dimmed to
      45 % opacity, the hovered category highlighted, and Escape cancels through the `DoDragDropAsync`
      return so the `finally` block always clears both the dimming and the indicators.
- [x] Debug sample channels cannot be reordered or moved as source or target; the manager refuses
      them with `SampleLocked` and their grip tooltip says so.
- [x] The reorder is persisted through the existing ordered `ChannelLibraryPersistence` queue and is
      restored after restart. Other sorts never write the rank.
- [x] All new strings are localized in English and French; every color comes from a theme token.
- [x] 17 new tests (689 total, 682 Release): pure rank permutation unfiltered and filtered, no-op
      and invalid drops, manager sample guard and persistence round-trip, view-model filter/sort and
      category moves, sidebar counts, and headless assertions for drop targets, grips and tooltips.

### Avalonia 12.1.6 drag-and-drop API (verified 2026-12-01)

Verified by compiling and reflecting over a throwaway `net10.0` project that references
`Avalonia` 12.1.6, before writing the feature:

| Member | Signature / behaviour |
|---|---|
| `DragDrop.DoDragDropAsync` | `Task<DragDropEffects> DoDragDropAsync(PointerPressedEventArgs, IDataTransfer, DragDropEffects)` |
| `DragEventArgs` | Exposes `DataTransfer`, mutable `DragEffects`, `GetPosition(Visual)` |
| Attached events | `DragDrop.AllowDrop`, `DragDrop.DragOver`, `DragDrop.DragLeave`, `DragDrop.Drop` |
| `DataTransfer` | `Add(DataTransferItem)`; items are created with `DataTransferItem.Create<T>(DataFormat<T>, T)` |
| `DataFormat<T>` | Requires a reference type, so the channel payload is a `DataFormat<string>` carrying `Guid.ToString("D")`; `DataFormat.CreateStringApplicationFormat` is used |
| `DragDropEffects` | Enum includes `None`, `Copy`, `Move`, `Link` |

The cancel path relies on `DoDragDropAsync` returning without a `Drop` event (Escape or a drop
outside any target), so a `finally` block clears the visual feedback in every case.

## Phase 7 — Theme and localization polish (DONE)

- [x] Accent color: eight curated presets plus a custom `#RRGGBB` field. A value is validated,
      normalized to uppercase and applied immediately through the same semantic tokens every view
      already consumes. An invalid value shows a localized error and changes nothing.
- [x] Hover, pressed and subtle accents are derived per theme (darker in light, lighter in dark).
      `OnAccentBrush` is the higher-contrast choice between white and the dark foreground
      (WCAG relative luminance), so text on the accent stays readable for light, dark and mid-tone
      colors. `OnAccentColor` is updated with the brush.
- [x] "Reset to default" removes the overrides and restores the values shipped in `Tokens.axaml`.
- [x] The accent is persisted as `accentColor` in `settings.json` (null means the theme default)
      and restored by the composition root before the main window is shown.
- [x] Accent tokens are written directly onto `Application.Resources` (winning over the merged
      theme dictionaries) and re-written on `ActualThemeVariantChanged`. Light/dark/system choices
      therefore keep the accent, and System follows live OS changes through Avalonia's
      `ThemeVariant.Default`.
- [x] Native frame theming: the original `IWindowTitleBarTheme` DWM seam (Windows dark frame,
      no-op elsewhere) was superseded in the second pass by the shared `IWindowChrome` client-area
      title bar described above. The DWM `DWMWA_USE_IMMERSIVE_DARK_MODE` call (attribute 20, with
      the pre-20H1 attribute 19 as a fallback) now lives in `WindowsWindowChrome` as the frame
      fallback and is still guarded by `OperatingSystem.IsWindows()` and a valid window handle.
- [x] Localization audit tests fail on: a missing or extra en/fr key, differing `{0}` placeholders,
      a `{loc:Tr}` key in XAML that does not exist in English, a key literal in C# that does not
      exist in English, hardcoded UI text in XAML or in view code, and color literals outside
      `Tokens.axaml`. The only color-literal allow-list entries are `AccentPresets.cs` (swatch data)
      and `CategoryColors.cs` (the pre-existing category palette), both data catalogs.
- [x] Live language switching is covered for the header title and count, empty states, sort menu
      labels, notification text (retranslated while visible), API error messages and settings
      accent errors. View-model runtime strings resolve from the current catalog by key instead of
      caching a translation.
- [x] French grammar and formatting: singular for 0 and 1 (`0 chaîne`, `1 chaîne`), English singular
      only for 1, and numbers formatted with the UI language culture rather than the OS culture via
      `LocalizedFormat`.
- [x] French layout: the accent swatch row wraps, so eight swatches plus "Rétablir par défaut"
      cannot overflow the card; a headless test opens the dialog in French and asserts every control
      stays inside the card. Sidebar entries keep `CharacterEllipsis`, while hints and validation
      messages wrap.
- [x] Adding a language needs no code: drop `<code>.json` into `Resources/Languages`, set
      `language.code`, `displayName` and `nativeName`, rebuild. A test proves that a third catalog
      (Spanish) is discovered, can be selected, and falls back to English for missing keys.
- [x] 59 new tests (748 Debug, 741 Release; the 7 seed-only tests are compiled out), 0 warnings and
      0 errors in both configurations. New coverage: hex parsing, palette derivation and contrast,
      service semantics, applier resources in both variants, title-bar wiring, catalog audits,
      plural/culture formatting, accent settings, live notification/error translation and the
      French dialog layout.

## Phase 7 polish (DONE)

- [x] Sidebar restructured to `Grid RowDefinitions="Auto,*,Auto"`: brand header, navigation and an
      independently scrolling category list, then a pinned footer. The footer uses the new
      `SidebarFooterColor`/`SidebarFooterBrush` token (light `#F7F8FA`, dark `#191D26`) and a subtle
      top border, so Settings and About stay reachable while the list scrolls.
- [x] Two new built-in categories in that pass: **Cooking/Cuisine** (`cooking`, icon `pot`,
      `#E4572E`) and **Tutorials/Tutoriels** (`tutorials`, icon `graduation`, `#F08C00`). It brought
      the count to **20** built-ins and **21** sidebar entries including Uncategorized; Pass A adds
      15 more for a current total of **35** built-ins and **36** sidebar entries. Every built-in
      carries a distinct palette color, and `CategoryColors.Palette` grew from 12 to 20 swatches in
      Phase 7 and to 35 in Pass A.
- [x] Startup migration: built-ins missing from a stored `categories.json` are inserted after the
      last built-in already in `categoryOrder`. Existing built-in and custom order is preserved;
      unmentioned customs still append at the end. A present file that gains entries is backed up
      through the existing `inconsistent-*.bak` path; the file is not rewritten at startup.
- [x] Duplicate category names are now compared case- **and accent**-insensitively through
      `ChannelSearch.Normalize`. A legacy custom category that shares a name with a newer built-in
      is grandfathered when it is edited unchanged, so it never becomes uneditable; both entries
      stay addressable by their own ID and neither is merged or deleted silently. Changing it to a
      genuinely new conflicting name still fails validation.
- [x] Grid cards and list rows share one 26 × 26 action slot per button, so the favorite star,
      the channel menu and "Open on YouTube" share one vertical centre and hit-area. Grid cards
      show a subtle centred grip at the top edge instead of a reorder button; it is only present
      in the Personalized sort and brightens on hover. Covered headless in light, dark and French,
      for both views.
- [x] Application artwork: `logo.png`, `logo_name.png` and the generated `logo.ico` live in
      `src/TubeNest/Assets/` and are embedded as `AvaloniaResource`. The original `logo/` folder is
      committed untouched. Every window and dialog declares `Icon="/Assets/logo.png"`, and
      `<ApplicationIcon>Assets\logo.ico</ApplicationIcon>` supplies the Windows executable icon.
- [x] `scripts/Generate-AppIcon.ps1` regenerates the four-size (16/32/48/256) PNG-compressed ICO
      from `logo.png` with `System.Drawing`. Run it only after replacing the artwork; the generated
      ICO is committed so normal builds need no Windows-only tooling. Linux icon sets and the macOS
      `.icns` bundle remain Phase 10 work.
- [x] Localized **About** window reached from the sidebar footer next to Settings: `logo_name.png`,
      app name and tagline, assembly version (currently 0.2.1), Debug/Release configuration, .NET, Avalonia and
      OS descriptions, data-folder path, "GitHub repository", "Open data folder",
      "Copy diagnostic info", the local-storage/privacy note, the non-affiliation notice and
      Avalonia/.NET credits. Escape closes it. `AppInfo.RepositoryUrl` is the single URL constant,
      and `ExternalLauncher` centralizes URL and folder launching.
- [x] Diagnostics contain version, build configuration, runtime versions, OS and data folder only.
      No secrets, API key or `secrets.json` path is included; a test asserts this.
- [x] 14 new tests (762 Debug, 755 Release): new built-in names/IDs/icons/colors, migration order
      and collision rules, accent-insensitive validation, sidebar footer and scroll layout, action
      row centring, About view model and diagnostics, headless About in English and French,
      Escape-to-close, and an audit that every window declares the app icon.

### Phase 7 UI polish — second pass

- [x] **Themed client-area title bar for every window.** Avalonia 12 draws the caption inside the
      client area while Win32 keeps the native frame: `WindowDecorations="Full"` plus
      `ExtendClientAreaToDecorationsHint="True"`. This keeps OS dragging, resize borders, Windows 11
      Snap Layouts, the system menu, Alt+F4/Escape and accessibility, and the caption buttons keep
      their `WindowDecorationProperties.ElementRole` roles. One reusable `ControlTheme`
      (`TubeNestWindowDecorations` in `Resources/Themes/WindowChrome.axaml`) paints the title bar in
      the overlay layer so the window background cannot hide it, and shows the app logo plus the
      bound window title. A second theme (`TubeNestDialogWindowDecorations`, `BasedOn` the first)
      hides minimize/maximize for modals; close remains. Modals are marked `Classes="dialog"`,
      which also applies the modal background and keeps them centred, taskbar-less and
      non-minimizable/maximizable.
- [x] **One platform seam.** `IWindowChrome` / `WindowsWindowChrome` / `NullWindowChrome` behind the
      `WindowChrome.IsEnabled` attached behaviour, enabled once by the global `Window` style. The
      Windows implementation extends the client area and keeps the DWM dark-frame call as a border
      fallback; other platforms and headless tests get the no-op and keep native decorations.
      Windows is verified; Linux and macOS use the native-decoration fallback and are unverified.
- [x] **Modal surfaces.** New tokens `ModalBackgroundColor`, `FormPanelColor`, `InputBackgroundColor`
      and `TitleBar*` (light and dark). The modal background is clearly distinct from the main window
      background in both themes, and `Window.dialog` applies it to every dialog.
- [x] **About** widened to 840 px (`MinWidth` 760) with the existing `WrapPanel`: the four actions
      (Repository, data folder, copy diagnostics, license) sit on one row in English and French, and
      only the vertical `ScrollViewer` remains as a safety net.
- [x] **Add/Edit channel**: the scrolling fields now live inside a framed `Border.formPanel` with a
      border, rounded corners, padding and the dedicated form-surface token. The fixed validation
      banner and the footer are unchanged, and the scrollbar never overlaps the fields.
- [x] **Favorite star** is a real 26 × 26 toggle button in both views: filled accent when favorite,
      outlined muted grey when not, with the localized "Add to favorites"/"Remove from favorites"
      tooltip and an immediate visual update.
- [x] **Grid drag grip**: the separate reorder button is gone; a subtle centred pill at the top edge
      takes its place, visible only in the Personalized sort and brighter on hover. The list keeps
      its existing grip slot. Clicks still select, double-click still opens, and the three action
      buttons never start a drag.
- [x] 6 new tests (768 Debug, 761 Release): About one-row layout in both themes and French, modal and
      form surfaces distinct in light/dark, About dialog chrome and background, every modal opting
      into the shared dialog title bar, the editor form panel and its token, the star's two states
      and tooltip, the grid grip only in Personalized, and the three-button centre line.

### Phase 7 UI polish — third pass

- [x] **Grid card favorite star**: raised 2 px with a `TranslateTransform` for optical alignment with
      the Open and menu glyphs while keeping its 26 × 26 hit area. The alignment test documents the
      intentional 2 px offset (grid) versus the shared centre line (list).
- [x] **Grid drag grip spacing**: the card's own padding moved to an inner content `Grid` so the grip
      can sit near the top edge while the content keeps its 16 px inset. Final deliberate values: the
      grip is a 3 px tall pill whose top is 6 px from the card's outer edge (1 px border + 5 px
      margin, i.e. 5 px inside the border), and it clears the highest icon below it (the raised star)
      by 21 px. It stays visible only in Personalized sort, brighter on hover, with the same drag
      logic and cursor.
- [x] **Minimize glyph centred**: the caption dash is now a 10 × 1 `Path` centred by the caption
      button's `VerticalContentAlignment=Center` (fixed in our `TubeNestCaptionButton` theme, not by
      replacing the system buttons). Verified against a real window with a Win32 `PrintWindow`
      capture: the dash's pixel centre (y=18) matches the maximize square and close cross (y=17.5)
      within 0.5 px. Modal dialogs hide minimize/maximize, so only the main window shows the glyph.
      A headless contract test pins the 10 × 1 dash and the centring setter.
- [x] **Toolbar refresh removed**: metadata refresh stays reachable from the card, list-row and
      three-dot channel menus (all built from `ChannelActionsMenuDefinition`). The toolbar button,
      its command/property and the `Toolbar.RefreshMetadata` strings were removed; the channel menu
      label and tooltip remain.
- [x] **Toolbar layout**: a Grid with a flexible `*` search column (`MinWidth` 180, `MaxWidth` 420)
      and separate Auto columns for Add, the view switch and Sort. The search shrinks first; below
      1100 px the `Window.compact` class hides the Add/Sort labels (icons keep their tooltips). The
      window `MinWidth` is now 900 px. Headless tests exercise 800/900/1000/1200/1400 px in English
      and French, assert no toolbar control overlaps, that content reflows, and that the sidebar and
      two-card grid stay usable at the minimum width.
- [x] 5 new tests (773 Debug, 766 Release): the raised-star alignment offset, the grip's top gap and
      icon clearance in both themes and French, the toolbar reflow/overlap sweep in English and
      French, the minimum-width sidebar/card-grid check, the refresh menu in grid/list/three-dot,
      and the minimize-dash theme contract.

### Regenerating the application icon

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-AppIcon.ps1
```

The script only reads `src/TubeNest/Assets/logo.png` and overwrites
`src/TubeNest/Assets/logo.ico`. Commit both the artwork change and the regenerated ICO.

## Phase 8 — ZIP library export / import (DONE)

Recorded before implementation, as required.

**Archive layout (format `tubenest-library`, format version 1).** `manifest.json` (format,
format version, document schema versions, app version, UTC export date and counts), `channels.json`
(the existing schema-2 channel document, sample channels filtered out), `categories.json` (the
existing category document: full display order plus custom categories), `settings.json` (theme,
accent, default view, card size and sort only — never the language or any credential) and
`avatars/<generated-name>.<ext>` with forward-slash entry names. Exported channel thumbnail paths
are rewritten to those generated relative names. The export writes to a temporary file beside the
destination and moves it into place only after the ZIP is complete.

**Import pipeline.** `LibraryArchiveReader` opens the ZIP once and enforces: a manifest with a
supported format version (older documents are accepted, a newer format is rejected with a clear
message), an entry-count limit, a total uncompressed-size limit, per-entry and compression-ratio
limits, case-insensitive duplicate names, and strict entry-name validation (no backslash, drive
letter, absolute path, `.`/`..` segment or empty segment). Unknown entries reject the archive;
`secrets.json` is ignored and never imported. JSON documents are read with the existing persistence
options, then repaired through `ChannelDocument.ToChannels()` / `CategoryCatalogFactory`; rejected
records are reported. Avatars are validated with the existing magic-byte detector, size-limited and
staged in a temporary folder owned by the package.

**Planning (no mutation).** `LibraryImportPlanner` produces a plan: channels to append, duplicates
matched by channel ID then normalized URL, category remapping (built-in by stable ID, custom by ID
then normalized base name), unknown built-in IDs mapped to Uncategorized with a warning, and new
channels appended after the current global rank in archive order. Modes are Merge (default) and
Replace; the duplicate strategy is Keep existing (default) or Replace with imported. Appearance is
opt-in in both modes through "Also import appearance settings"; in Merge nothing else from
`settings.json` is used, while Replace also restores the view/sort preferences.

**Apply, backup and recovery.** Before any mutation the applier writes a normal library ZIP to
`<data folder>/backups/`, keeping the five most recent files. Categories are written first, then
channels, then settings, all through the existing stores (`ICategoryStore`, `IChannelStore`,
`ISettingsService`); in-memory state is updated only after each write succeeds. Any failure restores
the captured pre-import snapshot through the same stores and reports the backup path. The YouTube
key in `secrets.json` is never read, written or included. A result report lists imported, skipped,
replaced, conflicting and failed counts with readable skipped/failed entries.

**UI.** The Settings dialog gains a Library section: Export (StorageProvider save picker), Import
(open picker → `ImportPreviewDialog` → apply → `ImportReportDialog`), a backup list with
"Restore selected backup" (previewed in Replace mode), and "Open backups folder". Export and Import
use short button labels; the full wording stays available as the tooltip and accessibility name.
Export/import run asynchronously with an inline progress bar and a Cancel button. Every new string
lives in en/fr and every surface uses the existing modal styles and theme tokens.

### Implementation result

The design above is implemented in `src/TubeNest/Services/Library/`:

- `LibraryArchiveFormat` / `LibraryArchiveModels` / `LibraryArchivePackage` — archive contract,
  manifest and settings documents, typed errors, warnings and progress.
- `LibraryArchiveReader` — one-pass validation (manifest and schema versions, entry count, total
  and per-entry size, compression ratio, duplicate and unsafe names, unknown entries), JSON repair
  through the existing persistence paths, avatar magic-byte validation and staging.
- `LibraryArchiveExporter` — temporary-file-then-move export, generated relative avatar names,
  sample and secret exclusion.
- `LibraryImportPlanner` — side-effect-free Merge/Replace plan, duplicate and category matching,
  rank append, avatar mapping and warnings.
- `LibraryImportApplier` — flush, backup, avatar copy, category/channel/settings writes, in-memory
  catalog/library update and rollback on failure.
- `LibraryBackupService` — ordinary export ZIPs in `<data>/backups`, newest five retained.
- `LibraryTransferService` — the single façade used by the UI.

Supporting additions are `AvatarCache.StoreImported` (new safe names for archive avatars),
`CategoryCatalog.Replace` and the DI registrations in `CompositionRoot`. The Settings dialog now
has a Library section, and two modal dialogs (`ImportPreviewDialog`, `ImportReportDialog`) show the
preview/report. Restoring an automatic backup reuses the normal import flow with Replace forced and
appearance import enabled, so it receives the same validation and backup guarantees. All new text
exists in English and French, and every surface uses the shared dialog styles and theme tokens.

**Verification (2026-12-01).** Debug build: 0 warnings, 0 errors. Release build: 0 warnings,
0 errors. `dotnet test` (Debug): **837 passed**. `dotnet test -c Release`: **830 passed**.
Phase 8 adds 64 tests covering export contents and secret exclusion, round-trip restore, merge
duplicate strategies, Replace, category ID/BaseName mapping, unknown categories, rank order,
non-mutating previews, backup creation and retention, rollback and backup failure, future and
corrupted archives, traversal, duplicate/unknown entries, size and compression limits, invalid and
missing avatars, cross-platform entry names, progress reporting, the transfer view model and the
headless preview/report dialogs. The localization and color audits remain green.

## Phase 8 fix pass — manual-test defects (DONE)

Root causes were confirmed by code reading and are now pinned by regression tests.

- **The app exited after an import.** `LibraryImportApplier` used `ConfigureAwait(false)` for
  every await. After disk I/O the continuation ran on a thread-pool thread and mutated UI-bound
  state (`ChannelLibrary.Replace`, `CategoryCatalog.Replace`, `SettingsService.Update`, and
  `ThemeService.Apply`/`AccentService.Apply`), which raised Avalonia collection/resource
  notifications off the UI thread and terminated the process. The applier now snapshots, commits
  and rolls back through `IUiDispatcher`: `AvaloniaUiDispatcher` posts to `Dispatcher.UIThread`,
  while unit tests use `InlineUiDispatcher`. Only live appearance application is marshalled
  separately.
- **Appearance import failed in both Merge and Replace.** The same off-thread mutation reached
  `ThemeService.Apply`/`AccentService.Apply`, and the exception surfaced as a failed import.
  Appearance values are now validated in `LibraryArchiveSettingsDocument.ApplyTo`; invalid values
  keep the current setting and add `InvalidAppearance` warnings. A live theme/accent failure is
  non-fatal: the library import succeeds and the report carries an `AppearanceNotApplied`
  warning.
- **Rollback was not independent of the failed step.** Rollback used the injected stores, so a
  store that had just failed could fail again and hide the original state. Rollback now creates
  fresh `ChannelStore`, `CategoryStore` and `SettingsStore` instances from `PersistencePaths`,
  retries each write three times, and restores channels, categories and settings consistently.
  If recovery still cannot complete, the dialog gives the exact steps (Import → choose the backup
  file → Replace, appearance unchecked) and the backup path; it never claims success.
- **`backup` versus `backups`.** The canonical folder is `backups`. `LibraryBackupService`
  migrates ZIPs from a legacy `<data>/backup` folder into `backups` without overwriting a file or
  deleting the legacy folder.
- **Crash logging.** A minimal `AppLog` in `Infrastructure` records unhandled exceptions
  (`AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException` and the Avalonia UI
  thread handler) to `<data>/tubenest.log` with the type, message and stack only; Debug builds
  also echo to stderr. It is initialized from `Program.Main` and extended by `App`, and caught
  import errors are logged before the existing report dialog is shown. The design leaves room for
  the Phase 9a diagnostics work.

**Sidebar brand.** The logo is no longer repeated in the sidebar header. The header shows
"TubeNest" with `AppInfo.DisplayVersion` (`v0.2.1`) directly below in the muted `caption` style,
read from the assembly so there is one source of truth. The footer no longer shows a second
version. The logo remains the window and executable icon and the About window artwork.

**Settings Library section.** The dialog is 720 px wide with `MinWidth` 640, and the three Library
buttons sit in a `WrapPanel` with `HorizontalAlignment="Left"` as a safety net. Export and Import
use the short labels "Export"/"Import" (fr "Exporter"/"Importer"); the full wording remains the
tooltip and automation name. "Open backups folder" keeps its full label. A headless layout test
checks one row and card containment in both languages.

**Verification (2026-12-02).** Debug and Release builds: 0 warnings, 0 errors.
`dotnet test` (Debug): **854 passed**. `dotnet test -c Release`: **847 passed**. The fix pass adds
17 tests: appearance import in Merge/Replace (live, persisted and after restart), invalid
appearance values and invalid settings JSON, fault injection at category/channel/settings writes
with exact profile restore, non-fatal live appearance failure, view-model catch/log, the recovery
message, legacy backup migration, the crash log, the headless post-import main window and report,
the sidebar brand, and the Settings Library layout in en/fr. The localization and color audits
remain green. Headless tests now register Inter, matching the real app's font metrics.

## Pre-Phase 9a improvement pass (DONE)

A small hardening pass before Phase 9, without starting Phase 9 itself.

**Avatar cache cleanup.** Channel delete, avatar replace/reset and metadata refresh now remove a
cached file only after the new state has been persisted and only when no remaining channel (keyed
case-insensitively on Windows) still references it, so hash-named remote avatars shared by several
channels survive. `AvatarCache.SweepOrphans` removes unreferenced regular files directly inside
`avatars/`: it never follows a reparse point or an outside path, leaves files modified in the last
five minutes alone, tolerates locked files, and writes one `avatar-sweep` line with the count and
freed bytes. `AvatarMaintenance` allows a startup sweep only when the last channel load was
`Missing` or `Loaded` (never after a failed or recovered load) and when no sample channel is loaded;
imports and restores sweep after their successful commit. No file contents are logged.

**Settings selection state.** `SettingsViewModel` now reads the language, theme and accent from
`LocalizationService`, `ThemeService`, `AccentService` and `SettingsService` and subscribes to their
change notifications. An import can therefore update the selectors of an already-open dialog, and
the custom `#RRGGBB` accent reports as selected instead of leaving every preset unchecked: a filled
indicator next to the colour input marks the active custom accent.

**Category sorting.** A sort button next to the sidebar's "+" opens a keyboard-accessible menu with
Personalized, Name A–Z and Name Z–A; the current choice carries a radio check. Name modes compare
the displayed localized names with a culture-aware, case- and accent-insensitive comparison, mixing
built-in and custom categories; Uncategorized is always last. The same order feeds the Add/Edit and
Change-category pickers and the channel "Category" sections, and a language change re-sorts live.
Outside Personalized, category drag-and-drop is disabled with a localized tooltip while dropping a
channel onto a category still works. The manual catalog order is never modified, the choice is
stored as `AppSettings.CategorySort`, and old or invalid settings fall back to Personalized. The
display preference travels with the existing appearance export/import.

**Archive diagnostics.** Expected `LibraryArchiveException` rejections now log one `AppLog.Write`
line containing only the error code, with no stack trace; unexpected exceptions still log in full.
Every `LibraryArchiveError` value is covered by a localized English and French message, and a
rejected archive leaves the data folder byte-for-byte unchanged (pinned by test).

**Verification (2026-12-02).** Debug and Release builds: 0 warnings, 0 errors.
`dotnet test` (Debug): **893 passed**. `dotnet test -c Release`: **886 passed**. The pass adds 39
tests covering exclusive/shared avatar deletion, replace, orphan sweep age/path/reparse handling,
sweep logging, unsafe-load and sample guards, import Replace and backup restore cleanup, external
accent/theme/language changes with an open or reopened Settings dialog, appearance applied through
the import path, category ordering in every mode with accented mixed names, Uncategorized last,
picker/sidebar/group parity, language re-sort, drag gating, manual-order preservation, settings
migration, the headless sort menu, expected-rejection logging, full archive-error localization and
the no-write rejection guarantee. The localization and color audits remain green.

## Phase 9a — quality pass (DONE)

Coverage, robustness, diagnostics and large-library performance. Accessibility and CI are
Phase 9b; this phase stops before them.

**Coverage audit.** `docs/QA.md` maps every requested area to its test files and records the gaps
that were filled: category deletion with channel reassignment across a restart, full
export → clean-profile import through the composition root, startup with a missing/empty/unwritable
data folder, reorder → restart, and the global error and single-instance paths. `IntegrationFlowTests`
runs the three required end-to-end flows with real stores in temporary folders and a mocked API.

**Diagnostics.** `AppLog` now rotates `tubenest.log` at 512 KiB and keeps three older files.
Failed channel, settings and category saves log one line with the exception type and message; failed
YouTube calls log the reason and HTTP status only — never a URL, query string, key or library
content. The existing unhandled-exception hooks remain.

**Global error dialog.** An unhandled UI-thread exception is logged, marked handled and shown in a
localized, non-modal window with a scrubbed, truncated detail block, a "Copy details" action and a
pointer to the log folder. Repeated failures while the dialog is open do not stack. Expected
user-input rejections stay one-line warnings without stack traces.

**Single instance.** `SingleInstanceGuard` takes an exclusive `FileShare.None` handle on
`<data>/tubenest.lock` using only cross-platform .NET file APIs. A held handle makes the second
launch show a localized notice without building the composition root or touching the profile. A
marker left by a crash is reusable, and an unwritable folder starts without a guard rather than
blocking the app.

**Large library.** The grouped presentation is flattened into `LibraryRowViewModel` rows and bound
to a `VirtualizingStackPanel`; the grid slices channels into `GridColumns` cards per row and the
list uses one channel per row. `MainWindow` recomputes `GridColumns` from its width (clamped 1..8).
Avatars decode lazily at 96 px and use a 256-image LRU cache. `PerformanceTests` builds 2,000
channels across 44 categories: build ≈49 ms, search ≈4 ms, sort ≈32 ms, 667 grid rows with 12
realized cards, 9 realized list rows and 12 avatar requests. No speculative rewrite was required.

**Threading.** Every continuation that mutates observable or Avalonia state goes through
`IUiDispatcher`; `ConfigureAwait(false)` is kept only where no UI-bound state is touched.
`UiThreadDiagnostics` is an opt-in guard: `ChannelLibrary` and `CategoryCatalog` throw when an
off-thread mutation happens while a test probe is installed. The rule is documented in `AGENTS.md`
and pinned by `UiThreadDiagnosticsTests`.

**Dependencies.** `dotnet list package --vulnerable --include-transitive` reports no vulnerable
packages. Outdated versions are intentionally pinned; upgrading is a separate change. The
localization audit keeps code keys and both catalogs in sync.

**Verification (2026-12-02).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test`
(Debug): **915 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **908 passed**. The phase
adds 22 tests (rotation/redaction, single instance, UI-thread guard and guarded main flows,
unexpected-error view model, three integration flows, three startup folder cases,
virtualization/performance and lazy avatars).

## Phase 9b — accessibility, UI refinement and CI (DONE)

Keyboard-first operation, screen-reader metadata, a contrast audit, non-color state cues,
layout hardening and a cross-platform pipeline. No new features and no token-only color
regressions; the localization and color audits stay green.

**Keyboard.** Global shortcuts are tunnelled so they work whatever control has focus:
`Ctrl+F` focuses and selects the search field, `Ctrl+N` adds a channel, and `Esc` clears an
active search (dialogs already close with `Esc`). Channel cards and rows are focusable and
handle `Enter` (open), `Space` (select), `Delete` (existing confirmation), `Menu`/`Shift+F10`
(context menu) and arrow navigation (`Left`/`Right` in the grid, `Up`/`Down` in the list, with
row stepping in the grid). Shortcuts are shown in tooltips and in `README.md`.

**Reordering without a mouse.** The channel menu gained localized **Move up** / **Move down**
items. They are visible only when the active sort is Personalized and the channel is modifiable,
enabled only when a reorderable neighbour exists, and route through
`MainWindowViewModel.MoveChannel` → `ReorderChannel`, so rank persistence and validation are
shared with drag and drop.

**Dialogs and focus.** `DialogFocusBehavior` is attached to the `Window.dialog` style. It focuses
a control named `InitialFocus` first, then the first text field, picker or button. Editors focus
their name field; destructive confirmations (channel delete, category delete, refresh overwrite,
import preview) moved `InitialFocus` and `IsDefault` to Cancel, so `Enter` is always the safe
action. Every dialog launch now goes through `ShowDialogWithFocusRestoreAsync`, which returns
focus to the invoker when the modal closes.

**Screen readers.** Every icon-only button in the shell and dialogs now carries
`AutomationProperties.Name`; channel cards/rows expose name, category and favorite state, and
category entries expose name plus live count. All values come from localized keys, so they follow
a language change. Notifications and validation errors are live regions (`Polite`/`Assertive`).
`AccessibilityTests` walks the visual tree of the shell and six dialogs and fails on a visible
icon-only `Button` with no name.

**Contrast and non-color cues.** `ThemeContrastTests` checks text tokens on every surface in both
themes (4.5:1), semantic and on-accent pairs, the focus ring and every curated/sample accent
(3:1). Token fixes: light tertiary text `#8B93A3 → #626A78`, dark tertiary `#717A8C → #8A93A6`,
light warning `#A86400 → #965900`, Slate preset `#475569 → #64748B`. `BorderSubtleColor` and
`BorderStrongColor` are the only documented decorative exceptions. Accent-colored text was
replaced by primary text where the accent could not guarantee AA (selected navigation, active
segment, avatar initials). Selection and drop targets add a 2 px border; favorites
switch filled/outline stars; notifications add success/warning/error glyphs.

**Layout hardening.** Card and row titles trim with `CharacterEllipsis` and expose the full name
in a tooltip. `LayoutRefinementTests` checks the 900×640 minimum window in English and French,
24 px minimum targets and a 300-character name inside the fixed card width. DPI scaling is a
documented manual check.

**CI and cross-platform review.** `.github/workflows/ci.yml` restores, builds Release and runs
the headless suite on Windows and Ubuntu for every push and pull request; a macOS job runs on
main pushes and manual dispatch only. Actions are pinned to major versions, `contents: read` is
the only permission, NuGet is cached and `.trx` results are uploaded. Cross-platform fixes:
the JSON write-gate now normalizes case on macOS as well as Windows, and the folder launcher
falls back to `explorer.exe` / `open` / `xdg-open` when Avalonia has no launcher. `docs/PLATFORMS.md`
records the honest matrix: Windows is manually verified; Linux and macOS are CI build/test only.

**Verification (2026-12-02).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test`
(Debug): **935 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **928 passed**. The phase
adds 20 tests: keyboard/focus (10), accessible-name and live-region audits (4), contrast matrix
(4) and layout/long-text checks (2). The workflow YAML was parsed locally; the workflow itself
cannot be run from this machine and will be exercised on the first push.

## Pass A — categories, search, URL and RTL fixes (DONE)

An improvement and bug-fix pass after Phase 9b, without starting Phase 10. It keeps the UI-thread
rule, token-only colors, localization parity and the contrast/accessibility audits green.

**15 new built-in categories.** Travel, Movies & Series, Design, Mythology, Thriller & Crime, Books &
Stories, ASMR, Vlogs, Animated Backgrounds, Podcasts, Arts, Magic Tricks, Audiobooks, PC & Consoles,
and Restoration & Repair bring the total from 20 to **35** built-ins (36 sidebar entries with
Uncategorized). IDs are stable (`travel`, `movies-series`, …), English/French names ship in both
catalogs, and sort orders 20–34 append after the existing built-ins. Each has a fitting icon and a
distinct palette color; `CategoryColors.Palette` now has 35 entries. Startup migration inserts only
the missing built-ins after the last present built-in, so the user's existing order is preserved.
Custom categories may still share a built-in display name (kept, never merged), as documented.

**Uncategorized icon.** The virtual filter now shows a folder icon in the sidebar, in every category
picker and in category section headers, while staying `null`-backed, last and non-reorderable.

**Category search.** A live filter sits above the category list (below All Channels/Favorites). It
matches the displayed localized name case- and accent-insensitively, keeps the current selection
even when filtered out, shows a localized "No matching categories" state, and keeps Uncategorized
only when it matches and always last. While filtering, drag reordering is disabled with a localized
tooltip; channel drops onto visible categories still work. `Esc` clears the filter when it has focus.
The filter is transient and never persisted.

**Reusable clearable search.** `ClearableSearchBox` is now used by the channel toolbar, the sidebar
category filter and the category picker. Its clear button appears only when the field has text, has a
localized tooltip and automation name, is reachable with Tab and activated with Space/Enter, and
returns focus to the field after clearing.

**YouTube URL fixes.** `YouTubeUrlParser` now percent-decodes and NFC-normalizes handles and legacy
names, accepts Unicode in both raw and encoded form, tolerates query strings and trailing tabs, and
still rejects videos, shorts, live, embeds, playlists, `youtu.be` and non-YouTube hosts. A single
non-reserved path segment is treated as a legacy custom name using a documented reserved list.
`YouTubeService` verifies `@handle` with `channels.list?forHandle` (properly encoded); `/user/`,
`/c/` and legacy names try `forHandle`, then `forUsername`, then `search.list`, stopping at the first
verified match. An accented handle gets one `forHandle` retry with combining marks stripped, but the
returned handle/custom URL must still match the original case- and accent-insensitively, so a
different channel is never added. Duplicates treat raw, percent-encoded, NFC and NFD forms as the
same URL identity; the real `ChannelId` remains the primary key once the API returns it. Manual add
works for every accepted form offline and stores a decoded NFC URL. Localized errors distinguish
unsupported URL type, not found (with an `@handle` / `/channel/UC…` suggestion), quota, network and
invalid key; the API key is never logged or shown. Official API behavior was re-verified on
2026-12-02 (see the Phase 5b facts table).

**Right-to-left text.** `TextDirection` implements the browser `dir="auto"` first-strong rule for
Arabic, Hebrew and neighbouring RTL scripts, ignoring leading spaces, digits, punctuation and emoji.
Channel names, handles and category names in cards, lists and tooltips, every editor field and the
lookup preview bind their `FlowDirection`; a `ContentFontFamily` fallback chain covers Arabic glyphs.
Ellipsis and right alignment are preserved and covered by headless tests.

**Verification (2026-12-03).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test`
(Debug): **1037 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **1030 passed**. The pass
and its follow-up fixes add 102 tests covering built-ins, migration/import, category search, the
clearable search control, list-row control order, URL parsing and resolution (mocked HTTP only),
duplicate normalization, localized errors, key redaction and RTL rendering.

**Clear-search icon fix.** `PathIcon` renders its `Data` as a filled geometry, so the clear button's
open line-only `"M2,2 L10,10 M10,2 L2,10"` path had no area and drew nothing. The clear and
notification-dismiss glyphs now use a closed, filled X, and an explicit `closeIcon` style keeps the
foreground at `TextTertiaryBrush` by default and in the disabled state, at `TextPrimaryBrush` on
hover, press and focus. A headless test renders the real control in both themes and checks that the
glyph fills its centre, stays visible, and keeps at least 4.5:1 contrast against the surface in all
four states.

## Pass B — precise channel drop preview (DONE)

An improvement pass after Pass A, still without starting Phase 10. It keeps the UI-thread rule,
token-only colors, localization parity and the contrast/accessibility audits green, and leaves the
Phase 6b contract untouched: reordering only in Personalized sort, a 6 px drag threshold, Escape
cancels, sidebar category drops still move the channel, and Move up / Move down remain the keyboard
alternative.

**Precise insertion index.** `ChannelDropIndex.Compute` is a pure helper that maps a pointer point to
a gap between channel slots. It first picks the row band (wrapped rows are tested row-first, then by
horizontal midpoint), then counts card centres strictly left of the pointer; the list view is the
single-column case. First and last slots, the last partial row and empty space after the last item are
covered by theory tests for several grid column counts. The window no longer draws a free-floating
line that can overlap a card.

**Ghost placeholder.** During a drag the presentation-only `GridRows` / `ListRows` collections receive
one transient `ChannelViewModel` placeholder at the exact target slot; `VisibleChannels`,
`Channel.SortOrder` and the persisted file are never touched before the drop. The placeholder is
card- or row-sized, shows a dashed accent outline with a subtle accent tint (theme tokens only), and
is not focusable or hit-testable. The dragged item stays dimmed at its origin. Neighbouring cards and
rows shift with a 150 ms cubic ease-out `TranslateTransform`; the animation is skipped when Windows
reports reduced motion or the jump exceeds 500 px, so large moves never block input.

**Cancellation is total.** Escape, a drop outside the list, a lost pointer capture or window
deactivation all clear the preview and restore the original layout with no leftover placeholder.
Dropping commits the previewed slot through the existing `ReorderChannel` path, so the persisted order
matches what the user saw. The sidebar category highlight is unchanged; the ghost disappears while
the pointer is over the sidebar and reappears when it returns to the library.

**Auto-scroll and virtualization.** A 16 ms `DispatcherTimer` scrolls the active `ScrollViewer` when
the pointer is within 56 px of the top or bottom edge, up to 28 px per tick and faster nearer the edge;
it stops at the bounds and is disposed with the drag. The preview is recomputed after layout at
`DispatcherPriority.Loaded`, so it stays correct while rows are recycled. A 2,000-channel performance
test confirms the ghost preview rebuilds quickly, realized cards stay bounded (virtualization intact)
and the preview clears cleanly.

**Verification (2026-12-03).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test` (Debug):
**1061 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **1054 passed** (the seed-only tests
are compiled out). New coverage: 8 pure geometry/auto-scroll/animation tests, 8 view-model preview
tests, the headless `ChannelDragDropTests` class (18 tests, including the Phase 6b cases) with ghost
appear/move/cancel/reappear, list-row ghost, realized grid/list geometry and persisted-after-drop
assertions, plus the 2,000-channel performance check.

## Fix pass C — exact drop slot, stable ghost, multi-selection (DONE)

A follow-up to Pass B, still before Phase 10. It keeps the UI-thread rule, token-only colors,
localization parity and the contrast/accessibility audits green, and preserves the Phase 6b/Pass B
contract: reordering only in the Personalized sort, a 6 px drag threshold, Escape/outside/capture-loss
cancellation, auto-scroll, sidebar category drops, Move up / Move down and reduced motion.

**Drop-slot semantics (BUG 1).** The dragged channel or group is removed from the displayed layout
and the ghost is a single cell at insertion index `k`, a 0-based position among the remaining cells
plus the ghost. The preview order is `rest.Take(k) + ghost + rest.Skip(k)`, and the drop writes that
same `k`. `ChannelRanking.MoveToSlot(channels, visibleIds, movedIds, slot)` is the one shared
definition: it removes the moved group, keeps its visible relative order, inserts it consecutively
at `k`, leaves hidden channels in their slots and renumbers the rank densely. `ShowChannelDropPreview`
and `CompleteChannelDropPreview` both delegate to it, so the preview can never disagree with the
write. Owner examples (9 cards, 3 columns: 2→5 lands 5, 8→5 lands 5) and exhaustive `(from, to)`
tests cover several library sizes and column counts, including filtered views where hidden channels
keep their global relative order.

**Fixed-geometry ghost (BUG 2).** `ChannelDropLayout` captures the uniform grid once at drag start
(columns, card size, pitch, origin, scroll offset) and maps a pointer point to a ghost-cell index by
nearest cell, clamping past the end. The handler never hit-tests the moving cards, so the ghost
cannot feed back into its own position; the only rebuilds happen on a column change or resize, and
the preview is recomputed after auto-scroll once layout settles. A 6 px hysteresis keeps a pointer
sitting on a boundary from oscillating. The slot is unchanged → no row rebuild and no animation.
The ghost stays at the nearest valid slot over the whole library (gaps, margins, below the last row)
and hides only over the sidebar, outside the window or on cancel. Tests cover pointer paths,
stability, ghost-never-disappears-over-the-library and the 2,000-item performance case.

**Multi-selection (improvement 3).** One `HashSet<Guid>` selection is shared by the grid and the
list, with an anchor for ranges. A plain click selects only, `Ctrl+click` toggles, `Shift+click`
selects the visible range, `Ctrl+A` selects all visible, `Esc` clears (after a cancelled drag), and
`Shift+arrows` extend while `Ctrl+Space` toggles and `Space` selects only. The selected card carries
the existing border/tint plus a check badge, and a localized "N selected" indicator offers a clear
action. The selection is transient and pruned when channels disappear or are filtered out, then
restored onto the rebuilt view models after a reload. Debug samples are never selectable for moves
or modifications.

**Group actions.** Dragging a selected card drags the whole selection; an unselected card first
becomes the sole selection. The visible relative order is preserved, the ghost shows one slot with a
`×N` badge, and the group lands consecutively at `k` using the BUG 1 semantics; filtered writes keep
hidden channels in order and every operation is one snapshot save. Sidebar group drops move all
selected channels in one save. The context menu disables Open/Copy/Edit/Refresh for a multi-selection
with a localized explanation, while Move up/down, Change category, favorite and Delete apply to the
whole group; Delete shows one count-aware confirmation. Accessible names and live announcements say
"N selected".

**Verification (2026-12-03).** Debug and Release builds: 0 errors. `dotnet test` (Debug): **1097
passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **1090 passed** (the seed-only tests are
compiled out). New coverage: pure drop-layout and ranking-slot theory tests, exhaustive group-drop
and filtered group-reorder logic, selection set operations and keyboard selection, one-save category
move, bulk-delete confirmation, and persisted final order after restart.

## Fix pass C follow-up — press semantics, authoritative drag payload and list scrollbar (DONE)

A follow-up to Fix pass C, still before Phase 10. It keeps the UI-thread rule, token-only colors,
localization parity and the contrast/accessibility audits green, and preserves every completed
Pass B / Fix pass C behavior: exact drop slot, fixed geometry, ghost/count badge, auto-scroll,
sidebar category drops, bulk menu actions, keyboard selection/navigation and single-item drags.

**Press and right-click semantics (BUG 2, BUG 4).** `OnChannelPointerPressed` is button-aware. A
plain left press on an unselected card selects only it; a plain press on an already-selected card
keeps the whole group and stores a deferred collapse. Releasing without crossing the 6 px threshold
collapses to the pressed card; crossing the threshold clears the deferred state and drags the group.
Ctrl toggles, Shift extends, and right-click keeps a selected group (or replaces an unselected
selection) before opening the collective menu. Pointer capture loss, window deactivation, close and
Escape clear the deferred collapse without changing the selection. There are no timing hacks; the
gesture is resolved from pointer events alone.

**One authoritative payload (BUG 1, BUG 3, BUG 5).** `ChannelDragPayload` owns a private
`tubenest.channel-ids` application format containing newline-separated GUIDs in visible order.
`BeginChannelDrag` builds it once from the selection; single- and multi-item drags use the same
shape. Every drop path (`OnChannelDragOver`, `OnChannelDrop`, `OnCategoryDragOver`,
`OnCategoryDrop`, `ShowChannelCategoryDropFeedback`) reads that payload and validates it through
`ValidateChannelDragIds`: malformed, duplicate, unknown, sample and (for reordering) invisible IDs
are dropped while order is preserved, and an empty result is a safe no-op. No handler falls back to
`_draggedChannelId` or the item under the pointer; the payload is the only source of truth. Category
moves reuse `ChangeCategoryMany` and reorders reuse `MoveChannelsToSlot`, so a group operation is
one bulk save.

**List scrollbar clearance (UI).** `ListItems` gets an 18 DIP right inset inside the list
`ScrollViewer`, so the overlay scrollbar clears every row frame. Grid geometry is untouched, row
sizes and alignment stay consistent, and the horizontal scrollbar remains disabled.

**Verification (2026-12-03).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test`
(Debug): **1121 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **1114 passed** (the
seed-only tests are compiled out). The follow-up adds 24 tests: payload round-trip/order/dedupe and
malformed/empty shapes (4), press/capture-loss/deactivation/right-click selection (12), payload
category and reorder paths including Uncategorized, invalid payloads, filtered views and grid/list
(7), and the realized list-scrollbar geometry check (1). The localization, color and contrast audits
remain green.

## Small pass — wider category icon picker and "Edit" menu label (DONE)

A small follow-up before Phase 10. It keeps the UI-thread rule, token-only colors, localization
parity and the existing category behavior unchanged.

**Wider icon catalog.** `CategoryIcons` grows from 39 to **66** icons with 27 new vector paths:
rocket, bell, flag, gift, clock, calendar, bar chart, pie chart, cloud, sun, moon, fire,
snowflake, water, shield, key, lock, shopping cart, coffee, pizza, dumbbell, car, home, location,
light bulb, map and trophy. Every key is unique and stable for `categories.json`, every path is
valid SVG data inside the documented 24 × 24 box, and every label exists in English and French.
The Add/Edit Category dropdown picks the new entries up automatically from `CategoryIcons.All`.

**Menu label.** The custom-category context menu now reads **Edit** / **Modifier** instead of
Rename/Renommer. The `Category.Edit` key is only used by that menu item, which remains hidden for
built-in categories through `CanEdit`.

**Verification (2026-12-03).** Debug and Release builds: 0 warnings, 0 errors. Debug tests:
**1122 passed, 0 failed, 0 skipped**. Release tests: **1115 passed** (the 7 seed-only tests are
compiled out). A new `CategoryIconsTests` case parses every embedded path, checks key uniqueness
and confirms each geometry is non-empty and stays inside the 24 × 24 box; the localization audit
confirms every icon key has both English and French labels.

## Phase 10 — publishing and packaging (DONE)

Phase 10 adds no product features. It makes the build reproducible, packages the four target
runtimes, documents the distribution methods and records exactly what was and was not verified.

### One version source

`Directory.Build.props` is now the only place that defines the product version (currently
`0.2.1`):

- `$(Version)` drives `AssemblyVersion` (`0.2.1.0`), `FileVersion` and the informational version.
- `app.manifest.template` is copied to `obj/<config>/<tfm>/app.manifest` by the
  `GenerateTubeNestAppManifest` target and stamped with `$(AssemblyVersion)`; the committed
  `app.manifest` with a hardcoded version was removed.
- `Infrastructure/AppInfo.cs` reads the informational version for the sidebar, About window and
  diagnostics, with `"unknown"` as the fallback instead of a second literal.
- `scripts/publish.ps1`, `scripts/publish.sh`, `scripts/build-installer.ps1`,
  `scripts/build-macos-app.sh`, `scripts/smoke-test.ps1` and the release workflow all read the
  version through MSBuild. Archive names, installer metadata and `CFBundleShortVersionString` use
  that value.
- `AppInfoTests` checks the displayed version against `AppInfo.Version`, not a literal, and the
  Windows smoke test compares the startup log with the MSBuild version.

### Publish profiles

Four self-contained Release profiles in `src/TubeNest/Properties/PublishProfiles/`:

| Profile | RID | Trimming | Single-file | ReadyToRun | Debug symbols |
|---|---|---|---|---|---|
| `win-x64.pubxml` | `win-x64` | Off | Off | Off | None |
| `linux-x64.pubxml` | `linux-x64` | Off | Off | Off | None |
| `osx-x64.pubxml` | `osx-x64` | Off | Off | Off | None |
| `osx-arm64.pubxml` | `osx-arm64` | Off | Off | Off | None |

Trimming stays off because Avalonia resolves XAML resources and bindings by reflection. A trimmed
build would need a full runtime test on every platform, which this phase cannot provide.

Single-file and ReadyToRun were evaluated on Windows and left off:

| Windows x64 variant | Size without PDBs | Decision |
|---|---|---|
| Directory publish | 108.46 MiB | **Chosen**: one layout, simple `.app` assembly, predictable native-library loading |
| Single-file executable | 101.79 MiB | Works, but saves only ~6.7 MiB and was not verified on Linux/macOS |
| ReadyToRun directory | 123.86 MiB | Works, but ~15 MiB larger; the startup gain was not measured |

### Publish scripts

- `scripts/publish.ps1` — publishes one or all four RIDs, strips PDBs, stages README/notices,
  adds Linux desktop assets and a macOS raw-build note, writes `.zip`/`.tar.gz` archives and
  `SHA256SUMS`. All output goes to git-ignored `artifacts/`.
- `scripts/publish.sh` — the Bash equivalent. On macOS it assembles a real `TubeNest.app` with
  `build-macos-app.sh` and zips it with `ditto`; on other hosts it keeps the raw build and writes
  `README-macOS.txt`.
- `scripts/smoke-test.ps1` — launches the published Windows build with an isolated
  `TUBENEST_DATA_DIR`, checks that the process stays alive, matches the startup log line, extracts
  the executable icon and confirms that the notices were packaged.
- `scripts/build-macos-app.sh` — assembles `TubeNest.app` from a raw publish folder, writes
  `Info.plist`, bundles README/LICENSE/notices, builds or copies `TubeNest.icns`, and ad-hoc signs with
  `codesign` unless `--no-sign` is passed.
- `scripts/build-installer.ps1` — optional Inno Setup 6 wrapper. It finds `ISCC.exe` on PATH, in the standard folders or through the uninstall registry, stages `LICENSE`, `README.md` and the notices into the publish folder, builds `artifacts/releases/TubeNest-<version>-win-x64-setup.exe` and regenerates `SHA256SUMS`. The portable ZIP remains primary.
- `scripts/Generate-ThirdPartyNotices.ps1` — regenerates `THIRD-PARTY-NOTICES.txt` from the NuGet
  dependency graph.
- `scripts/Generate-PlatformIcons.ps1` — regenerates the Linux hicolor PNG set and the committed
  macOS `.icns` from `logo.png`.

`TUBENEST_DATA_DIR` was added to `AppDataPaths` for portable installs and the smoke test. Normal
launches still use the OS application-data folder. `Program.Main` writes one startup line with
product name, version and PID so a packaged launch can be verified without a UI automation host.

### Archives produced on 2026-12-05 (0.2.0)

| Archive | Size | SHA-256 |
|---|---|---|
| `TubeNest-0.2.0-win-x64.zip` | 47.84 MiB | `2a01d80e33307fa6324a745f201506179a2706ff12cb92b1f3f01e5e17ecec26` |
| `TubeNest-0.2.0-linux-x64.tar.gz` | 46.04 MiB | `82e01394785269f1a4787bc0f407c3d63b2be0b9481a2c7b36d130c41cd4871f` |
| `TubeNest-0.2.0-osx-x64.zip` | 47.67 MiB | `d3df40981c7c1bcb98bf59909c39f366ab0b1e0555a3b06bfc6ea109638e9868` |
| `TubeNest-0.2.0-osx-arm64.zip` | 45.56 MiB | `08869f19b29d9cace9bc5908de0ae2b55459d96f98f60ee690e83f9510ea0b28` |
| `TubeNest-0.2.0-win-x64-setup.exe` | 36.32 MiB | `49417dfffe4ecd7f47dbb1e4a236d9803806d71d40ed93ac2b170074722a7ec2` |

The full hashes are also in `artifacts/releases/SHA256SUMS`. Raw publish sizes without PDBs:
win-x64 108.81 MiB, linux-x64 106.00 MiB, osx-x64 108.75 MiB, osx-arm64 115.35 MiB. No archive
or publish folder is committed. The earlier `0.1.0` set was superseded and removed from
`artifacts/releases` before this publish.

### Verification

**Windows x64 — verified.** `scripts/publish.ps1 -RuntimeIdentifier win-x64` succeeded, then
`scripts/smoke-test.ps1` reported:

```
Version       : 0.2.0
Alive         : True
Log           : ... [startup] TubeNest 0.2.0 starting (PID ...)
Icon          : 32x32
Notices       : True
```

The smoke test uses a temporary data directory; the real `%APPDATA%\TubeNest` profile is never
opened. Visual checks of the real window remain the owner's job.

**Linux x64 — build only.** Cross-published successfully on Windows. The archive contains the
executable, README, notices, `tubenest.desktop`, `install.sh` and hicolor icons (16–512 px). It
was not launched on Linux, and `install.sh` was not run. Archives built on Windows lose the
executable bit, so the README documents `chmod +x TubeNest install.sh`.

**macOS x64 / ARM64 — build only.** Both RIDs cross-published successfully. On Windows the
archives are raw publish folders plus `README-macOS.txt`, not `.app` bundles.
`build-macos-app.sh --no-sign` was run with Git Bash on Windows against the `0.2.0` `osx-arm64`
publish folder to validate the assembly: the bundle contained `Info.plist` with bundle id
`io.github.aziizfarhat.tubenest`, version `0.2.0`, minimum macOS `15.0`, executable `TubeNest`,
icon `TubeNest.icns`, plus the runtime, README, LICENSE and notices. The
bundle was not launched; native `sips`/`iconutil` icon generation, ad-hoc signing and Gatekeeper
remain unverified.

**Optional Windows installer — verified.** Inno Setup 6.7.3 is installed on the build
machine. `scripts/build-installer.ps1 -SkipPublish` compiled
`artifacts/releases/TubeNest-0.2.0-win-x64-setup.exe` from the `win-x64` publish folder. A
silent end-to-end test installed it into a temporary folder, smoke-tested the installed
executable with `TUBENEST_DATA_DIR`, installed over the previous copy, uninstalled silently and
confirmed that the real `%APPDATA%\TubeNest` profile was byte-for-byte unchanged. The wizard's
visual layout, SmartScreen on a fresh machine and an elevated all-users install were not verified.

### Distribution methods

- **Windows:** portable ZIP is primary. The Inno Setup installer is a verified second method
  (per-user by default, Start Menu shortcut, optional desktop shortcut, license page, silent
  install/uninstall). SmartScreen guidance and Authenticode signing notes are in the README.
- **Linux:** `tar.gz` is primary, with a `.desktop` file, hicolor icons and a per-user
  `install.sh` (no `sudo`). AppImage and `.deb` are future work.
- **macOS:** assemble `TubeNest.app` on a Mac with `build-macos-app.sh`; ad-hoc signing only.
  Developer ID signing, hardened runtime and notarization are future work. Minimum macOS is 15.0
  because .NET 10 supports macOS 15+ and macOS 14 is out of support.

### Release workflow

`.github/workflows/release.yml` runs on `v*` tags and manual dispatch. It builds the four RIDs on
`windows-latest`, `ubuntu-latest`, `macos-15-intel` and `macos-15`, builds the Windows
installer with Inno Setup 6 on `windows-latest` (installing the pinned Chocolatey package
`innosetup` 6.7.1 if no compiler is present), uploads the archives and installer, regenerates
`SHA256SUMS`, verifies that the tag matches `Directory.Build.props`, and creates a **draft**
GitHub Release. Actions are pinned to major versions, the workflow default permission is
`contents: read`, and only the release job requests `contents: write`. There are no signing
secrets and no automatic publish. The YAML was parsed locally with PyYAML; the workflow has not
run on GitHub.

### Third-party notices and license

`THIRD-PARTY-NOTICES.txt` lists 7 direct and 25 transitive NuGet packages with their declared
licenses. It is generated by `scripts/Generate-ThirdPartyNotices.ps1`, included in every archive
and credited in the About window in every UI language. `AvaloniaUI.DiagnosticsSupport` does not
declare a license in its package metadata; the generator falls back to the Avalonia project's MIT
license and says so explicitly.

TubeNest itself is licensed under the **PolyForm Noncommercial License 1.0.0**. `LICENSE` at
the repository root starts with the required `Required Notice:` line and then the official
license text, copied verbatim from the `polyformproject/polyform-licenses` repository at tag
`1.0.0`. It is shipped in every archive, the installer license page and the installed folder.
The third-party notices keep their own licenses and do not replace the project license. The
README carries a short non-binding summary and the YouTube/Google non-affiliation statement.

### Decisions recorded

1. **One version source, generated manifest.** Avoids a second hardcoded version that silently drifts.
2. **Directory publish over single-file.** The saving is small, and directory output makes the
   macOS bundle and native-library loading straightforward.
3. **No trimming and no ReadyToRun.** Neither is justified without per-platform runtime testing;
   ReadyToRun is also larger.
4. **Windows portable ZIP first.** It needs no installer, no admin rights and no Inno Setup.
5. **Raw macOS archives are labelled.** Cross-publishing cannot produce a trustworthy `.app`;
   the release workflow builds the real bundle on macOS.
6. **Draft release only.** A human reviews the archives and notes before publishing.
7. **PolyForm Noncommercial 1.0.0.** The owner chose a public-source, free for
   noncommercial use license; the README describes it that way, not as OSI "open source".

## Final release pass — 0.2.0 (DONE)

The final pass shipped no new product features. It bumped the product version, recorded the
release notes, re-ran release hygiene and packaged the four self-contained targets from a clean
working tree. Nothing was tagged, pushed or published.

- [x] **One version source.** `Directory.Build.props` now defines `0.2.0`; the Release and
      published assemblies report file/product version `0.2.0.0`, the generated Windows manifest
      is `0.2.0.0`, and `AppInfo`, the sidebar, About, the installer template metadata, the macOS
      `Info.plist` and the archive names all derive from it. No hardcoded `0.1.0` remains outside
      the historical changelog and development notes.
- [x] **Changelog.** `CHANGELOG.md` follows Keep a Changelog and records factual `0.1.0` and
      `0.2.0` sections (languages, RTL/CJK, accessibility, packaging, fixes, verification).
- [x] **Dependency hygiene.** `dotnet list package --vulnerable --include-transitive` reports no
      vulnerabilities for the app or the test project. Outdated packages remain intentionally
      pinned: Avalonia 12.2.1, DI 11.0.0, test SDK 18.12.0, xunit 4.0.4 and runner 4.0.2 are
      available, while the verified set stays on 12.1.6 / 10.0.15 / 17.14.2 / 3.2.2 / 3.1.5.
      `THIRD-PARTY-NOTICES.txt` was regenerated from the current graph (7 direct, 25 transitive).
- [x] **Release-only content.** The Release assembly and all four published `TubeNest.dll` copies
      contain no `DevSeedData`, `Sample data`, `sampleBadge` or `PseudoLocalization` test code.
      The `qps` pseudo-locale remains test-only; the three-letter token is not used as a scan
      token because it collides with random bytes in the embedded logo images. No debug badge or
      sample channel can reach a Release build.
- [x] **Secret scan.** No YouTube API keys, private keys or `secrets.json` files appear in the
      source tree, publish folders or archives. Test assemblies contain only obvious fixtures such
      as `AIza-test-key`. `AppLogTests` keep `tubenest.log` free of keys and request URLs.
- [x] **Build and tests.** Debug build 0 warnings / 0 errors, **1,501 passed**; Release build
      0 warnings / 0 errors, **1,494 passed**; 0 failed and 0 skipped in both.
- [x] **Performance.** The 2,000-channel / 44-category synthetic library builds in ~39 ms,
      searches in ~6 ms and sorts in ~52 ms; the grid virtualizes to 667 rows / 12 realized cards
      and the list to 9 realized rows. A full drop preview rebuilds 16 times in ~101 ms. Details
      and thresholds are in `docs/QA.md`.
- [x] **Packaging.** `scripts/publish.ps1` produced the four `0.2.0` archives and `SHA256SUMS`
      under git-ignored `artifacts/releases/` (full hashes in `docs/ACCEPTANCE.md`). Every archive
      contains the executable, README, LICENSE and notices; Linux adds `.desktop`, hicolor icons and
      `install.sh`; macOS adds `README-macOS.txt`. Language catalogs and the logo assets are
      embedded in the assembly; the Windows executable icon was extracted by the smoke test.
- [x] **Windows smoke test.** The published `win-x64` executable ran with an isolated
      `TUBENEST_DATA_DIR`: process alive, log line `TubeNest 0.2.0 starting`, icon 32×32, notices
      present. The real `%APPDATA%\TubeNest` profile was not opened.
- [x] **macOS bundle structure.** `build-macos-app.sh --no-sign` assembled a 0.2.0 `TubeNest.app`
      from the `osx-arm64` publish folder (Git Bash on Windows): `Info.plist` version 0.2.0,
      bundle id `io.github.aziizfarhat.tubenest`, minimum macOS 15.0, executable, `TubeNest.icns`,
      README and notices. It was not launched.
- [x] **Installer.** Inno Setup 6.7.3 built `TubeNest-0.2.0-win-x64-setup.exe`; the silent
      install/upgrade/uninstall test passed with isolated data and the real profile untouched.
- [x] **Documentation.** `README.md`, `DEVELOPMENT.md`, `docs/ACCEPTANCE.md`,
      `docs/PLATFORMS.md` and `docs/QA.md` were updated to 0.2.0 with the measured archive sizes,
      hashes, test totals and remaining unverified items.

Linux and macOS remain build-only. The release is **not** tagged, pushed or published: those are
explicit owner operations and are listed under *Next steps*.

## Pass L1 - language registry, CLDR plurals and live RTL (DONE)

Language support is now data plus one registry entry, not a chain of special cases.

- [x] `LanguageRegistry` declares every planned language (`en`, `fr`, `ar`, `it`, `de`,
      `es`, `pt`, `ru`, `uk`, `ja`, `zh`, `ko`) with native name, direction, CLDR plural
      rule and optional font fallback. `ar-EG` and other region codes resolve to their base
      language; the fallback chain stays current language → English → key.
- [x] `PluralRules` implements the CLDR integer categories `zero`, `one`, `two`, `few`,
      `many` and `other` for those languages. `GetCounted`/`FormatCounted` select the
      variant, fall back to `other`, then to English. Existing English and French output is
      unchanged, including French singular for 0 and 1.
- [x] Arabic catalog (`ar.json`, 419 keys) covers every UI string, all 35 built-in category
      names, all 66 icon labels, placeholders and plural variants. It is machine-assisted MSA and
      still needs a native review; Latin brand and technical terms stay in Latin script.
- [x] Live direction: `AppDirection` tracks open windows weakly and applies `FlowDirection` on
      startup, on every dialog, and on every language change. Popups, menus, tooltips and flyouts
      inherit through the visual/logical tree. The title bar keeps dragging, double-click
      maximize and Snap Layouts; platform caption buttons are left to the OS.
- [x] The channel grid, sidebar, toolbar, lists, dialogs, fields and scrollbars mirror. Channel
      drop geometry (`ChannelDropIndex`, `ChannelDropLayout`) stays direction-neutral: translated
      bounds and drag positions live in one layout coordinate space, and the framework performs the
      RTL mirror when it renders. Keyboard Left/Right follow visual order.
- [x] Mixed-direction text is isolated with Unicode LRI/RLI…PDI runs when dynamic values are
      concatenated (accessible card/navigation names, group-delete lists, backup file names), so
      separators stay in the surrounding paragraph direction. Per-text `FlowDirection` still
      drives ellipsis side, and card/list tooltips show the full untrimmed name in the same
      direction.
- [x] A test-only `qps` pseudo-locale builds an RTL catalog from English with roughly +40%
      text. It is excluded from Release and drives headless layout tests for the main window,
      Settings, About and every dialog at minimum size.
- [x] `TextNormalization` is the single script-aware search normalizer. It removes Latin
      diacritics only for Latin, strips Arabic harakat/tashkeel, preserves Japanese voiced and
      semi-voiced marks, Hangul and Cyrillic `й`/`ё`/`ї`, and is shared by channel,
      category, picker and URL-diacritics paths.
- [x] No `InvariantGlobalization`; numbers and dates use the active catalog culture. Arabic
      UI numbers deliberately keep Western digits to match typed handles and URLs, with Arabic
      separators/dates.
- [x] The localization audit now covers every catalog: exact key and placeholder parity, all six
      plural variants, non-empty values and an explicit untranslated-English allow-list.
- [x] Fonts: no new large bundle. `ContentFontFamily` falls back through Segoe UI Arabic, Noto
      Sans Arabic, Noto Sans/CJK, Yu Gothic UI, Microsoft YaHei UI and Malgun Gothic. Linux needs
      the Noto families and ICU installed; both are documented in PLATFORMS.md.

### Pass L1 follow-up - RTL drag coordinate space (DONE)

- [x] **Root cause**: Avalonia applies `FlowDirection` mirroring while rendering a visual, but
      `Visual.TranslatePoint` and `DragEventArgs.GetPosition` keep returning layout coordinates
      where X still increases left-to-right. The old drop code also inverted X for RTL, so the
      mirror was applied twice: only layout column 0 (drawn on the right) mapped correctly, and
      every other pointer position resolved one or more cells away from the card under it.
- [x] **Rule**: pure drop geometry receives already-visual geometry in one coordinate space and
      never branches on direction. The shell maps the pointer from the scroll viewport into the
      same content space used to capture the cards, through a single
      `scroll.TranslatePoint(pointerInScroll, items)`. Scroll offset, margins and the RTL
      scrollbar are therefore included once by the framework, not re-derived by hand.
- [x] **Coverage**: headless tests drive the real drag-over/drop handlers with window coordinates
      in LTR and RTL, 1-5 columns, partial last rows, cell centres, gaps, row edges, below the last
      row, filtered grids, group drags with the count badge, sidebar category drops (ghost hidden
      and restored), Escape/outside cancel, resize mid-drag, scrolled content and keyboard arrow
      order. A real RTL drop asserts the persisted order equals the previewed slot. The pure
      mirrored-bounds test was replaced by direction-neutral layout-space bounds.
- [x] Test totals after this fix: **1224 Debug**, **1217 Release**, 0 failed, 0 skipped, 0 warnings
      and 0 errors.

## Pass L1.5 - sample badge removal and icon RTL policy (DONE)

- [x] The "Sample data" badge is gone from every build, including Debug. The seed state remains
      on `MainWindowViewModel.IsDevelopmentSeed`; `Dev.SampleData` was removed from en/fr/ar and
      the unused `Border.badge` style was deleted. Sample channels keep every read-only
      guarantee: they are never written, refreshed, moved, favorited or counted as duplicates.
- [x] Icons now render through `AppIcon` / `AppPath` / `AppImage` in `TubeNest.Controls`,
      backed by `CategoryIcons`, the new `UiIcons` chrome catalog and `AppIcons`. Views pass an
      `IconKey`; no raw `PathIcon`, `Path` or `Image` remains in XAML.
- [x] `MirrorInRtl` lives on each catalog entry and defaults to false. `AppIcon` and `AppPath`
      override `BypassFlowDirectionPolicies => !MirrorInRtl`, so non-direction glyphs cancel the
      ambient RTL mirror while directional glyphs inherit it. `AppImage` always bypasses it.
- [x] Policy: all 66 category icons stay unmirrored because they name a topic, not a direction.
      The only mirrored chrome icon is `chevronRight`, used by the channel-refresh comparison.
      Media controls (`openPlay`), brand marks, checks, stars, Search/Close, clocks, grips, menu
      dots, folders and the window caption glyphs never mirror. The category picker's down
      chevron is vertical and stays put. Concept arrows inside category glyphs (play, history,
      rocket, refresh) stay unmirrored because they depict the topic, not the reading direction.
      There is no external-link glyph today; if one is added, mirror it only when it marks the
      reading direction rather than a universal action.
- [x] Tests: catalog flag assertions for every category and chrome icon, key/uniqueness/geometry
      checks, a XAML audit (no raw icon tags or inline path data), an effective-mirror headless
      test (play stays unmirrored while the chevron mirrors in RTL), a real-shell play-icon
      check, a brand-image check, and a view-model seed test replacing the old badge test.
- [x] Test totals after this pass: **1232 Debug**, **1225 Release**, 0 failed, 0 skipped,
      0 warnings and 0 errors.

## Fix pass L1.6 - blank icons after the icon refactor (DONE)

A post-L1.5 regression made every **`AppIcon`** render blank while `AppPath` (favorite star,
title-bar glyphs) and `AppImage` (avatars, brand mark) still painted. The failure was independent
of language and theme: it affected the drag grip, Open on YouTube, filter/sort, sidebar category
icons, Add category, Settings/About, the three-dot menu and every other `AppIcon` use site.

**Root cause.** Avalonia matches a templated control's default `ControlTheme` by its exact
`StyleKey`. `AppIcon : PathIcon` inherited the style key `AppIcon`, so the Fluent `PathIcon`
theme never applied, `Template` stayed `null`, and the control had no visual children to draw.
Its `Data`, `Foreground`, size and RTL policy were all correct; only the template was missing.
The previous catalog tests checked those properties, which is why the blank rendering passed them.

**Fix.** `AppIcon` now overrides `StyleKeyOverride => typeof(PathIcon)`. It reuses the Fluent
template (a `Border`/`Viewbox`/`Path` subtree) and therefore keeps the normal `Foreground`
inheritance from buttons, menus and disabled states. This is the shared root fix; no per-view
geometry, color or visibility workaround was added.

**Disabled primary buttons.** The same audit found Fluent's disabled `ContentPresenter` painting
a black overlay, which left the accent button's label and icon nearly invisible. The disabled
primary state now uses the `AccentSubtleBrush` surface with `TextTertiaryBrush` text, so the
glyph keeps its contrast in both themes.

**Missing catalog keys.** A non-empty key that is not in `AppIcons` now throws an
`InvalidOperationException` in Debug builds and tests, so a typo cannot reach a release. Release
builds paint the new `UiIcons.Missing` warning glyph instead of an empty slot. An empty or unset
key remains a legitimate empty icon.

**Real-control audit.** `IconRenderingTests` walks the realized visual tree of the real shell in
LTR/RTL and light/dark: the main grid and list (with real rows, avatars, favorites, a channel
manager and both view modes), the sidebar, toolbar, title bar, hover/pressed/disabled/selected
states, the sort/category-sort/channel/card context menus, and every dialog and picker (About,
category editor and icon picker, channel editor and category picker, delete dialogs, channel
refresh, channel category, import preview, import report, unexpected error, second instance and
Settings). For each visible `AppIcon`/`AppPath`/`AppImage` it asserts non-zero bounds inside the
explicit slot, non-null geometry or image, a non-null and non-transparent fill/stroke, opacity, and
at least 3:1 contrast against the background painted behind the glyph. It also checks the card drag
grip and the five title-bar glyphs. Removing `StyleKeyOverride` makes the suite fail at
`Template is null`; restoring it makes the suite pass. The headless host cannot sample reliable
pixels (`RenderTargetBitmap` is empty under `UseHeadlessDrawing`), so the audit asserts the
realized visual tree and effective colors instead, and the desktop app was checked visually with a
`PrintWindow` screenshot.

**Verification (2026-12-04).** Debug and Release builds: 0 warnings, 0 errors. `dotnet test`
(Debug): **1237 passed, 0 failed, 0 skipped**. `dotnet test -c Release`: **1230 passed**. The five
new tests are the two missing-key policy cases and three realized-rendering suites.

## Pass L2 - Italian, German, Spanish, Brazilian Portuguese, Russian and Ukrainian (DONE)

The six remaining L2 catalogs were added without touching XAML. Each one is a full 419-key
catalog plus the 35 built-in category names, and the registry already carried the metadata from
Pass L1.

- [x] **Catalogs.** `it.json`, `de.json`, `es.json`, `pt-BR.json`, `ru.json` and
      `uk.json` each define exactly the English key set, the same `{0}`/`{1}`/`{2}`
      placeholders and non-empty values. Brand and format names stay verbatim. The six catalogs
      are machine-assisted and have **not** been reviewed by a native speaker; this is stated in
      the README and in the review CSV.
- [x] **Register.** Buttons use impersonal infinitives/nouns; German avoids both `Sie` and
      `du`; Spanish is neutral Latin-American; Brazilian Portuguese uses `você` only where a
      sentence cannot avoid it; Russian uses `вы`; Ukrainian uses `ви`; Italian is impersonal.
      Russian and Ukrainian are independent translations, not copies.
- [x] **Plural variants.** Every catalog keeps all six CLDR slots for `Count.Channels` and
      `Category.DeleteChannels` because the audit requires schema parity. Slots that the
      language does not use are inert aliases of the nearest reachable form; the boundary tests
      prove which slot is actually selected. German uses one/other; Italian, Spanish and
      Portuguese use one/many/other; Russian and Ukrainian use one/few/many/other.
- [x] **Region inheritance.** `LocalizationService.ResolveLanguageCode` tries the exact
      catalog, then the registered base language, then the registry's default regional catalog
      (`pt` → `pt-BR`), then the first regional catalog in stable code order. `es-MX`,
      `de-AT`, `it-CH`, `ru-RU` and `uk-UA` all resolve, and a saved region-qualified
      setting is honoured at startup.
- [x] **Selector.** Native names are `Italiano`, `Deutsch`, `Español`, `Português (Brasil)`,
      `Русский` and `Українська`; the list stays ordered by catalog code so the menu does not
      jump when a language is added.
- [x] **Search.** `TextNormalization` already folded Latin diacritics and preserved Cyrillic
      identity. New per-language tests cover `à é ü ö ä ß ñ ç ã õ` and prove that Russian and
      Ukrainian `й/ё` and `ї/є/ґ` never collapse into their base letters.
- [x] **Culture-aware sorting.** `CategoryOrdering` uses the catalog culture with
      `IgnoreCase | IgnoreNonSpace`. `CultureSortingTests` pins the actual .NET 10 ICU order
      for German umlauts/ß, Spanish ñ, Portuguese ç/accents, Russian ё and Ukrainian
      ґ/є/і/ї. Accent/base pairs compare equal, so the stable category ID decides their relative
      position; the tests document that tie-break instead of assuming a platform-specific table.
- [x] **Layout with real catalogs.** `RealLanguageLayoutTests` loads each real catalog and
      measures the main window in grid and list view at 1280×820 and at the 900×640 minimum, plus
      Settings, About and every dialog at default and minimum size. It opens both sort menus and
      fails on a control wider than the window, a horizontal `ScrollViewer` extent, an
      interactive control outside the window, overlapping controls in a stack/wrap panel, or
      unwrapped text wider than its parent. This covers the sidebar footer, toolbar, sort menus,
      import preview/report, delete confirmations and metadata refresh.
- [x] **Audits.** `LocalizationAuditTests` now also rejects mixed-script words (with an
      allow-list for technical Latin tokens attached to Arabic text) and checks brand/format
      names in every catalog, accepting established localized spellings such as Arabic
      `يوتيوب`. The existing key, placeholder, plural, empty-value and untranslated-English
      audits cover all nine catalogs.
- [x] **Review tooling.** `scripts/export-translation-review.ps1` writes
      `artifacts/i18n-review/translation-review-<code>.csv` with Key, English, Translation,
      Context and Status. Status is either `Machine-assisted - awaiting native review`,
      `Unchanged from English - verify it is intentional` or `Missing - translate before
      review`; it never claims a review that did not happen. Corrections go back into the JSON
      catalog, then the Debug suite and the script are re-run.

### Test totals after Pass L2

- Debug: **1,404 passed**, 0 failed, 0 skipped, 0 warnings.
- Release: **1,397 passed**, 0 failed, 0 skipped, 0 warnings. The 7-test difference is the
  Debug-only seed suite.
- The L1.6 baseline was 1,237 Debug / 1,230 Release, so Pass L2 adds 167 tests.

## Pass L3 - Japanese, Simplified Chinese and Korean (DONE)

Three CJK catalogs were added on top of the L2 registry and audit infrastructure without touching
XAML. Adding another language still means one catalog, one registry entry and the 35 built-in
category names.

- [x] **Catalogs.** `ja.json`, `zh-CN.json` and `ko.json` define 409 keys each: the English
      set minus the ten unused non-`Other` variants of `Count.Channels` and
      `Category.DeleteChannels`. Placeholders match exactly, values are non-empty, and the
      35 built-in category names and 66 icon labels are translated. The catalogs are
      machine-assisted and have **not** been reviewed by a native speaker.
- [x] **Register.** Japanese uses polite です/ます with 「」 and full-width punctuation.
      Simplified Chinese is concise and neutral with “ ” and full-width punctuation. Korean uses
      polite formal 합니다/하세요체 with normal spacing. Latin brand and technical terms (TubeNest,
      YouTube, API, JSON, ZIP, URL) stay in Latin.
- [x] **Registry and region mapping.** Native names are `日本語`, `中文（简体）` and
      `한국어`. `zh`, `zh-CN`, `zh-SG` and `zh-Hans` resolve to `zh-CN`; `ja-JP`
      resolves to `ja` and `ko-KR` to `ko`. `zh-TW`, `zh-HK`, `zh-MO` and
      `zh-Hant` deliberately resolve to no catalog and fall back to English until a real
      Traditional Chinese catalog exists; this is documented rather than silently reusing
      Simplified wording.
- [x] **Plurals.** `PluralRules.Categories` samples the boundaries an integer can hit, and
      `LocalizationPlural.RequiredCategoriesFor` drives the key-parity and plural audits.
      Japanese, Simplified Chinese and Korean require only `other`, so the ten unused variants
      may be absent without a false missing-key failure. Boundary and catalog tests cover
      negatives, zero, one, small counts and a million.
- [x] **Live font fallback.** `AppFontFallback` publishes `ContentFontFamily` with the current
      UI font first and the language chain after it: Yu Gothic UI / Meiryo UI / Noto Sans CJK JP /
      Hiragino Sans for Japanese, Microsoft YaHei UI / Noto Sans CJK SC / PingFang SC for
      Simplified Chinese, and Malgun Gothic / Noto Sans CJK KR / Apple SD Gothic Neo for Korean.
      It is initialized in the composition root and for the second-instance notice, and follows
      `LanguageChanged`, so a saved language gets the correct chain at startup and a live switch
      updates open windows. No font is bundled.
- [x] **Glyph coverage and layout.** `CjkFontCoverageTests` resolves the same chain through Skia
      on Windows and reports every code point without a glyph; it skips with an explicit
      condition elsewhere because Linux and macOS font sets are outside the repository's
      control. `RealLanguageLayoutTests` now covers ja/zh-CN/ko with long unbroken names and
      asserts vertical line boxes and CJK fit/ellipsis in the shell, Settings, About and every
      dialog at default and minimum size.
- [x] **Search and sorting.** `TextNormalization` folds full-width ASCII letters, digits,
      punctuation and the ideographic space to their plain forms, while preserving kana,
      dakuten/handakuten, Hangul and the Simplified/Traditional Han distinction. Tests cover
      full-width digits and Latin, kana, Hangul and Han across channel search, category search,
      the picker and URL comparison. Culture-sorting tests assert only stable relative orders:
      kana and Hangul have stable orders; kanji are not sorted by Japanese reading, and Han
      pinyin order remains host-ICU dependent.
- [x] **IME.** `ImeCompositionTests` sets the `TextPresenter` preedit string in the headless
      host and proves that channel search, category search, the editor fields, the API key field
      and the category picker neither filter nor commit nor clear composition text, and that the
      committed characters arrive intact. A real OS input method remains a documented manual
      check in `docs/PLATFORMS.md`.
- [x] **Audits and tooling.** The localization audits now cover all twelve catalogs, including
      script rules for CJK (Japanese may use kanji and kana but no Hangul; Simplified Chinese
      must not contain kana or Hangul; Korean must not contain kana), the untranslated-English
      allow-list, brand/format consistency, empty values and per-language plural completeness.
      `scripts/export-translation-review.ps1` marks L2/L3 rows as machine-assisted and reports
      the intentionally absent CJK plural variants as not applicable instead of missing.

### Test totals after Pass L3 and Settings findability

- Debug: **1,501 passed**, 0 failed, 0 skipped, 0 warnings.
- Release: **1,494 passed**, 0 failed, 0 skipped, 0 warnings. The 7-test difference remains the
  Debug-only seed suite.
- Pass L3 adds 60 tests over the L2 baseline (the CJK catalog audits, normalization, sorting,
  startup, IME and glyph-coverage tests); the Settings findability addition adds 37 more.

## Settings findability (DONE)

A user who switches to a language they cannot read must still be able to find the language
selector again. The change reuses the existing chrome icon catalog and test infrastructure.

- [x] **Globe marker.** `UiIcons.Globe` is a filled globe with `MirrorInRtl = false`. It is
      rendered through `AppIcon` before the Language heading, using `TextPrimaryBrush` in both
      themes. The heading text supplies the accessible name; the icon is marked
      `AccessibilityView.Raw` so screen readers do not announce "Language" twice.
- [x] **First section.** Language remains the first card section. The header, wrapped hint and
      selector fit inside the scroll viewport at the default 720x680 and minimum 640x560 sizes
      in all twelve languages. The globe sits on the start side of the title in LTR and RTL and
      shares its vertical centre.
- [x] **Footer and selector.** The pinned Settings (gear) and About (info) entries keep their
      unmirrored glyphs in every language and direction. The selector lists all twelve languages
      by native name in the same catalog order, including the selected-item display and the open
      list; tests cover each current UI language.
- [x] **Tests.** `IconCatalogTests` pins the globe key and RTL policy; the realized icon audit
      checks its bounds, geometry, fill and contrast in LTR/RTL and light/dark; new headless
      `RealLanguageLayoutTests` cases cover the Settings first section, the footer icons and the
      selector for every language at default and minimum size.

## Known issues and limitations

| Item | Notes |
|---|---|
| A desktop API key cannot be fully secret | The key is used directly by the app, so anyone with access to the machine and profile can read `secrets.json`. Restrict the key to the YouTube Data API v3 in Google Cloud and monitor its quota; do not reuse a key from a server project. |
| API quota is per key, per day | 10,000 units/day for `channels.list` (1 unit each); `search.list` is limited to 100 calls/day in its own bucket. `/c/…` lookups consume that search quota, which is why the add dialog warns before using them. |
| `/c/…` lookups are best-effort | There is no lookup path that avoids `search.list` for legacy custom URLs, and search can return an unrelated channel for ambiguous names. Prefer `@handle`, `/channel/UC…` or `/user/…` URLs. |
| Metadata is a snapshot | An explicit refresh previews the live name, description, handle, channel ID and avatar. Existing non-empty values are replaced only after a confirmation dialog lists each change; identical values, empty-field fills and avatar-only changes apply directly. Notes, category, favorite, sort order, URL and a user-chosen avatar are never touched. A refresh that misses a field or cannot store the avatar reports a warning instead of a full success. |
| Auto avatars can be refreshed | Only an API-downloaded avatar (`IsAvatarAutomatic`) is replaced by a refresh. A locally chosen image is never touched. |
| Sample channels in Debug builds | 16 fictional channels from `DevSeedData`, tracked by `MainWindowViewModel.IsDevelopmentSeed` (no badge). They are in-memory only and read-only: they are filtered out of every write, cannot be edited, deleted, favorited or refreshed, and never count as duplicates. Release builds start empty. |
| Drag-and-drop channel ordering | Drag a card or row onto another in the Personalized sort to reorder; the dragged card leaves the layout and one dashed ghost cell marks the exact insertion point, neighbours shift smoothly and the view auto-scrolls near the edges. The ghost follows a fixed grid captured at drag start, so it cannot flicker against the cards it displaces. Hidden channels keep their relative order and the single rank is persisted. Dragging a selected card drags the whole selection and shows an `×N` badge. Other sorts reject the drop and explain why in the grip tooltip. Dragging onto a sidebar category moves the channel or selection in any sort. Sample channels cannot be reordered or moved. |
| Custom categories are file-backed | Custom categories and the sidebar order live in `categories.json`; built-in categories remain application data with stable IDs. Deleting a category never deletes its channels. |
| `channels.json` is schema 2 | Version 1 files are still read. Duplicate or negative personalized ranks are repaired on load, while distinct ranks and gaps are kept; the next save writes version 2. The repair is never written at startup. |
| Writes are serialized per process | Concurrent writes from one app instance are ordered. A cross-platform lock file prevents a second instance from opening the same profile: it shows a localized notice and exits. It does not focus the first window. A crash leaves a marker that the next launch reuses. |
| Backup files accumulate | Each unreadable file is preserved as `<name>.<reason>-<timestamp>-<guid>.bak`; nothing deletes old backups automatically yet. |
| Crash log | Unhandled exceptions are appended to `tubenest.log` in the data folder with the type, message and stack only. The file rotates at 512 KiB and keeps three older files. It never contains `secrets.json`, the API key, a key-bearing request URL or the full library. Failed saves and failed API calls are logged as one-line diagnostics. Debug builds also echo to stderr. An unhandled UI-thread exception shows a localized dialog with scrubbed details and keeps the app alive. |
| Client-area title bar | Every window draws one themed title bar through `WindowDecorationsTheme` while Win32 keeps the native frame, resize borders, Snap Layouts and system menu. Modals hide minimize/maximize and keep only close. On platforms without the extension the reusable theme is not instantiated and the OS decorations remain; Linux and macOS are unverified. |
| Dialog validation errors are language snapshots | Editor and delete dialogs resolve their error text when the error occurs. They are modal and the language selector lives in another modal dialog, so both cannot be open at once; reopening after a language change shows the new language. No runtime relabel is needed. |
| Native translation review pending | The nine catalogs added in passes L2 and L3 are machine-assisted and have not been reviewed by native speakers. Traditional Chinese (`zh-TW`, `zh-HK`, `zh-MO`, `zh-Hant`) deliberately falls back to English. |
| French string lengths | Styles use `CharacterEllipsis` by default for `TextBlock`, the sidebar trims long names and hints/errors wrap. The accent row and the three Library buttons wrap, and both are guarded by French headless layout tests. Other languages with even longer labels use the same styles but have no dedicated layout test. |
| Sidebar category list scrolls | At the minimum window height (640 px) the category entries do not all fit once several custom categories exist; the list scrolls independently while the Settings/About footer stays pinned. A live filter above the list narrows it by displayed name; filtering is transient, keeps the current selection, and disables drag reordering with an explanatory tooltip until cleared. |
| A custom category may share a built-in name | A custom category created before a built-in took that name is kept, never merged or deleted; both appear in the sidebar and channels keep their own ID. Editing the legacy entry unchanged is grandfathered, but choosing a genuinely new duplicate name is rejected in both languages. |
| Per-platform icons | `logo.ico` sets the Windows `ApplicationIcon`; `packaging/linux/icons` holds the 16–512 px hicolor PNGs; `packaging/macos/TubeNest.icns` is committed and regenerated natively on a Mac. The Linux icons and the `.icns` have not been inspected in a real file manager or Dock. |
| Linux and macOS untested at runtime | CI builds and runs the headless suite on Ubuntu and macOS; the real desktop window, native menus, DPI scaling and screen-reader bridges remain unverified. Linux packaging (`tar.gz`, `install.sh`, `.desktop`) and the macOS `.app` bundle are build-only. See `docs/PLATFORMS.md` and `docs/ACCEPTANCE.md`. |
| Installer visual and elevated paths unverified | The installer was tested silently (install, upgrade, uninstall, isolated data). The wizard's visual layout, SmartScreen on a fresh machine and an elevated all-users install were not exercised. The portable ZIP remains the primary method. |
| macOS signing and notarization not implemented | `build-macos-app.sh` ad-hoc signs the bundle; it does not use a Developer ID, a hardened runtime or `notarytool`. Gatekeeper behavior on a real Mac is unverified. |
| Release workflow not executed | `.github/workflows/release.yml` was syntax-validated with PyYAML but has not run on GitHub; the draft release path is untested. |
| License is noncommercial | TubeNest is public source code under PolyForm Noncommercial 1.0.0, not OSI open source. Commercial use is not permitted. Forks must keep `LICENSE` and its `Required Notice:` line. |
| Screenshots are from Phase 8 | The headless test host cannot capture a real desktop window, so `docs/screenshots/` was not regenerated for 0.2.1. Refresh it manually if the project is published. |
| Accessibility scope | Keyboard, automation names and contrast are covered by headless tests. DPI scaling and actual screen-reader announcements were not verified with a real accessibility bridge. |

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
   `#if DEBUG`; `CompositionRoot` reports `UsesDevelopmentSeed`, which the view model exposes as
   `IsDevelopmentSeed`. A release build therefore shows the real empty state.
6. **Future actions are disabled, not hidden.** Every control whose logic belongs to a later phase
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

## Architecture decisions (Phase 4)

1. **One order list for built-in and custom categories.** `categories.json` stores a single
   `categoryOrder` of IDs, so a custom category can sit between built-ins. Only custom categories
   store names; built-in names stay in the language catalogs.
2. **Stable IDs, mutable names.** Custom IDs are `custom-<guid>` and survive renames, so
   `Channel.CategoryId` never has to be rewritten for an edit. Deleting a category is the only
   operation that changes channel references, and it reassigns them explicitly.
3. **The catalog repairs, the store preserves.** `CategoryStore` backs up unreadable files;
   `CategoryCatalogFactory` merges and repairs a readable but inconsistent file (unknown or
   duplicate order entries, unusable custom entries, missing categories) and reports that a repair
   happened so the original can also be backed up. Channel references to missing categories are
   reset to Uncategorized at startup.
4. **Validation is pure and shared.** `CategoryValidator` trims and checks drafts (mandatory unique
   name, lengths, icon key, `#RRGGBB` color) before anything reaches the catalog. The editor and
   `CategoryManager` use the same rules, so the dialog can show an error without mutating state.
5. **Deletion is a single transaction-like save.** Reassigning the channels and removing the
   category are queued together; the ordered save queue writes the channel snapshot before the
   category snapshot, so a failure is exposed rather than leaving a dangling reference.
6. **Drag-and-drop is optimistic but bounded.** Reordering starts after a 6 px movement threshold,
   uses a private application data format carrying the stable ID, and clamps the target index
   before the virtual Uncategorized entry. A failed write is surfaced through `CategoryManager`.
7. **Built-ins are locked by capability, not by ID checks in the view.** Built-in items get null
   edit/delete commands and `CanEdit`/`CanDelete` flags; the same row template serves both, so
   there is no duplicate UI path.

## Architecture decisions (Phase 5a)

1. **The URL parser is pure and static.** `YouTubeUrlParser` has no I/O and no network access, so
   every rejection is testable and the editor can validate before touching the library. It
   canonicalizes accepted URLs and computes a normalized identity used only for duplicate detection.
2. **Identity first, URL second.** Duplicates are detected by `ChannelId` when the URL contains one,
   otherwise by normalized URL. Handle URLs remain distinct from `/channel/UC…` URLs because YouTube
   does not expose the mapping without the API; Phase 5b reconciles them by storing the API
   `ChannelId` on the channel, so a later `@handle` add detects the match.
3. **Manual values and API metadata are different fields.** `Channel` stores the user's name,
   description and notes; `ChannelMetadata` stores API values. Editing never writes metadata, and
   changing the URL clears metadata that described the previous channel, so a refresh can never
   silently overwrite a manual edit.
4. **The manager owns every mutation.** `ChannelManager` validates, imports the avatar, writes and
   reports a typed error; view models only forward a `ChannelDraft`. A rejected save therefore never
   leaves a partially mutated channel.
5. **Avatars are copied, renamed and re-validated.** The original filename is never trusted: the
   file is validated by magic bytes, size-limited, copied as `avatars/<guid>.<detected-ext>`, and
   stored relative to the data folder. `Resolve` and `Delete` reject rooted, nested, traversal and
   non-avatar paths, so a tampered JSON file cannot escape the avatar folder.
6. **Samples are in-memory and read-only.** `Channel.IsSample` is `[JsonIgnore]`, `ChannelDocument.From`
   filters samples out of every write, and `ChannelManager` rejects all mutations with
   `SampleLocked` while ignoring them during duplicate detection.
7. **Shell interactions stay in the view.** `ChannelViewModel` commands call `IChannelInteraction`;
   `MainWindowViewModel` raises events and `MainWindow` owns dialogs, the browser launcher and the
   clipboard. View models remain free of Avalonia controls and platform APIs.
8. **Schema version 1 is unchanged.** Every persisted field (including `thumbnailPath`) already
   existed in the model, so Phase 5a adds no migration; round-trip tests pin the format.

## Architecture decisions (Phase 5b)

1. **One seam for the API.** `IYouTubeService` exposes resolve-by-URL, resolve-by-ID and a
   connectivity test; the implementation builds requests, parses JSON and classifies failures.
   `ChannelManager` never sees HTTP, and the UI never sees parser code.
2. **The key is read at call time, not captured.** `YouTubeService` asks `ISecretsStore` for the
   key on every request, so saving or clearing the key in Settings takes effect immediately with no
   service restart and no key copy living in a long-lived object.
3. **`x-goog-api-key` header instead of a query parameter.** Keeping the key out of the URL means
   request URLs can be logged or shown in an exception without exposing it, and it matches the
   header-based auth Google documents. Error and log text is still built from a generic message,
   never from the request URI; a test asserts the key is absent from every failure message.
4. **Failures are typed, not message-matched.** `YouTubeApiException` carries a
   `YouTubeApiFailure`; a single `YouTubeFailureText` map turns it into a localization key shared by
   the editor and the refresh command. Error strings never leak the endpoint or the key.
5. **The editor's lookup is explicit.** Metadata is fetched only when the user presses "Look up",
   never while typing, because every keystroke-triggered lookup could burn quota. Editing the URL
   after a lookup discards the preview, so a stale preview can never be saved for another channel.
6. **Metadata is additive.** `ChannelMetadata` records what the API said; refreshing fills empty
   user fields and updates the metadata copy but never rewrites a non-empty user value. A
   `Channel.IsAvatarAutomatic` flag is the only field a refresh may replace, so an automatically
   downloaded avatar stays current while a user-chosen one is locked.
7. **Remote avatars are content-addressed and re-validated.** The cache name is
   `remote-` + the first 16 hex chars of SHA-256 of the URL, so the same URL maps to the same file
   and an unchanged avatar is downloaded once. The downloader enforces HTTPS, a byte ceiling,
   magic-byte validation and a timeout before handing the stream to `AvatarCache`, which repeats
   the validation and path checks it already applies to local images.
8. **The refresh action lives where the channel lives.** `ChannelViewModel.RefreshMetadataCommand`
   calls `IChannelInteraction.RefreshMetadata`; `MainWindowViewModel` runs the manager call, sets
   `IsRefreshing`, and shows a localized banner. The context menu, toolbar button and view model
   all share that one path, so they cannot drift.
9. **Quota is part of the UX.** Only `channels.list` is used for `@handle`, `/user/` and
   `/channel/` URLs; `search.list` is reserved for `/c/` URLs and flagged with a visible warning in
   the dialog. `DEVELOPMENT.md` records the verified quota facts so future work does not
   accidentally make `search.list` the default.

## Architecture decisions (Phase 6a)

1. **Sorting is a pure projection.** `ChannelOrdering` returns new sequences and never writes
   `Channel.SortOrder`. Only a new channel or a future drag-and-drop action changes the rank, so
   switching between sorts cannot destroy the user's manual order.
2. **One global rank, not one per view.** `Channel.SortOrder` is the single personalized order.
   All Channels, Favorites and a category view each show the subset that matches their filter;
   none of them owns a separate list. `ChannelRanking` repairs duplicate or negative values into
   `0..n-1` while preserving the visible order (rank, then name, then id).
3. **Search and sort keys share one normalizer.** `ChannelSearch.Normalize` strips diacritics,
   folds common ligatures, lowercases and collapses whitespace. Search uses it for AND tokens;
   the name and handle sorts use it as their key, so "éclair" and "Eclair" order together and a
   query for "eclair" finds both.
4. **Groups are the presentation model.** `VisibleGroups` always holds at least one group. A
   normal sort produces one unlabelled group; the category sort produces one section per category
   in sidebar order with Uncategorized last and name A–Z inside. Grid and list bind to the same
   groups, so their content cannot diverge.
5. **Repair on load, write on the next save.** Schema 2 normalizes bad ranks while reading a
   version 1 file but never writes at startup. Distinct ranks and gaps survive, so deleting a
   channel does not renumber everything; the next ordinary save persists the version 2 shape.
6. **The category sort is contextual.** It is offered only where several categories are visible.
   Leaving All Channels or Favorites while it is active falls back to Personalized and persists
   the fallback, because a single-category view has nothing to group.
7. **Settings store the enum by name.** `SortOption` joins `DefaultView` in `settings.json` as a
   string, parsed with a fallback, so a hand-edited or future value cannot break startup and an
   older settings file remains valid.

## Architecture decisions (Phase 6b)

1. **Reordering is still a pure permutation of the rank.** `ChannelRanking.Reorder` takes the whole
   library and the visible id set, reads the current order (rank, then id), permutes only the
   visible entries, writes them back into their original slots and renumbers `0..n-1`. Hidden
   channels therefore keep their slots and relative order, and the operation remains deterministic.
2. **The manager owns the guard and the write.** `ChannelManager.Reorder` resolves both channels,
   rejects samples and unknown ids, calls the pure helper, saves one snapshot and raises `Changed`.
   The view model never mutates `SortOrder` itself.
3. **The sort gate lives on the view model and in the drop handler.** `CanReorderChannels` is true
   only for Personalized with a live manager; the handler checks it, so a drag can never reorder in
   a projection sort even if the UI state lags.
4. **One drag gesture serves two destinations.** The channel id travels in a private string format.
   A card/row target reorders; a sidebar category target moves. The handlers branch on the same
   `_draggedChannelId`, so category reorder and channel move share the drag start and cancel path.
5. **The threshold protects clicks and double clicks.** The candidate pointer press is recorded, and
   `DoDragDropAsync` starts only after 6 px of travel. This preserves single-click selection and
   double-click opening without a second gesture system.
6. **Feedback is cleared in `finally`.** Escape returns from `DoDragDropAsync` without a drop, so
   dimming, the card/row indicator and the category highlight are always reset there, never only in
   the drop handler.
7. **Samples are protected at both ends.** They are excluded from the draggable set, rejected as a
   drop target, and refused by the manager, so a crafted call cannot reorder them either.

## Architecture decisions (Phase 7)

1. **Accent overrides are direct application resources.** `AvaloniaAccentApplier` writes
   `AccentColor`, `AccentBrush`, the hover/pressed/subtle colors and `OnAccentColor` onto
   `Application.Resources`. Direct resources win over the merged `Tokens.axaml` dictionaries, so
   every `DynamicResource` updates immediately, including in already-open windows and popups.
2. **The applier owns the variant swap.** It subscribes to `ActualThemeVariantChanged` and rewrites
   the derived colors for the new variant. `Reset` removes exactly the keys it added, so the
   original tokens reappear; no shadow dictionary is left behind.
3. **Contrast, not a fixed foreground.** `AccentPalette` derives hover/pressed/subtle colors with HSL
   luminance moves and chooses `OnAccent` by WCAG contrast. This keeps custom mid-tone accents
   readable without a per-preset table.
4. **One platform seam for window chrome.** Shared code depends only on `IWindowChrome`.
   `WindowsWindowChrome` extends the client area so Avalonia draws the shared title bar and keeps
   the DWM P/Invoke (frame colour fallback) behind `OperatingSystem.IsWindows()` and a handle check.
   Every other platform gets `NullWindowChrome` and the native decorations; one global style wires
   the behaviour into every window.
5. **Runtime strings resolve by key.** Notifications and status messages store localization keys and
   re-resolve on `LanguageChanged`; settings errors store the active `LocalizedString`. This avoids
   caching a translation while still letting a message survive a language switch.
6. **Plural and number rules follow the UI language.** `PluralRules` implements the CLDR
   categories per language, and `LocalizedFormat` uses the selected catalog's culture for
   `string.Format` instead of the OS culture. A missing variant falls back to the active
   language's `other`, then to English.
7. **Audits are tests, not conventions.** The catalog parity, placeholder, key-reference, hardcoded
   text and color-literal checks run in the normal suite, so a new string or color cannot bypass
   localization or theming silently.

## Adding a language

1. Copy `src/TubeNest/Resources/Languages/en.json` to `<code>.json` (for example `es.json`).
2. Translate every `strings` value and set `language.code`, `displayName` and `nativeName`.
   Keep UI text, `{0}` placeholders and key names unchanged; only values are translated.
   Counted keys must match English key-for-key, including every plural variant the audit checks.
   At runtime a missing variant falls back to `other`, then to English.
   Add the 35 built-in category names to `BuiltInCategories.Create()` as well: those names are
   domain data stored with the built-in category, not catalog keys, so they are the one extra
   place a language touches. `BuiltInCategoriesTests` fails until every built-in has a name.
3. Add or confirm one `LanguageRegistry` entry: BCP-47 code, English and native names, writing
   direction, plural-rule id and optional font fallback. Region codes inherit their base entry, so
   `es-MX` needs no separate row when `es` exists.
4. Rebuild. `LanguageCatalogProvider` embeds every JSON resource and the selector lists the new
   language automatically. No XAML change is needed.
5. Run the suite. `LocalizationAuditTests` checks key/placeholder parity, non-empty values,
   plural completeness, the untranslated-English allow-list, mixed-script contamination and
   brand/format names. `PluralBoundaryTests` covers the CLDR boundaries, `CultureSortingTests`
   the A-Z order, `TextNormalizationTests` the search folding, and `RealLanguageLayoutTests`
   the shell and every dialog at default and minimum size. `LocalizationTests` and
   `LanguageRegistryTests` prove selection, fallback and region resolution; the test-only
   `qps` pseudo-locale covers right-to-left layout.
6. Export the review CSV with `scripts/export-translation-review.ps1 -Language <code>` and give
   it to a native speaker. Do not mark the catalog as reviewed until the corrections are merged
   and the script is re-run.

## Data safety pass (2026-12-06)

Triggered by an external review of silent data loss. Each claim was checked against the real code
before it was changed.

- [x] `StoreLoadStatus` (`Unknown`, `Missing`, `Loaded`, `Recovered`, `Failed`) on every store.
  Three bounded read retries with a short delay; a best-effort `.bak` copy when the file exists
  but cannot be read.
- [x] `Failed` channels/categories never activate persistence and never overwrite the file. The
  shell is replaced by `StorageRecoveryWindow` (Retry / Open data folder / Quit). Retry rebuilds
  the composition root; Quit changes nothing.
- [x] Recovered or failed loads never fall back to Debug sample data. Recovered files and failed
  settings/credentials show localized, non-blocking notices.
- [x] `SerializedSaveQueue<T>`: ordered writes, optional coalescing, `LastError`,
  `HasUnsavedChanges`, state events, flush and cancellation-safe waits. Channel, category and
  settings services use it.
- [x] Persistent "Changes are not saved" banner with Retry, and a close warning with Retry / Quit
  anyway. `ChannelManager` async writes return `SaveFailed` and only delete a replaced avatar
  after the write succeeded.
- [x] Channel snapshots are deep copies captured on the UI thread before enqueue.
- [x] `JsonFileStore` and `LibraryArchiveExporter` call `Flush(flushToDisk: true)` before the
  replacing move.
- [x] `FireAndForget.Run` observes background work, logs through `AppLog` and raises a localized
  error notification. The metadata refresh uses it.
- [x] Twenty new keys in all twelve catalogs; the localization audit stays green.
- [x] 18 new tests: `DataSafetyTests` plus mechanical status renames in the existing suites.
  Debug 1519 passed, Release 1512 passed, 0 warnings/errors.

### Non-reproducible review claims

- The review implied every channel load failure seeded sample data. The existing `ChannelStore`
  already distinguished `Failed`; the real defect was `ChannelLibraryFactory` checking only
  `stored is null`. Fixed there, not by rewriting the store.
- The review described the queue as coalescing. The existing services intentionally preserved every
  snapshot (tests assert it). The shared queue keeps ordered mode as the default; coalescing is
  available but not used by the normal service paths.

## Release 0.2.1 — data-safety patch (DONE)

A patch release for the data-safety work above. It adds no product features and no refactor. The
version is `0.2.1` in the single source; the changelog records the user-visible fixes only.

- [x] **Version.** `Directory.Build.props` is `0.2.1`; assembly, file and informational versions,
      the generated Windows manifest, `AppInfo`/sidebar/About, the installer metadata, the macOS
      `Info.plist` and the archive names all derive from it. No current-version literal remains
      outside the historical changelog and development notes.
- [x] **Changelog.** `[0.2.1] - 2026-12-06` replaces `[Unreleased]` and is factual and short.
- [x] **Verification.** Debug and Release builds have 0 warnings and 0 errors; 1519 Debug and 1512
      Release tests passed; no vulnerable NuGet packages; secret and Release-only string scans are
      clean.
- [x] **Packaging.** Four self-contained archives, the Windows installer and `SHA256SUMS` were
      produced under git-ignored `artifacts/releases/`. Every archive contains the executable,
      `README.md`, `LICENSE` and `THIRD-PARTY-NOTICES.txt`; Linux adds `.desktop`, `install.sh`
      and the hicolor icons; the macOS raw zips add `README-macOS.txt`. ZIP entries use forward-slash
      names, and `publish.ps1` rejects backslash entries so extraction keeps the folder structure.
      Each published `TubeNest.dll`
      embeds all twelve catalogs, contains no `DevSeedData`, `Sample data`, `sampleBadge` or
      `PseudoLocalization` string, and no publish folder contains `secrets.json`.
- [x] **Windows smoke test.** The published `win-x64` executable ran with an isolated
      `TUBENEST_DATA_DIR`: process alive, log line `TubeNest 0.2.1 starting`, icon 32×32, notices
      present. The real `%APPDATA%\TubeNest` profile was not opened.
- [x] **macOS `Info.plist`.** `build-macos-app.sh --no-sign` assembled a `0.2.1` `TubeNest.app` from
      the `osx-arm64` publish folder with Git Bash on Windows. `Info.plist` reports
      `CFBundleShortVersionString` and `CFBundleVersion` `0.2.1`, bundle id
      `io.github.aziizfarhat.tubenest`, minimum macOS `15.0`, executable `TubeNest` and icon
      `TubeNest.icns`. The bundle was not launched.
- [x] **Installer.** Inno Setup 6.7.3 built `TubeNest-0.2.1-win-x64-setup.exe` with `ProductVersion`
      `0.2.1`. A silent test installed `0.2.0` into a temporary folder, upgraded it to `0.2.1`
      (executable `0.2.0.0` → `0.2.1.0`, uninstall entry `0.2.1`), smoke-tested the upgraded
      installation with isolated data, and uninstalled it; the executable, Start Menu shortcut and
      uninstall registry entry were removed. The real `%APPDATA%\TubeNest` profile was byte-for-byte
      unchanged. `0.2.1` was then installed at the default per-user location.
- [x] **Docs.** README, DEVELOPMENT.md, docs/QA.md, docs/ACCEPTANCE.md and docs/PLATFORMS.md were
      updated to 0.2.1; scripts already read the version from `Directory.Build.props`.

### Archives produced on 2026-12-06 (0.2.1)

| Archive | Size | SHA-256 |
|---|---|---|
| `TubeNest-0.2.1-win-x64.zip` | 47.9 MiB | `57c5db4c334aa4ee9ad0bd5c298da157714e4d067a065d963b580f17ab6d15a4` |
| `TubeNest-0.2.1-linux-x64.tar.gz` | 46.1 MiB | `79f035402154bee51d6d4e304fc67c62b00fdc552e607e7f31e8f65ecac0d8e5` |
| `TubeNest-0.2.1-osx-x64.zip` | 47.7 MiB | `f4d8cccf698c1f5681e88d18fe5a2b6d8baab59b8bc7faa671d34163aae52389` |
| `TubeNest-0.2.1-osx-arm64.zip` | 45.6 MiB | `43f6f9e439cf1c529bb37b98b34487e2d295c97eca8b3f0599ff50b682ba16b2` |
| `TubeNest-0.2.1-win-x64-setup.exe` | 36.3 MiB | `30ba65290baec5ac91c23a1010ec5b2f8040d50a703e3fad01619489c26a06ec` |

Smoke test output:

```
Version       : 0.2.1
Alive         : True
Log           : ... [startup] TubeNest 0.2.1 starting (PID ...)
Icon          : 32x32
Notices       : True
```

`artifacts/releases` contains only the 0.2.1 set. Nothing was tagged, pushed or published.

## Next steps

The product work, the 0.2.0 release and the 0.2.1 data-safety patch are complete. What remains
is validation on real hardware and the explicit owner decision to publish:

1. Launch the Linux `tar.gz` and run `install.sh` on a real desktop; follow the manual checklist
   in `docs/PLATFORMS.md` and move Linux out of “unverified”.
2. Build, sign and launch `TubeNest.app` on a Mac; verify the native `.icns`, Gatekeeper and the
   ad-hoc signature. Decide whether to add Developer ID signing and notarization.
3. Exercise the installer wizard visually and, if needed, an elevated all-users install on a
   clean Windows machine; the silent install/upgrade/uninstall path is already verified.
4. Get the nine machine-assisted catalogs reviewed by native speakers and merge the corrections
   (`scripts/export-translation-review.ps1`). Do not mark them reviewed before that.
5. Decide whether the second-instance notice should focus the first window; it currently shows
   only the localized notice and exits.
6. Refresh `docs/screenshots/` from a real desktop session; the headless host cannot capture a
   window.
7. ~~Choose and add a project license.~~ Done: PolyForm Noncommercial 1.0.0, with
   `LICENSE`, `CONTRIBUTING.md` and a README summary.
8. If releasing, commit the final tree, then create the annotated tag and push it deliberately:

   ```powershell
   git tag -a v0.2.1 -m "TubeNest 0.2.1"
   git push origin v0.2.1
   ```

   The tag must match `Directory.Build.props`. The release workflow then rebuilds the four RIDs on
   native runners, regenerates `SHA256SUMS`, checks the tag and creates a **draft** release.
   Before publishing, verify the workflow run, all four archives, `SHA256SUMS`, the Windows smoke
   test and the draft notes. No tag or push has been performed from this checkout.
9. Consider Authenticode signing for Windows if a certificate is available.
10. Keep the pinned dependency set until a separate, tested upgrade pass.
