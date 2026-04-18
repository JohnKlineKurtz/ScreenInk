param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

# Paths
$SourceDir = "$PSScriptRoot\..\src\ScreenInk"
$OutputDir = "$PSScriptRoot\..\publish"

Write-Host "Publishing ScreenInk in $Configuration mode for $Runtime..."
dotnet publish "$SourceDir\ScreenInk.csproj" -c $Configuration -r $Runtime --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true -o $OutputDir

if ($LASTEXITCODE -eq 0) {
    Write-Host "Publish successful. Executable is at $OutputDir" -ForegroundColor Green
} else {
    Write-Host "Publish failed." -ForegroundColor Red
}
