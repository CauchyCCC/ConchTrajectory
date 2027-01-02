# ConchTrajectory

[English](README.md) | 简体中文

《空洞骑士：丝之歌》弹道预测 Mod。虚线从每枚敌方螺壳的当前位置延伸到预计终点，小圆点标记反弹位置。你可以单独设置弹回后的轨迹外观，也可以在扔出**螺切刃**之前预瞄它的反弹路线。

**[下载 Windows 版 v1.2.1](https://github.com/CauchyCCC/ConchTrajectory/releases/download/v1.2.1/ConchTrajectory-1.2.1.zip)** · [版本说明](https://github.com/CauchyCCC/ConchTrajectory/releases/tag/v1.2.1) · [BepInEx 加载器](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)

[在 B 站观看实机演示（中文字幕）](https://www.bilibili.com/video/BV1tX2vz2EsH/)

[![点击在 B 站观看弹道预测实机演示，两条螺壳轨迹在大黄蜂头顶交叉](docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

## v1.2.1 · 远端渐淡

每枚钻头前方的虚线和反弹点最清晰，沿着反弹路线越往后越淡。随着钻头靠近，同一处反弹点会逐渐变亮。下面是三枚钻头在同一帧的轨迹对比，只显示 Mod 绘制的部分。也可以看[继续飞行后的轨迹](docs/fade-later.png)。

| 0% · 全程等亮 | 80% · 默认渐淡 |
| --- | --- |
| ![关闭渐淡时，三枚钻头的所有反弹路线同样醒目](docs/fade-before.png) | ![开启渐淡后，钻头即将经过的路段更清楚](docs/fade-after.png) |

在 **Esc → 弹道预测 → 原始轨迹 / 弹回轨迹 → 远端渐淡** 中分别调整。每次增减 5%，设为 **0%** 可恢复旧版效果。默认 **80%** 时，近处保留设定的不透明度，最远处保留它的 20%。螺切刃预瞄和飞行轨迹始终等亮。

## 安装

v1.2.1 在 Steam Windows 64 位游戏 **1.1.33502** 上验证。测试使用 **BepInExPack_Silksong 1.0.3**（BepInEx 5.4.23.4）。

1. 完全退出游戏。在 Steam 库中右键游戏，选择 **管理 → 浏览本地文件**。找到 `Hollow Knight Silksong.exe` 所在的目录。
2. 如果已经能用 BepInEx 5 加载 Mod，跳过这一步。否则下载 [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)，解压到临时文件夹。打开 `BepInExPack`，把**里面的所有内容**复制到游戏目录。确认 `winhttp.dll` 和游戏主程序在同一层。
3. 从发布页下载并解压 **ConchTrajectory-1.2.1.zip**，把其中的 `BepInEx` 文件夹合并到游戏目录。同一个插件只保留一份。插件在游戏目录中的相对路径如下。

   ```text
   BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll
   ```

4. 正常启动游戏。如果模组管理器使用独立配置，请把 DLL 放进当前配置的 `BepInEx/plugins` 目录，并通过该配置启动。

**从旧版升级**时，退出游戏并替换原 DLL，保留配置文件。从 v1.2.0 升级会保留三组外观和全部快捷键，两个新增的渐淡选项默认均为 80%。从 v1.0 或 v1.1 升级时，弹回轨迹首次沿用你现有的外观，默认的单击 L3 开关敌方弹道改为双击。原有自定义绑定优先，若 F7 或单击 L3 已被占用，新瞄准操作对应的键位会保持未绑定。

安装包内含 DLL、MIT 许可证和中英文说明。GitHub 自动生成的 **Source code** 供开发者使用。游玩无需安装 .NET SDK。

## 使用

遇到**掷面虫、重甲掷面虫、巨型螺蝇或狂暴的螺蝇**时，观察它们发射的螺壳。多个弹体各有独立轨迹，飞过的部分会消失。弹体破碎、回收或切换场景时，轨迹自动清除。插件只读取游戏状态并绘图，保留原有物理、伤害判定和敌人行为。

**弹回的钻头仍可能伤到自己。** 撞墙反弹不会引起换色。把钻头弹回后，剩余路线会改用“弹回轨迹”的外观，直到这一枚钻头消失。两者默认同色，想区分时可单独调整。

**螺切刃瞄准**默认关闭。装备螺切刃后按一次 **F7** 或单击 **L3**，琥珀色虚线会跟着你移动、转向和滑墙，再按一次关闭。无需一直按住。暂停、切换场景或卸下工具时会隐藏预瞄。实际发射高度有 ±0.10 个世界单位的随机偏移，预瞄取中间值，出手后按实际位置修正。贴近墙角时，小偏移可能改变后面几次反弹。

| 游戏中操作 | 默认键盘 | 默认手柄 |
| --- | --- | --- |
| 开关螺切刃预瞄与飞行轨迹 | **F7** | **单击 L3** |
| 开关敌方原始与弹回轨迹 | **F8** | **双击 L3** |
| 从磁盘重载配置 | **F9** | **长按 L3** 至少 0.65 秒 |

L3 是左摇杆按键（Xbox 的 LS）。像按按钮一样将摇杆垂直按进手柄，保持摇杆居中即可。默认松开后会等待 0.28 秒判断双击。长按只重载一次，松手不会误切换。两个显示开关互不影响，状态自动保存。R3 保留给游戏。

### 在暂停菜单中设置

进入游戏后按 **Esc** 或手柄暂停键，选择 **弹道预测**。入口位于“选项”和“退出至菜单”之间。页面沿用游戏的菜单字体、花饰、光标和提示音。中文游戏显示中文，其他语言显示英文。

- 分别进入 **原始轨迹**、**弹回轨迹**、**螺切刃轨迹**。在“弹回轨迹”中连续确认两次 **复制原始轨迹外观** 可一次性同步两者。
- 上下移动光标，左右调整数值。页面上方会即时预览轨迹，改动自动保存。
- 选中 **轨迹颜色**，左右切换九种预设，按确认可分别微调红、绿、蓝。还可调整不透明度、线宽、反弹点半径和虚线的长度、间距。
- 打开 **快捷键设置**，选中要修改的操作并确认，再按下新键。手柄支持单击、双击和长按。按 Esc 或暂停键取消。键盘录入时按退格键清除绑定，手柄可左右切换到“未绑定”。
- 外观和快捷键分别重置，连续确认两次生效。返回上一级时游戏保持暂停。

Mod 会提示自身快捷键重复，原游戏的按键功能仍有效，建议避开常用操作。

### 手动编辑配置

首次启动后，可编辑 `BepInEx/config/local.silksong.conchtrajectory.cfg`。保存后回到游戏，按 **F9**。如果修改了重载键，首次重载请用原来的按键。

外观分三组，`[Appearance]` 是原始轨迹，`[Deflected]` 是弹回轨迹，`[Conchcutter]` 是螺切刃。三组共用六种外观参数，前两组还可分别设置渐淡强度。请保留 `SplitProfiles = true`，避免下次启动时重新迁移。

| 配置项 | 默认值 | 含义 |
| --- | --- | --- |
| `Enabled` / `AimEnabled` | `true` / `false` | 敌方弹道与螺切刃瞄准 |
| `Color` / `Opacity` | `#85FFE1` / `0.68` | 螺切刃默认色为 `#FFCA76`，不透明度取值 0 到 1 |
| `FadeStrength` | `0.80` | 仅用于原始和弹回轨迹。0 关闭渐淡，1 让最远处完全透明 |
| `Width` / `DotRadius` | `0.065` / `0.112` | 线宽和圆点半径，采用游戏世界单位。半径为 0 时隐藏圆点 |
| `Dash` / `Gap` | `0.34` / `0.20` | 虚线的实段长度和间隔 |
| `AimKey` / `ToggleKey` / `ReloadKey` | `F7` / `F8` / `F9` | 快捷键，使用 Unity Input System 按键名 |
| `AimPad` / `TogglePad` / `ReloadPad` | `L3` / `DoubleL3` / `HoldL3` | 单击、双击、长按。`None` 为未绑定 |
| `Refresh` | `0.1` | 定期检查地形的间隔秒数。转向时可提前刷新 |
| `MaxLength` / `MaxTurns` | `110` / `64` | 单条轨迹的长度和转向上限。MaxTurns 为 0 时只画首段 |

## 常见问题

- **主菜单没有任何提示？** 这是正常现象。打开 `BepInEx/LogOutput.log`，找到同时含有 `ConchTrajectory` 和 `Ready` 的一行即可确认加载。找不到时，检查是否多套了一层文件夹，以及模组管理器当前启用的配置。
- **加载成功却看不到轨迹？** 确认对应开关已打开，所选外观的不透明度大于 0。螺切刃需要装备。敌方弹道从螺壳发射后开始显示，暂不包含攻击前摇和螺蝇本体冲刺。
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

本版在游戏运行时使用虚拟键盘和手柄验证了暂停菜单与快捷键。v1.2.0 另有 Xbox 实体手柄实测反馈，本版沿用相同操作。其他手柄型号与 Steam Input 自定义布局尚未逐一验证。

固定测试覆盖四个方向的弹回、原始和弹回轨迹同屏、十二枚弹体并发，以及螺切刃的滑墙、贴墙和发射高度偏移。另在四个房间的局部地形上抽查敌方弹道和螺切刃预瞄。详见[测试报告](docs/Testing.md)。

[预测原理](docs/Mechanics.md) · [测试方法与限制](docs/Testing.md) · [丝之歌模组开发模板](https://github.com/silksong-modding/Silksong.Modding.Templates)

## 开源许可证

ConchTrajectory 采用 [MIT 许可证](LICENSE) 开源。

本项目由玩家独立制作。游戏、游戏资源及加载器均需另行获取。
