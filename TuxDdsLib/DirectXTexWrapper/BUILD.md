# Building the DirectXTex wrapper library

To reliably extract DDS image data from DDS containers, TuxDDS uses Microsoft's `DirectXTex` library.
To prevent name mangling, missing dependencies, or version mismatches, `DirectXTex` is exposed through the thin C wrapper library in this directory.

Dependencies (`directxtex`, `magic-enum`, and `gtest` for C++ unit tests) are declared in `vcpkg.json` and installed automatically by `vcpkg` in manifest mode when configuring CMake.

## Prerequisites

- **CMake** (3.15+)
- **vcpkg** with the `VCPKG_ROOT` environment variable pointing to your `vcpkg` installation
  - **Linux:** Clone and bootstrap `vcpkg` (`git clone https://github.com/microsoft/vcpkg && ./vcpkg/bootstrap-vcpkg.sh -disableMetrics`) and export `VCPKG_ROOT` (the helper script also checks `$HOME/source/vcpkg` and `$HOME/vcpkg`).
  - **Windows:** Install Visual Studio (or Visual Studio Build Tools) with **Desktop development with C++** (the helper script automatically detects Visual Studio's bundled CMake, Ninja, and `vcpkg`, or uses `VCPKG_ROOT` if set).

## Automatic Build via `dotnet build` / `dotnet test`

`TuxDdsLib.csproj` automatically invokes the platform-appropriate build script (`TuxDdsLib/DirectXTexWrapper/build-native.sh` on Linux, `TuxDdsLib/DirectXTexWrapper/build-native.ps1` on Windows) whenever the native library is missing or any C++/CMake input file has changed:

```bash
dotnet build TuxDDS.sln
```

Useful MSBuild properties:
- `-p:BuildNativeWrapper=false` — Skip the native build step completely.
- `-p:SkipNativeTests=false` — Also build and run the C++ unit tests (`ctest`) during `dotnet build`.
- `-p:ForceRebuildNative=true` — Force a rebuild of the native wrapper even if it is up to date.
- `-p:NativeConfiguration=Debug` — Build the Windows wrapper in `Debug` configuration (defaults to `Release`).

## Standalone Script Build (including C++ Unit Tests)

From the repository root:

### Linux (builds `libDirectXTexWrapper.so`)

```bash
./TuxDdsLib/DirectXTexWrapper/build-native.sh
```

This configures and builds the `linux-x64` CMake preset, runs the C++ unit tests via `ctest`, and copies the result to `TuxDdsLib/lib/linux-x64/libDirectXTexWrapper.so`. Pass `--skip-tests` to skip building/running C++ tests.

### Windows (builds `DirectXTexWrapper.dll`)

```powershell
.\TuxDdsLib\DirectXTexWrapper\build-native.ps1
```

This configures and builds the `win-x64` CMake preset (using `x64-windows-static-md` so no extra vcpkg DLLs are needed), runs the C++ unit tests via `ctest`, and copies the result to `TuxDdsLib\lib\win-x64\DirectXTexWrapper.dll`. Pass `-SkipTests` to skip C++ tests.

## Manual CMake Presets

From `TuxDdsLib/DirectXTexWrapper` (with `VCPKG_ROOT` set):

### Linux

```bash
cmake --preset linux-x64
cmake --build --preset linux-x64
ctest --preset linux-x64
mkdir -p ../lib/linux-x64
cp build/linux-x64/bin/libDirectXTexWrapper.so ../lib/linux-x64/
```

### Windows

```powershell
cmake --preset win-x64
cmake --build --preset win-x64
ctest --preset win-x64
New-Item -ItemType Directory -Path ..\lib\win-x64 -Force | Out-Null
Copy-Item build\win-x64\bin\Release\DirectXTexWrapper.dll ..\lib\win-x64\
```
