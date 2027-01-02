# ConchTrajectory

English | [简体中文](README.zh.md)

See where a shell will bounce in *Hollow Knight: Silksong*. A dashed line follows each shell and dots mark the predicted bounces. Give deflected shells their own style and preview your **Conchcutter** throw before you fire.

**[Download v1.2.1 for Windows](https://github.com/CauchyCCC/ConchTrajectory/releases/download/v1.2.1/ConchTrajectory-1.2.1.zip)** · [Release notes](https://github.com/CauchyCCC/ConchTrajectory/releases/tag/v1.2.1) · [BepInEx loader](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)

[Watch the gameplay demo on Bilibili (Chinese captions)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

[![Watch ConchTrajectory on Bilibili — two predicted shell paths cross above Hornet](docs/cover.jpg)](https://www.bilibili.com/video/BV1tX2vz2EsH/)

## New in v1.2.1 · Distance fade

The next stretch of each enemy shell’s route stands out. Dashes and bounce markers fade farther along the path, then brighten as the shell approaches. These captures show only the overlay for three shells on the same frame. [See the same shells a moment later](docs/fade-later.png).

| 0% · Uniform opacity | 80% · Default fade |
| --- | --- |
| ![All three paths at uniform opacity](docs/fade-before.png) | ![The next stretch of each shell’s path stands out](docs/fade-after.png) |

Go to **Esc → ConchTrajectory → Original paths / Deflected paths → Distance fade**. Adjust either style independently in 5% steps. **0%** restores the previous look. At the default **80%**, the closest section keeps your chosen opacity and the farthest section retains 20% of it. Conchcutter aim and flight paths stay at uniform opacity.

## Install

v1.2.1 was tested on the Windows x64 Steam build **1.1.33502** with **BepInExPack_Silksong 1.0.3** (BepInEx 5.4.23.4).

1. Close the game. In Steam, right-click the game and choose **Manage → Browse local files**. Keep the folder containing `Hollow Knight Silksong.exe` open.
2. If BepInEx 5 is already working, skip this step. Otherwise, extract [BepInExPack_Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) to a temporary folder. Open `BepInExPack` and copy **its contents** into the game folder. Check that `winhttp.dll` sits beside the game executable.
3. Extract **ConchTrajectory-1.2.1.zip** from the release assets. Merge its `BepInEx` folder into the game folder. Keep only one copy of the plugin. The correct location relative to the game folder is

   ```text
   BepInEx/plugins/ConchTrajectory/ConchTrajectory.dll
   ```

4. Launch the game. If you use a mod manager with separate profiles, put the DLL under the active profile’s `BepInEx/plugins` folder and launch through that profile.

**Upgrading from an earlier release?** Close the game and replace the DLL. Keep the configuration file. Upgrading from v1.2.0 preserves all three styles and your shortcuts. Both new fade settings start at 80%. When upgrading from v1.0 or v1.1, your existing style is copied once to deflected shells and the default enemy toggle moves to a double tap on L3. Custom bindings take priority. If F7 or a single L3 tap is already in use by the mod, the corresponding aim shortcut starts unbound.

The ZIP contains the plugin, the MIT license and bilingual instructions. GitHub’s **Source code** downloads are for developers. Players do not need the .NET SDK.

## Playing

Look for shells fired by **Driznit**, **Driznarga**, **Great Conchflies** and **Raging Conchfly**. Each path shortens as the shell travels and disappears when it breaks, despawns or leaves the scene. The overlay reads game state without changing movement, damage or enemy behaviour.

**Deflected shells can still hurt you.** Wall bounces keep the current style. Parrying a shell switches its remaining path to the deflected style until it disappears. Both enemy styles match by default.

**Conchcutter aim** starts off. Equip the tool and tap **F7** or **L3** once. An amber line follows your movement, facing and wall slides. Tap again to switch it off. The preview hides while paused, during room transitions and when the tool is unequipped. The game randomises the launch height by ±0.10 world units. The preview uses the midpoint and the live path corrects to the actual shot. A small offset near a corner can change later bounces.

| In-game action | Keyboard default | Controller default |
| --- | --- | --- |
| Toggle Conchcutter aim and flight paths | **F7** | **Tap L3** |
| Toggle original and deflected enemy paths | **F8** | **Double tap L3** |
| Reload configuration from disk | **F9** | **Hold L3** for at least 0.65 seconds |

L3 is the left stick button (LS on Xbox). Press the stick straight into the controller while keeping it centred. The default single tap waits 0.28 seconds after release for a possible second tap. Holding L3 reloads once without toggling either overlay. The two switches save independently. R3 remains available for the game.

### Pause menu

Press **Esc** or the controller’s pause button during play. Choose **ConchTrajectory** between the options and quit buttons. The panel uses the game’s fonts, ornaments, cursors and menu sounds. Chinese game locales use Chinese labels. Other locales use English.

- Choose **Original paths**, **Deflected paths** or **Conchcutter paths**. Under Deflected paths, confirm **Copy original style** twice to match the current original style once.
- Move up and down to select a row. Press left or right to adjust it. The preview updates immediately and changes save automatically.
- On **Colour**, cycle through nine presets or confirm to edit individual RGB channels. You can also change opacity, line width, bounce marker radius, dash length and gap length.
- In **Shortcuts**, confirm a row and press a new key, or tap, double tap or hold a controller button and release it. Press Esc or Pause to cancel. Backspace clears a keyboard binding. On a gamepad row, cycle left or right to **Off** to unbind it.
- Reset appearance and shortcuts separately by confirming twice. Back returns one level and keeps the game paused.

The menu checks for duplicate mod shortcuts. Game actions still work on their original buttons, so avoid bindings you use in combat.

### Configuration file

After the first launch, you can edit `BepInEx/config/local.silksong.conchtrajectory.cfg`. Save the file and press **F9** during play. If you changed the reload key, use the previous key once.

The `[Appearance]`, `[Deflected]` and `[Conchcutter]` sections share six style settings. The two enemy styles each have an additional setting for distance fade. Keep `SplitProfiles = true` to prevent repeating the one-time migration.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Enabled` / `AimEnabled` | `true` / `false` | Enemy paths and Conchcutter aim |
| `Color` / `Opacity` | `#85FFE1` / `0.68` | Conchcutter uses `#FFCA76`. Opacity ranges from 0 to 1 |
| `FadeStrength` | `0.80` | Original and deflected paths only. Use 0 for uniform opacity or 1 for a fully transparent far end |
| `Width` / `DotRadius` | `0.065` / `0.112` | Line width and dot radius in world units. Set the radius to 0 to hide dots |
| `Dash` / `Gap` | `0.34` / `0.20` | Dash length and spacing |
| `AimKey` / `ToggleKey` / `ReloadKey` | `F7` / `F8` / `F9` | Unity Input System key names |
| `AimPad` / `TogglePad` / `ReloadPad` | `L3` / `DoubleL3` / `HoldL3` | Tap, double tap or hold. Use `None` to unbind |
| `Refresh` | `0.1` | Seconds between terrain checks. Turns can trigger an earlier update |
| `MaxLength` / `MaxTurns` | `110` / `64` | Limits per path. Set MaxTurns to 0 to show only the first segment |

## Troubleshooting

- **No line at the title screen?** This is expected. Check `BepInEx/LogOutput.log` for a line containing both `ConchTrajectory` and `Ready`. If missing, check for an extra folder level and confirm the active profile.
- **Loaded but invisible?** Check the corresponding toggle and opacity. Equip Conchcutter to aim. Enemy paths start at launch. Enemy wind-ups and conchfly body charges are outside the current scope.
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

The pause menu and shortcuts were tested in the Unity player with a virtual keyboard and gamepad. A player confirmed the same controls on an Xbox controller in v1.2.0. Other controllers and custom Steam Input layouts may vary.

The fixed Unity tests cover four parry directions, mixed style rendering, 12 concurrent shells and Conchcutter throws while sliding, near walls and at both height offsets. The [test report](docs/Testing.md) also covers launches against collision geometry sampled from four rooms.

[Prediction details (中文)](docs/Mechanics.md) · [Test methods (中文)](docs/Testing.md) · [Silksong modding templates](https://github.com/silksong-modding/Silksong.Modding.Templates)

## License

ConchTrajectory is released under the [MIT License](LICENSE).

An unofficial fan project. The game, its assets and the loader are distributed separately.
