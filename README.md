# ConchTrajectory

English | [简体中文](README.zh.md)

See where a conch shell will bounce in *Hollow Knight: Silksong*. A dashed line follows each shell from its current position, and a dot marks each predicted bounce. Parry a shell and the line follows its new direction.

**[Download v1.1.0 for Windows](https://github.com/CauchyCCC/ConchTrajectory/releases/download/v1.1.0/ConchTrajectory-1.1.0.zip)** · [Release notes](https://github.com/CauchyCCC/ConchTrajectory/releases/tag/v1.1.0) · [BepInEx loader](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)

[Watch the gameplay demo on Bilibili (Chinese captions)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

[![Watch ConchTrajectory on Bilibili — two predicted shell paths cross above Hornet](docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

## Install

Tested on Steam for Windows x64 with game versions **1.1.33502** and **1.0.30000**, using **BepInExPack_Silksong 1.0.3** (BepInEx 5.4.23.4). The same plugin works on both builds.

1. Close the game. In Steam, right-click the game and choose **Manage → Browse local files**. Keep the folder containing `Hollow Knight Silksong.exe` open.
2. If BepInEx 5 is already working, skip this step. Otherwise, extract [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) to a temporary folder. Open `BepInExPack` and copy **its contents** into the game folder. Check that `winhttp.dll` sits beside the game executable.
3. Extract **ConchTrajectory-1.1.0.zip** from the release assets. Merge its `BepInEx` folder into the game folder. Keep only one copy of the plugin. The correct location relative to the game folder is

   ```text
   BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll
   ```

4. Launch the game. If you use a mod manager with separate profiles, put the DLL under the active profile’s `BepInEx/plugins` folder and launch through that profile.

Upgrading from v1.0.0? Close the game and replace the existing DLL. The mod keeps your settings. The ZIP contains the plugin, the MIT license and bilingual instructions. GitHub’s **Source code** downloads are for developers. Players do not need the .NET SDK.

## Playing

Look for shells fired by **Driznit**, **Driznarga**, **Great Conchflies** and **Raging Conchfly**. Each path shortens as the shell travels and disappears when it breaks, despawns or leaves the scene. The overlay reads game state without changing movement, damage or enemy behaviour.

### Pause menu

Press **Esc** or the controller’s pause button during play. Choose **ConchTrajectory** between the options and quit buttons. The panel uses the game’s fonts, ornaments, cursors and menu sounds. Chinese game locales use Chinese labels. Other locales use English.

- Move up and down to select a row. Press left or right to adjust it. The preview updates immediately and changes save automatically.
- On **Colour**, cycle through nine presets or confirm to edit individual RGB channels. You can also change opacity, line width, bounce marker radius, dash length and gap length.
- In **Shortcuts**, confirm a row and press a new key, or tap or hold a controller button and release it. Press Esc or Pause to cancel. Backspace clears a keyboard binding. On a gamepad row, cycle left or right to **Off** to unbind it.
- Reset appearance and shortcuts separately by confirming twice. Back returns one level and keeps the game paused.

| In-game action | Keyboard default | Controller default |
| --- | --- | --- |
| Toggle paths and save | **F8** | **Tap L3** (click and release the left stick) |
| Reload configuration from disk | **F9** | **Hold L3** for at least 0.65 seconds |

A tap and a hold can share one button. With the defaults, holding L3 reloads once and releasing it leaves visibility unchanged. The menu checks for duplicate mod shortcuts. Game actions still work on their original buttons, so avoid bindings you use in combat.

### Configuration file

After the first launch, you can edit `BepInEx/config/local.silksong.conchtrajectory.cfg`. Save the file and press **F9** during play. If you changed the reload key, use the previous key once.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `true` | Show paths |
| `Color` / `Opacity` | `#85FFE1` / `0.68` | RGB colour and opacity from 0 to 1 |
| `Width` / `DotRadius` | `0.065` / `0.112` | Line width and dot radius in world units. Set the radius to 0 to hide dots |
| `Dash` / `Gap` | `0.34` / `0.20` | Dash length and spacing |
| `ToggleKey` / `ReloadKey` | `F8` / `F9` | Unity Input System key names |
| `TogglePad` / `ReloadPad` | `L3` / `HoldL3` | Controller bindings. Prefix a button with `Hold` for a long press. Use `None` to unbind |
| `Refresh` | `0.1` | Seconds between terrain checks. Turns can trigger an earlier update |
| `MaxLength` / `MaxTurns` | `110` / `64` | Limits per path. Set MaxTurns to 0 to show only the first segment |

## Troubleshooting

- **No line at the title screen?** This is expected. Check `BepInEx/LogOutput.log` for a line containing both `ConchTrajectory` and `Ready`. If missing, check for an extra folder level and confirm the active profile.
- **Loaded but invisible?** Check `Enabled` and `Opacity`. The overlay starts when a supported shell is flying. It does not predict windups or body charges.
- **A later bounce looks wrong?** Sharp corners, moving terrain and future camera movement can change the path. [Report an issue](https://github.com/CauchyCCC/ConchTrajectory/issues) with the game version, room, enemy and a short description. Remove personal paths from any log excerpts.
- **Uninstall** by closing the game and removing `ConchTrajectory.dll`. Keep BepInEx if other mods use it.

## Build and test

Use PowerShell 7 on Windows with a local Steam installation. Adjust the game path as needed.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong'
.\scripts\Setup.ps1
.\scripts\Build.ps1 -GameDir $game -Test -WithHarness
.\scripts\Verify.ps1 -GameDir $game
.\scripts\Package.ps1
.\scripts\Test-Package.ps1 -GameDir $game
```

Setup downloads a pinned .NET 10 SDK and loader into project-local folders and verifies their hashes. Game assemblies are read from the local installation. These commands build into `artifacts/` and test installation in an isolated directory. They do not deploy to Steam.

The pause menu was tested in the Unity player with a virtual keyboard and gamepad. Physical controller layouts remain unverified.

The release DLL passed the fixed Unity tests on both game builds. These covered four parry directions, 12 simultaneous shells and terrain samples from four rooms. The [test report](docs/Testing.md) lists results from 1,152 additional launches per build. Sharp corners can still change later bounces.

[Prediction details (中文)](docs/Mechanics.md) · [Test methods (中文)](docs/Testing.md) · [Silksong modding templates](https://github.com/silksong-modding/Silksong.Modding.Templates)

## License

ConchTrajectory is released under the [MIT License](LICENSE).

An unofficial fan project. The game, its assets and the loader are distributed separately.
