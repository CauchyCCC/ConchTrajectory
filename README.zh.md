# ConchTrajectory

[English](README.md) | 简体中文

《空洞骑士：丝之歌》螺壳弹道预测 Mod。螺壳发射后，虚线会从当前位置延伸到预计终点，小圆点标记每次反弹。把螺壳弹回去，轨迹也会随之转向。

**[下载 Windows 版 v1.1.0](https://github.com/CauchyCCC/ConchTrajectory/releases/download/v1.1.0/ConchTrajectory-1.1.0.zip)** · [版本说明](https://github.com/CauchyCCC/ConchTrajectory/releases/tag/v1.1.0) · [BepInEx 加载器](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)

[在 B 站观看实机演示（中文字幕）](https://www.bilibili.com/video/BV1tX2vz2EsH/)

[![点击在 B 站观看弹道预测实机演示，两条螺壳轨迹在大黄蜂头顶交叉](docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

## 安装

已在 Steam Windows 64 位游戏 **1.1.33502** 和 **1.0.30000** 上测试，两个版本使用同一个安装包。测试使用 **BepInExPack_Silksong 1.0.3**（BepInEx 5.4.23.4）。

1. 完全退出游戏。在 Steam 库中右键游戏，选择 **管理 → 浏览本地文件**。找到 `Hollow Knight Silksong.exe` 所在的目录。
2. 如果已经能用 BepInEx 5 加载 Mod，跳过这一步。否则下载 [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)，解压到临时文件夹。打开 `BepInExPack`，把**里面的所有内容**复制到游戏目录。确认 `winhttp.dll` 和游戏主程序在同一层。
3. 从发布页下载并解压 **ConchTrajectory-1.1.0.zip**，把其中的 `BepInEx` 文件夹合并到游戏目录。同一个插件只保留一份。插件在游戏目录中的相对路径如下。

   ```text
   BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll
   ```

4. 正常启动游戏。如果模组管理器使用独立配置，请把 DLL 放进当前配置的 `BepInEx/plugins` 目录，并通过该配置启动。

从 v1.0.0 升级时，退出游戏后只替换同名 DLL 即可。原有颜色、按键等设置会保留。安装包内含 DLL、MIT 许可证和中英文说明。GitHub 自动生成的 **Source code** 供开发者使用。游玩无需安装 .NET SDK。

## 使用

遇到**掷面虫、重甲掷面虫、巨型螺蝇或狂暴的螺蝇**时，观察它们发射的螺壳。多个弹体各有独立轨迹，飞过的部分会消失。弹体破碎、回收或切换场景时，轨迹自动清除。插件只读取游戏状态并绘图，保留原有物理、伤害判定和敌人行为。

### 在暂停菜单中设置

进入游戏后按 **Esc** 或手柄暂停键，选择 **弹道预测**。入口位于“选项”和“退出至菜单”之间。页面沿用游戏的菜单字体、花饰、光标和提示音。中文游戏显示中文，其他语言显示英文。

- 上下移动光标，左右调整数值。页面上方会即时预览轨迹，改动自动保存。
- 选中 **轨迹颜色**，左右切换九种预设，按确认可分别微调红、绿、蓝。还可调整不透明度、线宽、反弹点半径和虚线的长度、间距。
- 打开 **快捷键设置**，选中要修改的操作并确认，再按下新键。手柄按键可短按或长按，松开后完成录入。按 Esc 或暂停键取消。键盘录入时按退格键清除绑定，手柄可左右切换到“未绑定”。
- 外观和快捷键分别重置，连续确认两次生效。返回上一级时游戏保持暂停。

| 游戏中操作 | 默认键盘 | 默认手柄 |
| --- | --- | --- |
| 开关轨迹并保存 | **F8** | **短按 L3**（按下左摇杆再松开） |
| 从磁盘重载配置 | **F9** | **长按 L3**（至少 0.65 秒） |

同一按键可分别绑定短按和长按。默认长按只重载一次，松开时不会再切换显示。Mod 会提示自身快捷键重复，原游戏的按键功能仍有效，建议避开常用操作。

### 手动编辑配置

首次启动后，可编辑 `BepInEx/config/local.silksong.conchtrajectory.cfg`。保存后回到游戏，按 **F9**。如果修改了重载键，首次重载请用原来的按键。

| 配置项 | 默认值 | 含义 |
| --- | --- | --- |
| `Enabled` | `true` | 显示轨迹 |
| `Color` / `Opacity` | `#85FFE1` / `0.68` | RGB 颜色与不透明度，后者取值 0 到 1 |
| `Width` / `DotRadius` | `0.065` / `0.112` | 线宽和圆点半径，采用游戏世界单位。半径为 0 时隐藏圆点 |
| `Dash` / `Gap` | `0.34` / `0.20` | 虚线的实段长度和间隔 |
| `ToggleKey` / `ReloadKey` | `F8` / `F9` | 快捷键，使用 Unity Input System 按键名 |
| `TogglePad` / `ReloadPad` | `L3` / `HoldL3` | 手柄按键，`Hold` 前缀表示长按，`None` 为未绑定 |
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

暂停菜单在游戏运行时通过了虚拟键盘和手柄测试。不同型号实体手柄和 Steam Input 自定义布局尚未逐一验证。

同一份正式 DLL 在两版游戏中均通过固定场景测试，覆盖四个方向的弹回、十二枚弹体并发和四个房间的局部地形。每个游戏版本另抽查 1,152 次发射，[测试报告](docs/Testing.md)分别列出结果。尖角仍可能影响后续弹道。

[预测原理](docs/Mechanics.md) · [测试方法与限制](docs/Testing.md) · [丝之歌模组开发模板](https://github.com/silksong-modding/Silksong.Modding.Templates)

## 开源许可证

ConchTrajectory 采用 [MIT 许可证](LICENSE) 开源。

本项目由玩家独立制作。游戏、游戏资源及加载器均需另行获取。
