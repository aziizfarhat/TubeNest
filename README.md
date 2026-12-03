# TubeNest

<p align="center">
  <img src="src/TubeNest/Assets/logo_name.png" alt="TubeNest" width="220">
</p>

**Your Personal YouTube Channel Library** — version **0.1.0**

[![CI](https://github.com/aziizfarhat/TubeNest/actions/workflows/ci.yml/badge.svg)](https://github.com/aziizfarhat/TubeNest/actions/workflows/ci.yml)

TubeNest is a cross-platform desktop application for organising YouTube channels by topic.
It is a personal library, not a player: add channels, sort them into categories, search them,
and keep everything on your own machine.

- Works **offline** — your library is local JSON data.
- **No account required** — no Google login, no OAuth.
- **API key optional** — paste a channel URL and add it manually at any time; add a YouTube Data
  API key to look up metadata and avatars.
- **English and French** — switch language instantly, no restart.
- **Light, dark or system theme** — with a custom accent color that keeps text readable.

> **Status: Phase 9b of 10 complete.** This build contains the application shell,
> localization and theming infrastructure, the main interface (sidebar navigation, category
> counts, grid and list views with selection, empty states and a settings dialog), JSON
> persistence with autosave and corruption recovery, full category management, manual channel
> management (add, edit, delete, change category, favorite, open on YouTube, copy the URL and a
> local avatar cache), optional YouTube Data API integration (metadata lookup and preview while
> adding, metadata refresh, and remote avatar caching with your own API key), instant search,
> filters and sorting with a persisted personalized order, drag-and-drop reordering, and theme
> and localization polish (custom accent colors, an automated localization audit). A small Phase 7
> polish pass added two built-in categories, a pinned sidebar footer with a localized
> About window, a usable application icon, and aligned card actions. A second polish pass gives every
> window and dialog a themed client-area title bar with the native Windows frame, resize borders and
> Snap Layouts intact, distinct modal/form surfaces, a framed Add/Edit channel form, an always-visible
> favorite star, and a subtle top-edge grip on grid cards. A third polish pass raises the grid star
> for optical alignment, tightens the drag-grip spacing, centres the minimize glyph, removes the
> toolbar refresh button (refresh lives in every channel menu), and makes the toolbar reflow down to
> a 900 px minimum window width. Phase 8 adds portable ZIP export/import of the whole library,
> with a validation preview, merge or replace modes, duplicate handling, automatic pre-import
> backups and a restore path. Phase 9a adds the quality pass: a coverage and robustness audit
> ([docs/QA.md](docs/QA.md)), a bounded rotating log, a global unexpected-error dialog, a
> cross-platform single-instance guard, virtualized grid and list views for large libraries,
> lazy avatars with a bounded cache, and integration tests over real temporary profiles.
> Pass A expands the built-in set from 20 to **35** categories (Travel, Movies & Series, Design,
> Mythology, Thriller & Crime, Books & Stories, ASMR, Vlogs, Animated Backgrounds, Podcasts, Arts,
> Magic Tricks, Audiobooks, PC & Consoles, Restoration & Repair), adds a live category filter and a
> single reusable clearable search box, accepts Unicode and percent-encoded YouTube URLs (including
> Arabic handles and accented legacy names) with quota-aware resolution, and renders Arabic and
> Hebrew names, handles and descriptions right-to-left in cards, lists and dialogs.
> Pass B makes drag-and-drop reordering precise: a dashed ghost slot previews the exact insertion
> point in grid and list views, neighbouring cards shift smoothly, the view auto-scrolls near the
> edges, and cancelling restores the original layout with nothing left behind.
> Fix pass C makes the drop slot exact (the dragged cards leave the layout and the ghost is the
> insertion point, with the preview and the write sharing one definition) and pins the ghost to a
> fixed grid captured at drag start so it can never flicker against the cards it displaces. It also
> adds a shared multi-selection with group drag, group Move up / Move down, group category,
> favorite and delete, plus Ctrl+A, Ctrl+click, Shift+click, Ctrl+Space and Shift+arrow selection.
> A follow-up fix pass makes every drag carry one private ID payload in visible order, so dragging
> any selected item moves the whole group onto a category or reorder slot; a plain press keeps the
> group until release, right-click preserves a selected group, and the list scrollbar clears the row
> frames.
> Phase 9b adds full keyboard operation (shortcuts, arrow navigation, context menus and
> reordering without a mouse), screen-reader names and live regions, WCAG AA contrast checks,
> non-color state cues, and a cross-platform GitHub Actions pipeline that builds and tests on
> Windows, Linux and macOS. Phase 10 adds publish profiles. See
> [DEVELOPMENT.md](DEVELOPMENT.md) for the current state.

![TubeNest main interface, light theme, grid view](docs/screenshots/shell-light-en.png)

![TubeNest main interface, dark theme, grid view](docs/screenshots/shell-dark-en.png)

> These screenshots show the Phase 8 interface. The sidebar brand now shows the version directly
> under the "TubeNest" title and no longer repeats the logo; the logo remains the window and
> executable icon. Phase 9b did not refresh them: the headless test host cannot capture a real
> desktop window, and fabricating a screenshot would misrepresent the UI. Refresh them manually
> alongside the Phase 10 packaging pass.

## What works today (0.1.0, Phase 9b)

| Capability | State |
|---|---|
| Avalonia shell with sidebar and content area | Working |
| MVVM with a single composition root (DI) | Working |
| Localization from embedded JSON catalogs | Working |
| Instant language switching (English / French) | Working |
| Light / dark / system themes from theme resources | Working |
| Centralized color tokens (no colors in views) | Working |
| Sidebar navigation: all, favorites, 35 built-in and custom categories, uncategorized | Working |
| Pinned sidebar footer with Settings and About | Working |
| Localized About window (version, runtime, links, data folder, diagnostics) | Working |
| Application logo, window icons and Windows executable icon | Working |
| Live counts per navigation entry | Working |
| Create, rename and delete custom categories | Working |
| Optional category translations (English / French) with base-name fallback | Working |
| Category icons and accent colors | Working |
| Drag-and-drop category ordering, restored across restarts (Personalized mode) | Working |
| Category sort menu (Personalized, Name A–Z, Name Z–A) shared by the sidebar and category pickers | Working |
| Deleting a category reassigns its channels instead of deleting them | Working |
| Grid and list views sharing one data source | Working |
| Single-click channel selection shared by both views | Working |
| Multi-selection: Ctrl+click, Shift+click range, Ctrl+A, Ctrl+Space, Shift+arrows | Working |
| Group drag and group Move up / Move down, category, favorite and delete | Working |
| One drag payload in visible order; any selected item drags the whole group | Working |
| Press keeps a selected group until release; right-click preserves it | Working |
| Instant search by name, handle, description and notes | Working |
| Live sidebar category filter (case- and accent-insensitive, localized empty state) | Working |
| Reusable clearable search box with a keyboard-accessible clear button | Working |
| Case- and accent-insensitive search combined with every navigation filter | Working |
| Sort by personalized order, name, handle, date added or category | Working |
| Category sections with localized headers and name A–Z inside | Working |
| Selected sort and grid/list choice restored at startup | Working |
| Add a channel manually from a YouTube channel URL | Working |
| Unicode, percent-encoded and legacy YouTube URLs, including Arabic handles | Working |
| Right-to-left rendering for Arabic and Hebrew names, handles and descriptions | Working |
| Edit name, URL, handle, category, description and notes | Working |
| Duplicate detection by channel ID or normalized URL | Working |
| Delete a channel with confirmation (never touches YouTube) | Working |
| Change category and toggle favorite from the context menu | Working |
| Open on YouTube and copy the channel URL | Working |
| Optional local avatar (validated, 5 MB limit, cached offline) | Working |
| YouTube API key in Settings (masked, stored only in `secrets.json`) | Working |
| "Test connection" for the API key | Working |
| Metadata lookup and preview while adding a channel | Working with an API key |
| Refresh name, description, handle, channel ID and avatar from the channel menu | Working with an API key |
| Remote avatar download and offline cache | Working with an API key |
| Automatic avatar cache cleanup; shared and recently written files are kept | Working |
| Localized YouTube errors (key, quota, network, not found, timeout) | Working |
| Localized empty states | Working |
| Accent color: eight presets or a custom `#RRGGBB` value, applied instantly | Working |
| Readable text on any accent (automatic contrast) | Working |
| Themed client-area title bar on every window, native frame and Snap Layouts kept | Working |
| Modals: close-only title bar, distinct modal background, framed form panel | Working |
| Favorite star on cards and rows; drag grip only in the Personalized grid | Working |
| Precise drag-and-drop insertion preview: ghost slot, shifting neighbours, edge auto-scroll | Working |
| Fixed-geometry drop mapping with a one-ghost group preview and no moving-element hit-test | Working |
| Keyboard-only operation: Ctrl+F, Ctrl+N, arrows, Enter, Space, Menu/Shift+F10, Delete | Working |
| Move up / Move down channel actions without a mouse (Personalized sort) | Working |
| Screen-reader names on every icon-only control, card, row and navigation entry | Working |
| Accessible dialogs: initial focus, focus restore, Esc to close, safe default action | Working |
| WCAG AA contrast checks and non-color state cues (selection, favorites, errors) | Working |
| Settings dialog (language, appearance, accent) | Working |
| Settings saved and restored across restarts | Working |
| Channel library saved to JSON on every change | Working |
| Export the whole library to a portable ZIP (channels, categories, avatars, appearance) | Working |
| Import with a validation preview before anything changes | Working |
| Merge (default) or Replace, with a warning and explicit confirmation for Replace | Working |
| Duplicate channels matched by channel ID then normalized URL; keep or replace | Working |
| Custom categories matched by ID then base name; unknown references become Uncategorized | Working |
| Automatic backup before every import; the five most recent are kept | Working |
| Restore an automatic backup through the same preview flow | Working |
| Import report with imported/skipped/replaced/conflicting/failed counts and names | Working |
| Safe writes, backups and corruption recovery | Working |
| Bounded rotating diagnostic log (`tubenest.log`) | Working |
| Localized global unexpected-error dialog with copyable, redacted details | Working |
| Cross-platform single-instance guard (second launch shows a notice) | Working |
| Virtualized grid and list views for large libraries | Working |
| Lazy avatars decoded at display size with a bounded cache | Working |
| Automated test suite (unit + headless UI) | Working, 1097 tests (Debug) / 1090 (Release) |

Everything listed as "working" is implemented and covered by tests. Search, filters and sorting
are fully functional, and the personalized order can be rearranged by drag and drop. Adding and
editing channels works fully offline without an API key; the YouTube features are optional and
degrade to the manual path when the key is missing, invalid or out of quota. In Debug builds the
library is seeded with 16 fictional channels, identified by a "Sample data" badge; the seed is
read-only and never written to disk, so it can never replace real user data. Release builds start
with an empty library.

## Planned features

Publish profiles for Windows, Linux and macOS.

## Platforms

| Platform | Status |
|---|---|
| Windows x64 | **Runtime verified manually** — built, tested and run on Windows 10/11 |
| Linux x64 | **CI build/test only** — workflow added, first run pending; runtime not verified |
| macOS x64 / ARM64 | **CI build/test only** — workflow added, first run pending; runtime not verified |

Publish profiles are added in Phase 10. The CI matrix proves that the solution compiles and the
headless test suite passes; it does not exercise the real desktop window. See
[docs/PLATFORMS.md](docs/PLATFORMS.md) for the detailed matrix and known platform risks.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (LTS) — the project pins SDK `10.0.401`
  via `global.json` with `rollForward: latestFeature`.
- No database and no external service are needed to build, run or use TubeNest. A YouTube Data
  API key is optional and only enables metadata lookup, refresh and remote avatars.

## Build and run

```powershell
# from the repository root
dotnet restore
dotnet build TubeNest.sln
dotnet run --project src/TubeNest/TubeNest.csproj
```

### Tests

```powershell
dotnet test TubeNest.sln
```

The suite includes headless Avalonia UI tests, so it needs no display server and no network.

## Keyboard and accessibility

TubeNest can be used without a mouse. Shortcuts never fire while they would conflict with text
entry, and `Esc` only clears the search when there is something to clear.

| Shortcut | Action |
|---|---|
| `Ctrl+F` | Focus the search field and select its text |
| `Ctrl+N` | Add a channel |
| `Esc` | Clear the search, then the selection (dialogs close with `Esc` as well) |
| `Enter` | Open the focused channel on YouTube |
| `Space` | Select only the focused channel |
| `Ctrl+Space` | Toggle the focused channel in the selection |
| `Ctrl+A` | Select every visible channel |
| `Shift+Arrow` | Extend the selection from the anchor |
| `Menu` or `Shift+F10` | Open the focused channel's action menu |
| `Delete` | Delete the focused channel or the selection, after one confirmation |
| Arrow keys | Move focus between cards (grid) or rows (list) |
| `Tab` / `Shift+Tab` | Move through controls in logical order |

With a mouse, a plain click selects one channel, `Ctrl+click` toggles a channel and `Shift+click`
selects the visible range from the anchor. Dragging a selected channel drags the whole selection;
dragging an unselected one first makes it the only selection.

- **Channel menus** include **Move up** and **Move down**, enabled only in the Personalized sort
  when a reorderable neighbour exists. With several channels selected they move the whole group
  instead. They reuse the same reorder path as drag and drop. Open, copy, edit and refresh stay
  disabled for a group selection, with a localized explanation; change category, favorite and
  delete apply to all selected channels.
- **Group drag** removes the selected cards from the layout, shows one ghost with an `×N` badge at
  the shared insertion point, and lands the group consecutively there. The preview and the write
  use the same slot definition, including filtered views where hidden channels keep their relative
  order. Every drag builds one private newline-GUID payload in visible order at drag start; card,
  list and sidebar drops read and validate that same payload, so any selected item moves the whole
  group exactly once with no pointer-item fallback. A plain press on a selected card keeps the group
  until release, crossing the drag threshold drags the group, and right-click keeps a selected group
  (or replaces an unselected selection) before opening the collective menu.
- **Dialogs** focus a sensible field on open (the name field in editors, Cancel in destructive
  confirmations), keep focus inside the modal, close with `Esc`, and return focus to the control
  that opened them.
- **Screen readers** receive a spoken name for every icon-only button, channel card and row
  (name, category and favorite state) and category entry (name and live count). Notifications and
  validation errors are exposed as live regions.
- **Contrast** is checked in both themes and for every accent preset at WCAG AA (4.5:1 for text,
  3:1 for focus rings and UI boundaries). State is never conveyed by color alone: selection uses a
  thicker border, favorites switch between filled and outline stars, and notifications add a
  success/warning/error glyph.
- **Layout** is tested at the 900×640 minimum window size in English and French, with very long
  channel names. DPI scaling (100/125/150/200%) is not simulated by the headless tests and remains
  a manual check; see [docs/PLATFORMS.md](docs/PLATFORMS.md).

## Optional: YouTube Data API key

TubeNest works without a key. A key adds channel lookup while adding, metadata refresh, and remote
avatars. The key is sent as an `x-goog-api-key` header and stored only in `secrets.json`; it is
never written to `settings.json`, logs, exports or error messages.

1. Open the [Google Cloud Console](https://console.cloud.google.com/) and create or select a
   project.
2. Enable **YouTube Data API v3** for that project (APIs & Services → Library).
3. Create an API key (APIs & Services → Credentials → Create credentials → API key).
4. Restrict the key: under **API restrictions**, allow only **YouTube Data API v3**. Application
   restrictions do not protect a desktop app, so do not rely on them.
5. In TubeNest, open **Settings → YouTube**, paste the key, save, and press **Test connection**.
   A green/neutral status means the key works; the field stays masked.

Quota is per project and per day. `channels.list` costs 1 unit of the 10,000-unit default.
`search.list` has its own limit of 100 calls per day, and TubeNest only uses it for legacy `/c/`
URLs, with a warning in the add dialog. Monitor usage under **APIs & Services → Quotas** and set a
budget alert if the project is shared.

A key embedded in a desktop application cannot be fully secret: anyone with access to your user
profile can read `secrets.json`. Restricting the key to this one API and rotating it if it leaks is
the practical protection.

## Project layout

```
TubeNest.sln
src/TubeNest/
  App.axaml(.cs)          application entry, resources and styles
  Program.cs              Avalonia bootstrap
  Assets/                 logo.png, logo_name.png, generated logo.ico
  Infrastructure/         composition root, app metadata and repository URL
  Models/                 Channel, ChannelMetadata, Category, AppSettings, AppSecrets
  Persistence/            JSON stores, paths, safe writes, settings and library services
  ViewModels/             main shell, navigation, channels, dialogs, settings, about
  Views/                  MainWindow, AboutWindow, SettingsDialog, category and channel dialogs
  Services/Categories/    built-in categories, validation, catalog, manager
  Services/Channels/      library, URL parser, manager, avatar cache, YouTube API, load-or-seed factory
  Services/Library/       archive format/reader/exporter, import planner/applier, backups, transfer façade
  Services/Localization/  catalogs, observable strings, {loc:Tr}
  Services/Themes/        theme mapping, accent palette/service/applier
  Services/Platform/      title-bar abstraction and the shared URL/folder launcher
  Resources/Languages/    en.json, fr.json — embedded catalogs
  Resources/Themes/       Tokens.axaml (colors), Styles.axaml (typography, surfaces), WindowChrome.axaml (title bar)
  Helpers/                {loc:Tr} markup extension
scripts/                  Generate-AppIcon.ps1 — regenerates logo.ico from logo.png
tests/TubeNest.Tests/     xUnit v3 tests, including headless UI tests
docs/                     architecture notes and screenshots
```

## Adding a language

1. Copy `src/TubeNest/Resources/Languages/en.json` to `<code>.json`.
2. Translate the `strings` values and update `language.code`, `displayName` and `nativeName`.
3. Build. The language appears in the selector automatically — no code change.

A test fails if a catalog is missing keys that exist in English, or defines unknown keys.

## Data and privacy

TubeNest stores its data in the OS application-data directory:

| Build | Folder | Contents |
|---|---|---|
| Release | `%APPDATA%\TubeNest` (or the platform equivalent) | `settings.json`, `channels.json`, `categories.json`, `secrets.json`, `avatars/`, `backups/`, `tubenest.log` |
| Debug | `%APPDATA%\TubeNest-Dev` | the same files, never shared with a release install |

Each file carries a `schemaVersion`. Writes go to a temporary file first and replace the target,
so an interrupted write cannot leave a half-file. A file that cannot be read is copied to a
timestamped `.bak` file before TubeNest falls back to defaults or recovers what it can. Debug
builds never write their sample library at startup. `channels.json` is schema 2: older files with
duplicate or negative personalized ranks are repaired on load, while distinct ranks and gaps are
preserved.

No telemetry is sent anywhere. When the YouTube Data API is used, it is with **your own** API
key, stored in a separate `secrets.json` that is never committed, exported or included in
backups. A desktop API key cannot be fully secret; restrict the key in Google Cloud and monitor
its quota.

Library export writes a portable ZIP containing `manifest.json`, `channels.json`,
`categories.json`, a restricted `settings.json` (theme, accent, view, card size and sort only) and
validated avatars under `avatars/`. The API key and `secrets.json` are never read or included, and
Debug sample channels are never exported. Every import first writes an ordinary library ZIP to
`backups/`; the five most recent are kept. The backup also never contains credentials.

The About window's **Copy diagnostic info** action copies only the version, build configuration,
.NET/Avalonia versions, operating system and data-folder path. It never reads `secrets.json` or
the API key. Unhandled exceptions are recorded in `tubenest.log` with the exception type, message
and stack only; the log rotates at 512 KiB and keeps three older files, and it never contains the
API key, a key-bearing request URL or the full library. Failed saves and failed API calls are
logged as one-line diagnostics (HTTP status only). An unhandled UI-thread exception shows a
localized dialog with scrubbed details and a pointer to the log folder instead of closing the app.

## Documentation

- [DEVELOPMENT.md](DEVELOPMENT.md) — phase status, build/test results, known issues
- [docs/QA.md](docs/QA.md) — coverage matrix, robustness and performance measurements
- [docs/PLATFORMS.md](docs/PLATFORMS.md) — per-platform verification status and known risks
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — structure and design decisions
- [AGENTS.md](AGENTS.md) — permanent project rules
