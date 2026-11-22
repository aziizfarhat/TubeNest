# Development status — TubeNest

Last updated: 2026-11-22 · Version: 0.1.0 · **Current phase: 1 complete, awaiting Phase 2 approval**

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
dotnet test  TubeNest.sln                    ->  31 passed, 0 failed, 0 skipped
```

Verified manually on Windows 10/11 (win-x64): the app launches, renders light and dark themes,
and switches between English and French at runtime.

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
- [x] App shell: sidebar branding + settings card with working language and theme selectors
- [x] Test project with unit tests and headless Avalonia UI tests
- [x] Documentation: README, ARCHITECTURE, AGENTS, this file

## Phase 2 — Main interface (PENDING)

Not started. Planned: sidebar navigation (All Channels, Favorites, categories with counts),
top toolbar (search, add channel, grid/list switch, sort), content area with empty states,
channel card and compact row designs, basic dialogs and context menus.

## Known issues and limitations

| Item | Notes |
|---|---|
| Settings are not persisted | Language/theme reset to defaults on restart. Deliberate: JSON persistence is Phase 3. |
| Native window title bar stays light in dark theme | Windows draws the title bar itself. Will be addressed during theme polish (Phase 7) without Windows-only APIs in shared code. |
| Linux and macOS untested | Documented as *unverified*. No publish profiles yet (Phase 10). |
| No channel data | Models and storage arrive in Phases 3–5. |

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

## Next steps

1. Wait for approval to start Phase 2.
2. Phase 2: build the real shell (sidebar, toolbar, content area, views) using only localized
   strings and theme tokens.
3. Phase 3: models and JSON persistence, replacing the in-memory defaults.
