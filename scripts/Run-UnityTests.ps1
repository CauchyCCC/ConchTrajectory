[CmdletBinding()]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $Installed,
    [switch] $Survey,
    [switch] $Menu,
    [switch] $Aim,
    [int] $Seed = 143620
)
$ErrorActionPreference = 'Stop'
if (([int]$Survey.IsPresent + [int]$Menu.IsPresent + [int]$Aim.IsPresent) -gt 1) {
    throw 'Choose at most one of -Survey, -Menu and -Aim.'
}
$Project = Split-Path -Parent $PSScriptRoot
$Pack = Join-Path $Project '.tools\pack\BepInExPack'
$Profile = Join-Path $Project '.cache\Lab\BepInEx'
$LabLog = Join-Path $Profile 'lab.txt'
$Executable = Join-Path $GameDir 'Hollow Knight Silksong.exe'
if (Get-Process -Name 'Hollow Knight Silksong' -ErrorAction SilentlyContinue) { throw 'Game already running.' }
if (!(Test-Path -LiteralPath "$GameDir\winhttp.dll")) { throw 'Install the game-specific loader before running the tests.' }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$out = Join-Path $Project "artifacts\tests\$stamp"
New-Item -ItemType Directory -Path $out,"$Profile\plugins","$Profile\config","$Profile\core" -Force | Out-Null
Copy-Item -Path "$Pack\BepInEx\core\*" -Destination "$Profile\core" -Force
Copy-Item -LiteralPath "$Pack\BepInEx\config\BepInEx.cfg" -Destination "$Profile\config" -Force
Set-Content -LiteralPath "$Profile\config\local.silksong.conchtrajectory.cfg" -Value "[Diagnostics]`r`nLogEvents = true" -Encoding utf8
if (!$Menu) {
    & node "$Project\analysis\Prepare-Rooms.mjs" "$GameDir"
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare local collision fixtures' }
}
$plugin = "$Project\src\bin\Release\netstandard2.1\ConchTrajectory.dll"
if ($Installed) {
    $installedFile = "$GameDir\BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll"
    if ((Get-FileHash -LiteralPath $plugin).Hash -ne (Get-FileHash -LiteralPath $installedFile).Hash) { throw 'Deploy the same release before testing it.' }
    $plugin = $installedFile
}
Copy-Item -LiteralPath $plugin,"$Project\tests\Unity\bin\Release\netstandard2.1\ConchTrajectory.Lab.dll" -Destination "$Profile\plugins" -Force
if ((Get-FileHash -LiteralPath $plugin).Hash -ne (Get-FileHash -LiteralPath "$Profile\plugins\ConchTrajectory.dll").Hash) { throw 'Lab copy differs.' }
Get-FileHash -LiteralPath $plugin | Format-List | Out-File -FilePath "$out\plugin.txt" -Encoding utf8
if (Test-Path -LiteralPath $LabLog) { Move-Item -LiteralPath $LabLog -Destination "$Profile\last-lab.txt" -Force }
$arguments = "-batchmode -force-d3d11 -silent-crashes -ct-lab -logFile ""$out\Player.log"" --doorstop-target-assembly ""$Profile\core\BepInEx.Preloader.dll"""
Write-Host "Unity profile: $Profile"
if ($Menu) { $arguments += " -ct-menu" }
elseif ($Aim) { $arguments += " -ct-aim" }
elseif ($Survey) { $arguments += " -ct-survey -ct-seed $Seed" }
Write-Host "Report: $out"
$process = Start-Process -FilePath $Executable -WorkingDirectory $GameDir -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(210000)) {
    # This is only the batch-mode test process started above. No existing player session is ever closed.
    $process.Kill()
    $process.WaitForExit()
    throw "Test timed out. Inspect $out\Player.log"
}
$evidence = @('LogOutput.log','lab.txt')
if ($Menu) { $evidence += 'options.jpg','entry.jpg','home.jpg','home-en.jpg','profiles.jpg','appearance.jpg','returned.jpg','cutter.jpg','rgb.jpg','keys.jpg','closed.jpg','appearance-en.jpg','keys-en.jpg' }
if ($Menu) { $evidence += 'fade.jpg','fade-en.jpg' }
if (!$Survey -and !$Menu -and !$Aim) { $evidence += 'preview.png','fade-before.png','fade-after.png','fade-later.png' }
if ($Aim) { $evidence += 'aim.png' }
foreach ($name in $evidence) {
    $file = Join-Path $Profile $name
    if ((Test-Path -LiteralPath $file) -and (Get-Item -LiteralPath $file).LastWriteTime -ge (Get-Item -LiteralPath "$out\plugin.txt").LastWriteTime) {
        Copy-Item -LiteralPath $file -Destination $out
    }
}
if (!(Test-Path -LiteralPath "$out\lab.txt")) { throw "Lab failed to load. Inspect $out\Player.log" }
Get-Content -LiteralPath "$out\lab.txt" -Tail 5
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath "$out\lab.txt" -Pattern '^PASS ' -Quiet)) {
    throw "Unity test failed with code $($process.ExitCode). Inspect $out"
}
if (Select-String -LiteralPath "$out\LogOutput.log" -Pattern '\[(Warning|Error|Fatal)\s*:ConchTrajectory\]' -Quiet) {
    throw "Mod logged a warning or error. Inspect $out\LogOutput.log"
}
