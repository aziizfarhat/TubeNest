#!/usr/bin/env bash
# Builds self-contained Release outputs and release archives for TubeNest.
#
#   ./scripts/publish.sh
#   ./scripts/publish.sh --rid linux-x64
#   ./scripts/publish.sh --rid osx-arm64 --output /tmp/tubenest-artifacts
#
# Default targets: win-x64, linux-x64, osx-x64, osx-arm64.
# On macOS the osx archives contain a real TubeNest.app assembled by build-macos-app.sh.
# On Linux the osx archives are raw cross-published builds marked as unverified.
# Trimming, single-file and ReadyToRun are deliberately off; see DEVELOPMENT.md.

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$script_dir/.." && pwd)"
project="$repo_root/src/TubeNest/TubeNest.csproj"

rids=()
configuration="Release"
output_root=""
checksums=1

usage() {
    cat <<'EOF'
Usage: publish.sh [options]

  --rid RID[,RID]      build only the listed targets (default: all four)
  --configuration CFG  Release (default) or Debug
  --output DIR         artifacts root (default: <repo>/artifacts)
  --no-checksums       do not write SHA256SUMS
  -h, --help           show this help
EOF
}

while [ $# -gt 0 ]; do
    case "$1" in
        --rid)
            IFS=',' read -r -a requested <<< "$2"
            rids+=("${requested[@]}")
            shift 2 ;;
        --configuration)
            configuration="$2"; shift 2 ;;
        --output)
            output_root="$2"; shift 2 ;;
        --no-checksums)
            checksums=0; shift ;;
        -h|--help)
            usage; exit 0 ;;
        *)
            echo "Unknown argument: $1" >&2
            usage >&2
            exit 2 ;;
    esac
done

if [ ${#rids[@]} -eq 0 ]; then
    rids=(win-x64 linux-x64 osx-x64 osx-arm64)
fi

for rid in "${rids[@]}"; do
    case "$rid" in
        win-x64|linux-x64|osx-x64|osx-arm64) ;;
        *)
            echo "Unsupported runtime identifier '$rid'." >&2
            exit 2 ;;
    esac
done

if [ -z "$output_root" ]; then
    output_root="$repo_root/artifacts"
fi
output_root="$(cd "$output_root" 2>/dev/null && pwd || (mkdir -p "$output_root" && cd "$output_root" && pwd))"

version="$(dotnet msbuild "$project" -getProperty:Version -getProperty:AssemblyVersion \
    | sed -n 's/.*"Version": *"\([^"]*\)".*/\1/p' | tr -d '[:space:]')"
if [ -z "$version" ]; then
    echo "Could not read the version from Directory.Build.props." >&2
    exit 1
fi

publish_root="$output_root/publish"
staging_root="$output_root/staging"
release_root="$output_root/releases"
mkdir -p "$publish_root" "$staging_root" "$release_root"

for file in README.md THIRD-PARTY-NOTICES.txt LICENSE; do
    if [ ! -f "$repo_root/$file" ]; then
        echo "Required archive file is missing: $repo_root/$file" >&2
        exit 1
    fi
done

echo "TubeNest $version - publishing ${rids[*]}"

for rid in "${rids[@]}"; do
    publish_dir="$publish_root/$rid"
    staging_name="TubeNest-$version-$rid"
    staging_dir="$staging_root/$staging_name"

    rm -rf "$publish_dir" "$staging_dir"

    echo "Publishing $rid..."
    dotnet publish "$project" \
        -p:PublishProfile="$rid" \
        -c "$configuration" \
        -o "$publish_dir" \
        --nologo \
        -v:minimal

    find "$publish_dir" -name '*.pdb' -delete
    mkdir -p "$staging_dir"
    cp -R "$publish_dir/." "$staging_dir/"

    if [ "$rid" = "linux-x64" ]; then
        cp "$repo_root/packaging/linux/tubenest.desktop" "$staging_dir/"
        cp "$repo_root/packaging/linux/install.sh" "$staging_dir/"
        cp -R "$repo_root/packaging/linux/icons" "$staging_dir/icons"
    fi

    # macOS bundles are assembled natively on a Mac. Other hosts keep the raw build and
    # say so, because the .app and its executable permissions have not been verified.
    if [ "${rid#osx-}" != "$rid" ]; then
        if [ "$(uname -s)" = "Darwin" ]; then
            bash "$repo_root/scripts/build-macos-app.sh" \
                --publish-dir "$publish_dir" \
                --output "$staging_dir" \
                --version "$version"
        else
            cat > "$staging_dir/README-macOS.txt" <<'EOF'
This archive is a raw cross-published build. It is not a .app bundle and has not been run
on macOS. From a checkout of the TubeNest repository on a Mac, assemble the bundle with:

  ./scripts/build-macos-app.sh --publish-dir <this extracted folder> --output <output folder>

See README.md and docs/PLATFORMS.md. macOS support is build-only and unverified.
EOF
        fi
    fi

    cp "$repo_root/README.md" "$staging_dir/README.md"
    cp "$repo_root/THIRD-PARTY-NOTICES.txt" "$staging_dir/THIRD-PARTY-NOTICES.txt"
    cp "$repo_root/LICENSE" "$staging_dir/LICENSE"

    if [ "${rid#osx-}" != "$rid" ] && [ "$(uname -s)" = "Darwin" ]; then
        # The .app already contains README and notices in Contents/Resources; do not leave
        # loose copies inside the bundle's parent in the archive.
        rm -f "$staging_dir/README.md" "$staging_dir/THIRD-PARTY-NOTICES.txt" "$staging_dir/LICENSE"
    fi

    if [ "$rid" = "linux-x64" ]; then
        archive_name="TubeNest-$version-$rid.tar.gz"
        archive_path="$release_root/$archive_name"
        rm -f "$archive_path"
        echo "Archiving $archive_name..."
        tar -czf "$archive_path" -C "$staging_root" "$staging_name"
    else
        archive_name="TubeNest-$version-$rid.zip"
        archive_path="$release_root/$archive_name"
        rm -f "$archive_path"
        echo "Archiving $archive_name..."
        if [ "${rid#osx-}" != "$rid" ] && [ "$(uname -s)" = "Darwin" ]; then
            ditto -c -k --sequesterRsrc --keepParent \
                "$staging_dir/TubeNest.app" "$archive_path"
        elif command -v zip >/dev/null 2>&1; then
            (cd "$staging_root" && zip -q -r -y "$archive_path" "$staging_name")
        else
            python3 - "$staging_root" "$staging_name" "$archive_path" <<'PY'
import os
import sys
import zipfile

root, name, archive = sys.argv[1], sys.argv[2], sys.argv[3]
with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as output:
    for directory, _, files in os.walk(os.path.join(root, name)):
        for file in files:
            path = os.path.join(directory, file)
            output.write(path, os.path.relpath(path, root))
PY
        fi
    fi

    size="$(wc -c < "$archive_path" | tr -d '[:space:]')"
    printf '  %s (%s MiB)\n' "$archive_name" "$(awk "BEGIN {printf \"%.1f\", $size/1048576}")"
done

rm -rf "$staging_root"

if [ "$checksums" = "1" ]; then
    checksum_path="$release_root/SHA256SUMS"
    : > "$checksum_path"
    while IFS= read -r file; do
        if [ "$(basename "$file")" = "SHA256SUMS" ]; then
            continue
        fi
        if command -v sha256sum >/dev/null 2>&1; then
            (cd "$release_root" && sha256sum "$(basename "$file")") >> "$checksum_path"
        else
            (cd "$release_root" && shasum -a 256 "$(basename "$file")") >> "$checksum_path"
        fi
    done < <(find "$release_root" -maxdepth 1 -type f | sort)
    echo "Wrote $checksum_path"
fi

echo "Done. Archives are in $release_root"
