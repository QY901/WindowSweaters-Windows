[CmdletBinding()]
param(
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs/WindowSweatersWindows'),
    [switch]$NoShortcut,
    [switch]$NoLaunch
)
$ErrorActionPreference = 'Stop'
$sourceRoot = if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'portable/WindowSweaters.exe')) { Join-Path $PSScriptRoot 'portable' } else { $PSScriptRoot }
$destinationRoot = [IO.Path]::GetFullPath($InstallDirectory).TrimEnd([IO.Path]::DirectorySeparatorChar)
if ($destinationRoot -eq [IO.Path]::GetPathRoot($destinationRoot).TrimEnd('\') -or $destinationRoot -eq [IO.Path]::GetFullPath($env:USERPROFILE).TrimEnd('\')) { throw 'Choose a dedicated application folder.' }
if ($destinationRoot -eq [IO.Path]::GetFullPath($sourceRoot).TrimEnd('\')) { throw 'Source and installation folder must differ.' }
$markerPath = Join-Path $destinationRoot '.window-sweaters-install.json'
$ownedFiles = @('WindowSweaters.exe', 'WindowSweaters.ico', 'LICENSE', 'NOTICE.md', 'README.md', 'uninstall-user.ps1')
if (Test-Path -LiteralPath $markerPath) {
    $marker = Get-Content -LiteralPath $markerPath -Raw | ConvertFrom-Json
    if ($marker.Product -ne 'WindowSweatersWindows') { throw 'Installation marker does not match.' }
} else {
    foreach ($fileName in $ownedFiles) {
        if (Test-Path -LiteralPath (Join-Path $destinationRoot $fileName)) { throw ('Refusing to replace an unmanaged file: ' + $fileName) }
    }
}
$existingExe = Join-Path $destinationRoot 'WindowSweaters.exe'
$runningProcesses = @(Get-Process WindowSweaters -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $existingExe })
if ($runningProcesses.Count -gt 0) { throw 'Quit the installed Window Sweaters instance before upgrading.' }
New-Item -ItemType Directory -Force -Path $destinationRoot | Out-Null
foreach ($fileName in @('WindowSweaters.exe', 'WindowSweaters.ico', 'LICENSE', 'NOTICE.md', 'README.md')) {
    Copy-Item -LiteralPath (Join-Path $sourceRoot $fileName) -Destination (Join-Path $destinationRoot $fileName) -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall-user.ps1') -Destination (Join-Path $destinationRoot 'uninstall-user.ps1') -Force
@{ Product = 'WindowSweatersWindows'; Version = (Get-Item -LiteralPath (Join-Path $sourceRoot 'WindowSweaters.exe')).VersionInfo.FileVersion; Directory = $destinationRoot } | ConvertTo-Json | Set-Content -LiteralPath $markerPath -Encoding UTF8
if (!$NoShortcut) {
    $shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'Window Sweaters.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = Join-Path $destinationRoot 'WindowSweaters.exe'
    $shortcut.WorkingDirectory = $destinationRoot
    $shortcut.IconLocation = Join-Path $destinationRoot 'WindowSweaters.ico'
    $shortcut.Description = 'Knitted window borders for Windows'
    $shortcut.Save()
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) | Out-Null
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null
}
Write-Host ('Installed: ' + $destinationRoot)
if (!$NoLaunch) { Start-Process -FilePath (Join-Path $destinationRoot 'WindowSweaters.exe') -WorkingDirectory $destinationRoot -WindowStyle Hidden }
