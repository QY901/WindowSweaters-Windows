[CmdletBinding()]
param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'obj/asset-preview' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe' }
$toolsDirectory = Join-Path $PSScriptRoot 'obj/tools'
New-Item -ItemType Directory -Path $toolsDirectory -Force | Out-Null
$runner = Join-Path $toolsDirectory 'AssetPreview.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'tests/ThemePreview.cs'
$sources += Join-Path $PSScriptRoot 'tests/AssetPreview.cs'
& $compiler /nologo /target:exe /platform:anycpu /optimize+ /utf8output /main:WindowSweaters.AssetPreview ("/out:" + $runner) /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll @sources
if ($LASTEXITCODE -ne 0) { throw 'Preview compilation failed.' }
$destination = [IO.Path]::GetFullPath($OutputDirectory)
& $runner $destination
if ($LASTEXITCODE -ne 0) { throw 'Preview rendering failed.' }
Write-Host ('Rendered: ' + $destination)
