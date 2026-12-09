#Requires -Version 7.0
<#
Package a BetterInteractions release zip.

Usage:
  pwsh -File tools/package-release.ps1 -Tag v1.0.0 [-Dll <path>] [-OutDir dist]
#>
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [string]$Dll = 'src/BetterInteractions/bin/Release/net6.0/BetterInteractions.dll',
    [string]$OutDir = 'dist'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root

if ($Tag -notmatch '^v\d+\.\d+\.\d+$') { throw "Tag must look like v1.2.3 (got '$Tag')" }
$version = $Tag.Substring(1)
$plugin = Get-Content 'src/BetterInteractions/Plugin.cs' -Raw -Encoding UTF8
if ($plugin -notmatch 'const string PluginVersion = "([^"]+)"') { throw 'PluginVersion not found' }
if ($Matches[1] -ne $version) { throw "Tag $Tag does not match PluginVersion $($Matches[1])" }
if (-not (Test-Path -LiteralPath $Dll)) { throw "Built DLL not found: $Dll" }

$asm = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $Dll).Path)
if ($asm.Version.ToString() -ne "$version.0") { throw "DLL version $($asm.Version) does not match $version.0" }

$zip = Join-Path $OutDir "BetterInteractions-$version.zip"
$stage = Join-Path $OutDir "BetterInteractions-$version"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
if (Test-Path $zip) { Remove-Item -Force $zip }
New-Item -ItemType Directory -Force (Join-Path $stage 'BepInEx/plugins/BetterInteractions') | Out-Null
Copy-Item -LiteralPath $Dll -Destination (Join-Path $stage 'BepInEx/plugins/BetterInteractions/BetterInteractions.dll')
Copy-Item -LiteralPath 'README.md' -Destination $stage
Copy-Item -LiteralPath 'LICENSE' -Destination $stage
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash
"Created $zip"
"SHA256 $hash"
