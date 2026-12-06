# Changelog

All notable changes to TubeNest are recorded here. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versions follow
[Semantic Versioning](https://semver.org/). Dates are ISO-8601.

TubeNest has not published a tagged GitHub release yet. The version in
`Directory.Build.props` is the single source for the application, the Windows manifest,
the About window, the installer metadata and the archive names.

## [Unreleased]

### Added

- Explicit load health for every persisted document. `channels.json` or `categories.json`
  that exists but cannot be read now blocks the main window with a localized recovery screen
  (Retry, Open data folder, Quit) instead of silently starting empty. Nothing is overwritten
  before a successful retry, and a best-effort `.bak` copy is kept beside an unreadable file.
- Up to three bounded read retries with a short delay, so a transient lock no longer looks like
  a corrupt file.
- A persistent "Changes are not saved" banner with a Retry action, and a close warning offering
  Retry or Quit anyway. Library, category and settings writes share the same observable state.
- A shared `SerializedSaveQueue<T>` with ordered and coalescing modes, `LastError`,
  `HasUnsavedChanges`, state notifications and shutdown flushing.
- `FireAndForget` logs an unexpected background exception to `tubenest.log` and shows a
  localized error notification instead of leaving an unobserved task.

### Changed

- Failed channel and category loads never activate persistence; settings and credentials fall
  back to defaults in memory with a non-blocking notice and never overwrite the unreadable file.
- A recovered or failed load never falls back to Debug sample data.
- Channel writes now report `SaveFailed` and keep the change in memory for retry. An old avatar
  is only deleted after the new state reached the disk.
- Each queued channel save captures a deep copy on the UI thread, so a later edit cannot change
  what an earlier write stores.
- JSON stores and the ZIP exporter call `Flush(flushToDisk: true)` before the replacing move,
  so a power loss cannot publish a truncated file.
- The twelve catalogs add the storage recovery, unsaved-changes and notification strings.

### Fixed

- Silent data loss when a load or save failed: unreadable files are preserved, failures stay
  observable, and no empty library replaces a file that was not actually read.

## [0.2.0] - 2026-12-05

The first version that ships the complete twelve-language interface. No new product
features beyond language support and the Settings findability change; existing behaviour
is preserved.

### Added

- Full internationalization for twelve UI languages: English (`en`, default), French
  (`fr`), Arabic (`ar`), Italian (`it`), German (`de`), Spanish (`es`), Brazilian
  Portuguese (`pt-BR`), Russian (`ru`), Ukrainian (`uk`), Japanese (`ja`),
  Simplified Chinese (`zh-CN`) and Korean (`ko`).
- Live right-to-left interface for Arabic: the sidebar, toolbar, grids, dialogs, menus,
  scrollbars and drag-and-drop feedback mirror without a restart. Drag geometry stays in
  one layout coordinate space, so the previewed slot matches the persisted order.
- CLDR plural categories (`zero`, `one`, `two`, `few`, `many`, `other`) selected per
  language, with fallback to the active language's `other` form and then to English.
- CJK support: per-language font fallback chains, full-width search folding, culture-aware
  sorting without assuming a reading order, CJK plural rules, and layout tests for long
  unbroken Japanese, Simplified Chinese and Korean strings.
- A globe-marked **Language** section at the top of Settings. The heading text supplies
  the accessible name; the decorative globe is never mirrored in RTL and uses the normal
  text colour in both themes.
- A language selector that lists every language by its native name in a stable order, in
  both the selected-item display and the open list.
- Locale-aware region resolution: `es-MX`, `de-AT`, `it-CH`, `ru-RU`, `uk-UA`,
  `ar-EG`, `pt`/`pt-PT`, `zh`/`zh-CN`/`zh-SG`/`zh-Hans`, `ja-JP` and `ko-KR`
  resolve through the language registry. Traditional Chinese variants
  (`zh-TW`, `zh-HK`, `zh-MO`, `zh-Hant`) deliberately fall back to English because no
  Traditional Chinese catalog exists yet.
- The project is released under the **PolyForm Noncommercial License 1.0.0**. `LICENSE` is
  added at the repository root with the required `Required Notice:` credit line; it is
  shipped in every archive, the installer license page and the installed folder.
- A short `CONTRIBUTING.md` note: issues and pull requests are welcome under the same
  noncommercial terms.
- The About window shows a localized "Free for noncommercial use" notice and a **License**
  action that opens the public `LICENSE` through the existing safe URL launcher.
- A real Windows installer built with Inno Setup 6, in English, French, Arabic, Italian,
  German, Spanish, Brazilian Portuguese, Russian, Ukrainian, Japanese and Korean. It is
  per-user by default, offers an elevation option, creates a Start Menu shortcut, offers an
  unchecked desktop shortcut, registers an uninstaller and never deletes
  `%APPDATA%\TubeNest`.

### Changed

- The single version source in `Directory.Build.props` is now `0.2.0`; assembly, file,
  informational, Windows-manifest, About, installer and archive versions derive from it.
- Language remains the first Settings section and is now visually marked so a user who
  cannot read the current interface can find it again.
- The debug-only "Sample data" badge is removed from every build. Sample channels remain
  in-memory, read-only and excluded from writes, duplicates and exports.
- Icons render through the shared `AppIcon` / `AppPath` / `AppImage` controls. Each
  catalog entry declares its RTL policy; directional chrome icons mirror in RTL and all
  category, brand and control glyphs stay unmirrored.
- The category editor's menu label is **Edit** instead of **Rename**, consistently in
  every language.

### Fixed

- Right-to-left channel drops no longer apply the framework mirror twice; the real
  persisted order matches the previewed slot in RTL.
- `AppIcon` no longer renders blank after the icon refactor: it reuses the Fluent
  `PathIcon` template through `StyleKeyOverride`, restoring the drag grip, Open, filter,
  sort, sidebar, Settings/About and menu glyphs.
- The clear-search button uses a closed, filled X that stays visible and high-contrast in
  the default, hover, pressed, focus and disabled states.
- A missing icon key fails in Debug and tests and paints a visible fallback in Release
  instead of shipping an empty slot.
- Disabled primary buttons keep readable text and glyph contrast in both themes.
- The list scrollbar clears the row frames.

### Packaging

- Self-contained Release archives for `win-x64`, `linux-x64`, `osx-x64` and
  `osx-arm64`, produced by `scripts/publish.ps1`, with `SHA256SUMS`. Every archive now
  includes `LICENSE` alongside `README.md` and `THIRD-PARTY-NOTICES.txt`.
- `TubeNest-0.2.0-win-x64-setup.exe`, the optional Inno Setup installer, produced by
  `scripts/build-installer.ps1` from the `win-x64` publish folder. The version comes from
  `Directory.Build.props`, and `SHA256SUMS` includes the installer.
- The Windows smoke test launches the published executable with an isolated temporary data
  folder and confirms the version line, process liveness, icon and packaged notices.
- The installer was tested silently end to end: install into a temporary folder, isolated
  runtime smoke test, install over the previous version, silent uninstall, and a check that
  the real `%APPDATA%\TubeNest` profile was untouched.
- Linux and macOS remain build-only and are not claimed as tested.

### Verification

- Debug build: 0 warnings, 0 errors. Debug tests: **1,501 passed**, 0 failed, 0 skipped.
- Release build: 0 warnings, 0 errors. Release tests: **1,494 passed**, 0 failed, 0 skipped.
  The 7-test difference is the Debug-only seed suite.
- No vulnerable NuGet packages. Outdated packages remain intentionally pinned; see
  `docs/QA.md`.
- The localization, icon rendering, accessibility, contrast and large-library performance
  audits all pass in this version.

## [0.1.0] - 2026-12-03

The initial baseline prepared for release. It was never tagged or published.

### Added

- C# / Avalonia / MVVM desktop application with a single composition root.
- Local JSON persistence with schema versions, atomic writes, ordered autosave, corruption
  recovery and a separate `secrets.json` for the optional API key.
- Channel library with manual add/edit/delete, avatar cache, favorites, notes, categories,
  duplicate detection and optional YouTube Data API v3 metadata lookup and refresh.
- 35 built-in categories with stable IDs, icons and a 66-icon picker; custom categories
  with optional per-language translations, icon and colour; drag reordering and a live
  category filter.
- Grid and list views over one shared collection, instant search, favorites/category
  filters, personalized and read-only sorts, multi-selection and keyboard operation.
- Drag-and-drop channel reordering with a fixed-geometry ghost slot, auto-scroll, reduced
  motion support and group moves to sidebar categories.
- Light, dark and system themes with eight accent presets and a custom accent colour,
  readable on-accent text and a themed client-area title bar on Windows.
- English and French interface with instant switching. Arabic and the L2/L3 catalogs are
  grouped under 0.2.0.
- ZIP library export and import with validation, merge/replace, duplicate handling,
  automatic backups and a detailed report.
- Keyboard shortcuts, accessible names, live regions, WCAG AA contrast checks and
  non-colour state cues.
- Publish profiles, packaging scripts, a Windows smoke test, a third-party notices
  generator and a draft-release GitHub Actions workflow.
