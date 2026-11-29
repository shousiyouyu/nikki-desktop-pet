param([string]$OutputDirectory=(Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'build-installer.ps1') -OutputDirectory $OutputDirectory
