# TubeNest

<p align="center">
  <img src="src/TubeNest/Assets/logo_name.png" alt="TubeNest" width="220">
</p>

**Your Personal YouTube Channel Library** — version **0.1.0**

TubeNest is a cross-platform desktop application for organising YouTube channels by topic.
It is a personal library, not a player: add channels, sort them into categories, search them,
and keep everything on your own machine.

- Works **offline** — your library is local JSON data.
- **No account required** — no Google login, no OAuth.
- **API key optional** — paste a channel URL and add it manually at any time; add a YouTube Data
  API key to look up metadata and avatars.
- **English and French** — switch language instantly, no restart.
- **Light, dark or system theme** — with a custom accent color that keeps text readable.

> **Status: Phase 9a of 10 complete.** This build contains the application shell,
> localization and theming infrastructure, the main interface (sidebar navigation, category
> counts, grid and list views with selection, empty states and a settings dialog), JSON
> persistence with autosave and corruption recovery, full category management, manual channel
> management (add, edit, delete, change category, favorite, open on YouTube, copy the URL and a
> local avatar cache), optional YouTube Data API integration (metadata lookup and preview while
> adding, metadata refresh, and remote avatar caching with your own API key), instant search,
> filters and sorting with a persisted personalized order, drag-and-drop reordering, and theme
> and localization polish (custom accent colors, an automated localization audit). A small Phase 7
> polish pass added two built-in categories (20 in total), a pinned sidebar footer with a localized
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
> Accessibility and CI (Phase 9b) and publish profiles (Phase 10) remain. See
> [DEVELOPMENT.md](DEVELOPMENT.md) for the current state.

![TubeNest main interface, light theme, grid view](docs/screenshots/shell-light-en.png)

![TubeNest main interface, dark theme, grid view](docs/screenshots/shell-dark-en.png)

> These screenshots show the Phase 8 interface. The sidebar brand now shows the version directly
> under the "TubeNest" title and no longer repeats the logo; the logo remains the window and
> executable icon.

## What works today (0.1.0, Phase 9a)

| Capability | State |
|---|---|
| Avalonia shell with sidebar and content area | Working |
| MVVM with a single composition root (DI) | Working |
| Localization from embedded JSON catalogs | Working |
| Instant language switching (English / French) | Working |
| Light / dark / system themes from theme resources | Working |
| Centralized color tokens (no colors in views) | Working |
| Sidebar navigation: all, favorites, 20 built-in and custom categories, uncategorized | Working |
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
| Instant search by name, handle, description and notes | Working |
| Case- and accent-insensitive search combined with every navigation filter | Working |
| Sort by personalized order, name, handle, date added or category | Working |
| Category sections with localized headers and name A–Z inside | Working |
| Selected sort and grid/list choice restored at startup | Working |
| Add a channel manually from a YouTube channel URL | Working |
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
| Automated test suite (unit + headless UI) | Working, 915 tests (Debug) / 908 (Release) |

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
| Windows x64 | **Verified** — built and run on Windows 10/11 |
| Linux x64 | *Unverified* — expected to work, not yet tested |
| macOS x64 | *Unverified* — expected to work, not yet tested |
| macOS ARM64 | *Unverified* — expected to work, not yet tested |

Publish profiles are added in Phase 10. Until a platform has actually been run, it is
documented as unverified.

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
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — structure and design decisions
- [AGENTS.md](AGENTS.md) — permanent project rules
