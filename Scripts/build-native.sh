#!/usr/bin/env bash
set -euo pipefail

SKIP_TESTS=0
for arg in "$@"; do
    case "$arg" in
        --skip-tests)
            SKIP_TESTS=1
            ;;
        -h|--help)
            echo "Usage: $0 [--skip-tests]"
            exit 0
            ;;
        *)
            echo "Unknown argument: $arg" >&2
            echo "Usage: $0 [--skip-tests]" >&2
            exit 1
            ;;
    esac
done

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
WRAPPER_DIR="$REPO_ROOT/TuxDdsLib/DirectXTexWrapper"
OUTPUT_LIB_DIR="$REPO_ROOT/TuxDdsLib/lib/linux-x64"

if [[ -z "${VCPKG_ROOT:-}" || ! -f "${VCPKG_ROOT}/scripts/buildsystems/vcpkg.cmake" ]]; then
    for candidate in "$HOME/source/vcpkg" "$HOME/vcpkg"; do
        if [[ -f "$candidate/scripts/buildsystems/vcpkg.cmake" ]]; then
            export VCPKG_ROOT="$candidate"
            break
        fi
    done
fi

if [[ -z "${VCPKG_ROOT:-}" || ! -f "${VCPKG_ROOT}/scripts/buildsystems/vcpkg.cmake" ]]; then
    echo "Error: vcpkg was not found. Set VCPKG_ROOT to your vcpkg checkout." >&2
    exit 1
fi

echo "Using VCPKG_ROOT: $VCPKG_ROOT"

CONFIGURE_ARGS=(--preset linux-x64)
if [[ "$SKIP_TESTS" -eq 1 ]]; then
    CONFIGURE_ARGS+=(-DBUILD_TESTING=OFF)
else
    CONFIGURE_ARGS+=(-DBUILD_TESTING=ON)
fi

(
    cd "$WRAPPER_DIR"
    cmake "${CONFIGURE_ARGS[@]}"
    cmake --build --preset linux-x64

    if [[ "$SKIP_TESTS" -eq 0 ]]; then
        ctest --preset linux-x64
    fi
)

BUILT_SO="$WRAPPER_DIR/build/linux-x64/bin/libDirectXTexWrapper.so"
if [[ ! -f "$BUILT_SO" ]]; then
    echo "Error: Expected built shared library not found at '$BUILT_SO'." >&2
    exit 1
fi

mkdir -p "$OUTPUT_LIB_DIR"
cp "$BUILT_SO" "$OUTPUT_LIB_DIR/libDirectXTexWrapper.so"
touch "$OUTPUT_LIB_DIR/libDirectXTexWrapper.so"

echo "Copied libDirectXTexWrapper.so to $OUTPUT_LIB_DIR"
