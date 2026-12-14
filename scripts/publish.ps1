[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [ValidateSet("win-x64", "win-x86", "win-arm64")]
    [string]$Runtime = "win-x64",
    [string]$Version = "1.1.0",
    [switch]$FrameworkDependent,
    [switch]$CompileInstaller
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$projectPath = Join-Path $repoRoot "src\Crow\Crow.csproj"
$pngIconPath = Join-Path $repoRoot "crow-logo.png"
$installerRoot = Join-Path $repoRoot "installer"
$icoPath = Join-Path $installerRoot "crow.ico"
$artifactsRoot = Join-Path $repoRoot "artifacts"
$publishRoot = Join-Path $artifactsRoot "publish\$Runtime"
$setupOutputRoot = Join-Path $artifactsRoot "installer"
$innoScriptPath = Join-Path $installerRoot "crow.iss"
$localInnoCompilerPath = Join-Path $repoRoot ".tools\InnoSetup\ISCC.exe"

function Convert-PngToIco {
    param(
        [Parameter(Mandatory)] [string]$PngPath,
        [Parameter(Mandatory)] [string]$IcoPath
    )

    if (-not (Test-Path -LiteralPath $PngPath)) {
        throw "Icon source not found: $PngPath"
    }

    $pngBytes = [System.IO.File]::ReadAllBytes($PngPath)
    $stream = [System.IO.MemoryStream]::new()
    $writer = [System.IO.BinaryWriter]::new($stream)

    try {
        $writer.Write([UInt16]0)                 # Reserved
        $writer.Write([UInt16]1)                 # ICO
        $writer.Write([UInt16]1)                 # One image
        $writer.Write([byte]0)                   # Width: 256
        $writer.Write([byte]0)                   # Height: 256
        $writer.Write([byte]0)                   # Palette colors
        $writer.Write([byte]0)                   # Reserved
        $writer.Write([UInt16]1)                 # Color planes
        $writer.Write([UInt16]32)                # Bits per pixel
        $writer.Write([UInt32]$pngBytes.Length)  # Image bytes
        $writer.Write([UInt32]22)                # Image offset
        $writer.Write($pngBytes)
        [System.IO.File]::WriteAllBytes($IcoPath, $stream.ToArray())
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

function Get-InnoCompilerPath {
    $command = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $knownPaths = @(
        $localInnoCompilerPath,
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )

    foreach ($path in $knownPaths) {
        if ($path -and (Test-Path -LiteralPath $path)) {
            return $path
        }
    }
    return $null
}

New-Item -ItemType Directory -Force -Path $installerRoot, $publishRoot, $setupOutputRoot | Out-Null
Convert-PngToIco -PngPath $pngIconPath -IcoPath $icoPath

$publishArgs = @(
    "publish", $projectPath,
    "--configuration", $Configuration,
    "--runtime", $Runtime,
    "--output", $publishRoot,
    "-p:ApplicationIcon=$icoPath",
    "-p:DebugType=None",
    "-p:DebugSymbols=false",
    "-p:EnableCompressionInSingleFile=true",
    "-p:InvariantGlobalization=true",
    "-p:PublishReadyToRun=false",
    "-p:PublishSingleFile=true",
    "-p:PublishTrimmed=true",
    "-p:SatelliteResourceLanguages=en-US",
    "-p:TrimMode=full"
)

if ($FrameworkDependent) {
    $publishArgs += "--self-contained"
    $publishArgs += "false"
}
else {
    $publishArgs += "--self-contained"
    $publishArgs += "true"
}

Write-Host "Publishing crow/Crow for $Runtime..."
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$exePath = Join-Path $publishRoot "Crow.exe"
if (-not (Test-Path -LiteralPath $exePath)) {
    throw "Publish succeeded, but Crow.exe was not found at $exePath"
}

$publishedSize = (Get-Item -LiteralPath $exePath).Length
Write-Host ("Published: {0} ({1:N2} MiB)" -f $exePath, ($publishedSize / 1MB))

if ($CompileInstaller) {
    $iscc = Get-InnoCompilerPath
    if (-not $iscc) {
        throw "Inno Setup 6 compiler (ISCC.exe) was not found. Install Inno Setup from https://jrsoftware.org/isinfo.php, then rerun with -CompileInstaller."
    }

    Write-Host "Compiling installer with Inno Setup..."
    & $iscc `
        "/DAppVersion=$Version" `
        "/DRuntime=$Runtime" `
        "/DSourceDir=$publishRoot" `
        "/DOutputDir=$setupOutputRoot" `
        "/DIconFile=$icoPath" `
        $innoScriptPath

    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    Write-Host "Installer output: $setupOutputRoot"
}
else {
    Write-Host "Skipped installer compilation. Rerun with -CompileInstaller after installing Inno Setup 6."
}