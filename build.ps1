$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $compilerPath)) {
    $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
}
if (!(Test-Path -LiteralPath $compilerPath)) { throw '.NET Framework 4.x compiler was not found.' }
$portablePath = Join-Path $projectRoot 'portable'
New-Item -ItemType Directory -Force -Path $portablePath | Out-Null
& (Join-Path $projectRoot 'build-icon.ps1') -OutputPath (Join-Path $portablePath 'WindowSweaters.ico')
$sourcePaths = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$compilerArgs = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output',
    ('/out:' + (Join-Path $portablePath 'WindowSweaters.exe')),
    ('/win32manifest:' + (Join-Path $projectRoot 'src/app.manifest')),
    ('/win32icon:' + (Join-Path $portablePath 'WindowSweaters.ico')),
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', '/reference:System.Runtime.Serialization.dll')
& $compilerPath @compilerArgs @sourcePaths
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination $portablePath -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'NOTICE.md') -Destination $portablePath -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'PORTABLE-README.md') -Destination (Join-Path $portablePath 'README.md') -Force
foreach ($scriptName in @('install-user.ps1', 'uninstall-user.ps1')) { Copy-Item -LiteralPath (Join-Path $projectRoot $scriptName) -Destination $portablePath -Force }
Write-Host ('Built: ' + (Join-Path $portablePath 'WindowSweaters.exe'))
