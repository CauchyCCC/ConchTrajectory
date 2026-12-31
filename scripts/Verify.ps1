[CmdletBinding()]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $Installed,
    [switch] $CompareBaseline
)
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
$core = Join-Path $Project '.tools\pack\BepInExPack\BepInEx\core'
$plugin = Join-Path $Project 'src\bin\Release\netstandard2.1\ConchTrajectory.dll'
[void][Reflection.Assembly]::LoadFrom("$core\Mono.Cecil.dll")
$reader = [Mono.Cecil.ReaderParameters]::new()
$reader.InMemory = $true
$assembly = [Mono.Cecil.ModuleDefinition]::ReadModule($plugin, $reader)
try {
    $meta = $assembly.GetType('ConchTrajectory.Plugin').CustomAttributes |
        Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' }
    $version = $assembly.Assembly.Name.Version.ToString(3)
    if (!$meta -or $meta.ConstructorArguments[2].Value -ne $version) { throw 'Assembly and plugin versions do not match.' }
    $hooks = @()
    $calls = 0
    foreach ($type in $assembly.GetTypes()) {
        if ($type.Namespace -match '\.Lab') { throw 'Test code in production binary' }
        foreach ($method in $type.Methods) {
            $attrs = $method.CustomAttributes.AttributeType.FullName
            if ($attrs -match '^HarmonyLib\.Harmony(Prefix|Transpiler|Finalizer)$') { throw "Unexpected hook $method" }
            if ($attrs -contains 'HarmonyLib.HarmonyPatch') {
                if ($attrs -notcontains 'HarmonyLib.HarmonyPostfix') { throw "Unexpected patch kind $method" }
                $hooks += $method.Name
            }
            if (!$method.HasBody) { continue }
            foreach ($op in $method.Body.Instructions) {
                if ($op.Operand -is [Mono.Cecil.FieldReference] -and $op.OpCode.Name -in 'stfld','stsfld') {
                    $scope = $op.Operand.DeclaringType.Scope.Name
                    if ($op.Operand.DeclaringType.FullName -eq 'UnityEngine.ContactFilter2D') { continue } # local query filter
                    if ($scope -in 'Assembly-CSharp','PlayMaker','UnityEngine.Physics2DModule') { throw "Game field write $op" }
                }
                if ($op.Operand -isnot [Mono.Cecil.MethodReference]) { continue }
                $calls++
                $owner = $op.Operand.DeclaringType
                $name = $op.Operand.Name
                if (($owner.Scope.Name -in 'Assembly-CSharp','PlayMaker','UnityEngine.Physics2DModule') -and
                    ($name -match '^set_|^SendEvent|^Set(Direction|State|Velocity|Position|LayerCollisionMask)|^AddForce|^Simulate|^Ignore(Layer)?Collision|^SyncTransforms|^Move(Position|Rotation)|^ApplyDamage|^TakeDamage')) {
                    if ($owner.FullName -eq 'UnityEngine.ContactFilter2D') { continue }
                    throw "Unexpected gameplay call $op"
                }
            }
        }
    }
    if ($hooks.Count -ne 4) { throw "Unexpected number of postfixes: $($hooks.Count)" }
    Write-Host "Verified $version, $calls method references, four observer postfixes ($($hooks -join ', '))."
}
finally { $assembly.Dispose() }
$dllHash = (Get-FileHash -LiteralPath $plugin).Hash
if ($Installed) {
    $install = Join-Path $GameDir 'BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll'
    if ((Get-FileHash -LiteralPath $install).Hash -ne $dllHash) { throw 'Installed plugin differs from the build' }
    if (Get-ChildItem -Path "$GameDir\BepInEx\plugins" -Recurse -File -Filter 'ConchTrajectory.Lab.dll') { throw 'Test fixture found in game plugins' }
    Write-Host 'Installed binary matches. Lab is absent from the game folder.'
}
if ($CompareBaseline) {
    $expected = [ordered]@{
        'Hollow Knight Silksong.exe' = '5957B04989DE6E242938F5EE0FC745A5B1AF42DA8CCA44B0E6F8DAF30D836496'
        'Hollow Knight Silksong_Data\Managed\Assembly-CSharp.dll' = '70713BB2B1F1B0C4C6B7007FA6A8446CF79818CB5E308C48C094C4D1DE7114BB'
        'Hollow Knight Silksong_Data\Managed\PlayMaker.dll' = '6EBC8EE3F805576395CCA2AE391473F653128083C70B41F1E0AACBDB4FCC3EC9'
    }
    foreach ($rel in $expected.Keys) {
        if ((Get-FileHash -LiteralPath (Join-Path $GameDir $rel)).Hash -ne $expected[$rel]) { throw "Different from 1.0.30000 baseline: $rel" }
        Write-Host "Unchanged $rel"
    }
}
Write-Host "ConchTrajectory.dll SHA256 $dllHash"
