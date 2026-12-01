# Compila o K-Subs e coloca o .exe em dist\
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (-not (Test-Path 'recursos\icone.ico')) { & .\ferramentas\gerar-icone.ps1 }

dotnet build KSubs.csproj -c Release -nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação.' }

New-Item -ItemType Directory -Force dist | Out-Null
Copy-Item 'bin\Release\net48\KSubs.exe' 'dist\KSubs.exe' -Force
Write-Host "Pronto: $(Resolve-Path dist\KSubs.exe)"
