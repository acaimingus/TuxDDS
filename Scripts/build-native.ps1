[CmdletBinding()]
param(
    [ValidateSet("Release", "Debug")]
    [string]$Configuration = "Release",

    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$wrapperDir = Join-Path $repoRoot "TuxDdsLib\DirectXTexWrapper"
$outputLibDir = Join-Path $repoRoot "TuxDdsLib\lib\win-x64"

function Find-VisualStudioInstall {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $installPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2>$null
        if ($installPath -and (Test-Path $installPath)) {
            return $installPath.Trim()
        }
    }

    $candidates = Get-ChildItem "C:\Program Files\Microsoft Visual Studio\*\*" -Directory -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending
    foreach ($candidate in $candidates) {
        if (Test-Path (Join-Path $candidate.FullName "VC\Tools\MSVC")) {
            return $candidate.FullName
        }
    }
    return $null
}

function Import-VsDevEnvironment {
    param([string]$VsInstallPath)

    $vsDevCmd = Join-Path $VsInstallPath "Common7\Tools\VsDevCmd.bat"
    if (-not (Test-Path $vsDevCmd)) {
        throw "VsDevCmd.bat not found at '$vsDevCmd'."
    }

    $envLines = & cmd.exe /d /s /c "`"$vsDevCmd`" -arch=x64 -host_arch=x64 -no_logo >nul && set"
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to initialize Visual Studio developer environment."
    }

    foreach ($line in $envLines) {
        if ($line -match '^([^=]+)=(.*)$') {
            [System.Environment]::SetEnvironmentVariable($matches[1], $matches[2], "Process")
        }
    }
}

$vsInstall = Find-VisualStudioInstall

# Ensure MSVC compiler (cl.exe) is available in PATH
if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) {
    if (-not $vsInstall) {
        throw "MSVC compiler (cl.exe) was not found. Install Visual Studio or Visual Studio Build Tools with 'Desktop development with C++'."
    }
    Write-Host "Initializing Visual Studio x64 environment from $vsInstall..."
    Import-VsDevEnvironment -VsInstallPath $vsInstall
}

# Ensure CMake and Ninja are on PATH (falling back to Visual Studio bundled tools)
if ($vsInstall) {
    $vsCmakeBin = Join-Path $vsInstall "Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin"
    $vsNinjaBin = Join-Path $vsInstall "Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja"
    if (-not (Get-Command cmake -ErrorAction SilentlyContinue) -and (Test-Path $vsCmakeBin)) {
        $env:PATH = "$vsCmakeBin;$env:PATH"
    }
    if (-not (Get-Command ninja -ErrorAction SilentlyContinue) -and (Test-Path $vsNinjaBin)) {
        $env:PATH = "$vsNinjaBin;$env:PATH"
    }
}

$cmakeCmd = Get-Command cmake -ErrorAction SilentlyContinue
if (-not $cmakeCmd) {
    throw "CMake was not found. Install CMake or the Visual Studio C++ CMake tools."
}
$cmakeExe = $cmakeCmd.Source
$ctestExe = Join-Path (Split-Path -Parent $cmakeExe) "ctest.exe"

if (-not (Get-Command ninja -ErrorAction SilentlyContinue)) {
    throw "Ninja was not found. Install Ninja or the Visual Studio C++ CMake tools."
}

# Locate VCPKG_ROOT
if (-not $env:VCPKG_ROOT -or -not (Test-Path (Join-Path $env:VCPKG_ROOT "scripts\buildsystems\vcpkg.cmake"))) {
    $vcpkgCandidates = @()
    if ($vsInstall) {
        $vcpkgCandidates += (Join-Path $vsInstall "VC\vcpkg")
    }
    $vcpkgCandidates += @(
        (Join-Path $HOME "source\vcpkg"),
        (Join-Path $HOME "vcpkg"),
        "C:\vcpkg"
    )

    $resolvedVcpkg = $vcpkgCandidates | Where-Object { Test-Path (Join-Path $_ "scripts\buildsystems\vcpkg.cmake") } | Select-Object -First 1
    if (-not $resolvedVcpkg) {
        throw "vcpkg was not found. Set the VCPKG_ROOT environment variable or install vcpkg (e.g. via Visual Studio Installer)."
    }
    $env:VCPKG_ROOT = $resolvedVcpkg
}

Write-Host "Using CMake:      $cmakeExe"
Write-Host "Using VCPKG_ROOT: $env:VCPKG_ROOT"
Write-Host "Configuration:    $Configuration"

# Self-heal stale CMakeCache.txt when Visual Studio updates its MSVC toolset version/path
$buildDir = Join-Path $wrapperDir "build\win-x64"
$cmakeCache = Join-Path $buildDir "CMakeCache.txt"
if (Test-Path $cmakeCache) {
    $cachedCompilerLine = Select-String -Path $cmakeCache -Pattern '^CMAKE_CXX_COMPILER:FILEPATH=(.+)$' | Select-Object -First 1
    if ($cachedCompilerLine) {
        $cachedCompiler = $cachedCompilerLine.Matches[0].Groups[1].Value.Trim()
        if ($cachedCompiler -and -not (Test-Path $cachedCompiler)) {
            Write-Host "Cached C++ compiler '$cachedCompiler' no longer exists (Visual Studio update detected). Clearing stale CMake build cache..."
            Remove-Item -Path $buildDir -Recurse -Force
        }
    }
}

Push-Location $wrapperDir
try {
    $configureArgs = @("--preset", "win-x64")
    if ($SkipTests) {
        $configureArgs += "-DBUILD_TESTING=OFF"
    } else {
        $configureArgs += "-DBUILD_TESTING=ON"
    }

    & $cmakeExe @configureArgs
    if ($LASTEXITCODE -ne 0) {
        throw "CMake configure failed with exit code $LASTEXITCODE."
    }

    & $cmakeExe --build --preset win-x64 --config $Configuration
    if ($LASTEXITCODE -ne 0) {
        throw "CMake build failed with exit code $LASTEXITCODE."
    }

    if (-not $SkipTests) {
        & $ctestExe --preset win-x64 -C $Configuration
        if ($LASTEXITCODE -ne 0) {
            throw "C++ unit tests failed with exit code $LASTEXITCODE."
        }
    }
} finally {
    Pop-Location
}

$builtDll = Join-Path $wrapperDir "build\win-x64\bin\$Configuration\DirectXTexWrapper.dll"
if (-not (Test-Path $builtDll)) {
    throw "Expected built DLL not found at '$builtDll'."
}

$destDll = Join-Path $outputLibDir "DirectXTexWrapper.dll"
New-Item -ItemType Directory -Path $outputLibDir -Force | Out-Null
Copy-Item -Path $builtDll -Destination $destDll -Force
(Get-Item $destDll).LastWriteTime = Get-Date

Write-Host "Copied DirectXTexWrapper.dll to $outputLibDir"
