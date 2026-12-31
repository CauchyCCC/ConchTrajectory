[CmdletBinding()]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $WithHarness,
    [switch] $Test
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"
function Build-LocalProject([string] $RelativePath) {
    & $Dotnet build "$Project\$RelativePath" -c Release --configfile "$Project\NuGet.Config" --disable-build-servers -nologo "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $RelativePath" }
}
Build-LocalProject 'src\ConchTrajectory.csproj'
if ($WithHarness) { Build-LocalProject 'tests\Unity\ConchTrajectory.Lab.csproj' }
if ($Test) {
    Build-LocalProject 'tests\Core\ConchTrajectory.Tests.csproj'
    & $Dotnet "$Project\tests\Core\bin\Release\net10.0\ConchTrajectory.Tests.dll"
    if ($LASTEXITCODE -ne 0) { throw 'Test failure' }
}
