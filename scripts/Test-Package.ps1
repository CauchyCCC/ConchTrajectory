[CmdletBinding()]
param([string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong')
# Check the two archives in isolation, including a full deploy, removal and recovery
# on an empty fixture. This script never starts the game or installs to the Steam tree.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"
$version = [Reflection.AssemblyName]::GetAssemblyName("$Project\src\bin\Release\netstandard2.1\ConchTrajectory.dll").Version.ToString(3)
$base = Join-Path $Project "artifacts\ConchTrajectory-$version"
$parent = Join-Path $Project '.cache\package-tests'
$fixture = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$src = Join-Path $fixture 'source'
$archive = Join-Path $fixture 'package'
$dummy = Join-Path $fixture 'fixture-game'
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
if (!(Resolve-Path -LiteralPath $fixture).Path.StartsWith((Resolve-Path -LiteralPath $parent).Path + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Invalid test path'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory("$base-source.zip",$src)
[IO.Compression.ZipFile]::ExtractToDirectory("$base.zip",$archive)
if (@(Get-ChildItem -LiteralPath $src -File -Recurse -Force | Where-Object { $_.Extension -in '.dll','.exe','.bundle','.zip','.pdb','.assets','.tsv' }).Count) {
    throw 'Unexpected binary or game fixture in source package'
}
if (@(Get-ChildItem -LiteralPath $archive -File -Recurse -Force).Count -ne 3) { throw 'Unexpected release payload' }
$licenseHash = (Get-FileHash -LiteralPath "$Project\LICENSE").Hash
foreach ($folder in $src, $archive) {
    if ((Get-FileHash -LiteralPath "$folder\LICENSE").Hash -ne $licenseHash) {
        throw "License mismatch in $folder"
    }
}
$captures = 'fade-before.png','fade-after.png','fade-later.png'
foreach ($file in @('cover.jpg','preview.png') + $captures) {
    if ((Get-FileHash -LiteralPath "$src\docs\$file").Hash -ne (Get-FileHash -LiteralPath "$Project\docs\$file").Hash) {
        throw "Missing or changed image in docs/$file"
    }
}
foreach ($name in 'README.md','README.zh.md') {
    $text = Get-Content -LiteralPath "$src\$name" -Raw
    if (!$text.Contains('(docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)') -or
        !$text.Contains("releases/download/v$version/ConchTrajectory-$version.zip")) { throw "Invalid cover or installer link in $name" }
    foreach ($file in $captures) {
        if (!$text.Contains("(docs/$file)")) { throw "Missing $file in $name" }
    }
    foreach ($binding in 'F7','DoubleL3','HoldL3','AimEnabled','[Deflected]','[Conchcutter]','FadeStrength') {
        if (!$text.Contains($binding)) { throw "Missing $binding in $name" }
    }
}
$guide = Get-Content -LiteralPath "$archive\ConchTrajectory-README.txt" -Raw
if (!$guide.StartsWith("ConchTrajectory $version ") -or !$guide.Contains('Shortcuts') -or !$guide.Contains('快捷键设置')) {
    throw 'Missing or outdated bilingual installation instructions'
}
foreach ($phrase in 'F7 or tap L3','F8 or double tap L3','F9 or hold L3','单击 L3','双击 L3','长按 L3','螺切刃','远端渐淡','Distance fade') {
    if (!$guide.Contains($phrase)) { throw "Missing control instructions for $phrase" }
}
Write-Host 'PASS distance fade captures, clickable cover, versioned links, license and bilingual instructions.'
$plugin = 'BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll'
$digest = (Get-FileHash -LiteralPath "$archive\$plugin").Hash
New-Item -ItemType Directory -Path "$src\.tools\pack" -Force | Out-Null
Copy-Item -LiteralPath "$Project\.tools\pack\BepInExPack" -Destination "$src\.tools\pack" -Recurse -Force
& $Dotnet build "$src\ConchTrajectory.slnx" -m:1 -c Release --configfile "$src\NuGet.Config" --disable-build-servers -nologo "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw 'Source archive build failed' }
$rebuilt = (Get-FileHash -LiteralPath "$src\src\bin\Release\netstandard2.1\ConchTrajectory.dll").Hash
if ($rebuilt -ne $digest) { throw "Rebuild differs from release $rebuilt vs $digest" }
Write-Host 'PASS independent build from the source zip matches the DLL in the release zip.'
& $Dotnet "$src\tests\Core\bin\Release\net10.0\ConchTrajectory.Tests.dll"
if ($LASTEXITCODE -ne 0) { throw 'Rebuilt unit tests failed' }

# The placeholder is a zero-byte file used exclusively for the path checks.
New-Item -ItemType Directory -Path $dummy | Out-Null
New-Item -ItemType File -Path "$dummy\Hollow Knight Silksong.exe" | Out-Null
$fixtureRoot = (Resolve-Path -LiteralPath $fixture).Path
if ((Resolve-Path -LiteralPath $dummy).Path -ne (Join-Path $fixtureRoot 'fixture-game') -or
    (Resolve-Path -LiteralPath $dummy).Path -eq (Resolve-Path -LiteralPath $GameDir).Path) { throw 'Unexpected test game path' }
& "$src\scripts\Deploy.ps1" -GameDir $dummy -InstallLoader | Out-Null
$record = Get-Content -LiteralPath "$src\artifacts\installed.json" -Raw | ConvertFrom-Json
if ($record.files.Count -lt 2 -or (Get-FileHash -LiteralPath "$dummy\$plugin").Hash -ne $digest) { throw 'Deployment mismatch' }
& "$src\scripts\Deploy.ps1" -GameDir $dummy | Out-Null
$foreign = Join-Path $dummy 'BepInEx\plugins\ExampleOtherPlugin.dll'
New-Item -ItemType File -Path $foreign | Out-Null
$refused = $false
try { & "$src\scripts\Uninstall.ps1" -GameDir $dummy -IncludeLoader -Confirm:$false }
catch { if ($_.Exception.Message -notlike 'Other plugins*') { throw }; $refused = $true }
if (!$refused -or !(Test-Path -LiteralPath "$dummy\$plugin")) { throw 'Loader protection check failed' }
& "$src\scripts\Uninstall.ps1" -GameDir $dummy -Confirm:$false
if ((Test-Path -LiteralPath "$dummy\$plugin") -or !(Test-Path -LiteralPath $foreign) -or
    !(Test-Path -LiteralPath "$dummy\winhttp.dll")) { throw 'Plugin-only rollback failed' }
Move-Item -LiteralPath $foreign -Destination (Join-Path $fixtureRoot 'other-plugin-marker')
& "$src\scripts\Deploy.ps1" -GameDir $dummy | Out-Null
$cfg = Join-Path $dummy 'BepInEx\config\BepInEx.cfg'
Add-Content -LiteralPath $cfg -Value '# Fixture custom setting'
$expected = (Get-FileHash -LiteralPath $cfg).Hash
& "$src\scripts\Uninstall.ps1" -GameDir $dummy -IncludeLoader -Confirm:$false
if ((Test-Path -LiteralPath "$dummy\winhttp.dll") -or (Test-Path -LiteralPath "$dummy\$plugin") -or
    !(Test-Path -LiteralPath $cfg) -or (Get-FileHash -LiteralPath $cfg).Hash -ne $expected) {
    throw 'Loader rollback did not preserve custom configuration'
}
$copies = @(Get-ChildItem -LiteralPath "$src\artifacts\removed" -File -Recurse -Filter 'ConchTrajectory.dll')
if ($copies.Count -ne 2) { throw 'Rollback backup missing' }
foreach ($copy in $copies) {
    if ((Get-FileHash -LiteralPath $copy.FullName).Hash -ne $digest) { throw 'Backup differs from package' }
}
Write-Host "PASS isolated deployment and rollback, $($record.files.Count) managed files, unrelated plugins and edited settings preserved."
Write-Host "PASS plugin SHA256 $digest"
