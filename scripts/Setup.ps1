[CmdletBinding()]
param([switch] $UseSystemSdk)
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Path "$Project\.cache","$Project\.tools" -Force | Out-Null

function Get-VerifiedArchive([string] $Address, [string] $File, [string] $Algorithm, [string] $Digest, [string] $Destination) {
    if (!(Test-Path -LiteralPath $File) -or (Get-FileHash -LiteralPath $File -Algorithm $Algorithm).Hash -ne $Digest) {
        Write-Host "Downloading $Address"
        Invoke-WebRequest -Uri $Address -OutFile $File -TimeoutSec 1200
    }
    if ((Get-FileHash -LiteralPath $File -Algorithm $Algorithm).Hash -ne $Digest) { throw "Checksum mismatch for $File" }
    if (!(Test-Path -LiteralPath $Destination)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($File, $Destination)
    }
}
if (!$UseSystemSdk) {
    Get-VerifiedArchive 'https://dotnetcli.blob.core.windows.net/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip' "$Project\.cache\sdk.zip" SHA512 '0F6F74B00A3A610520F722AE54EF00FDD5039DF797EAE23F42ED705A0D7D156759CA4AEDBF888F5039D60D75E9A547E330E03E3F73A567A06C519FB09237C282' "$Project\.tools\dotnet"
}
Get-VerifiedArchive 'https://thunderstore.io/package/download/silksong_modding/BepInExPack_Silksong/1.0.3/' "$Project\.cache\bep-1.0.3.zip" SHA256 'A343275C6953FF12233E059D6D406FBDB9FAF795FA695F12D5E7AD5C70FB6DA7' "$Project\.tools\pack"
. "$PSScriptRoot\Env.ps1"
if (!(Test-Path -LiteralPath "$Project\.tools\pack\BepInExPack\BepInEx\core\BepInEx.dll")) { throw 'Loader extraction incomplete.' }
& $Dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'The .NET SDK was not found.' }
