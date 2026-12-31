$Project = Split-Path -Parent $PSScriptRoot
$ToolsDir = Join-Path $Project '.tools'
$Dotnet = Join-Path $ToolsDir 'dotnet\dotnet.exe'
if (!(Test-Path -LiteralPath $Dotnet)) {
    $Dotnet = (Get-Command dotnet.exe -ErrorAction Stop).Source
}
$env:DOTNET_ROOT = Split-Path -Parent $Dotnet
$env:DOTNET_CLI_HOME = Join-Path $Project '.cache\cli'
$env:NUGET_PACKAGES = Join-Path $Project '.cache\nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
$env:TMP = $env:TEMP = Join-Path $Project '.cache\tmp'
New-Item -ItemType Directory -Path $env:TEMP -Force | Out-Null
