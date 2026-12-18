#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
MODE=""
ACTION="install"
SELF_CONTAINED="true"
SET_DEFAULT=0
RID="linux-x64"

usage() {
    cat <<'EOF'
Usage: bash Packaging/Linux/install.sh [options]

Builds and installs TuxDDS as a single unified Linux package (GUI + CLI + native library +
freedesktop .desktop entry + application icon + .dds thumbnailer).

Options:
  --system              Install system-wide under /usr/local & /usr/share (recommended for GNOME Nautilus)
  --user                Install for the current user under ~/.local
  --framework-dependent Publish without bundling the .NET runtime (requires .NET 10 runtime installed)
  --set-default         Register TuxDDS as the default application for .dds files via xdg-mime
  --uninstall           Remove the unified TuxDDS installation
  -h, --help            Show this help message

Default mode: --system when run as root, --user otherwise.
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --system)
            MODE="system"
            shift
            ;;
        --user)
            MODE="user"
            shift
            ;;
        --framework-dependent)
            SELF_CONTAINED="false"
            shift
            ;;
        --set-default)
            SET_DEFAULT=1
            shift
            ;;
        --uninstall)
            ACTION="uninstall"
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

if [[ -z "$MODE" ]]; then
    if [[ "$(id -u)" -eq 0 ]]; then
        MODE="system"
    else
        MODE="user"
    fi
fi

if [[ "$MODE" == "system" ]]; then
    LIB_DIR="/usr/local/lib/tuxdds"
    BIN_DIR="/usr/local/bin"
    APPS_DIR="/usr/share/applications"
    THUMB_DIR="/usr/share/thumbnailers"
    ICON_DIR="/usr/share/icons/hicolor/256x256/apps"
    ICON_THEME_DIR="/usr/share/icons/hicolor"
else
    XDG_DATA="${XDG_DATA_HOME:-$HOME/.local/share}"
    LIB_DIR="$HOME/.local/lib/tuxdds"
    BIN_DIR="$HOME/.local/bin"
    APPS_DIR="$XDG_DATA/applications"
    THUMB_DIR="$XDG_DATA/thumbnailers"
    ICON_DIR="$XDG_DATA/icons/hicolor/256x256/apps"
    ICON_THEME_DIR="$XDG_DATA/icons/hicolor"
fi

TARGET_DESKTOP="$APPS_DIR/tuxdds.desktop"
TARGET_THUMBNAILER="$THUMB_DIR/tuxdds.thumbnailer"
TARGET_ICON="$ICON_DIR/tuxdds.png"

refresh_caches() {
    if command -v update-desktop-database >/dev/null 2>&1 && [[ -d "$APPS_DIR" ]]; then
        update-desktop-database "$APPS_DIR" >/dev/null 2>&1 || true
    fi
    if command -v gtk-update-icon-cache >/dev/null 2>&1 && [[ -d "$ICON_THEME_DIR" ]]; then
        gtk-update-icon-cache -f -t "$ICON_THEME_DIR" >/dev/null 2>&1 || true
    fi
}

if [[ "$ACTION" == "uninstall" ]]; then
    rm -f "$TARGET_DESKTOP" "$TARGET_THUMBNAILER" "$TARGET_ICON" \
          "$BIN_DIR/tuxdds" "$BIN_DIR/tuxdds-gui"
    rm -rf "$LIB_DIR"
    refresh_caches
    echo "Removed TuxDDS ($MODE installation)."
    exit 0
fi

if ! command -v dotnet >/dev/null 2>&1; then
    echo "Error: 'dotnet' SDK is required to publish TuxDDS." >&2
    exit 1
fi

echo "Publishing TuxDdsCli + TuxDdsGui into $LIB_DIR (self-contained=$SELF_CONTAINED)..."
rm -rf "$LIB_DIR"
mkdir -p "$LIB_DIR" "$BIN_DIR" "$APPS_DIR" "$THUMB_DIR" "$ICON_DIR"

dotnet publish "$REPO_ROOT/TuxDdsCli/TuxDdsCli.csproj" \
    -c Release \
    -r "$RID" \
    --self-contained "$SELF_CONTAINED" \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    -o "$LIB_DIR"

dotnet publish "$REPO_ROOT/TuxDdsGui/TuxDdsGui.csproj" \
    -c Release \
    -r "$RID" \
    --self-contained "$SELF_CONTAINED" \
    -p:BuildNativeWrapper=false \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    -o "$LIB_DIR"

chmod 0755 "$LIB_DIR/tuxdds" "$LIB_DIR/tuxdds-gui"
ln -sf "$LIB_DIR/tuxdds" "$BIN_DIR/tuxdds"
ln -sf "$LIB_DIR/tuxdds-gui" "$BIN_DIR/tuxdds-gui"

# Install desktop entry and thumbnailer pointing to the installed binaries
sed "s|^Exec=.*|Exec=$BIN_DIR/tuxdds-gui %f|" "$SCRIPT_DIR/tuxdds.desktop" > "$TARGET_DESKTOP"
sed -e "s|^TryExec=.*|TryExec=$BIN_DIR/tuxdds|" \
    -e "s|^Exec=.*|Exec=$BIN_DIR/tuxdds thumbnail %i %o %s|" \
    "$SCRIPT_DIR/tuxdds.thumbnailer" > "$TARGET_THUMBNAILER"

if [[ -f "$REPO_ROOT/TuxDdsGui/Assets/icon.png" ]]; then
    cp "$REPO_ROOT/TuxDdsGui/Assets/icon.png" "$TARGET_ICON"
fi

refresh_caches

# Clear failed thumbnail cache for the invoking user so .dds files regenerate
USER_HOME="$HOME"
if [[ "$(id -u)" -eq 0 && -n "${SUDO_USER:-}" ]]; then
    USER_HOME="$(getent passwd "$SUDO_USER" | cut -d: -f6 || echo "$HOME")"
fi
FAIL_CACHE="$USER_HOME/.cache/thumbnails/fail"
if [[ -d "$FAIL_CACHE" ]]; then
    rm -rf "$FAIL_CACHE"/*
    echo "Cleared failed thumbnail cache ($FAIL_CACHE)."
fi

echo ""
echo "Installed TuxDDS ($MODE):"
echo "  Binaries:    $BIN_DIR/tuxdds, $BIN_DIR/tuxdds-gui"
echo "  App dir:     $LIB_DIR"
echo "  Desktop:     $TARGET_DESKTOP"
echo "  Thumbnailer: $TARGET_THUMBNAILER"

if [[ "$SET_DEFAULT" -eq 1 ]]; then
    if [[ "$(id -u)" -eq 0 && -n "${SUDO_USER:-}" ]]; then
        echo ""
        echo "Note: Run the following command without sudo to set TuxDDS as your default .dds viewer:"
        echo "  xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds"
    elif command -v xdg-mime >/dev/null 2>&1; then
        xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds
        echo "Registered TuxDDS as default application for .dds files."
    fi
else
    echo ""
    echo "Optional: Set TuxDDS as the default .dds viewer (without sudo):"
    echo "  xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds"
fi

if [[ "$MODE" == "user" ]]; then
    echo ""
    echo "Note for GNOME Files (Nautilus): Nautilus sandboxes thumbnailers with bubblewrap"
    echo "and may block executing binaries inside \$HOME. For Nautilus thumbnails, install"
    echo "system-wide via 'sudo bash Packaging/Linux/install.sh --system' or build the .deb"
    echo "package via 'bash Packaging/Linux/Debian/build-deb.sh'."
fi
