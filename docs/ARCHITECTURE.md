# Architecture

TubeNest is a C# / Avalonia desktop application built with MVVM. The code is split into
UI (`Views`), logic (`ViewModels`, `Services`) and persistence (`Services`, `Infrastructure`,
added in later phases).

```
Program.cs ──> App.axaml.cs ──> CompositionRoot.Build()
                                     │
                                     ├── ILocalizationService  (embedded JSON catalogs)
                                     ├── IThemeService         (IThemeApplier -> Avalonia)
                                     ├── CategoryCatalog       (18 built-in categories)
                                     ├── ChannelLibrary        (in-memory until Phase 3)
                                     ├── SettingsViewModel     (language + appearance)
                                     └── MainWindow + MainWindowViewModel
```

## Layers

| Folder | Responsibility |
|---|---|
| `Views` | XAML only. No business logic, no literals for text or color. |
| `ViewModels` | Presentation state and commands. No Avalonia controls. |
| `Services` | Single-responsibility logic. Async and cancellation-aware when doing I/O. |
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
- `Resources/Themes/Styles.axaml` defines typography classes (`.display`, `.h1`, `.h2`, `.body`,
  `.caption`, `.eyebrow`) and surface styles (`.card`, `.divider`).
- Views use `{DynamicResource ...}` exclusively. **No color literal appears outside
  `Tokens.axaml`.**
- `ThemeService` maps the user choice (`System`, `Light`, `Dark`) to an Avalonia
  `ThemeVariant` and applies it through `IThemeApplier`, which keeps the service unit-testable.

Accent customization (presets and a custom color) arrives in Phase 7 and will write into the
same token layer.

## Channel library (Phase 2)

- `ChannelLibrary` is an `ObservableCollection<Channel>`; `Replace` raises a single reset event,
  so bulk loads do not produce N notifications. Phase 3 swaps its backing store for a JSON file
  without changing the view-model surface.
- `MainWindowViewModel` projects the library into **one** `ChannelViewModel` per channel. Both
  the grid and the list bind to the same `VisibleChannels` collection, so selection and filtering
  cannot diverge between presentations. View mode only toggles which presentation is visible.
- Channels reference categories by stable ID. `CategoryCatalog` resolves an ID to a `Category`,
  and the displayed name is chosen at display time from the active language. Uncategorized is a
  navigation filter (`null` ID), not a persisted category.
- Actions whose logic belongs to a later phase (search, add, sort, category management, channel
  actions) are rendered disabled with a localized tooltip. The shell never ships a button that
  silently does nothing.
- `DevSeedData` (16 fictional channels) is compiled only under `#if DEBUG`. A "Sample data"
  badge tells the user when it is active; release builds start with an empty library.

## Testing strategy

- Pure unit tests for services and view models (no Avalonia required).
- Headless Avalonia tests (`[AvaloniaFact]`) boot the real `App` and instantiate the real
  `MainWindow`, asserting that localized text updates in the live visual tree and that theme
  variants resolve their brushes.
- Test parallelization is disabled because Avalonia's headless host and the localization host
  are process-wide.
- Tests never require the network or an API key.

## Data (planned)

JSON files (`channels.json`, `categories.json`, `settings.json`, plus `secrets.json`) in the OS
application-data directory, each with a `schemaVersion`. Writes will be serialized, written to a
temporary file and atomically replaced, with corrupted files backed up and recovered.
API-provided metadata and user overrides are stored separately so refreshes never destroy
manual edits. `secrets.json` is excluded from exports and backups.
