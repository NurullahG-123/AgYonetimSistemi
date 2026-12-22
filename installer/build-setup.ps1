# Uygulamayı bağımsız (self-contained) olarak yayımlar ve Inno Setup ile setup.exe üretir.
# Kullanım: powershell -ExecutionPolicy Bypass -File installer\build-setup.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $root 'publish\win-x64'

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
dotnet publish (Join-Path $root 'src\AgYonetim.UI\AgYonetim.UI.csproj') -c Release -r win-x64 --self-contained true -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish başarısız oldu.' }

# Gizli ayar dosyası kurulum paketine girmemeli.
Remove-Item (Join-Path $publish 'appsettings.json') -ErrorAction SilentlyContinue

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı: winget install JRSoftware.InnoSetup' }
& $iscc (Join-Path $PSScriptRoot 'AgYonetimSistemi.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup derlemesi başarısız oldu.' }
Write-Host "Kurulum dosyası: $(Join-Path $PSScriptRoot 'Output')"
