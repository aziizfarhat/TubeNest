# TubeNest

<p align="center">
  <img src="src/TubeNest/Assets/logo_name.png" alt="TubeNest" width="220">
</p>

**Your Personal YouTube Channel Library** — version **0.2.1** · [Changelog](CHANGELOG.md) ·
[PolyForm Noncommercial 1.0.0](LICENSE)

**License:** public source code, free for noncommercial use. Commercial use is not permitted.
`LICENSE` is the only authoritative text; see the [plain-language summary](#license).

[![CI](https://github.com/aziizfarhat/TubeNest/actions/workflows/ci.yml/badge.svg)](https://github.com/aziizfarhat/TubeNest/actions/workflows/ci.yml)

TubeNest is a cross-platform desktop application for organising YouTube channels by topic. It is
a personal library, not a player: add channels, group them into categories, search them, and keep
everything on your own machine.

- Works **offline** — the library is local JSON data.
- **No account required** — no Google login, no OAuth.
- **API key optional** — paste a channel URL and add it manually at any time; add a YouTube Data
  API key to look up metadata and avatars.
- **Twelve languages** — English, French, Arabic, Italian, German, Spanish, Brazilian Portuguese,
  Russian, Ukrainian, Japanese, Simplified Chinese and Korean. Switch instantly, no restart.
  Arabic mirrors the whole interface right to left.
- **Light, dark or system theme** — with a custom accent color that keeps text readable.
- **Portable data** — export and import the whole library as a ZIP, including cached avatars.

![TubeNest main interface, light theme, grid view](docs/screenshots/shell-light-en.png)

![TubeNest main interface, dark theme, grid view](docs/screenshots/shell-dark-en.png)

> The screenshots show the Phase 8 interface. The sidebar brand now shows the version under the
> "TubeNest" title and the logo remains the window and executable icon. The headless test host
> cannot capture a real desktop window, so the screenshots were not regenerated for 0.2.1;
> refresh them manually if you publish the project.

## What it is — and what it is not

TubeNest is a **catalog**. You decide which channels belong in it and how they are grouped.

It is deliberately **not** a YouTube player, downloader, subscription manager, feed reader,
notification centre or social network. It does not monitor channels in the background, does not
track what you watched, and does not require an Internet connection to open your library.

## Features

### Channels

- Add a channel manually from a YouTube URL — always available, with or without an API key.
- Optional automatic lookup of channel ID, name, handle, description, canonical URL and avatar
  through the YouTube Data API v3.
- Supported URL forms: `youtube.com/@handle`, `/channel/UC…`, `/user/…`, `/c/…`, plus Unicode and
  percent-encoded handles (including Arabic names). Video and `youtu.be` links are rejected with
  a clear message instead of being treated as channels.
- Edit name, URL, handle, category, description, notes and a local avatar at any time.
- Open the channel in the default browser, copy its URL, change its category, toggle a favorite,
  refresh metadata, or delete it with confirmation.
- Duplicate detection by channel ID first, then by normalized URL.
- Right-to-left rendering for Arabic and Hebrew names, handles and descriptions.
- Local avatar cache with validation, a 5 MB limit, lazy decoding and automatic cleanup.

### Categories

- **35 built-in categories** with stable IDs, names in all twelve languages, icons and colors.
- Custom categories with a mandatory base name, optional per-language translations, an icon and a
  color. A missing translation falls back to the base name.
- Create, edit and delete custom categories. Deleting a category reassigns its channels instead
  of deleting them.
- Reorder categories by drag and drop; the order is restored across restarts.
- A shared category sort menu (Personalized, Name A–Z, Name Z–A) in the sidebar and pickers.
- 66 embedded vector icons, all labelled in every shipped language.

### Search, filters, sorting and selection

- Instant, case- and accent-insensitive search over name, handle, description and notes.
- Filters: All Channels, Favorites, every category, Uncategorized, plus a live sidebar category
  filter.
- Sorting: Personalized order, Name A–Z, Name Z–A, Newest first, Oldest first.
- One personalized rank per channel, preserved when switching to a temporary sort and back.
- Grid and list views share the same data, filters, search and selection.
- Single click selects; Ctrl+click toggles; Shift+click selects a range; Ctrl+A selects all;
  Ctrl+Space toggles; Shift+arrows extend; group drag and group Move up / Move down.
- Channel drag and drop in both views: reorder within the personalized sort, or drop on a
  sidebar category to move one channel or a whole selection. A dashed ghost slot previews the
  exact insertion point and the view auto-scrolls near the edges.

### Themes, languages and accessibility

- Light, dark and system themes, applied instantly.
- Eight accent presets plus a custom `#RRGGBB` accent, with automatic readable text contrast.
- Twelve languages, switchable at runtime. The interface mirrors to right-to-left as soon as
  Arabic is selected, including dialogs, menus, the sidebar, the channel grid, drag-and-drop and
  keyboard Left/Right. All UI text lives in embedded JSON catalogs.

  | Language | Code | Direction | Catalog status |
  |---|---|---|---|
  | English | `en` | LTR | Source language |
  | French | `fr` | LTR | Shipped before the L2 pass |
  | Arabic | `ar` | RTL | Shipped before the L2 pass |
  | Italian (`Italiano`) | `it` | LTR | Machine-assisted — awaiting native review |
  | German (`Deutsch`) | `de` | LTR | Machine-assisted — awaiting native review |
  | Spanish (`Español`) | `es` | LTR | Machine-assisted — awaiting native review |
  | Portuguese — Brazil (`Português (Brasil)`) | `pt-BR` | LTR | Machine-assisted — awaiting native review |
  | Russian (`Русский`) | `ru` | LTR | Machine-assisted — awaiting native review |
  | Ukrainian (`Українська`) | `uk` | LTR | Machine-assisted — awaiting native review |
  | Japanese (`日本語`) | `ja` | LTR | Machine-assisted — awaiting native review |
  | Chinese — Simplified (`中文（简体）`) | `zh-CN` | LTR | Machine-assisted — awaiting native review |
  | Korean (`한국어`) | `ko` | LTR | Machine-assisted — awaiting native review |

  The nine non-English catalogs added in passes L2 and L3 were produced with machine assistance
  and have not been reviewed by a native speaker. Traditional Chinese is deliberately not mapped
  to the Simplified catalog: `zh-TW`, `zh-HK`, `zh-MO` and `zh-Hant` keep English until a
  real Traditional Chinese catalog exists, because the two scripts do not share wording
  conventions. `scripts/export-translation-review.ps1` writes a per-language CSV under the
  git-ignored `artifacts/i18n-review/` folder so a reviewer can correct them; see
  `scripts/README.md` for the round-trip.

- Adding a language is one JSON catalog, one entry in `LanguageRegistry` (code, native
  name, direction, CLDR plural rule and optional font fallback), and the 35 built-in category
  names in `BuiltInCategories.cs`. The category names are domain data rather than UI strings, so
  they are the one extra place a new language must touch; `BuiltInCategoriesTests` fails until
  every built-in has a name in the new language. Region-qualified codes resolve through the
  registry: `es-MX` uses `es`, `pt` and `pt-PT` use the `pt-BR` catalog, `ar-EG`
  inherits Arabic, `zh`, `zh-CN`, `zh-SG` and `zh-Hans` use the Simplified catalog,
  `ja-JP` uses Japanese and `ko-KR` uses Korean.
- CLDR plural categories (`zero`, `one`, `two`, `few`, `many`, `other`) are resolved per
  language rather than hardcoded per string. Japanese, Simplified Chinese and Korean only select
  `other`, so their catalogs define that single form per counted key. Missing variants fall
  back to the active language's `other`, then to English.
- Search is script-aware: Latin diacritics are removed for Latin text, Arabic harakat (tashkeel)
  are stripped, and Japanese voiced/semi-voiced marks, Hangul and Cyrillic `й`/`ё`/`ї` are
  preserved. Full-width ASCII letters, digits, punctuation and the ideographic space fold to
  their plain forms for channel search, category search, the pickers and URL fallback, while
  half-width katakana, kana, Han and Hangul keep their identity; Simplified and Traditional
  characters are never folded into each other.
- A–Z sorting uses the active catalog's culture. Kana and Hangul have stable orders; kanji are
  not sorted by Japanese reading, and Han pinyin order depends on the host ICU data, which the
  tests document instead of asserting.
- CJK fallback is applied live with the current UI font first: Yu Gothic UI / Meiryo UI /
  Noto Sans CJK JP for Japanese, Microsoft YaHei UI / Noto Sans CJK SC / PingFang SC for
  Simplified Chinese, and Malgun Gothic / Noto Sans CJK KR / Apple SD Gothic Neo for Korean.
  Windows and macOS ship these families; Linux needs the Noto CJK packages. No font is bundled.
- IME composition is never treated as committed text: channel and category search, the add/edit
  fields, the API key field and the category picker do not filter, commit or clear while a
  composition string is active.
- Keyboard-only operation for the shell, dialogs, menus and reordering.
- Screen-reader names for icon-only controls, cards, rows and navigation entries; live regions
  for notifications and validation errors.
- WCAG AA contrast checks and non-color state cues (selection, favorites, errors).
- Themed client-area title bars with the native Windows frame, resize borders and Snap Layouts
  kept intact.

### Data, backup and privacy

- Local JSON persistence with a schema version, atomic writes and corruption recovery.
- Autosave on every change; pending writes are flushed on shutdown.
- A bounded rotating log (`tubenest.log`, 512 KiB, three older files) with secrets redacted.
- Cross-platform single-instance guard: a second launch shows a localized notice.
- ZIP export of the whole library (channels, categories, appearance settings, avatars and a
  manifest) and import with preview, validation, merge or replace, duplicate handling, an
  automatic backup and a report.
- No telemetry. The optional API key lives only in `secrets.json` and is never exported,
  backed up or logged.

## Platforms

| Platform | Runtime | Packaging | Status |
|---|---|---|---|
| Windows 10/11 x64 | Verified manually on Windows | Portable ZIP verified; smoke test passed; Inno Setup installer verified | **Primary supported platform** |
| Linux x64 | Not run on real hardware | `tar.gz` + `.desktop` + per-user `install.sh` built | **Build-only, unverified** |
| macOS x64 (Intel) | Not run on real hardware | `.app` assembly script; cross-published raw ZIP | **Build-only, unverified** |
| macOS ARM64 (Apple silicon) | Not run on real hardware | `.app` assembly script; cross-published raw ZIP | **Build-only, unverified** |

The CI workflow builds and runs the headless test suite on Windows, Ubuntu and macOS. That proves
compilation and the headless UI tests, not a real desktop window. Linux and macOS remain
**unverified at runtime** until someone launches the packaged build on real hardware and follows
the manual checklist in [docs/PLATFORMS.md](docs/PLATFORMS.md).

**Fonts and globalization.** No large font is bundled beyond the Latin Inter face. Arabic, CJK
and Cyrillic user text falls back through the platform font stack; on Linux install the Noto
families (for example `fonts-noto-core`, `fonts-noto-arabic`, `fonts-noto-cjk`). The app
does not enable `InvariantGlobalization`, so Linux needs ICU (normally part of the .NET runtime
dependencies) for CLDR plurals, culture-aware sorting and date/number formatting. Arabic UI
numbers intentionally keep Western (ASCII) digits so they match the handles and URLs users type
and paste; separators and dates still follow the `ar` culture.

### Published archive sizes

The archives are self-contained Release builds without PDBs. Sizes vary slightly between SDK and
runtime updates; the measured sizes and SHA-256 values for this build are recorded in
[DEVELOPMENT.md](DEVELOPMENT.md) and [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md). `SHA256SUMS` is
generated next to the archives.

## Requirements

To **run** a published build:

- Windows 10/11 x64, a Linux x64 desktop session, or macOS 15 or later (x64 or ARM64; the
  .NET 10 minimum).
- No .NET installation, database, account or network connection is required.
- A YouTube Data API key is optional and only enables metadata lookup, refresh and remote
  avatars.

To **build** from source:

- [.NET 10 SDK](https://dotnet.microsoft.com/download) — the project pins SDK `10.0.401` in
  `global.json` with `rollForward: latestFeature`.
- Windows PowerShell 5.1+ or PowerShell 7 for the Windows scripts; Bash for the Unix scripts.
- Optional: Inno Setup 6 to build the Windows installer; macOS command-line tools to build a
  `.app` bundle and ad-hoc sign it.

## Install and run

### Windows (portable ZIP — primary)

1. Download `TubeNest-0.2.1-win-x64.zip` and extract it. The archive contains a
   `TubeNest-0.2.1-win-x64` folder.
2. Run `TubeNest.exe` from that folder. No installer and no .NET installation are needed.
3. Keep the whole folder together: the executable, DLLs and runtime files belong side by side.

The build and the installer are **not code-signed**. Windows SmartScreen may show “Windows
protected your PC” on first launch. Choose **More info → Run anyway** only if you obtained the
archive from a source you trust, or verify `SHA256SUMS` first:

```powershell
Get-FileHash .\TubeNest-0.2.1-win-x64.zip -Algorithm SHA256
Get-FileHash .\TubeNest-0.2.1-win-x64-setup.exe -Algorithm SHA256
```

For a signed release, sign `TubeNest.exe` and the optional installer with an Authenticode
certificate before distribution. Signing is not configured in this repository.

#### Windows installer (second method)

Download `TubeNest-0.2.1-win-x64-setup.exe` if you prefer a normal Windows install.

- **Per-user by default.** The installer uses `PrivilegesRequired=lowest` and installs under
  `%LOCALAPPDATA%\Programs\TubeNest`; the wizard also offers an elevation option for an
  all-users install under `C:\Program Files\TubeNest`.
- **Shortcuts.** A Start Menu shortcut is always created. The desktop shortcut task is
  unchecked by default.
- **License page.** The wizard shows the full `LICENSE` (PolyForm Noncommercial 1.0.0) and the
  installed folder contains `LICENSE`, `README.md` and `THIRD-PARTY-NOTICES.txt`.
- **Wizard languages.** English, French, Arabic, Italian, German, Spanish, Brazilian Portuguese,
  Russian, Ukrainian, Japanese and Korean. Simplified Chinese has no official Inno Setup
  translation and falls back to English; the installed application still supports all twelve
  languages.
- **Uninstall.** **Settings → Apps → TubeNest → Uninstall** removes the program files, shortcuts
  and uninstall entry. It deliberately does **not** delete `%APPDATA%\TubeNest`, so your library
  survives an uninstall. Delete that folder yourself for a clean removal.
- **Unsigned.** Like the portable ZIP, the installer is not code-signed. SmartScreen may warn.

Silent install and uninstall (useful for scripted deployment):

```powershell
# Install into a chosen folder; /LANG=en keeps the log in English.
.\TubeNest-0.2.1-win-x64-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LANG=en /DIR="$env:LOCALAPPDATA\Programs\TubeNest" /LOG="$env:TEMP\tubenest-install.log"

# Uninstall silently; user data in %APPDATA%\TubeNest is kept.
& "$env:LOCALAPPDATA\Programs\TubeNest\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG="$env:TEMP\tubenest-uninstall.log"
```

**Verified:** silent install into a temporary folder and into the default
`%LOCALAPPDATA%\Programs\TubeNest` path, isolated smoke test, install over the previous
version, silent uninstall, shortcut/registry cleanup, and that the real
`%APPDATA%\TubeNest` profile was not modified. **Not verified:** SmartScreen behavior on a fresh machine, the wizard's visual layout,
and an elevated all-users install.

### Linux (tar.gz — primary)

1. Download `TubeNest-0.2.1-linux-x64.tar.gz` and extract it:

   ```bash
   tar -xzf TubeNest-0.2.1-linux-x64.tar.gz
   cd TubeNest-0.2.1-linux-x64
   ```

2. Make the executable runnable. Archives built on Windows may lose the executable bit:

   ```bash
   chmod +x TubeNest install.sh
   ./TubeNest
   ```

3. Optional per-user installation (no `sudo`) — copies the app to
   `~/.local/opt/tubenest`, installs hicolor icons and a `.desktop` launcher:

   ```bash
   ./install.sh
   ```

   Then launch **TubeNest** from the application menu, or run
   `~/.local/opt/tubenest/TubeNest`. Set `TUBENEST_INSTALL_DIR` to choose another application
   folder.

Linux support is **build-only**. The archive contains the `.desktop` file, 16–512 px icons and
the install script, but the application has not been launched on a real Linux desktop. AppImage
and `.deb` packages are deliberately left as future work.

### macOS (`.app` bundle)

The macOS archives produced on Windows are **raw cross-published folders**, not `.app` bundles,
and they have not been run on macOS. They contain a `README-macOS.txt` that says so.

On a Mac, assemble a bundle from a repository checkout and a raw publish folder:

```bash
./scripts/build-macos-app.sh \
  --publish-dir /path/to/TubeNest-0.2.1-osx-arm64 \
  --output /path/to/output \
  --version 0.2.1
```

The script creates `TubeNest.app` with `Info.plist`, the published runtime, `README.md`,
`LICENSE`, `THIRD-PARTY-NOTICES.txt` and a `TubeNest.icns` icon. It builds the `.icns` natively with `sips`
and `iconutil` when available, and otherwise uses the committed icon. It ad-hoc signs the bundle
with `codesign --force --deep --sign -`; pass `--no-sign` to skip that step.

- Copy `TubeNest.app` to `/Applications` and open it.
- The build is **ad-hoc signed, not notarized**. Gatekeeper may block the first launch; use
  **System Settings → Privacy & Security → Open Anyway**, or right-click the app and choose
  **Open**.
- A Developer ID signature and notarization require an Apple Developer account, a hardened
  runtime and `notarytool`; they are documented as future work, not implemented here.
- The minimum macOS version is **15.0**, the minimum supported by the pinned .NET 10 runtime
  ([.NET 10 supported OS policy](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)).
  macOS 14 is out of support.
- The release workflow is configured to build a real `.app` on macOS runners and upload the
  zipped bundle. That workflow has not been executed yet.

### From source

```powershell
# from the repository root
dotnet restore
dotnet build TubeNest.sln
dotnet run --project src/TubeNest/TubeNest.csproj
```

On Linux or macOS the same commands work in a shell. The test suite includes headless Avalonia
UI tests, so it needs no display server and no network.

## Build, test and publish

```powershell
dotnet build TubeNest.sln --no-incremental
dotnet test  TubeNest.sln
dotnet build TubeNest.sln -c Release --no-incremental
dotnet test  TubeNest.sln -c Release
```

### Publish profiles

Four self-contained Release profiles live in `src/TubeNest/Properties/PublishProfiles/`:

| Profile | Runtime | Output |
|---|---|---|
| `win-x64` | Windows x64 | `artifacts/publish/win-x64` |
| `linux-x64` | Linux x64 | `artifacts/publish/linux-x64` |
| `osx-x64` | macOS Intel | `artifacts/publish/osx-x64` |
| `osx-arm64` | macOS Apple silicon | `artifacts/publish/osx-arm64` |

All four use `PublishTrimmed=false`, `PublishSingleFile=false`, `PublishReadyToRun=false` and
`DebugType=none`. Trimming is disabled because Avalonia resolves XAML resources and bindings by
reflection; a trimmed build is not accepted without a full runtime test on every platform.

Single-file and ReadyToRun were measured on Windows and are intentionally off:

| Variant | Size (Windows x64) | Decision |
|---|---|---|
| Directory publish, no PDBs | 108.46 MiB | Chosen |
| Single-file executable, no PDBs | 101.79 MiB | Works, but only a small saving and unverified on Linux/macOS |
| ReadyToRun directory, no PDBs | 123.86 MiB | Works, but larger; startup gain not measured |

### Publish scripts

```powershell
# Windows PowerShell: all four targets
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1

# one target
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 -RuntimeIdentifier win-x64

# isolated Windows smoke test (temporary data folder)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/smoke-test.ps1
```

```bash
# Linux/macOS
./scripts/publish.sh                       # all four targets
./scripts/publish.sh --rid linux-x64       # one target
./scripts/publish.sh --rid osx-arm64 --output /tmp/tubenest-artifacts
```

Outputs (ignored by git):

- `artifacts/publish/<rid>/` — raw `dotnet publish` output;
- `artifacts/releases/TubeNest-<version>-<rid>.zip` (`.tar.gz` for Linux);
- `artifacts/releases/SHA256SUMS`.

The scripts read the version once from `Directory.Build.props` through MSBuild. No binary is
committed. The Windows script copies `README.md`, `LICENSE` and `THIRD-PARTY-NOTICES.txt` into every archive;
the Linux archive also gets the `.desktop` file, icons and `install.sh`; macOS archives get a
`README-macOS.txt` explaining that they are raw builds unless they were produced on macOS.

### Release workflow

`.github/workflows/release.yml` runs on `v*` tags and manual dispatch. It builds the four targets
on native runners (`windows-latest`, `ubuntu-latest`, `macos-15-intel`, `macos-15`), builds the
Windows installer with Inno Setup 6 on `windows-latest` (installing the pinned Chocolatey package
if the compiler is absent), uploads the archives and installer, regenerates `SHA256SUMS`, checks
that the tag matches `Directory.Build.props`, and creates a **draft** GitHub Release. It uses pinned major versions of the official actions,
requests `contents: write` only in the release job, and contains no signing secrets and no
automatic publishing. The workflow has been syntax-validated but has not run on GitHub.

### Version

`0.2.1` is defined once in `Directory.Build.props` as `$(Version)`. Assembly, file and
informational versions, the generated Windows manifest, `AppInfo.DisplayVersion`, the sidebar,
the About window, installer metadata and archive names all derive from it. `AppInfoTests` and the
smoke test fail if the displayed version and the build version diverge.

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
profile can read `secrets.json`. Restricting the key to this one API and rotating it if it leaks
is the practical protection.

## Your data

TubeNest stores its data in the OS application-data directory:

| Build | Folder | Contents |
|---|---|---|
| Release | `%APPDATA%\TubeNest` (Windows), `$XDG_CONFIG_HOME/TubeNest` or `~/.config/TubeNest` (Linux), `~/Library/Application Support/TubeNest` (macOS) | `settings.json`, `channels.json`, `categories.json`, `secrets.json`, `avatars/`, `backups/`, `tubenest.log` |
| Debug | `%APPDATA%\TubeNest-Dev` (or platform equivalent) | the same files, never shared with a release install |

Set the `TUBENEST_DATA_DIR` environment variable to use another folder. This is intended for
portable installations and automated smoke tests; a normal launch ignores it.

Each JSON file carries a `schemaVersion`. Writes go to a temporary file first and replace the
target, so an interrupted write cannot leave a half-file. A file that cannot be read is copied to
a timestamped `.bak` file before TubeNest falls back to defaults or recovers what it can. Debug
builds never write their sample library at startup. `channels.json` is schema 2: older files with
duplicate or negative personalized ranks are repaired on load, while distinct ranks and gaps are
preserved.

No telemetry is sent anywhere. When the YouTube Data API is used, it is with **your own** API key,
stored in a separate `secrets.json` that is never committed, exported or included in backups. A
desktop API key cannot be fully secret; restrict the key in Google Cloud and monitor its quota.

### Logs and diagnostics

`tubenest.log` records startup, save failures, API failures and unhandled exceptions. It rotates
at 512 KiB and keeps three older files. It never contains the API key, a key-bearing request URL
or the full library. The About window's **Copy diagnostic info** action copies only the version,
build configuration, .NET/Avalonia versions, operating system and data-folder path; it never
reads `secrets.json`.

## Backup, export and import

- **Export** writes a portable ZIP containing `manifest.json`, `channels.json`,
  `categories.json`, a restricted `settings.json` (theme, accent, view, card size and sort only)
  and validated avatars under `avatars/`. The API key and `secrets.json` are never read or
  included, and Debug sample channels are never exported.
- **Import** validates the archive and shows a preview before anything changes. Choose **Merge**
  (default) or **Replace** (with an explicit confirmation). Duplicate channels are matched by
  channel ID, then normalized URL; custom categories are matched by ID, then base name. Unknown
  references become Uncategorized.
- Every import first writes an ordinary library ZIP to `backups/`; the five most recent are kept.
  Restore an automatic backup through the same preview flow.
- The import report lists imported, skipped, replaced, conflicting and failed records by name.
- For a manual backup, close TubeNest and copy the whole data folder. For a portable copy, use
  **Export** rather than copying `secrets.json`.

## Uninstall

- **Windows portable:** delete the extracted folder. Your data stays in `%APPDATA%\TubeNest`;
  delete that folder too if you want a clean removal.
- **Windows installer:** use **Settings → Apps → TubeNest → Uninstall**. The uninstaller
  deliberately leaves `%APPDATA%\TubeNest` in place.
- **Linux:** remove `~/.local/opt/tubenest`, the `tubenest.desktop` launcher under
  `~/.local/share/applications`, the icons under `~/.local/share/icons/hicolor`, and the data
  folder (`~/.config/TubeNest` unless `XDG_CONFIG_HOME` is set).
- **macOS:** delete `TubeNest.app` and `~/Library/Application Support/TubeNest`.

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
  instead. Open, copy, edit and refresh stay disabled for a group selection, with a localized
  explanation; change category, favorite and delete apply to all selected channels.
- **Dialogs** focus a sensible field on open, keep focus inside the modal, close with `Esc`, and
  return focus to the control that opened them.
- **Screen readers** receive a spoken name for every icon-only button, channel card and row
  (name, category and favorite state) and category entry (name and live count). Notifications and
  validation errors are exposed as live regions.
- **Contrast** is checked in both themes and for every accent preset at WCAG AA. State is never
  conveyed by color alone: selection uses a thicker border, favorites switch between filled and
  outline stars, and notifications add a success/warning/error glyph.
- **Layout** is tested at the 900×640 minimum window size in all twelve languages, with very long
  channel names, including unbroken CJK strings. The shell, Settings, About and every dialog are
  measured at their default and minimum sizes, and the test fails on clipping, overlapping
  interactive controls or horizontal scrolling. A test-only right-to-left pseudo-language expands
  every label by about 40% and proves the mirrored sidebar, grid order and arrow keys.
  DPI scaling (100/125/150/200%) is not simulated by the headless tests and remains a manual check.

## Troubleshooting

| Symptom | What to check |
|---|---|
| The app does not start | Look for `tubenest.log` in the data folder. A second instance shows a notice instead of opening a second window. On Linux, check that the file is executable and that a desktop session is available. |
| SmartScreen blocks Windows | The build is unsigned. Verify `SHA256SUMS`, then use **More info → Run anyway**, or sign the executable yourself. |
| macOS says the app is damaged or blocked | The bundle is ad-hoc signed and not notarized. Use **System Settings → Privacy & Security → Open Anyway**; rebuild and sign with a Developer ID for distribution. |
| “Test connection” fails | Check that the key is valid, that YouTube Data API v3 is enabled, and that the key's API restrictions allow it. Quota errors reset daily. |
| A channel URL is rejected | Use `@handle`, `/channel/UC…`, `/user/…` or `/c/…`. Video and `youtu.be` links are not channel URLs. Legacy `/c/` lookups use the limited search quota. |
| A channel is reported as a duplicate | TubeNest matches channel ID first, then normalized URL. Edit the existing channel instead of adding a second copy. |
| Data looks wrong after an import | Open the library import dialog and restore one of the five automatic backups from `backups/`. Nothing is overwritten silently. |
| The Linux app has no menu entry | Run `./install.sh` from the extracted archive, or check that `~/.local/share/applications/tubenest.desktop` and the hicolor icons exist. |
| Avatars are missing offline | Remote avatars are cached after the first successful download. A missing or corrupt cache file falls back to the letter placeholder; refresh metadata or choose a local image. |

## License

TubeNest is released under the [PolyForm Noncommercial License 1.0.0](LICENSE). The
`LICENSE` file is the only authoritative text; the summary below is a convenience, not a
substitute, and does not modify the license.

- **Free for noncommercial use.** You may use, copy, modify and share TubeNest for any
  noncommercial purpose, including personal projects, study and research.
- **Commercial use is not permitted.** You may not use TubeNest, or a modified version, to make
  money or in a commercial activity, as defined by the license.
- **Keep the license and the notice.** Forks and redistributions must keep `LICENSE` and its
  `Required Notice:` line, which credits TubeNest, its copyright holder and the project URL.
- **Third-party components keep their own licenses.** See `THIRD-PARTY-NOTICES.txt`; the project
  license does not replace them.

This is **public source code with a free, noncommercial license**, not "open source" in the OSI
sense. The application is not affiliated with, endorsed by, or sponsored by YouTube or Google.

Contributions are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md). By contributing, you agree
that your contribution is licensed under the same terms.

## Third-party notices

`THIRD-PARTY-NOTICES.txt` lists the 7 direct and 25 transitive NuGet packages with their declared
licenses. It is generated by `scripts/Generate-ThirdPartyNotices.ps1`, included in every release
archive and credited in the About window. The packages are used unmodified.

## Documentation

- [CHANGELOG.md](CHANGELOG.md) — release notes for `0.1.0`, `0.2.0` and `0.2.1`
- [DEVELOPMENT.md](DEVELOPMENT.md) — phase status, build/test results, decisions, known issues
- [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md) — the 28 acceptance checks and their evidence
- [docs/QA.md](docs/QA.md) — coverage matrix, robustness and performance measurements
- [docs/PLATFORMS.md](docs/PLATFORMS.md) — per-platform verification status and packaging notes
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — structure and design decisions
- [scripts/README.md](scripts/README.md) — build, publish and packaging scripts
- [CONTRIBUTING.md](CONTRIBUTING.md) — how to report issues and contribute
- [AGENTS.md](AGENTS.md) — permanent project rules
