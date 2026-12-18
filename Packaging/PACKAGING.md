# Packaging TuxDDS

This directory contains all deployment and packaging files for TuxDDS:

```text
Packaging/
  PACKAGING.md                 # This guide
  Linux/                       # Linux desktop integration, generic installer, and distro packages
    install.sh                 # Generic unified Linux installer (--system / --user / --uninstall)
    tuxdds.desktop             # Freedesktop .desktop entry for tuxdds-gui
    tuxdds.thumbnailer         # Freedesktop .thumbnailer entry for tuxdds thumbnail
    Debian/                    # Debian / Ubuntu .deb packaging
      build-deb.sh             # Builds tuxdds_<version>_amd64.deb
      DEBIAN/
        control.in             # Debian control metadata template
        postinst               # Post-install desktop/icon cache refresh
        postrm                 # Post-remove desktop/icon cache refresh
```

## Debian / Ubuntu (`.deb`)

### Prerequisites

- .NET 10 SDK (`dotnet`)
- `dpkg-deb` (pre-installed on Debian / Ubuntu)
- Native build toolchain for `DirectXTexWrapper` (`build-essential cmake ninja-build pkg-config curl zip unzip tar git` + `vcpkg`, see [TuxDdsLib/DirectXTexWrapper/BUILD.md](../TuxDdsLib/DirectXTexWrapper/BUILD.md))

### Build the `.deb` Package

From the repository root:

```bash
# Self-contained .deb (bundles .NET 10 runtime; no .NET runtime needed on target systems):
bash Packaging/Linux/Debian/build-deb.sh

# Optional: framework-dependent .deb (smaller package, depends on dotnet-runtime-10.0):
bash Packaging/Linux/Debian/build-deb.sh --framework-dependent
```

The resulting package is written to `Packaging/Linux/Debian/out/tuxdds_<version>_amd64.deb`.

### Inspect & Install

```bash
# Inspect package metadata and contents:
dpkg-deb -I Packaging/Linux/Debian/out/tuxdds_1.0.0_amd64.deb
dpkg-deb -c Packaging/Linux/Debian/out/tuxdds_1.0.0_amd64.deb

# Install:
sudo apt install ./Packaging/Linux/Debian/out/tuxdds_1.0.0_amd64.deb

# Optional: set TuxDDS as the default handler for .dds files (run without sudo):
xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds

# Remove:
sudo apt remove tuxdds
```

### Installed Files Layout

```text
/usr/lib/tuxdds/                               (tuxdds, tuxdds-gui, TuxDdsLib.dll, libDirectXTexWrapper.so, …)
/usr/bin/tuxdds                                -> ../lib/tuxdds/tuxdds
/usr/bin/tuxdds-gui                            -> ../lib/tuxdds/tuxdds-gui
/usr/share/applications/tuxdds.desktop
/usr/share/thumbnailers/tuxdds.thumbnailer
/usr/share/icons/hicolor/256x256/apps/tuxdds.png
/usr/share/doc/tuxdds/copyright
```

## Generic Linux Installer (Non-Debian Distros)

```bash
# System-wide install (recommended, especially for GNOME Files / Nautilus bubblewrap sandbox):
sudo bash Packaging/Linux/install.sh --system
xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds

# Per-user install under ~/.local:
bash Packaging/Linux/install.sh --user --set-default

# Uninstall:
sudo bash Packaging/Linux/install.sh --system --uninstall
```
