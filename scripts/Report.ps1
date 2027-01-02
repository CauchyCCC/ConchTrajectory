[CmdletBinding()]
param(
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong',
    [switch] $Installed,
    [string] $GameVersion,
    [int[]] $Seeds = @(143620,402197,236780,918247,671212,712995)
)
$ErrorActionPreference = 'Stop'
$Project = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $Project 'artifacts'
$binary = Join-Path $Project 'src\bin\Release\netstandard2.1\ConchTrajectory.dll'
$version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
$hash = (Get-FileHash -LiteralPath $binary).Hash
if ($Installed) {
    $binary = Join-Path (Resolve-Path -LiteralPath $GameDir).Path 'BepInEx\plugins\ConchTrajectory\ConchTrajectory.dll'
    if ((Get-FileHash -LiteralPath $binary).Hash -ne $hash) { throw 'Installed plugin differs from build' }
}
$regular = $null
$menu = $null
$aim = $null
$surveys = @{}
foreach ($dir in (Get-ChildItem -LiteralPath "$artifacts\tests" -Directory | Sort-Object -Property Name -Descending)) {
    $path = $dir.FullName
    if (!(Test-Path -LiteralPath "$path\plugin.txt") -or !(Test-Path -LiteralPath "$path\lab.txt")) { continue }
    $origin = Get-Content -LiteralPath "$path\plugin.txt" -Raw
    if (!$origin.Contains($hash) -or !$origin.Contains($binary)) { continue }
    $lines = Get-Content -LiteralPath "$path\lab.txt"
    if (!$lines -or $lines[0] -notmatch '^START (\S+) (\S+)') { throw "Unrecognized run at $path" }
    if (!$GameVersion) { $GameVersion = $Matches[1] }
    if ($Matches[1] -ne $GameVersion) { continue }
    $unityVersion = $Matches[2]
    if ($lines[-1] -notmatch '^PASS ') { throw "Incomplete run at $path" }
    if (Select-String -LiteralPath "$path\LogOutput.log" -Pattern '\[(Warning|Error|Fatal)\s*:ConchTrajectory\]' -Quiet) {
        throw "Plugin issue at $path"
    }
    $total = $lines | Where-Object { $_ -match '^SURVEY total ' }
    if ($total -match '^SURVEY total seed=(-?\d+) shots=(\d+) exact=(\d+) contacts=(\d+) frozen=(\d+) live=(\d+) excess=(\d+)') {
        $seed = [int]$Matches[1]
        if (!$surveys.ContainsKey($seed)) {
            $surveys[$seed] = [pscustomobject]@{
                Folder = $dir.Name; Shots = [int]$Matches[2]; All = [int]$Matches[3]
                Contacts = [int]$Matches[4]; Initial = [int]$Matches[5]; Live = [int]$Matches[6]; Excess = [int]$Matches[7]
            }
        }
    } elseif (!$menu -and $lines[-1] -match '^PASS menu and controls') {
        $menu = $dir.Name
    } elseif (!$aim -and $lines[-1] -match '^PASS tool aiming') {
        $aim = $dir.Name
        $aimStats = $lines | Where-Object { $_ -match '^AIM ' }
    } elseif (!$regular -and $lines[-1] -match '^PASS inspected') {
        $regular = $dir.Name
        $standard = $lines
    }
    if ($regular -and $menu -and $aim -and @($Seeds | Where-Object { !$surveys.ContainsKey($_) }).Count -eq 0) { break }
}
if (!$regular) { throw "No completed standard run for this binary, path and game version $GameVersion." }
if (!$menu -or !$aim) { throw "Run both -Menu and -Aim for the same binary and game version before reporting." }
$out = [Collections.Generic.List[string]]::new()
$out.Add("# ConchTrajectory $version 运行记录")
$out.Add('')
$out.Add("游戏版本 $GameVersion · Unity $unityVersion")
$out.Add('')
$out.Add("本次使用的 DLL 位于 $binary")
$out.Add('')
$out.Add("SHA-256 为 **$hash**。")
$out.Add('')
$out.Add("完整回归见 [运行报告](tests/$regular/lab.txt) 和 [加载日志](tests/$regular/LogOutput.log)。下列测试在标题场景内使用真实弹体与局部地形，不载入存档。")
$out.Add('')
if ($menu) {
    $out.Add("[菜单与虚拟输入测试](tests/$menu/lab.txt) · [暂停入口](tests/$menu/entry.jpg) · [三组外观](tests/$menu/profiles.jpg) · [弹回轨迹](tests/$menu/returned.jpg) · [螺切刃](tests/$menu/cutter.jpg) · [自定义颜色](tests/$menu/rgb.jpg) · [快捷键](tests/$menu/keys.jpg)")
    $out.Add('')
    $out.Add("三枚钻头同屏的实际渲染对比，显示同一帧的[均匀轨迹](tests/$regular/fade-before.png)与[默认渐淡](tests/$regular/fade-after.png)，以及[再飞行 25 个物理帧后](tests/$regular/fade-later.png)的轨迹。")
    $out.Add('')
    $out.Add("[菜单渐淡强度](tests/$menu/fade.jpg) · [英文菜单](tests/$menu/fade-en.jpg)")
    $out.Add('')
}
if ($aim) {
    $out.Add("[螺切刃预瞄与飞行测试](tests/$aim/lab.txt) · [预瞄图层](tests/$aim/aim.png)")
    $out.Add('')
    $out.Add('使用角色预制体中的投掷点构造测试支架。居中发射时对照发射前完整预测，另在高度偏移 ±0.10 时检查发射后的实时校正。测试没有操作玩家存档或实体手柄。')
    $out.Add('')
    $out.Add('```text')
    foreach ($line in $aimStats) { $out.Add($line) }
    $out.Add('```')
    $out.Add('')
}
if ($Installed -and (Test-Path -LiteralPath "$artifacts\startup" -PathType Container)) {
    foreach ($folder in (Get-ChildItem -LiteralPath "$artifacts\startup" -Directory | Sort-Object Name -Descending)) {
        $boot = Join-Path $folder.FullName 'LogOutput.log'
        if (!(Test-Path -LiteralPath $boot)) { continue }
        $log = Get-Content -LiteralPath $boot -Raw
        if ($log.Contains("Loading [ConchTrajectory $version]") -and $log.Contains('ConchTrajectory] Ready') -and
            $log.Contains("game $GameVersion.") -and !$log.Contains('ConchTrajectory Lab')) {
            $out.Add("另见同版本的[游戏默认配置启动记录](startup/$($folder.Name)/LogOutput.log)。这一轮单独检查正式插件能否加载，未启用测试插件。")
            $out.Add('')
            break
        }
    }
}
if (Test-Path -LiteralPath "$artifacts\verification\core.txt" -PathType Leaf) {
    $out.Add('[核心测试输出](verification/core.txt) · [构建与安装](../README.md) · [预测原理](../docs/Mechanics.md)')
    $out.Add('')
}
$out.Add("![Unity 绘制的轨迹图层](ConchTrajectory-preview.png)")
$out.Add('')
$out.Add('## 随机位置抽查')
$out.Add('')
$out.Add('| 发射点种子 | 发射数 | 全程事件吻合 | 实测接触 | 初始预测吻合 | 实时预测吻合 | 多预测事件的发射数 |')
$out.Add('| --- | ---: | ---: | ---: | ---: | ---: | ---: |')
$t = @(0,0,0,0,0,0)
foreach ($seed in $Seeds) {
    $v = $surveys[$seed]
    if (!$v) { throw "Missing survey for seed $seed and current DLL" }
    $numbers = @($v.Shots,$v.All,$v.Contacts,$v.Initial,$v.Live,$v.Excess)
    for ($i=0;$i -lt $t.Count;++$i) { $t[$i] += $numbers[$i] }
    $out.Add("| [$seed](tests/$($v.Folder)/lab.txt) | $($numbers -join ' | ') |")
}
$out.Add("| 合计 | $($t -join ' | ') |")
$out.Add('')
$out.Add('命中要求转向轴或破碎结果一致，且弹体中心距离误差不超过 0.10 个世界单位。全程统计也包括预期与实际都没有碰撞的发射。初始与实时两列比较同一批事件，不能相加。样本只能说明本次受控测试表现。')
$out.Add('')
$out.Add('## 固定用例原始摘要')
$out.Add('')
$out.Add('```text')
foreach ($line in $standard) {
    if ($line -match '^(START |LAB scene|SERIES |CHECK |PROJECTION |CORNER |PERF |REFRESH |PARRY |VOLLEY |SLOPE |TRIGGER result|ROOM-RESULT |HOTKEY |PASS )') { $out.Add($line) }
}
$out.Add('```')
$out.Add('')
$out.Add('详见[测试方法及限制](../docs/Testing.md)。')
Copy-Item -LiteralPath "$artifacts\tests\$regular\preview.png" -Destination "$artifacts\ConchTrajectory-preview.png" -Force
$out | Set-Content -LiteralPath "$artifacts\LatestTests.md" -Encoding UTF8
Write-Host "Verified $regular and $($Seeds.Count) surveys. Report saved to $artifacts\LatestTests.md"
Write-Host "Initial paths $($t[1])/$($t[0]), contacts $($t[3])/$($t[2]), refreshed $($t[4])/$($t[2]), excess $($t[5])."
