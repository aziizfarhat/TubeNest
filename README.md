# TubeNest

**Your Personal YouTube Channel Library** — version **0.1.0**

TubeNest is a cross-platform desktop application for organising YouTube channels by topic.
It is a personal library, not a player: add channels, sort them into categories, search them,
and keep everything on your own machine.

- Works **offline** — your library is local JSON data.
- **No account required** — no Google login, no OAuth.
- **API key optional** — paste a channel URL and add it manually at any time.
- **English and French** — switch language instantly, no restart.
- **Light, dark or system theme.**

> **Status: Phase 5a of 10 complete.** This build contains the application shell,
> localization and theming infrastructure, the main interface (sidebar navigation, category
> counts, grid and list views with selection, empty states and a settings dialog), JSON
> persistence with autosave and corruption recovery, full category management, and manual
> channel management: add, edit, delete, change category, favorite, open on YouTube, copy the
> URL and a local avatar cache. Metadata refresh from the YouTube API, search, sorting,
> import/export and publishing profiles arrive in later phases. See
> [DEVELOPMENT.md](DEVELOPMENT.md) for the current state.

![TubeNest main interface, light theme, grid view](docs/screenshots/shell-light-en.png)

![TubeNest main interface, dark theme, grid view](docs/screenshots/shell-dark-en.png)

## What works today (0.1.0, Phase 5a)

| Capability | State |
|---|---|
| Avalonia shell with sidebar and content area | Working |
| MVVM with a single composition root (DI) | Working |
| Localization from embedded JSON catalogs | Working |
| Instant language switching (English / French) | Working |
| Light / dark / system themes from theme resources | Working |
| Centralized color tokens (no colors in views) | Working |
| Sidebar navigation: all, favorites, built-in and custom categories, uncategorized | Working |
| Live counts per navigation entry | Working |
| Create, rename and delete custom categories | Working |
| Optional category translations (English / French) with base-name fallback | Working |
| Category icons and accent colors | Working |
| Drag-and-drop category ordering, restored across restarts | Working |
| Deleting a category reassigns its channels instead of deleting them | Working |
| Grid and list views sharing one data source | Working |
| Single-click channel selection shared by both views | Working |
| Add a channel manually from a YouTube channel URL | Working |
| Edit name, URL, handle, category, description and notes | Working |
| Duplicate detection by channel ID or normalized URL | Working |
| Delete a channel with confirmation (never touches YouTube) | Working |
| Change category and toggle favorite from the context menu | Working |
| Open on YouTube and copy the channel URL | Working |
| Optional local avatar (validated, 5 MB limit, cached offline) | Working |
| Localized empty states | Working |
| Settings dialog (language, appearance) | Working |
| Settings saved and restored across restarts | Working |
| Channel library saved to JSON on every change | Working |
| Safe writes, backups and corruption recovery | Working |
| Automated test suite (unit + headless UI) | Working, 433 tests |

Everything listed as "working" is implemented and covered by tests. Actions that belong to
later phases (search, sorting, metadata refresh) are visible but disabled, each with a tooltip
explaining when it will work. In Debug builds the library is seeded with 16 fictional
channels, identified by a "Sample data" badge; the seed is read-only and never written to disk,
so it can never replace real user data. Release builds start with an empty library.

## Planned features

API-assisted metadata refresh · search, filters and sorting · grid and list views with
drag-and-drop ordering · ZIP import/export · API key settings · publish profiles for Windows,
Linux and macOS.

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
- No database, no external service, no API key needed to build or run.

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

## Project layout

```
TubeNest.sln
src/TubeNest/
  App.axaml(.cs)          application entry, resources and styles
  Program.cs              Avalonia bootstrap
  Infrastructure/         composition root, app metadata
  Models/                 Channel, ChannelMetadata, Category, AppSettings, AppSecrets
  Persistence/            JSON stores, paths, safe writes, settings and library services
  ViewModels/             main shell, navigation, channels, channel dialogs, settings
  Views/                  MainWindow, SettingsDialog, category and channel dialogs
  Services/Categories/    built-in categories, validation, catalog, manager
  Services/Channels/      library, URL parser, manager, avatar cache, load-or-seed factory
  Services/Localization/  catalogs, observable strings, {loc:Tr}
  Services/Themes/        theme mapping and the Avalonia applier
  Resources/Languages/    en.json, fr.json — embedded catalogs
  Resources/Themes/       Tokens.axaml (colors), Styles.axaml (typography, surfaces)
  Helpers/                {loc:Tr} markup extension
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
| Release | `%APPDATA%\TubeNest` (or the platform equivalent) | `settings.json`, `channels.json`, `categories.json`, `secrets.json`, `avatars/` |
| Debug | `%APPDATA%\TubeNest-Dev` | the same files, never shared with a release install |

Each file carries a `schemaVersion`. Writes go to a temporary file first and replace the target,
so an interrupted write cannot leave a half-file. A file that cannot be read is copied to a
timestamped `.bak` file before TubeNest falls back to defaults or recovers what it can. Debug
builds never write their sample library at startup.

No telemetry is sent anywhere. When the YouTube Data API is used, it is with **your own** API
key, stored in a separate `secrets.json` that is never committed, exported or included in
backups. A desktop API key cannot be fully secret; restrict the key in Google Cloud and monitor
its quota.

## Documentation

- [DEVELOPMENT.md](DEVELOPMENT.md) — phase status, build/test results, known issues
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — structure and design decisions
- [AGENTS.md](AGENTS.md) — permanent project rules
