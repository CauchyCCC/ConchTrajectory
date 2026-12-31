[CmdletBinding()]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $InstallLoader
)
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
$Pack = Join-Path $Project '.tools\pack\BepInExPack'
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
if (!(Test-Path -LiteralPath "$GameDir\Hollow Knight Silksong.exe")) { throw 'Invalid game folder.' }
if (Get-Process -Name 'Hollow Knight Silksong' -ErrorAction SilentlyContinue) { throw 'Close the game before deployment.' }
$build = Join-Path $Project 'src\bin\Release\netstandard2.1\ConchTrajectory.dll'
if (!(Test-Path -LiteralPath $build)) { throw 'Build the plugin first.' }
$manifest = Join-Path $Project 'artifacts\installed.json'
New-Item -ItemType Directory -Path (Split-Path -Parent $manifest) -Force | Out-Null
$owned = @{}
if (Test-Path -LiteralPath $manifest) {
    $record = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    if ($record.game -ne $GameDir) { throw 'Deployment record belongs to another game folder.' }
    foreach ($entry in $record.files) { $owned[$entry.relative] = $entry.sha256 }
}
$plugin = 'BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll'
$plan = [ordered]@{}
if (!(Test-Path -LiteralPath "$GameDir\BepInEx\core\BepInEx.dll")) {
    if (!$InstallLoader) { throw 'No loader. Use -InstallLoader to install the official Windows files.' }
    foreach ($file in Get-ChildItem -File -LiteralPath "$Pack\BepInEx\core") {
        $plan["BepInEx\core\$($file.Name)"] = $file.FullName
    }
    foreach ($name in 'BepInEx\config\BepInEx.cfg','doorstop_config.ini','.doorstop_version','steam_appid.txt','winhttp.dll') {
        $plan[$name] = Join-Path $Pack $name
    }
}
$plan[$plugin] = $build
function Save-InstallationRecord {
    $files = @($owned.Keys | Sort-Object | ForEach-Object { @{ relative = $_; sha256 = $owned[$_] } })
    @{ game = $GameDir; files = $files } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifest -Encoding UTF8
}
foreach ($rel in $plan.Keys) {
    $target = Join-Path $GameDir $rel
    if (!(Test-Path -LiteralPath $plan[$rel] -PathType Leaf)) { throw "Missing file for $rel" }
    if (Test-Path -LiteralPath $target) {
        $actual = (Get-FileHash -LiteralPath $target).Hash
        if ($actual -eq (Get-FileHash -LiteralPath $plan[$rel]).Hash) { continue }
        if ($rel -ne $plugin -or $owned[$rel] -ne $actual) { throw "Refusing to overwrite existing $rel" }
    }
}
foreach ($rel in $plan.Keys) {
    $target = Join-Path $GameDir $rel
    $hash = (Get-FileHash -LiteralPath $plan[$rel]).Hash
    if ((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target).Hash -eq $hash) { continue }
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    if ($rel -eq $plugin -and (Test-Path -LiteralPath $target)) {
        $backup = Join-Path $Project "artifacts\previous\$($owned[$rel])"
        New-Item -ItemType Directory -Path $backup -Force | Out-Null
        Copy-Item -LiteralPath $target -Destination $backup
    }
    Copy-Item -LiteralPath $plan[$rel] -Destination $target
    if ((Get-FileHash -LiteralPath $target).Hash -ne $hash) { throw "Verification failed for $rel" }
    $owned[$rel] = $hash
    Save-InstallationRecord
    Write-Host "Installed $rel"
}
Get-FileHash -LiteralPath (Join-Path $GameDir $plugin) | Format-List
