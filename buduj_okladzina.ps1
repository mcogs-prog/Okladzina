$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

Write-Host "Budowanie OKŁADZINA 3.0.0 (win-x64)..." -ForegroundColor Cyan
dotnet clean
dotnet publish -c Release -r win-x64 --self-contained false

$iscc7 = "C:\Program Files (x86)\Inno Setup 7\ISCC.exe"
$iscc6 = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"

if (Test-Path $iscc7) {
    Write-Host "Tworzenie instalatora (Inno Setup 7)..." -ForegroundColor Cyan
    & $iscc7 .\Okladzina_Setup.iss
} elseif (Test-Path $iscc6) {
    Write-Host "Tworzenie instalatora (Inno Setup 6)..." -ForegroundColor Cyan
    & $iscc6 .\Okladzina_Setup.iss
} else {
    Write-Host "Nie znaleziono Inno Setup. Plik wykonywalny: bin\Release\net8.0-windows\win-x64\publish\Okladzina.exe" -ForegroundColor Yellow
}

Write-Host "Gotowe! Instalator: Installer\OKLADZINA_3.0.0_Setup.exe" -ForegroundColor Green
