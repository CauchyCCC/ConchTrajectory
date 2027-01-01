# ConchTrajectory

[English](README.md) | 简体中文

《空洞骑士：丝之歌》螺壳弹道预测 Mod。螺壳发射后，虚线会从当前位置延伸到预计终点，小圆点标记每次反弹。把螺壳弹回去，轨迹也会随之转向。

**[下载 Windows 版 v1.0.0](https://github.com/CauchyCCC/ConchTrajectory/releases/download/v1.0.0/ConchTrajectory-1.0.0.zip)** · [版本说明](https://github.com/CauchyCCC/ConchTrajectory/releases/tag/v1.0.0) · [BepInEx 加载器](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)

[在 B 站观看实机演示（中文字幕）](https://www.bilibili.com/video/BV1tX2vz2EsH/)

[![点击在 B 站观看弹道预测实机演示，两条螺壳轨迹在大黄蜂头顶交叉](docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

## 安装

已测试 Steam Windows 64 位游戏 **1.0.30000**，使用 **BepInExPack_Silksong 1.0.3**（BepInEx 5.4.23.4）。其他游戏版本尚未验证。

1. 完全退出游戏。在 Steam 库中右键游戏，选择 **管理 → 浏览本地文件**。找到 `Hollow Knight Silksong.exe` 所在的目录。
2. 如果已经能用 BepInEx 5 加载 Mod，跳过这一步。否则下载 [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)，解压到临时文件夹。打开 `BepInExPack`，把**里面的所有内容**复制到游戏目录。确认 `winhttp.dll` 和游戏主程序在同一层。
3. 从发布页下载并解压 **ConchTrajectory-1.0.0.zip**，把其中的 `BepInEx` 文件夹合并到游戏目录。同一个插件只保留一份。插件在游戏目录中的相对路径如下。

   ```text
   BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll
   ```

4. 正常启动游戏。如果模组管理器使用独立配置，请把 DLL 放进当前配置的 `BepInEx/plugins` 目录，并通过该配置启动。

安装包内含 DLL 和中英文说明。GitHub 自动生成的 **Source code** 供开发者使用。游玩无需安装 .NET SDK。

## 使用

遇到**掷面虫、重甲掷面虫、巨型螺蝇或狂暴的螺蝇**时，观察它们发射的螺壳。多个弹体各有独立轨迹，飞过的部分会消失。弹体破碎、回收或切换场景时，轨迹自动清除。插件只读取游戏状态并绘图，保留原有物理、伤害判定和敌人行为。

| 按键 | 功能 |
| --- | --- |
| **F8** | 开关轨迹显示并保存设置 |
| **F9** | 从磁盘重新读取配置 |

首次启动后，编辑 `BepInEx/config/local.silksong.conchtrajectory.cfg`，保存后按 **F9**。如果改了重载键，请先按一次原来的按键。

| 配置项 | 默认值 | 含义 |
| --- | --- | --- |
| `Enabled` | `true` | 显示轨迹 |
| `Color` / `Opacity` | `#85FFE1` / `0.68` | RGB 颜色与不透明度，后者取值 0 到 1 |
| `Width` / `DotRadius` | `0.065` / `0.112` | 线宽和圆点半径，采用游戏世界单位。半径为 0 时隐藏圆点 |
| `Dash` / `Gap` | `0.34` / `0.20` | 虚线的实段长度和间隔 |
| `ToggleKey` / `ReloadKey` | `F8` / `F9` | 快捷键，使用 Unity Input System 按键名 |
| `Refresh` | `0.1` | 定期检查地形的间隔秒数。转向时可提前刷新 |
| `MaxLength` / `MaxTurns` | `110` / `64` | 单条轨迹的长度和转向上限。MaxTurns 为 0 时只画首段 |

## 常见问题

- **主菜单没有任何提示？** 这是正常现象。打开 `BepInEx/LogOutput.log`，找到同时含有 `ConchTrajectory` 和 `Ready` 的一行即可确认加载。找不到时，检查是否多套了一层文件夹，以及模组管理器当前启用的配置。
- **加载成功却看不到轨迹？** 检查 `Enabled` 和 `Opacity`。轨迹从螺壳发射后开始显示，暂不包含攻击前摇和螺蝇本体冲刺。
- **后续反弹有偏差？** 尖角、移动地形和镜头变化都可能改变远端预测。[反馈问题](https://github.com/CauchyCCC/ConchTrajectory/issues)时请注明游戏版本、房间、敌人和现象。粘贴日志前请移除个人路径。
- **如何卸载？** 退出游戏后移走 `ConchTrajectory.dll`。如果其他 Mod 也在用 BepInEx，请保留加载器。

## 构建与测试

需要 Windows、PowerShell 7 和本地 Steam 游戏。按实际安装位置调整游戏路径。

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong'
.\scripts\Setup.ps1
.\scripts\Build.ps1 -GameDir $game -Test -WithHarness
.\scripts\Verify.ps1 -GameDir $game
.\scripts\Package.ps1
.\scripts\Test-Package.ps1 -GameDir $game
```

Setup 将指定版本的 .NET 10 SDK 和加载器下载到项目内并校验哈希。编译时从本地安装目录引用游戏程序集。上述命令会把发行包写入 `artifacts/`，并在隔离目录验证安装与回退，不会部署到 Steam 目录。

受控测试使用游戏原生弹体和四个房间的局部地形。1,152 次发射中，1,149 条初始路径的全程事件吻合。实时更新后，3,292 次接触中有 3,291 次的转向轴或破碎结果一致，且位置误差不超过 0.10 个世界单位。测试没有覆盖正常存档流程中的全部招式。

[预测原理](docs/Mechanics.md) · [测试方法与限制](docs/Testing.md) · [丝之歌模组开发模板](https://github.com/silksong-modding/Silksong.Modding.Templates)

## 开源许可证

ConchTrajectory 采用 [MIT 许可证](LICENSE) 开源。

本项目由玩家独立制作。游戏、游戏资源及加载器均需另行获取。
