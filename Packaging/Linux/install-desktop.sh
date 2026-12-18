#!/usr/bin/env bash
set -euo pipefail

MODE="user"
ACTION="install"
DO_PUBLISH=0
SET_DEFAULT=0
EXEC_PATH=""

usage() {
    cat <<'EOF'
Usage: bash Packaging/Linux/install-desktop.sh [options]

Installs or removes the freedesktop.org .desktop entry and application icon for TuxDDS,
and optionally registers TuxDDS as the default application for .dds files.

Options:
  --user            Install for the current user (~/.local/share/applications) [default]
  --system          Install system-wide (/usr/share/applications; requires root/sudo)
  --publish         Publish TuxDdsGui (Release) into lib/bin alongside the desktop entry
  --exec <path>     Explicit path to the 'tuxdds-gui' executable to use in Exec=
  --set-default     Register TuxDDS as the default handler for .dds files via xdg-mime
  --uninstall       Remove the installed desktop entry, icon (and published binary if present)
  -h, --help        Show this help message
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --user)
            MODE="user"
            shift
            ;;
        --system)
            MODE="system"
            shift
            ;;
        --publish)
            DO_PUBLISH=1
            shift
            ;;
        --set-default)
            SET_DEFAULT=1
            shift
            ;;
        --exec)
            if [[ $# -lt 2 ]]; then
                echo "Error: --exec requires a file path." >&2
                exit 1
            fi
            EXEC_PATH="$2"
            shift 2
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

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
TEMPLATE_FILE="$SCRIPT_DIR/tuxdds.desktop"
SOURCE_ICON="$REPO_ROOT/TuxDdsGui/Assets/icon.png"

if [[ "$MODE" == "system" ]]; then
    APPS_DIR="/usr/share/applications"
    ICON_DIR="/usr/share/icons/hicolor/256x256/apps"
    ICON_THEME_DIR="/usr/share/icons/hicolor"
    BIN_DIR="/usr/local/bin"
    LIB_DIR="/usr/local/lib/tuxdds-gui"
else
    XDG_DATA="${XDG_DATA_HOME:-$HOME/.local/share}"
    APPS_DIR="$XDG_DATA/applications"
    ICON_DIR="$XDG_DATA/icons/hicolor/256x256/apps"
    ICON_THEME_DIR="$XDG_DATA/icons/hicolor"
    BIN_DIR="$HOME/.local/bin"
    LIB_DIR="$HOME/.local/lib/tuxdds-gui"
fi

TARGET_DESKTOP="$APPS_DIR/tuxdds.desktop"
TARGET_ICON="$ICON_DIR/tuxdds.png"

refresh_desktop_caches() {
    if command -v update-desktop-database >/dev/null 2>&1 && [[ -d "$APPS_DIR" ]]; then
        update-desktop-database "$APPS_DIR" >/dev/null 2>&1 || true
    fi
    if command -v gtk-update-icon-cache >/dev/null 2>&1 && [[ -d "$ICON_THEME_DIR" ]]; then
        gtk-update-icon-cache -f -t "$ICON_THEME_DIR" >/dev/null 2>&1 || true
    fi
}

if [[ "$ACTION" == "uninstall" ]]; then
    if [[ -f "$TARGET_DESKTOP" ]]; then
        rm -f "$TARGET_DESKTOP"
        echo "Removed $TARGET_DESKTOP"
    else
        echo "Desktop entry not found at $TARGET_DESKTOP"
    fi

    if [[ -f "$TARGET_ICON" ]]; then
        rm -f "$TARGET_ICON"
        echo "Removed $TARGET_ICON"
    fi

    if [[ -L "$BIN_DIR/tuxdds-gui" ]]; then
        rm -f "$BIN_DIR/tuxdds-gui"
        echo "Removed symlink $BIN_DIR/tuxdds-gui"
    fi

    if [[ -d "$LIB_DIR" ]]; then
        rm -rf "$LIB_DIR"
        echo "Removed $LIB_DIR"
    fi

    refresh_desktop_caches
    echo "Uninstall complete."
    exit 0
fi

if [[ ! -f "$TEMPLATE_FILE" ]]; then
    echo "Error: Template file not found at $TEMPLATE_FILE" >&2
    exit 1
fi

if [[ "$DO_PUBLISH" -eq 1 ]]; then
    echo "Publishing TuxDdsGui (Release, linux-x64) to $LIB_DIR..."
    mkdir -p "$LIB_DIR" "$BIN_DIR"
    dotnet publish "$REPO_ROOT/TuxDdsGui/TuxDdsGui.csproj" \
        -c Release \
        -r linux-x64 \
        --no-self-contained \
        -o "$LIB_DIR"
    chmod +x "$LIB_DIR/tuxdds-gui"
    ln -sf "$LIB_DIR/tuxdds-gui" "$BIN_DIR/tuxdds-gui"
    EXEC_PATH="$BIN_DIR/tuxdds-gui"
fi

if [[ -z "$EXEC_PATH" ]]; then
    if command -v tuxdds-gui >/dev/null 2>&1; then
        EXEC_PATH="$(command -v tuxdds-gui)"
    elif [[ -x "$BIN_DIR/tuxdds-gui" ]]; then
        EXEC_PATH="$BIN_DIR/tuxdds-gui"
    elif [[ -x "$REPO_ROOT/TuxDdsGui/bin/Release/net10.0/tuxdds-gui" ]]; then
        EXEC_PATH="$REPO_ROOT/TuxDdsGui/bin/Release/net10.0/tuxdds-gui"
    elif [[ -x "$REPO_ROOT/TuxDdsGui/bin/Debug/net10.0/tuxdds-gui" ]]; then
        EXEC_PATH="$REPO_ROOT/TuxDdsGui/bin/Debug/net10.0/tuxdds-gui"
    else
        echo "Error: Could not locate a compiled 'tuxdds-gui' executable." >&2
        echo "Run with --publish, build TuxDdsGui first, or pass --exec /path/to/tuxdds-gui." >&2
        exit 1
    fi
fi

if [[ ! -x "$EXEC_PATH" ]]; then
    echo "Error: '$EXEC_PATH' does not exist or is not executable." >&2
    exit 1
fi

mkdir -p "$APPS_DIR"
sed "s|^Exec=.*|Exec=$EXEC_PATH %f|" "$TEMPLATE_FILE" > "$TARGET_DESKTOP"
echo "Installed desktop entry to $TARGET_DESKTOP (using $EXEC_PATH)."

if [[ -f "$SOURCE_ICON" ]]; then
    mkdir -p "$ICON_DIR"
    cp "$SOURCE_ICON" "$TARGET_ICON"
    echo "Installed application icon to $TARGET_ICON."
fi

refresh_desktop_caches

if [[ "$SET_DEFAULT" -eq 1 ]]; then
    if [[ "$(id -u)" -eq 0 && -n "${SUDO_USER:-}" ]]; then
        echo ""
        echo "Note: 'xdg-mime default' configures per-user MIME associations in ~/.config/mimeapps.list."
        echo "Run as your normal user (without sudo) to set TuxDDS as default:"
        echo "  xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds"
    elif command -v xdg-mime >/dev/null 2>&1; then
        xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds
        echo "Set TuxDDS as default application for .dds files."
    else
        echo "Warning: 'xdg-mime' was not found. Install xdg-utils or set the default in your file manager." >&2
    fi
else
    echo ""
    echo "To set TuxDDS as the default application for .dds files, run (without sudo):"
    echo "  xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds"
fi
