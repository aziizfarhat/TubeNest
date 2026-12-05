# TubeNest — Permanent Working Rules

These rules are permanent for this repository. Read them at the start of every session.
They are intentionally short and binding; details live in `DEVELOPMENT.md`.

## Project facts

- Name: **TubeNest** — "Your Personal YouTube Channel Library"
- Version: `0.2.0`
- License: **PolyForm Noncommercial 1.0.0**. Free for noncommercial use; commercial use is
  not permitted. `LICENSE` at the repository root is the only authoritative text, and every
  copy must keep its `Required Notice:` line.
- Stack: C# / Avalonia UI (XAML) / MVVM
- Persistence: JSON files only (`System.Text.Json`). No SQLite, no Entity Framework, no remote DB.
- Targets: `win-x64`, `linux-x64`, `osx-x64`, `osx-arm64`
- Languages: twelve catalogs — `en` (default), `fr`, `ar`, `it`, `de`, `es`, `pt-BR`, `ru`, `uk`, `ja`, `zh-CN`, `ko`
- TubeNest organizes YouTube channels by topic. It is **not** a player, downloader,
  subscription manager or social network. It must stay useful fully offline and without an API key.

## Working rules

1. Inspect the current directory before writing. Never overwrite existing work without inspecting it.
2. Check the installed .NET SDK and tools before changing build configuration.
3. Verify Avalonia/.NET versions are currently maintained; pin package versions explicitly.
4. Commit after each validated phase.
5. Keep `AGENTS.md` (these rules) and `DEVELOPMENT.md` (status) up to date.
6. Work incrementally — one phase at a time. Do not generate the whole app at once.
7. After each phase: build, run tests, fix errors, update `DEVELOPMENT.md`, summarize done/remaining.
8. Do not proceed past blocking errors.

## Hard constraints

- **No fake functionality.** No buttons that do nothing, no simulated API success.
- **No hardcoded API keys or secrets.** No unnecessary dependencies or architecture complexity.
- **No blocking network/file operations on the UI thread.** Everything async.
- **No Windows-only APIs and no hardcoded platform paths** in shared code. Use cross-platform
  .NET APIs for paths, files, processes and browser launching.
- **Do not rewrite working code without good reason.**
- **Do not claim a platform is supported just because it compiles.** Untested platforms are
  documented as *unverified*.
- **All UI strings come from localization resources. All colors come from theme resources.**
  No hardcoded strings or colors in XAML or C# — from the very first screen.

## Architecture rules

- C#, Avalonia, MVVM, `async`/`await`, `HttpClient`, `ObservableCollection`.
- Dependency injection via a clear composition root (`Microsoft.Extensions.DependencyInjection`).
- `CommunityToolkit.Mvvm` is allowed where it simplifies things (observable properties, commands).
- Strict separation: **UI** (`Views`) / **logic** (`ViewModels`, `Services`) / **persistence** (`Persistence`, `Services`, `Infrastructure`).
- Services are single-responsibility and independently testable.
- All services that touch disk or network are async and cancellation-aware.

## Threading rules

- Every `await` continuation that touches an `ObservableCollection`, a view model or any Avalonia
  object must resume through `IUiDispatcher`. Use `ConfigureAwait(false)` only where the
  continuation touches no UI-bound state.
- Long file and network work runs off the UI thread; only the final state update is marshalled
  back. A background task must never mutate `ChannelLibrary`, `CategoryCatalog` or a view model
  directly.
- `UiThreadDiagnostics` is the test guard: tests can install a UI-thread probe and the observable
  models throw on an off-thread mutation. Production keeps the guard disabled.
- New async code that updates observable state must be covered by a flow test run with the guard
  enabled (or by a dedicated `UiThreadDiagnosticsTests` case).

## Data rules

- JSON files only: `channels.json`, `categories.json`, `settings.json`, plus `secrets.json`.
- Stored in the OS application-data directory via cross-platform APIs.
- Every persisted file carries a `schemaVersion` for future migrations.
- Writes are serialized, written to a temp file, then atomically replaced. Corrupted JSON must be
  recovered gracefully with a backup preserved.
- API-provided metadata and user-owned fields are stored **separately**. An explicit metadata
  refresh may replace the name, description, handle and channel ID only after the user confirms a
  dialog listing each change; notes, category, favorite, order, URL and a user-chosen avatar are
  never touched.
- `ChannelId` is the primary key when available; otherwise a normalized URL.
- Categories are referenced by stable `Id` only. Built-in category IDs never change.
- `Uncategorized` is virtual (`CategoryId = null`): not stored, not deletable, not reorderable.
- `secrets.json` (API key) is never committed, never exported, never included in backups.
- Debug builds use a separate `TubeNest-Dev` data folder. Development sample data is loaded in
  memory only and is never written at startup.

## Testing rules

- Automated tests (xUnit) from Phase 1 onward.
- Tests must never require a real API key or Internet access; mock the YouTube API.
- Persistence tests use temporary directories only and never write to the real profile.
- Shared UI primitives (icon/button controls, control themes, data templates) are verified through
  their **realized controls**: show the actual window or dialog, then assert non-empty bounds,
  non-null geometry/image, and a visible, non-transparent fill or stroke with contrast against the
  background actually painted behind it. Property-only or flag-only tests are not sufficient — a
  missing style key or template can render a control completely blank while every property is set.
- A non-empty icon key that is absent from the catalog must fail in Debug/test builds and paint a
  visible fallback in Release; never allow a typo to ship as an empty icon slot.

## Excluded features (never implement)

Forgotten-channel reminders, notifications, last-visited timestamps, viewing history,
background monitoring, system tray icon, mandatory Google login, mandatory Internet connection.
