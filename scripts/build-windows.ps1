# Gen Flow — Windows'ta tek komutla .exe derleme
# Gereksinim: .NET 8 SDK (https://dotnet.microsoft.com/download)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Write-Host "Gen Flow derleniyor (win-x64, self-contained WinUI 3)..." -ForegroundColor Cyan
dotnet publish "$root\apps\desktop\GenFlow\GenFlow.csproj" -c Release -r win-x64 -o "$root\publish\GenFlow"
Write-Host ""
Write-Host "Hazır: $root\publish\GenFlow\GenFlow.exe" -ForegroundColor Green
