param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

# Paths
$SourceDir = "$PSScriptRoot\..\src\ScreenInk"
$OutputDir = "$PSScriptRoot\..\dist"
$MaxExeSizeMb = 20

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir | Out-Null
}

Write-Host "Publishing ScreenInk in $Configuration mode for $Runtime (framework-dependent single file)..."
dotnet publish "$SourceDir\ScreenInk.csproj" `
    -c $Configuration `
    -r $Runtime `
    --self-contained false `
    /p:PublishSingleFile=true `
    /p:IncludeNativeLibrariesForSelfExtract=false `
    /p:DebugType=None `
    /p:DebugSymbols=false `
    -o $OutputDir

if ($LASTEXITCODE -eq 0) {
    $exePath = Join-Path $OutputDir "ScreenInk.exe"
    if (-not (Test-Path $exePath)) {
        throw "Publish succeeded but $exePath was not found."
    }

    $exeSizeMb = [Math]::Round(((Get-Item $exePath).Length / 1MB), 2)
    Write-Host "Publish successful. Executable is at $exePath ($exeSizeMb MB)." -ForegroundColor Green
    if ($exeSizeMb -gt $MaxExeSizeMb) {
        throw "ScreenInk.exe is $exeSizeMb MB and exceeds the $MaxExeSizeMb MB limit."
    }
} else {
    Write-Host "Publish failed." -ForegroundColor Red
}
