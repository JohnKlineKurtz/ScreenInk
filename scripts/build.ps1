param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

# Paths
$SourceDir = "$PSScriptRoot\..\src\ScreenInk"

Write-Host "Building ScreenInk in $Configuration mode..."
dotnet build "$SourceDir\ScreenInk.csproj" -c $Configuration

if ($LASTEXITCODE -eq 0) {
    Write-Host "Build successful." -ForegroundColor Green
} else {
    Write-Host "Build failed." -ForegroundColor Red
}
