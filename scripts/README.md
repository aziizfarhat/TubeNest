# Scripts

## Available now

- `Generate-AppIcon.ps1` — regenerates `src/TubeNest/Assets/logo.ico` (16/32/48/256 px,
  PNG-compressed entries) from `src/TubeNest/Assets/logo.png`. Run it after replacing the artwork:

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Generate-AppIcon.ps1
  ```

  The generated `.ico` is committed, so ordinary builds do not need Windows-only tooling.

## Planned (Phase 10)

- `publish.ps1` / `publish.sh` — build self-contained outputs for `win-x64`, `linux-x64`,
  `osx-x64` and `osx-arm64`.
- Packaging notes for Windows (portable ZIP plus an optional installer), Linux
  (tarball / AppImage guidance) and macOS (`.app` bundle, signing and notarization, which
  require a Mac).
- Linux icon themes and the macOS `.icns` bundle generated from the same artwork.
