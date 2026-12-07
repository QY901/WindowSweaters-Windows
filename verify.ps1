$ErrorActionPreference = 'Stop'
$executablePath = Join-Path $PSScriptRoot 'portable/WindowSweaters.exe'
$validationPath = Join-Path $PSScriptRoot 'obj/validation'
$testPath = Join-Path $PSScriptRoot 'obj/tests'
New-Item -ItemType Directory -Path $testPath -Force | Out-Null
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $compilerPath)) { $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe' }
$testExecutable = Join-Path $testPath 'WindowSweaters.Tests.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src'), (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File | ForEach-Object { $_.FullName })
$compilerArgs = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/main:WindowSweaters.VerificationRunner', ('/out:' + $testExecutable), ('/win32manifest:' + (Join-Path $PSScriptRoot 'src/app.manifest')), '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Runtime.Serialization.dll')
& $compilerPath @compilerArgs @sources
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
$verificationStart = New-Object Diagnostics.ProcessStartInfo
$verificationStart.FileName = $testExecutable
$verificationStart.Arguments = '--verify "' + $validationPath + '" "' + $executablePath + '"'
$verificationStart.UseShellExecute = $false
$verificationProcess = [Diagnostics.Process]::Start($verificationStart)
$verificationProcess.WaitForExit()
$report = Get-Content -LiteralPath (Join-Path $validationPath 'results.json') -Raw | ConvertFrom-Json
if ($verificationProcess.ExitCode -ne 0 -or !$report.Passed) { throw 'Verification failed. See obj/validation/results.json.' }
$installTestPath = Join-Path $validationPath ('sandbox/installation test ' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $installTestPath | Out-Null
Set-Content -LiteralPath (Join-Path $installTestPath 'unrelated.txt') -Value 'Retain this unrelated file.'
function Add-InstallCheck([string]$Name, [scriptblock]$Action) {
    try { & $Action; $script:report.Checks += [pscustomobject]@{ Name = $Name; Passed = $true; Detail = 'OK' } }
    catch { $script:report.Checks += [pscustomobject]@{ Name = $Name; Passed = $false; Detail = $_.Exception.Message }; $script:report.Passed = $false }
}
Add-InstallCheck 'User installer copies the executable without shortcuts or startup changes' {
    & (Join-Path $PSScriptRoot 'install-user.ps1') -InstallDirectory $installTestPath -NoShortcut -NoLaunch
    if ((Get-FileHash -LiteralPath (Join-Path $installTestPath 'WindowSweaters.exe')).Hash -ne (Get-FileHash -LiteralPath $executablePath).Hash) { throw 'Installed executable hash differs.' }
}
Add-InstallCheck 'Managed installation can be upgraded in place' {
    & (Join-Path $PSScriptRoot 'install-user.ps1') -InstallDirectory $installTestPath -NoShortcut -NoLaunch
    if (!(Test-Path -LiteralPath (Join-Path $installTestPath 'unrelated.txt'))) { throw 'Upgrade removed unrelated data.' }
}
Add-InstallCheck 'Uninstaller preserves unrelated files and removes owned executable' {
    & (Join-Path $PSScriptRoot 'uninstall-user.ps1') -InstallDirectory $installTestPath
    if (!(Test-Path -LiteralPath (Join-Path $installTestPath 'unrelated.txt')) -or (Test-Path -LiteralPath (Join-Path $installTestPath 'WindowSweaters.exe'))) { throw 'Uninstall ownership check failed.' }
}
Add-InstallCheck 'Installer refuses an unmanaged executable collision' {
    $collisionPath = Join-Path $validationPath 'sandbox/unmanaged installation'
    New-Item -ItemType Directory -Force -Path $collisionPath | Out-Null
    $collisionExe = Join-Path $collisionPath 'WindowSweaters.exe'
    Set-Content -LiteralPath $collisionExe -Value 'Unmanaged application.'
    $beforeHash = (Get-FileHash -LiteralPath $collisionExe).Hash
    $rejected = $false
    try { & (Join-Path $PSScriptRoot 'install-user.ps1') -InstallDirectory $collisionPath -NoShortcut -NoLaunch } catch { $rejected = $true }
    if (!$rejected -or (Get-FileHash -LiteralPath $collisionExe).Hash -ne $beforeHash) { throw 'Unmanaged file was overwritten.' }
}
$report | Add-Member -NotePropertyName ExecutableSha256 -NotePropertyValue (Get-FileHash -LiteralPath $executablePath -Algorithm SHA256).Hash -Force
$sourceHashes = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -File | Sort-Object Name | ForEach-Object { $_.Name + ':' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash })
$sourceHasher = [Security.Cryptography.SHA256]::Create()
try { $sourceSignature = [BitConverter]::ToString($sourceHasher.ComputeHash([Text.Encoding]::UTF8.GetBytes(($sourceHashes -join "`n")))).Replace('-', '') } finally { $sourceHasher.Dispose() }
$report | Add-Member -NotePropertyName RuntimeSourceSha256 -NotePropertyValue $sourceSignature -Force
$report | Add-Member -NotePropertyName Version -NotePropertyValue (Get-Item -LiteralPath $executablePath).VersionInfo.FileVersion -Force
$report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $validationPath 'results.json') -Encoding UTF8
$report.Checks | Select-Object Name, Passed, Detail | Format-Table -AutoSize
if (!$report.Passed) { throw 'Installer verification failed. See obj/validation/results.json.' }
Write-Host ('Passed ' + $report.Checks.Count + ' checks.')
