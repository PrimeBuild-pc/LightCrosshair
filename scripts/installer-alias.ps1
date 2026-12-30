param([Parameter(Mandatory)][string]$Version)
# The README download button points to releases/latest/download/LightCrosshair-Installer.exe.
# Run after compiling the installer and attach both output files when creating the GitHub release:
# published releases are immutable, so they cannot be added later.
$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot '../setup/Output'
$alias = Join-Path $output 'LightCrosshair-Installer.exe'
Copy-Item -LiteralPath (Join-Path $output "LightCrosshair-Setup-$Version.exe") -Destination $alias -Force
$hash = (Get-FileHash -LiteralPath $alias -Algorithm SHA256).Hash
Set-Content -LiteralPath "$alias.sha256" -Value "$hash  LightCrosshair-Installer.exe" -Encoding ascii
Write-Host "Prepared $alias"
