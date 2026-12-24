<#
.SYNOPSIS
  Pati'yi test eder, yayınlar ve kurulum dosyasını üretir.
.EXAMPLE
  ./build.ps1 -Version 1.0.0
#>
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')] [string] $Version = '1.0.0',
    [switch] $SkipInstaller
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Invoke-Checked([scriptblock] $Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Komut başarısız oldu (çıkış kodu $LASTEXITCODE): $Command" }
}

Invoke-Checked { dotnet restore Pati.slnx --locked-mode }
Invoke-Checked { dotnet build Pati.slnx -c Release --no-restore "-p:Version=$Version" }
Invoke-Checked { dotnet test Pati.slnx -c Release --no-build }

if (Test-Path artifacts/publish) { Remove-Item artifacts/publish -Recurse -Force }
Invoke-Checked { dotnet publish src/Pati.App -c Release -r win-x64 --self-contained true -o artifacts/publish "-p:Version=$Version" -p:DebugType=none }

if (-not $SkipInstaller) {
    $iscc = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 bulunamadı. Kurmak için: winget install JRSoftware.InnoSetup' }
    Invoke-Checked { & $iscc /Qp "/DAppVersion=$Version" installer/Pati.iss }

    $setup = "artifacts/installer/Pati-Setup-$Version.exe"
    $hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  Pati-Setup-$Version.exe" | Out-File "$setup.sha256" -Encoding ascii
    Write-Host "Hazır: $setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB)"
}
