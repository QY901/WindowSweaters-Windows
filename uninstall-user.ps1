[CmdletBinding()]
param([string]$InstallDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$destinationRoot = [IO.Path]::GetFullPath($InstallDirectory).TrimEnd([IO.Path]::DirectorySeparatorChar)
$markerPath = Join-Path $destinationRoot '.window-sweaters-install.json'
if (!(Test-Path -LiteralPath $markerPath)) { throw 'No installation marker found; no files were removed.' }
$marker = Get-Content -LiteralPath $markerPath -Raw | ConvertFrom-Json
if ($marker.Product -ne 'WindowSweatersWindows' -or [IO.Path]::GetFullPath($marker.Directory).TrimEnd('\') -ne $destinationRoot) { throw 'Installation marker or directory does not match.' }
$targetExe = Join-Path $destinationRoot 'WindowSweaters.exe'
if (@(Get-Process WindowSweaters -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $targetExe }).Count -gt 0) { throw 'Quit Window Sweaters before uninstalling.' }
$runKeyPath = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Run'
$startupValue = (Get-ItemProperty -LiteralPath $runKeyPath -Name WindowSweatersWindows -ErrorAction SilentlyContinue).WindowSweatersWindows
if ($startupValue -and $startupValue.StartsWith(('"' + $targetExe + '" '), [StringComparison]::OrdinalIgnoreCase)) { Remove-ItemProperty -LiteralPath $runKeyPath -Name WindowSweatersWindows }
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Window Sweaters.lnk'
if (Test-Path -LiteralPath $shortcutPath) {
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $ours = $shortcut.TargetPath -eq $targetExe
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) | Out-Null
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null
    if ($ours) { Remove-Item -LiteralPath $shortcutPath }
}
# Only named application files are removed; unrelated files and user settings stay.
foreach ($fileName in @('WindowSweaters.exe', 'WindowSweaters.ico', 'LICENSE', 'NOTICE.md', 'README.md', 'uninstall-user.ps1', '.window-sweaters-install.json')) {
    $ownedPath = Join-Path $destinationRoot $fileName
    if (Test-Path -LiteralPath $ownedPath -PathType Leaf) { Remove-Item -LiteralPath $ownedPath }
}
if (@(Get-ChildItem -LiteralPath $destinationRoot -Force).Count -eq 0) { Remove-Item -LiteralPath $destinationRoot }
Write-Host 'Uninstalled. Saved settings were preserved.'
