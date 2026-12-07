[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$exe = Join-Path $PSScriptRoot 'portable/WindowSweaters.exe'
$report = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'obj/validation/results.json') -Raw | ConvertFrom-Json
$exeHash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$sourceHashes = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -File | Sort-Object Name | ForEach-Object { $_.Name + ':' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash })
$sourceHasher = [Security.Cryptography.SHA256]::Create()
try { $sourceSignature = [BitConverter]::ToString($sourceHasher.ComputeHash([Text.Encoding]::UTF8.GetBytes(($sourceHashes -join "`n")))).Replace('-', '') } finally { $sourceHasher.Dispose() }
if (!$report.Passed -or $report.Checks.Count -lt 45 -or $report.ExecutableSha256 -ne $exeHash -or $report.RuntimeSourceSha256 -ne $sourceSignature) {
    throw 'Build and run verify.ps1 against the current source and executable before packaging.'
}
$version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion -replace '\.0$', ''
$prefix = 'WindowSweaters-Windows-v' + $version
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$stage = Join-Path $PSScriptRoot ('obj/package/' + [Guid]::NewGuid().ToString('N'))
$portableRoot = Join-Path $stage ($prefix + '-win-portable')
$sourceRoot = Join-Path $stage ($prefix + '-source')
New-Item -ItemType Directory -Path $portableRoot, $sourceRoot -Force | Out-Null
foreach ($name in @('WindowSweaters.exe', 'README.md', 'LICENSE', 'NOTICE.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('portable/' + $name)) -Destination $portableRoot
}
Set-Content -LiteralPath (Join-Path $portableRoot 'SHA256SUMS.txt') -Encoding ASCII -Value ($exeHash + '  WindowSweaters.exe')
foreach ($name in @('README.md', 'README.en.md', 'PORTABLE-README.md', 'CHANGELOG.md', 'LICENSE', 'NOTICE.md', '.gitignore', '.gitattributes', 'WindowSweaters.csproj', 'build.ps1', 'build-icon.ps1', 'render-assets.ps1', 'verify.ps1', 'package.ps1', 'install-user.ps1', 'uninstall-user.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $sourceRoot
}
foreach ($group in @(@{ Directory = 'src'; Filters = @('*.cs', 'app.manifest') }, @{ Directory = 'tests'; Filters = @('*.cs') }, @{ Directory = 'presets'; Filters = @('*.json') })) {
    $destination = Join-Path $sourceRoot $group.Directory
    New-Item -ItemType Directory -Path $destination | Out-Null
    foreach ($filter in $group.Filters) {
        Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $group.Directory) -Filter $filter -File | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $destination
        }
    }
}
foreach ($directory in @('assets', 'docs', '.github')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $directory) -Destination $sourceRoot -Recurse
}
# ZipFile includes repository dotfiles; inputs above use an explicit allowlist.
$archives = @()
foreach ($root in @($portableRoot, $sourceRoot)) {
    $destination = Join-Path $out ((Split-Path $root -Leaf) + '.zip')
    $pending = $destination + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    $archive = [IO.Compression.ZipFile]::Open($pending, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in (Get-ChildItem -LiteralPath $root -Recurse -File -Force | Sort-Object FullName)) {
            $relative = $file.FullName.Substring($root.Length + 1).Replace('\', '/')
            $entryName = (Split-Path $root -Leaf) + '/' + $relative
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
    Move-Item -LiteralPath $pending -Destination $destination -Force
    $archives += $destination
    Write-Host ('Packaged: ' + $destination)
}
$archiveHashes = @($archives | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash + '  ' + [IO.Path]::GetFileName($_) })
Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding ASCII -Value $archiveHashes
