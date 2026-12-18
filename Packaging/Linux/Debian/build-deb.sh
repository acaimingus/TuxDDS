#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
LINUX_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
REPO_ROOT="$(cd "$LINUX_DIR/../.." && pwd)"
OUTPUT_DIR="$SCRIPT_DIR/out"
VERSION=""
SELF_CONTAINED="true"
ARCH="amd64"
RID="linux-x64"

usage() {
    cat <<'EOF'
Usage: bash Packaging/Linux/Debian/build-deb.sh [options]

Builds a unified self-contained Debian (.deb) package containing:
  - TuxDDS GUI (tuxdds-gui) and CLI (tuxdds) sharing /usr/lib/tuxdds
  - Native DirectXTexWrapper library (libDirectXTexWrapper.so)
  - Shared freedesktop .desktop entry, application icon, and .dds thumbnailer
  - MIT & third-party license documentation

Options:
  --version <ver>       Override package version (default: read from Directory.Build.props)
  --output <dir>        Output directory for the .deb file (default: Packaging/Linux/Debian/out)
  --framework-dependent Build without bundling the .NET runtime (adds dotnet-runtime-10.0 dependency)
  -h, --help            Show this help message
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --version)
            VERSION="${2:?Error: --version requires a value.}"
            shift 2
            ;;
        --output)
            OUTPUT_DIR="${2:?Error: --output requires a value.}"
            shift 2
            ;;
        --framework-dependent)
            SELF_CONTAINED="false"
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            echo "Unknown option: $1" >&2
            usage >&2
            exit 1
            ;;
    esac
done

for required_cmd in dotnet dpkg-deb; do
    if ! command -v "$required_cmd" >/dev/null 2>&1; then
        echo "Error: '$required_cmd' is required to build the Debian package." >&2
        exit 1
    fi
done

if [[ -z "$VERSION" ]]; then
    PROPS_FILE="$REPO_ROOT/Directory.Build.props"
    if [[ -f "$PROPS_FILE" ]]; then
        VERSION="$(sed -n 's|.*<Version>\([^<]*\)</Version>.*|\1|p' "$PROPS_FILE" | head -n 1)"
    fi
    if [[ -z "$VERSION" ]]; then
        echo "Error: Could not read <Version> from '$PROPS_FILE'. Pass --version explicitly." >&2
        exit 1
    fi
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

APP_DIR="$STAGE_DIR/usr/lib/tuxdds"
BIN_DIR="$STAGE_DIR/usr/bin"
APPS_DIR="$STAGE_DIR/usr/share/applications"
THUMB_DIR="$STAGE_DIR/usr/share/thumbnailers"
ICON_DIR="$STAGE_DIR/usr/share/icons/hicolor/256x256/apps"
DOC_DIR="$STAGE_DIR/usr/share/doc/tuxdds"
DEBIAN_DIR="$STAGE_DIR/DEBIAN"

mkdir -p "$APP_DIR" "$BIN_DIR" "$APPS_DIR" "$THUMB_DIR" "$ICON_DIR" "$DOC_DIR" "$DEBIAN_DIR"

echo "Publishing TuxDdsCli ($RID, self-contained=$SELF_CONTAINED)..."
dotnet publish "$REPO_ROOT/TuxDdsCli/TuxDdsCli.csproj" \
    -c Release \
    -r "$RID" \
    --self-contained "$SELF_CONTAINED" \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    -o "$APP_DIR"

echo "Publishing TuxDdsGui ($RID, self-contained=$SELF_CONTAINED)..."
dotnet publish "$REPO_ROOT/TuxDdsGui/TuxDdsGui.csproj" \
    -c Release \
    -r "$RID" \
    --self-contained "$SELF_CONTAINED" \
    -p:BuildNativeWrapper=false \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    -o "$APP_DIR"

if [[ ! -f "$APP_DIR/tuxdds" || ! -f "$APP_DIR/tuxdds-gui" ]]; then
    echo "Error: Expected published executables 'tuxdds' and 'tuxdds-gui' in $APP_DIR." >&2
    exit 1
fi

if [[ ! -f "$APP_DIR/libDirectXTexWrapper.so" ]]; then
    echo "Error: Expected native library 'libDirectXTexWrapper.so' in $APP_DIR." >&2
    exit 1
fi

chmod 0755 "$APP_DIR/tuxdds" "$APP_DIR/tuxdds-gui"

# Relative symlinks in /usr/bin (Debian Policy compliant)
ln -s ../lib/tuxdds/tuxdds "$BIN_DIR/tuxdds"
ln -s ../lib/tuxdds/tuxdds-gui "$BIN_DIR/tuxdds-gui"

# Shared freedesktop desktop entry, thumbnailer, and application icon from Packaging/Linux/
install -m 0644 "$LINUX_DIR/tuxdds.desktop" "$APPS_DIR/tuxdds.desktop"
install -m 0644 "$LINUX_DIR/tuxdds.thumbnailer" "$THUMB_DIR/tuxdds.thumbnailer"
if [[ -f "$REPO_ROOT/TuxDdsGui/Assets/icon.png" ]]; then
    install -m 0644 "$REPO_ROOT/TuxDdsGui/Assets/icon.png" "$ICON_DIR/tuxdds.png"
fi

# Copyright & third-party license bundle
{
    echo "TuxDDS $VERSION"
    echo "License: MIT"
    echo ""
    cat "$REPO_ROOT/LICENSE"
    if [[ -d "$REPO_ROOT/ThirdPartyLicenses" ]]; then
        for lic in "$REPO_ROOT/ThirdPartyLicenses"/*; do
            [[ -f "$lic" ]] || continue
            echo ""
            echo "================================================================================"
            echo "Third-Party License: $(basename "$lic")"
            echo "================================================================================"
            cat "$lic"
        done
    fi
} > "$DOC_DIR/copyright"
chmod 0644 "$DOC_DIR/copyright"

INSTALLED_SIZE="$(du -sk "$STAGE_DIR/usr" | awk '{print $1}')"

if [[ "$SELF_CONTAINED" == "true" ]]; then
    DEPENDS="libc6, libstdc++6, libgcc-s1, libicu76 | libicu74 | libicu72 | libicu70 | libicu67, libssl3t64 | libssl3 | libssl1.1, libfontconfig1, libx11-6, libice6, libsm6"
else
    DEPENDS="dotnet-runtime-10.0, libfontconfig1, libx11-6, libice6, libsm6"
fi

# Render DEBIAN/control from Packaging/Linux/Debian/DEBIAN/control.in
sed -e "s#@VERSION@#$VERSION#g" \
    -e "s#@ARCH@#$ARCH#g" \
    -e "s#@INSTALLED_SIZE@#$INSTALLED_SIZE#g" \
    -e "s#@DEPENDS@#$DEPENDS#g" \
    "$SCRIPT_DIR/DEBIAN/control.in" > "$DEBIAN_DIR/control"
chmod 0644 "$DEBIAN_DIR/control"

install -m 0755 "$SCRIPT_DIR/DEBIAN/postinst" "$DEBIAN_DIR/postinst"
install -m 0755 "$SCRIPT_DIR/DEBIAN/postrm" "$DEBIAN_DIR/postrm"

mkdir -p "$OUTPUT_DIR"
DEB_FILE="$OUTPUT_DIR/tuxdds_${VERSION}_${ARCH}.deb"

echo "Building $DEB_FILE..."
dpkg-deb --root-owner-group --build "$STAGE_DIR" "$DEB_FILE"

echo ""
echo "Package created: $DEB_FILE"
echo "Install with:    sudo apt install \"$DEB_FILE\""
echo "Set default app: xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds"
