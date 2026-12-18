#!/usr/bin/env bash
set -euo pipefail

MODE="user"
ACTION="install"
DO_PUBLISH=0
EXEC_PATH=""

usage() {
    cat <<'EOF'
Usage: bash Packaging/Linux/install-thumbnailer.sh [options]

Installs or removes the freedesktop.org DDS thumbnailer for Linux file managers
(GNOME Nautilus, Thunar, Nemo, Caja, PCManFM, etc.).

Options:
  --user            Install for the current user (~/.local/share/thumbnailers) [default]
  --system          Install system-wide (/usr/share/thumbnailers; recommended for GNOME Nautilus)
  --publish         Publish TuxDdsCli (Release) into lib/bin alongside the thumbnailer entry
  --exec <path>     Explicit path to the 'tuxdds' executable to use in TryExec/Exec
  --uninstall       Remove the installed thumbnailer entry (and published binary if present)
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
TEMPLATE_FILE="$SCRIPT_DIR/tuxdds.thumbnailer"

if [[ "$MODE" == "system" ]]; then
    THUMBNAILER_DIR="/usr/share/thumbnailers"
    BIN_DIR="/usr/local/bin"
    LIB_DIR="/usr/local/lib/tuxdds"
else
    XDG_DATA="${XDG_DATA_HOME:-$HOME/.local/share}"
    THUMBNAILER_DIR="$XDG_DATA/thumbnailers"
    BIN_DIR="$HOME/.local/bin"
    LIB_DIR="$HOME/.local/lib/tuxdds"
fi

TARGET_FILE="$THUMBNAILER_DIR/tuxdds.thumbnailer"

if [[ "$ACTION" == "uninstall" ]]; then
    if [[ -f "$TARGET_FILE" ]]; then
        rm -f "$TARGET_FILE"
        echo "Removed $TARGET_FILE"
    else
        echo "Thumbnailer entry not found at $TARGET_FILE"
    fi

    if [[ -L "$BIN_DIR/tuxdds" ]]; then
        rm -f "$BIN_DIR/tuxdds"
        echo "Removed symlink $BIN_DIR/tuxdds"
    fi

    if [[ -d "$LIB_DIR" ]]; then
        rm -rf "$LIB_DIR"
        echo "Removed $LIB_DIR"
    fi

    echo "Uninstall complete."
    exit 0
fi

if [[ ! -f "$TEMPLATE_FILE" ]]; then
    echo "Error: Template file not found at $TEMPLATE_FILE" >&2
    exit 1
fi

if [[ "$DO_PUBLISH" -eq 1 ]]; then
    echo "Publishing TuxDdsCli (Release, linux-x64) to $LIB_DIR..."
    mkdir -p "$LIB_DIR" "$BIN_DIR"
    dotnet publish "$REPO_ROOT/TuxDdsCli/TuxDdsCli.csproj" \
        -c Release \
        -r linux-x64 \
        --no-self-contained \
        -o "$LIB_DIR"
    chmod +x "$LIB_DIR/tuxdds"
    ln -sf "$LIB_DIR/tuxdds" "$BIN_DIR/tuxdds"
    EXEC_PATH="$BIN_DIR/tuxdds"
fi

if [[ -z "$EXEC_PATH" ]]; then
    if command -v tuxdds >/dev/null 2>&1; then
        EXEC_PATH="$(command -v tuxdds)"
    elif [[ -x "$BIN_DIR/tuxdds" ]]; then
        EXEC_PATH="$BIN_DIR/tuxdds"
    elif [[ -x "$REPO_ROOT/TuxDdsCli/bin/Release/net10.0/tuxdds" ]]; then
        EXEC_PATH="$REPO_ROOT/TuxDdsCli/bin/Release/net10.0/tuxdds"
    elif [[ -x "$REPO_ROOT/TuxDdsCli/bin/Debug/net10.0/tuxdds" ]]; then
        EXEC_PATH="$REPO_ROOT/TuxDdsCli/bin/Debug/net10.0/tuxdds"
    else
        echo "Error: Could not locate a compiled 'tuxdds' executable." >&2
        echo "Run with --publish, build TuxDdsCli first, or pass --exec /path/to/tuxdds." >&2
        exit 1
    fi
fi

if [[ ! -x "$EXEC_PATH" ]]; then
    echo "Error: '$EXEC_PATH' does not exist or is not executable." >&2
    exit 1
fi

mkdir -p "$THUMBNAILER_DIR"
cat > "$TARGET_FILE" <<EOF
[Thumbnailer Entry]
TryExec=$EXEC_PATH
Exec=$EXEC_PATH thumbnail %i %o %s
MimeType=image/x-dds;image/vnd-ms.dds;image/dds;
EOF

echo "Installed thumbnailer to $TARGET_FILE (using $EXEC_PATH)."

# Clear failed thumbnail cache so previously un-thumbnailed .dds files regenerate
FAIL_CACHE="${XDG_CACHE_HOME:-$HOME/.cache}/thumbnails/fail"
if [[ -d "$FAIL_CACHE" ]]; then
    rm -rf "$FAIL_CACHE"/*
    echo "Cleared failed thumbnail cache ($FAIL_CACHE)."
fi

if [[ "$MODE" == "user" && "$EXEC_PATH" == "$HOME"* ]]; then
    echo ""
    echo "Note for GNOME Files (Nautilus): Nautilus sandboxes thumbnailers with bubblewrap"
    echo "and may not allow executing binaries inside \$HOME. If thumbnails do not appear"
    echo "in Nautilus, install system-wide instead:"
    echo "  sudo bash Packaging/Linux/install-thumbnailer.sh --system --publish"
fi

echo ""
echo "Restart your file manager if needed (e.g. 'nautilus -q' or 'thunar -q')."
