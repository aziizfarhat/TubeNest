#!/usr/bin/env bash
# Installs TubeNest for the current Linux user from an extracted release archive.
#
#   ./install.sh
#
# This script is intentionally per-user (no sudo): the application goes to
# ~/.local/opt/tubenest, the icon theme under ~/.local/share/icons/hicolor, and the
# launcher under ~/.local/share/applications. Set TUBENEST_INSTALL_DIR to override the
# application folder. Remove those three locations to uninstall.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
data_home="${XDG_DATA_HOME:-$HOME/.local/share}"
install_dir="${TUBENEST_INSTALL_DIR:-$HOME/.local/opt/tubenest}"

if [ ! -x "$script_dir/TubeNest" ]; then
    echo "TubeNest executable not found in $script_dir" >&2
    echo "Run this script from the extracted release archive." >&2
    exit 1
fi

mkdir -p "$install_dir"
tar -C "$script_dir" \
    --exclude=./install.sh \
    --exclude=./tubenest.desktop \
    --exclude=./icons \
    -cf - . | tar -C "$install_dir" -xf -
chmod +x "$install_dir/TubeNest"

mkdir -p "$data_home/icons"
cp -R "$script_dir/icons/hicolor/." "$data_home/icons/hicolor/"

mkdir -p "$data_home/applications"
sed "s|^Exec=.*|Exec=$install_dir/TubeNest|" \
    "$script_dir/tubenest.desktop" > "$data_home/applications/tubenest.desktop"

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$data_home/applications" >/dev/null 2>&1 || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -f -t "$data_home/icons/hicolor" >/dev/null 2>&1 || true
fi

echo "Installed TubeNest to $install_dir"
echo "Launch it from the application menu or run $install_dir/TubeNest"
