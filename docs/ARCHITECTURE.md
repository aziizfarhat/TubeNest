# Architecture

TubeNest is a C# / Avalonia desktop application built with MVVM. The code is split into
UI (`Views`), logic (`ViewModels`, `Services`) and persistence (`Persistence`, `Infrastructure`).

```
Program.cs ──> App.axaml.cs ──> CompositionRoot.Build()
                                     │
                                     ├── ILocalizationService  (embedded JSON catalogs)
                                     ├── IThemeService         (IThemeApplier -> Avalonia)
                                     ├── CategoryCatalog       (built-in + custom categories)
                                     ├── CategoryManager       (create/edit/delete/reorder)
                                     ├── ISettingsService      (settings.json, autosave)
                                     ├── ChannelLibrary        (channels.json, load-or-seed)
                                     ├── ChannelManager        (add/edit/delete/favorite/category)
                                     ├── AvatarCache           (avatars/, validated copies)
                                     ├── IAvatarImageProvider  (decoded avatars for the UI)
                                     ├── ISecretsStore         (secrets.json, reserved)
                                     ├── SettingsViewModel     (language + appearance)
                                     └── MainWindow + MainWindowViewModel
```

## Layers

| Folder | Responsibility |
|---|---|
| `Views` | XAML only. No business logic, no literals for text or color. |
| `ViewModels` | Presentation state and commands. No Avalonia controls. |
| `Services` | Single-responsibility logic. Async and cancellation-aware when doing I/O. |
| `Persistence` | JSON documents, file stores, autosave services and path resolution. |
| `Infrastructure` | Composition root, application metadata, cross-cutting helpers. |
| `Resources` | Languages (embedded JSON) and theme tokens/styles. |
| `Helpers` | XAML markup extensions and converters. |

## Dependency injection

`Infrastructure/CompositionRoot.cs` is the only place where concrete services are constructed.
It builds a `ServiceProvider` with `ValidateOnBuild` and `ValidateScopes` enabled, so a missing
registration fails at startup rather than at first use.

Views are resolved from the container (`MainWindow` is registered as a singleton and receives
its view model through its constructor).

### The one static access point

XAML markup extensions are instantiated by the XAML parser and cannot take constructor
parameters. `LocalizationHost` therefore holds a single reference to the localization service,
published once by the composition root. This is a deliberate, contained exception to dependency
injection — not a general service locator. Nothing else in the application reads from it.

## Localization

- Catalogs live in `Resources/Languages/<code>.json` and are embedded as resources.
  `LanguageCatalogProvider` discovers them by name, so adding a language is a file drop.
- Resolution order: current language → English → the key itself (visible, never a crash).
- Every key resolves to a `LocalizedString` (an `ObservableObject` with a `Value` property).
  The `{loc:Tr Key}` markup extension returns a one-way binding to that `Value`.
  Switching language updates all entries in place, so the UI refreshes without rebuilding views.
- A test enforces key parity between catalogs, so a partially translated language cannot ship.

```xml
<TextBlock Text="{loc:Tr Nav.AllChannels}" />
```

Non-UI text (language names, user data) is never translated.

## Theming

- `Resources/Themes/Tokens.axaml` defines semantic color tokens in `Light` and `Dark` theme
  dictionaries (`TextPrimaryBrush`, `SurfaceBrush`, `AccentBrush`, `BorderSubtleBrush`, …),
  plus theme-independent metrics (`RadiusSm`, `RadiusMd`, `RadiusLg`).
- `Resources/Themes/WindowChrome.axaml` holds the reusable caption-button and window-decoration
  themes. Every window gets the themed client-area title bar from the global `Window` style; modals
  use the dialog variant, which keeps only the close button.
- `Resources/Themes/Styles.axaml` defines typography classes (`.display`, `.h1`, `.h2`, `.body`,
  `.caption`, `.eyebrow`) and surface styles (`.card`, `.divider`, `.formPanel`, `.dragGrip`).
- Views use `{DynamicResource ...}` exclusively. **No color literal appears outside
  `Tokens.axaml`**, except the two data catalogs (`AccentPresets.cs` and `CategoryColors.cs`),
  which publish their values through the token layer. A test enforces this.
- `ThemeService` maps the user choice (`System`, `Light`, `Dark`) to an Avalonia
  `ThemeVariant` and applies it through `IThemeApplier`, which keeps the service unit-testable.
- `AccentService` + `AvaloniaAccentApplier` write the accent tokens (`AccentBrush`,
  `AccentHoverBrush`, `AccentPressedBrush`, `AccentSubtleBrush`, `OnAccentBrush` and their color
  counterparts) directly onto `Application.Resources`, winning over the merged theme dictionaries.
  The applier re-derives them on `ActualThemeVariantChanged`, so the accent survives light/dark
  switches and follows the OS live in System mode. `AccentPalette` moves the base color for hover
  and pressed states and picks `OnAccent` by WCAG contrast, not by a fixed white.
- `IWindowChrome` is the only seam for window chrome. `WindowsWindowChrome` extends the client area
  so Avalonia draws the shared title bar while Win32 keeps the frame, resize borders, Snap Layouts
  and the system menu; it also updates the DWM immersive dark-mode attribute as a frame fallback,
  behind an OS and handle guard. Elsewhere `NullWindowChrome` keeps the native decorations. A single
  attached behaviour in the global style wires it into every window, and no platform P/Invoke is
  reachable from shared view code.

Accent presets live in `AccentPresets.cs`; their names are localization keys, and the values are
the only color literals outside `Tokens.axaml` (the category palette in `CategoryColors.cs` is the
other data catalog).

## Channel library (Phase 3)

- `ChannelLibrary` is an `ObservableCollection<Channel>`; `Replace` raises a single reset event,
  so bulk loads do not produce N notifications. Its content comes from `channels.json` at
  startup; the observable surface stays the same for the view models.
- `ChannelLibraryFactory` applies one order: stored channels, then (Debug builds only) the
  sample library when no file exists, then an empty library. An existing empty file is respected;
  a recovered or failed load never falls back to sample data.
- `MainWindowViewModel` projects the library into **one** `ChannelViewModel` per channel. Both
  the grid and the list bind to the same `VisibleChannels` collection, so selection and filtering
  cannot diverge between presentations. View mode only toggles which presentation is visible.
- Channels reference categories by stable ID. `CategoryCatalog` resolves an ID to a `Category`,
  and the displayed name is chosen at display time from the active language. Uncategorized is a
  navigation filter (`null` ID), not a persisted category.
- Actions whose logic belongs to a later phase (search, sorting, metadata refresh) are rendered
  disabled with a localized tooltip. The shell never ships a button that silently does nothing.
  Manual channel actions became active in Phase 5a.
- `DevSeedData` (16 fictional channels) is compiled only under `#if DEBUG`. The shell tracks
  that state through `MainWindowViewModel.IsDevelopmentSeed`; release builds start with an
  empty library.

## Categories (Phase 4)

- **One catalog, two kinds of categories.** `CategoryCatalog` holds built-in and custom categories
  in one display order. Built-in IDs (`gaming`, `science`, …) are stable application data; custom
  IDs are `custom-<guid>` and never change on rename. Only custom categories are persisted.
- **`categories.json`.** Stores `categoryOrder` (every ID, so custom entries can interleave with
  built-ins) and the custom categories (base name, optional translations, icon key, `#RRGGBB`
  color). Built-in names come from the language catalogs at display time.
- **Startup merge and repair.** `CategoryStore` backs up unreadable or newer-schema files.
  `CategoryCatalogFactory` merges the stored order with the built-in set, drops unknown/duplicate
  order IDs and unusable custom entries, inserts built-ins that a newer version added right after
  the last built-in already present, and appends unmentioned customs. It reports that a repair
  happened so the original file is preserved. `CategoryConsistency` resets channel references to
  missing categories to Uncategorized (with a backup).
- **Validation.** `CategoryValidator` normalizes and checks drafts: mandatory, trimmed, unique
  base name and translations, compared case- and accent-insensitively through
  `ChannelSearch.Normalize`; ≤ 60 characters for names and translations; known icon key;
  `#RRGGBB` color. A name that already
  belonged to the category being edited is grandfathered, so a custom that predates a same-named
  built-in stays editable. Translation fallback is current language → base name.
- **Editing and deletion.** `CategoryManager` owns create/update/delete/reorder and an ordered
  save queue. Deleting a category asks where its channels go and reassigns them; channels are
  never deleted. Built-in categories expose no edit/delete command.
- **Sidebar.** `MainWindowViewModel` rebuilds the category items when the catalog changes, keeping
  the current selection where possible. The category list scrolls inside the sidebar while the
  Settings/About footer stays pinned. Drag-and-drop uses a private data format with the stable
  ID, a movement threshold and a visible drop indicator; All Channels, Favorites and Uncategorized
  are not reorderable.

## Channels (Phase 5a)

- **Pure URL parsing.** `YouTubeUrlParser` accepts channel addresses only: `youtube.com/@handle`,
  `/channel/UC…`, `/user/…` and `/c/…`, with or without a scheme, on `youtube.com`, `www.`, `m.`
  and `music.` hosts. It strips queries, fragments and known channel tabs, rejects video, Shorts,
  live, embed, `youtu.be` and playlist links with a specific error, and refuses unsafe schemes,
  credentials and non-YouTube hosts. `TryCreateLaunchUri` re-validates a stored URL before it is
  ever handed to the browser, so a tampered file cannot launch an arbitrary URI.
- **Canonical value, normalized identity.** The accepted URL is stored canonically for display and
  opening; duplicate detection compares `ChannelId` first and the normalized URL second. Editing a
  channel to the same URL never reports a duplicate of itself.
- **Manual values and API metadata are separate.** `Channel.Name`, `Description` and `CustomNotes`
  are user values; `Channel.Metadata` is API data. `ChannelManager.UpdateAsync` never writes
  metadata, and when the URL identity changes it clears the metadata that described the previous
  channel. `Channel.DisplayName` falls back user name → metadata name → handle → URL.
- **One mutation path.** `ChannelManager` validates the draft, checks duplicates and categories,
  imports an optional avatar, mutates the library and queues the save. Create and delete await the
  write; favorite and category changes queue a snapshot. A failed write returns
  `ChannelValidationError.SaveFailed`, keeps the change in memory for the retry banner and leaves
  the previous avatar on disk. Every other failure also returns a typed `ChannelValidationError`
  mapped to a localized message by the dialog.
- **Avatars are untrusted input.** `AvatarCache` validates magic bytes (PNG, JPEG, GIF, BMP, WebP),
  enforces a 5 MB limit, copies to `avatars/<32-hex-guid>.<detected-ext>` and stores the path
  relative to the data folder. `Resolve` and `Delete` reject rooted, nested, traversal and
  non-avatar paths. `AvaloniaAvatarImageProvider` decodes and caches bitmaps for display.
- **Samples are read-only.** `Channel.IsSample` is `[JsonIgnore]`; `ChannelDocument.From` filters
  samples out of every write, and the manager rejects mutations with `SampleLocked`. Samples are
  ignored by duplicate detection.
- **View boundary.** `ChannelViewModel` commands call `IChannelInteraction`. `MainWindowViewModel`
  raises `Add/Open/Copy/Edit/ChangeCategory/DeleteChannelRequested`, and `MainWindow` owns the
  dialogs, `TopLevel.Launcher`, the clipboard and the file picker. View models stay free of
  Avalonia controls and platform APIs.

## Persistence

- **Files.** `settings.json`, `channels.json`, `categories.json` and `secrets.json` live in the
  per-user data folder resolved by `AppDataPaths` (Release: `TubeNest`; Debug: `TubeNest-Dev`).
  User-chosen avatars are copied into `avatars/` in the same folder; `channels.json` stores only
  the relative path.
- **Schema.** Every document has a `schemaVersion`. Channels are at version 2 (version 1 had no
  guaranteed unique global rank); settings, categories and secrets are at version 1, and version 0
  is treated as 1 because there are no migrations yet. A newer version is copied to a `.bak` file
  and never interpreted as current data.
- **Safe writes.** `JsonFileStore<T>` serializes to a temporary file in the target folder, flushes
  the stream with `Flush(flushToDisk: true)`, then replaces the target with
  `File.Move(..., overwrite: true)`. `LibraryArchiveExporter` does the same for its ZIP before the
  move. A per-path semaphore serializes writes from any store instance in the process. Files are
  UTF-8 without a BOM, with readable non-ASCII text.
- **Load health.** Every store exposes `LastLoadStatus`: `Missing` (fresh profile), `Loaded`,
  `Recovered` (a file existed but was repaired or reset), or `Failed` (the file exists but could
  not be read at all). Reads retry a transient I/O failure three times with a short delay. On an
  unrecoverable read the original file is copied beside itself, best effort, and is never
  overwritten by defaults or sample data.
- **Recovery.** Unreadable or empty files are copied to `<name>.<reason>-<timestamp>-<guid>.bak`
  before falling back. Settings are sanitized per field; channel entries are repaired individually
  (blank or duplicate IDs, whitespace, missing URLs that can be rebuilt). One broken entry never
  discards a valid library.
- **Blocking startup recovery.** If `channels.json` or `categories.json` is `Failed`, the
  composition root records it in `StartupLoadReport`, does not activate channel persistence and
  the application shows `StorageRecoveryWindow` instead of the shell. Retry rebuilds the
  composition root and only opens the main window after both loads succeed; Open data folder and
  Quit are the other actions. Nothing is written before a successful retry.
- **Non-blocking load notices.** A failed or recovered settings or credentials file uses safe
  defaults in memory, refuses to overwrite the original file, and shows a localized notice. A
  recovered channels or categories file also shows a notice, but the shell stays usable.
- **Shared save queue.** `SerializedSaveQueue<T>` runs writes one at a time in order, records the
  last failure, exposes `HasUnsavedChanges`, raises a state event and supports a shutdown flush.
  Channel, category and settings services all use it. A save failure never throws into the UI
  thread; the shell shows a persistent "Changes are not saved" banner with Retry, and closing the
  window offers Retry or Quit anyway.
- **Snapshots.** Each channel save captures a deep `ChannelDocument` copy on the UI thread before
  it is queued, so a later edit cannot change what an earlier write stores. Category writes build
  their document the same way.
- **Activation.** The composition root loads settings, applies language and theme, then activates
  channel persistence. This ordering is what guarantees that merely opening the app never
  rewrites the library (in particular, never writes the Debug sample data). A blocked load skips
  activation entirely.
- **Secrets.** `secrets.json` is separate by design so the YouTube API key can never leak into
  exported preferences. The YouTube service reads it lazily for each request; the key is never
  logged or copied into settings.
- **Fire-and-forget.** `FireAndForget.Run` observes background work started from a synchronous UI
  path, logs an unexpected exception with `AppLog` (never the library, settings or secrets) and
  raises a localized error notification instead of leaving an unobserved task.

## Testing strategy

- Pure unit tests for services and view models (no Avalonia required).
- Headless Avalonia tests (`[AvaloniaFact]`) boot the real `App` and instantiate the real
  `MainWindow`, asserting that localized text updates in the live visual tree, that theme
  variants resolve their brushes, and that dialogs and context menus are bound to their view
  models.
- Test parallelization is disabled because Avalonia's headless host and the localization host
  are process-wide.
- Tests never require the network or an API key.
- Persistence tests create a unique temporary directory and delete it afterwards; they never
  touch the real user profile.

## Data

JSON files in the OS application-data directory, each with a `schemaVersion`: `settings.json`,
`channels.json`, `categories.json`, `secrets.json` (separate, reserved for the API key) and the
`avatars/` folder for local copies. Writes are
serialized, written to a temporary file and atomically replaced; corrupted files are backed up
before recovery. API-provided metadata and user overrides are stored separately so refreshes never
destroy manual edits. `secrets.json` is excluded from exports and backups.

Debug builds use a separate `TubeNest-Dev` folder. The development sample library is loaded in
memory only and is never written at startup, so it cannot reach a real user profile.
