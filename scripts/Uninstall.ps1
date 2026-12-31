[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $IncludeLoader
)
# Only files recorded by Deploy.ps1 with matching hashes are moved. No recursive deletion.
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
$manifest = Join-Path $Project 'artifacts\installed.json'
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
if (!(Test-Path -LiteralPath "$GameDir\Hollow Knight Silksong.exe" -PathType Leaf)) { throw 'Invalid game folder.' }
if (Get-Process -Name 'Hollow Knight Silksong' -ErrorAction SilentlyContinue) { throw 'Close Silksong first.' }
if (!(Test-Path -LiteralPath $manifest)) { throw 'No installation record found.' }
$record = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
if ($record.game -ne $GameDir) { throw 'Installation record does not match the game folder.' }
$plugin = 'BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll'
$plan = @($record.files | Where-Object { $_.relative -eq $plugin -or $IncludeLoader })
if ($IncludeLoader) {
    foreach ($sub in 'plugins','patchers') {
        $folder = Join-Path $GameDir "BepInEx\$sub"
        if (Test-Path -LiteralPath $folder) {
            $other = Get-ChildItem -LiteralPath $folder -File -Recurse -Filter '*.dll' |
                Where-Object { $_.FullName -ne (Join-Path $GameDir $plugin) }
            if ($other) { throw 'Other plugins or patchers are present. Uninstall only ConchTrajectory.' }
        }
    }
}
$archive = Join-Path $Project ("artifacts\removed\" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$done = @()
foreach ($entry in $plan) {
    $rel = $entry.relative
    $allowed = $rel -eq $plugin -or $rel -in @('winhttp.dll','steam_appid.txt','.doorstop_version','doorstop_config.ini','BepInEx\config\BepInEx.cfg') -or
        ($rel -match '^BepInEx\\core\\[A-Za-z0-9._-]+\.(dll|xml)$' -and (Test-Path -LiteralPath "$Project\.tools\pack\BepInExPack\$rel" -PathType Leaf))
    if (!$allowed) { throw "Unexpected install record $rel" }
    $file = [IO.Path]::GetFullPath((Join-Path $GameDir $rel))
    if (!$file.StartsWith($GameDir + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid installation record' }
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
    if ((Get-FileHash -LiteralPath $file).Hash -ne $entry.sha256) {
        if ($rel -eq 'BepInEx\config\BepInEx.cfg') { Write-Warning "Preserving changed $rel"; continue }
        throw "Changed file, aborting before moving anything: $rel"
    }
    $done += $rel
}
if ($done.Count -eq 0) { Write-Host 'No managed files to uninstall.'; return }
if ($PSCmdlet.ShouldProcess($GameDir, "Move $($done.Count) files to $archive")) {
    New-Item -ItemType Directory -Path $archive -Force | Out-Null
    Copy-Item -LiteralPath $manifest -Destination $archive
    foreach ($rel in $done) {
        $target = Join-Path $archive $rel
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Move-Item -LiteralPath (Join-Path $GameDir $rel) -Destination $target
    }
    $record.files = @($record.files | Where-Object { $_.relative -notin $done })
    $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifest -Encoding UTF8
    Write-Host "Backup retained at $archive"
}
