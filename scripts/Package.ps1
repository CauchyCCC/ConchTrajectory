[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot\Verify.ps1"
$binary = Join-Path $Project 'src\bin\Release\netstandard2.1\ConchTrajectory.dll'
$version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
$folder = Join-Path $Project 'artifacts'
$zip = Join-Path $folder "ConchTrajectory-$version.zip"
New-Item -ItemType Directory -Path $folder -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Write-LocalArchive([string] $Destination, [System.Collections.IDictionary] $Files) {
    $stream = [IO.File]::Open($Destination, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try {
        $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($name in $Files.Keys) {
                if ($name.Contains('..') -or $name.StartsWith('/')) { throw 'Unsafe file name' }
                $entry = $archive.CreateEntry([string]$name,[IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = [DateTimeOffset]::new(2026,12,30,0,0,0,[TimeSpan]::Zero)
                $inputFile = [IO.File]::OpenRead($Files[$name])
                try {
                    $payload = $entry.Open()
                    try { $inputFile.CopyTo($payload) }
                    finally { $payload.Dispose() }
                } finally { $inputFile.Dispose() }
            }
        } finally { $archive.Dispose() }
    } finally { $stream.Dispose() }
    $test = [IO.Compression.ZipFile]::OpenRead($Destination)
    try {
        if ($test.Entries.Count -ne $Files.Count) { throw 'Zip entry count mismatch' }
        foreach ($entry in $test.Entries) {
            if (!$Files.Contains($entry.FullName)) { throw 'Unexpected archive entry' }
            $s = $entry.Open()
            try {
                $expected = (Get-FileHash -LiteralPath $Files[$entry.FullName]).Hash
                if ((Get-FileHash -InputStream $s).Hash -ne $expected) { throw "Entry mismatch: $($entry.FullName)" }
            } finally { $s.Dispose() }
        }
    } finally { $test.Dispose() }
    Write-Host "Verified $Destination ($($Files.Count) files)"
}
# Deliberate allow-list. Neither game files nor test data can enter the plugin zip.
$package = [ordered]@{
    'LICENSE' = Join-Path $Project 'LICENSE'
    'BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll' = $binary
    'ConchTrajectory-README.txt' = "$Project\docs\Install.txt"
}
Write-LocalArchive $zip $package
$source = [ordered]@{}
foreach ($name in '.gitignore','.gitattributes','LICENSE','README.zh.md','docs/preview.png','docs/fade-before.png','docs/fade-after.png','docs/fade-later.png','docs/cover.jpg','Directory.Build.props','GameReferences.props','NuGet.Config','README.md','ConchTrajectory.slnx') {
    $source[$name] = Join-Path $Project $name
}
foreach ($folderName in 'src','scripts','tests','analysis','docs') {
    $items = Get-ChildItem -LiteralPath "$Project\$folderName" -Recurse -File |
        Where-Object { $_.FullName -notmatch '\\(obj|bin|private)\\' -and $_.Extension -in '.cs','.csproj','.ps1','.mjs','.md','.txt' } |
        Sort-Object FullName
    foreach ($item in $items) {
        $rel = $item.FullName.Substring($Project.Length+1).Replace('\','/')
        $source[$rel] = $item.FullName
    }
}
$sourceZip = Join-Path $folder "ConchTrajectory-$version-source.zip"
Write-LocalArchive $sourceZip $source
$standalone = Join-Path $folder 'ConchTrajectory.dll'
Copy-Item -LiteralPath $binary -Destination $standalone -Force
if ((Get-FileHash -LiteralPath $standalone).Hash -ne (Get-FileHash -LiteralPath $binary).Hash) {
    throw 'Standalone DLL differs from the verified release.'
}
@($standalone,$zip,$sourceZip) | ForEach-Object {
    "$((Get-FileHash -LiteralPath $_).Hash)  $([IO.Path]::GetFileName($_))"
} | Set-Content -LiteralPath "$folder\SHA256SUMS.txt" -Encoding ASCII
Get-Content -LiteralPath "$folder\SHA256SUMS.txt"
