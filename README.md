# TuxDDS

## TODO

- Create README

## CLI Usage

```bash
tuxdds <command> [options]
```

### Commands

| Command | Description |
| --- | --- |
| `info <file.dds>` | Display metadata (dimensions, format, bits per pixel/color) of a DDS file |
| `convert [options]` | Convert a single DDS file to PNG or JPG |
| `batch [options]` | Batch convert DDS files inside a directory |
| `thumbnail <in> <out> [size]` | Generate a proportionally scaled PNG thumbnail (freedesktop.org compatible) |
| `log` | Print the TuxDDS log file |
| `about`, `version`, `-v`, `--version` | Show version, copyright, and license information |
| `help [command]`, `-h`, `--help` | Show general help or detailed options for a command |

### Single Image Conversion (`convert`)

```bash
tuxdds convert -i <input.dds> -o <output> [-f png|jpg]
```

- `-i`, `--input <file.dds>`: Input DDS file path (required).
- `-o`, `--output <path>`: Output file path or target directory (required).
- `-f`, `--format <png|jpg>`: Target image format (`png` or `jpg`/`jpeg`). Optional — inferred from the output file extension if omitted, defaulting to `png`.

### Batch Conversion (`batch`)

```bash
tuxdds batch -i <input-dir> -o <output-dir> [-f png|jpg] [-r] [-k] [-a <suffix> | -n <name> | --keep-name]
```

- `-i`, `--input <dir>`: Input directory containing DDS files (required).
- `-o`, `--output <dir>`: Target output directory (required, created automatically if needed).
- `-f`, `--format <png|jpg>`: Target image format (default: `png`).
- `-r`, `--recursive`: Search subdirectories recursively.
- `-k`, `--keep-structure`, `--keep-folders`: Preserve the relative subdirectory structure in the output folder.
- `--keep-name`: Keep original file names (default).
- `-a`, `--append <suffix>`: Append `-<suffix>` to exported file names (`<filename>-<suffix>.<ext>`).
- `-n`, `--rename`, `--batch-rename <name>`: Rename exported files sequentially (`<name>-1.<ext>`, `<name>-2.<ext>`, ...).

### Thumbnail Generation (`thumbnail`)

```bash
tuxdds thumbnail <input.dds> <output.png> [size]
```

- `<input.dds>`: Source DDS file path or `file://` URI (required).
- `<output.png>`: Output path written directly as PNG without modifying the filename/extension (required).
- `[size]`: Maximum width/height in pixels (optional, default: `256`; smaller textures are not upscaled).
- Does not touch `$HOME` or the application log file, making it safe inside desktop sandboxes such as GNOME Nautilus (`bwrap`).

## Linux Packaging & Installation

TuxDDS installs as a single unified Linux package containing the GUI (`tuxdds-gui`), CLI (`tuxdds`), shared native `libDirectXTexWrapper.so`, freedesktop `.desktop` entry ([Packaging/Linux/tuxdds.desktop](Packaging/Linux/tuxdds.desktop)), application icon, and `.dds` file-manager thumbnailer ([Packaging/Linux/tuxdds.thumbnailer](Packaging/Linux/tuxdds.thumbnailer)). See [Packaging/PACKAGING.md](Packaging/PACKAGING.md) for full details.

### Debian / Ubuntu (`.deb` Package)

```bash
# Build a self-contained tuxdds_<version>_amd64.deb (no .NET runtime required on target machines):
bash Packaging/Linux/Debian/build-deb.sh

# Install the package:
sudo apt install ./Packaging/Linux/Debian/out/tuxdds_*_amd64.deb

# Optional: set TuxDDS as the default application for .dds files (run without sudo):
xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds

# Remove cleanly:
sudo apt remove tuxdds
```

### Generic Linux Installer (Other Distros / Direct Install)

```bash
# System-wide install (recommended, especially for GNOME Files / Nautilus bubblewrap sandbox):
sudo bash Packaging/Linux/install.sh --system
xdg-mime default tuxdds.desktop image/x-dds image/vnd-ms.dds image/dds

# Or per-user install under ~/.local:
bash Packaging/Linux/install.sh --user --set-default

# Uninstall:
sudo bash Packaging/Linux/install.sh --system --uninstall
```

## Supported DDS Formats

These file formats have been tested and work as expected.

- A4B4G4R4_UNORM
- A8_UNORM
- AYUV
- B4G4R4A4_UNORM
- B5G5R5A1_UNORM
- B5G6R5_UNORM
- B8G8R8A8_UNORM
- B8G8R8A8_UNORM_SRGB
- B8G8R8X8_UNORM
- B8G8R8X8_UNORM_SRGB
- BC1_UNORM
- BC1_UNORM_SRGB
- BC2_UNORM
- BC2_UNORM_SRGB
- BC3_UNORM
- BC3_UNORM_SRGB
- BC4_SNORM
- BC4_UNORM
- BC5_SNORM
- BC5_UNORM
- BC6H_SF16
- BC6H_UF16
- BC7_UNORM
- BC7_UNORM_SRGB
- G8R8_G8B8_UNORM
- R10G10B10A2_UINT
- R10G10B10A2_UNORM
- R10G10B10_XR_BIAS_A2_UNORM
- R11G11B10_FLOAT
- R16_FLOAT
- R16G16B16A16_FLOAT
- R16G16B16A16_SINT
- R16G16B16A16_SNORM
- R16G16B16A16_UINT
- R16G16B16A16_UNORM
- R16G16_FLOAT
- R16G16_SINT
- R16G16_SNORM
- R16G16_UINT
- R16G16_UNORM
- R16_SINT
- R16_SNORM
- R16_UINT
- R16_UNORM
- R32_FLOAT
- R32G32B32A32_FLOAT
- R32G32B32A32_SINT
- R32G32B32A32_UINT
- R32G32B32_FLOAT
- R32G32B32_SINT
- R32G32B32_UINT
- R32G32_FLOAT
- R32G32_SINT
- R32G32_UINT
- R32_SINT
- R32_UINT
- R8G8B8A8_SINT
- R8G8B8A8_SNORM
- R8G8B8A8_UINT
- R8G8B8A8_UNORM
- R8G8B8A8_UNORM_SRGB
- R8G8_B8G8_UNORM
- R8G8_SINT
- R8G8_SNORM
- R8G8_UINT
- R8G8_UNORM
- R8_SINT
- R8_SNORM
- R8_UINT
- R8_UNORM
- R9G9B9E5_SHAREDEXP
- Y210
- Y216
- Y410
- Y416
- YUY2

## Building & Running Unit Tests

`dotnet build` and `dotnet test` automatically build the native `DirectXTexWrapper` library for your current OS (Linux `.so` / Windows `.dll`) when it is missing or its C++ sources change (see [TuxDdsLib/DirectXTexWrapper/BUILD.md](TuxDdsLib/DirectXTexWrapper/BUILD.md) for prerequisites and MSBuild options):

```bash
dotnet test TuxDDS.sln
```

To build the native wrapper standalone and also run the C++ unit tests (`ctest`):

```bash
# Linux (builds libDirectXTexWrapper.so and runs C++ unit tests)
./TuxDdsLib/DirectXTexWrapper/build-native.sh
```

```powershell
# Windows (builds DirectXTexWrapper.dll and runs C++ unit tests)
.\TuxDdsLib\DirectXTexWrapper\build-native.ps1
```

## Contributing

Contributions, bug reports, and feature requests are welcome!

### How to Contribute

1. **Reporting Issues:** Use the provided [issue templates](.github/ISSUE_TEMPLATE) when opening a bug report, feature request, or general issue, and include steps to reproduce or DDS format details (`tuxdds info <file.dds>`) where applicable.
2. **Submitting Changes:**
   - Fork the repository and create a new branch from `main`.
   - Keep your changes focused and follow the [Coding Style](#coding-style) guidelines below.
   - Add or update unit tests where appropriate (`TuxDdsTests` for C# / Avalonia, `DirectXTexWrapperTests.cpp` for C++).
   - Verify that all tests pass before opening a Pull Request:
     - Run `dotnet test TuxDDS.sln` for the .NET solution.
     - If you modified files in `TuxDdsLib/DirectXTexWrapper`, also build and run the C++ tests via `./TuxDdsLib/DirectXTexWrapper/build-native.sh` (Linux) or `.\TuxDdsLib\DirectXTexWrapper\build-native.ps1` (Windows).

### Coding Style

#### C# / .NET (`TuxDdsLib`, `TuxDdsCli`, `TuxDdsGui`, `TuxDdsTests`)

- **Guidelines:** Follows the official [Microsoft C# Coding Conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions).
- **Formatting:** Defined in the root [`.editorconfig`](.editorconfig) (4-space indentation, `LF` line endings, Allman braces, file-scoped namespaces, `System.*` usings first and sorted alphabetically, `_camelCase` private fields). It is picked up automatically by Visual Studio, JetBrains Rider, and VS Code, or can be applied via `dotnet format TuxDDS.sln`.

#### C++ (`TuxDdsLib/DirectXTexWrapper`)

- **Guidelines:** Aims to conform with the [C++ Core Guidelines](https://isocpp.github.io/CppCoreGuidelines/CppCoreGuidelines). Reference them if you are in doubt about design or style decisions.
- **Formatting:** Uses the **Microsoft** style defined in [`TuxDdsLib/DirectXTexWrapper/.clang-format`](TuxDdsLib/DirectXTexWrapper/.clang-format). Please format C++ contributions using `clang-format` with this configuration.
- **Headers & Documentation:** Keep the MIT license header comment at the top of C++ files and Doxygen-style `///` comments (`@param`, `@return`) on exported C API functions.

