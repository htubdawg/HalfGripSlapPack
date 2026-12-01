# Slap Pack for Half Grip

**Version 0.8.22** · for Half Grip Demo 0.419 · needs [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools) **1.0.6 or newer**

More things to grab in your car: adjust the rear-view mirror, wind the windows down, use the turn signals, and clear rain and slush
with working windshield wipers. Rain builds up on the windshield and distorts the view until you wipe it away. Side and rear windows get lighter, self-clearing weather.

Slap Pack additions are limited to the game's original chassis. Custom chassis such as **Helicopter** and **Dacia Body** are skipped, even when they reuse stock cockpit parts. Refitting a custom chassis removes Slap Pack's additions; returning to a stock chassis lets them reattach. Other mods' guns and accessories do not disable Slap Pack.

| Wipers parked | Mid-sweep, clearing the rain |
|---|---|
| ![Rainy Tokyo through the windshield with both wipers parked along the bottom of the glass](docs/images/wipers-stopped.png) | ![Both wipers sweeping up the windshield, leaving a clear path through the rain](docs/images/wipers-moving.png) |

## In the cockpit

Use the game's normal hand/grab control.

| Control | How to use it |
|---|---|
| **Rear-view mirror** | Grab the casing and drag to aim it. Release to save the position. Right-click while hovering or holding to reset |
| **Window cranks** | Grab either door's crank and move your hand in circles. Clockwise lowers that window; counterclockwise raises it |
| **Turn-signal stalk** (left) | Grab the end and move down for left, up for right. A halfway tap gives three flashes; full travel latches it. Return to neutral to cancel |
| **Wiper speed sleeve** (right) | Hover the hand over the stalk and scroll up/down through **0 / I / II / III**: off, intermittent, continuous, fast. Holding right-click on the end and dragging up/down still works too, including on a controller |
| **Washer stalk** (right) | Left-click and pull down to spray and wipe. Release stops the spray; a quick pull completes at least three full wipe cycles |

The mirror now defaults to a **16° field of view**. Its adjustment is saved between races. If you have the Smart Mirror upgrade,
auto-aim stays active until you manually move or reset the mirror.

The two windows move independently and start fully raised each race. Turn signals have dashboard arrows, exterior lamps and a relay
click, and cancel after you complete the indicated turn. The wipers finish their stroke before parking when switched off.

### Rain and snow

Version **0.8.22** updates glass weather on a fixed whole number of frames (about 40 per second) instead of a 20 Hz timer, so snow, slush and the wiped area move in step with the picture, and draws thin snow and water in distance order so far-away exhaust smoke no longer paints over it. Version **0.8.21** stops see-through objects such as Procedural Mountain's ice arches and tree sprites from showing through windshield snow: every snow pixel is now either solid (and blocks everything behind it) or a faint dusting, and snow fills in as hard pixel speckles. Version **0.8.20** reworks windshield snow: packed snow and thick slush now fully hide what is behind the glass (transparent objects such as rain and effects no longer show through), snow melts into grey slush from the bottom of the glass and where it gets wet, and the blades plow snow into ridges at the ends of their stroke instead of deleting it. Version **0.8.19** removes the development-only cabin geometry report (`Windows.WriteGeometryReport`). Version **0.8.18** makes each wiper an arm plus an angled blade joined near its middle, like a real wiper, instead of one straight stick from the pivot. Version **0.8.17** restores the right-click drag on the wiper stalk for mouse users (0.8.16 had limited it to controllers). Version **0.8.16** sets the wiper speed with the **mouse wheel** while the hand hovers the right-hand stalk (the right-click drag still works, including on a controller), and lays the blades out in a **tandem pattern** whose sweeps overlap in the middle of the glass. Version **0.8.15** makes the turn-signal stalk and dash indicators respond to cockpit light like the washer stalk (they faced away from it and stayed black under a dark map's cabin lamp), and the flashing arrow now glows by itself. Version **0.8.14** added the mod manager icon. Version **0.8.13** is for game 0.419. Slap Pack now also works in the **tutorial**, where 0.8.11–0.8.12 stayed off. Version **0.8.12** added depth occlusion for the **held 3D gun**, whose model can extend past the windshield. Its mesh silhouette blocks glass tint/slush and refraction without moving the gun or its firing point. This also applies with refraction disabled. The stock-chassis restriction remains. Confirm the mod manager or startup log shows **Slap Pack 0.8.22** when testing.

On the windshield, rain leaves droplets and running water. Snow builds up into a solid, opaque layer; the defroster softens it into grey,
see-through slush from the bottom up, rain soaks it, and flakes landing on wet glass turn straight to slush. Impacts, airflow and car speed
affect the buildup and runoff. The blades squeegee water off their swept area and plow snow and slush ahead of them, leaving ridges below
the parked blades and at the top of each stroke. Water bends the view through the glass using the current frame,
with point filtering to match the game's pixels.

All side windows (including quarter panes) and the rear glass get sparse rain beads and light snow patches. A thin, irregular wet layer connects the brighter beads and runoff without requiring a wiper. Side droplets run downward
and trail with airflow, leaving narrow, fading rivulets with bright and dark rims; the sheltered rear beads move more slowly. Snow favors the edges. These surfaces drain/dry and shed snow
naturally, with added opacity capped at 40% per pixel on the sides and 36% on the rear, since there is no rear wiper or defroster.
Door-window deposits move with the crank-operated glass and disappear below the sill when lowered.

Vanilla rain and snow work on their own. **Continuous mode (II)** is intended for vanilla rain; use intermittent for lighter weather
and fast for heavier rain. Mode selection stays manual.

[Open World](https://github.com/htubdawg/HalfGripOpenWorld) weather is supported through its public **WeatherView v1** API, including
variable rain/snow intensity and world wind. Open World **0.24.0 or newer** provides it.
Older Open World builds fall back to the vanilla weather flags, without variable intensity.

## Install

You need Windows and the game on Steam.

### Easy way: the installer

1. Download `HalfGrip-Mods-Installer.exe` from the [HalfGripMods Releases page](https://github.com/4l3x4nd3r0/HalfGripMods/releases)
   (the newest release called **installer**) and open it.
2. Close the game. In the installer, press **+ ADD**, paste `https://github.com/htubdawg/HalfGripSlapPack`, then press **ADD**.
3. Find **Slap Pack** and press **INSTALL**.
4. Start the game from Steam. The first start compiles the mod, which takes a few seconds. The main-menu mod manager should list **Slap Pack**.

The installer sets up BepInEx and HalfGripTools if they are missing. Open it again to update; **CHECK NOW** checks for updates straight away.
More about installing and removing mods is in the [HalfGripMods README](https://github.com/4l3x4nd3r0/HalfGripMods#install).

### Manual steps

1. Install BepInEx and [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools) **1.0.6+** if needed. Steps 1 and 2 of the
   [HalfGripTools README](https://github.com/4l3x4nd3r0/HalfGripTools#install) cover both.
2. Download `SlapPack-<version>.zip` from this repository's **Releases** page (or **Code > Download ZIP**) and unzip it.
3. Delete any older `SlapPack` folder in `<game>\BepInEx\HalfGripMods\`, then copy the **`SlapPack`** folder from the download into it.
4. Start the game and wait for the main menu. The mod manager should list **Slap Pack**.

> [!IMPORTANT]
> **Copy only the `SlapPack` folder, not the whole download.** The release ZIP contains `SlapPack\` at its top; the Code ZIP contains `HalfGripSlapPack-main\`, with `SlapPack` inside it.
> `mod.json` must sit directly inside `HalfGripMods\SlapPack\`.

Correct layout:

```text
Half Grip Demo\
└── BepInEx\
    └── HalfGripMods\
        └── SlapPack\
            ├── icon.png
            ├── mod.json
            └── src\
```

`<game>` is usually `C:\Program Files (x86)\Steam\steamapps\common\Half Grip Demo`.
The `SlapPack` folder contains only `icon.png`, `mod.json` and `src`. Development files, including the root `SlapPack.csproj`, stay outside the installed mod.

## Settings

Settings are written to `BepInEx\config\halfgrip.slappack.cfg` after the first launch. Close the game before editing it in Notepad,
then restart. Each setting has a comment in the file. Existing saved settings are kept when updating, so a changed default (such as
`MirrorFOV = 16` or the wiper `StalkUpAngle = 24`) only applies to an existing file if you set it yourself.

| Setting | Default | What it does |
|---|---|---|
| `Mirror.MirrorFOV` | `16` | Rear-view field of view in degrees (10–60). Lower values zoom in |
| `Mirror.IncludeCarInterior` | `true` | Includes the car's 3D cabin in the mirror view |
| `Mirror.Sensitivity` | `8` | How quickly the mirror moves while dragging |
| `Mirror.HorizontalLimit` / `VerticalLimit` | `30` / `20` | Maximum mirror adjustment in degrees |
| `Windows.Enabled` | `true` | Enables the two window cranks and moving glass |
| `Windows.WeatherEffects` | `true` | Light side/rear rain and snow; independent of crank and wiper settings |
| `Windows.TintOpacity` | `0.04` | Tint on raised side-window glass |
| `Windows.TurnsForFullTravel` | `3` | Crank turns from fully raised to fully lowered |
| `TurnSignals.Enabled` | `true` | Enables the signal stalk, arrows and exterior lamps |
| `TurnSignals.ClickSound` / `ClickVolume` | `true` / `0.35` | Relay sound and volume |
| `TurnSignals.ShortFlashes` | `3` | Flashes for a released halfway tap (1–6) |
| `TurnSignals.BlinkHalfPeriod` | `0.4` | Seconds per on/off phase (0.2–1) |
| `TurnSignals.CancelArmSteering` / `CancelCenteredSteering` | `12` / `4` | Steering degrees into the turn that arm self-cancel, and how close to center completes it |
| `TurnSignals.CancelMinimumTurn` | `15` | Degrees the car must actually turn before the signal cancels, so moving the wheel while parked does not cancel it |
| `TurnSignals.StalkExtraLength` / `StalkUpAngle` | `1.8` / `30` | Signal stalk length past the wheel rim, and its upward angle in degrees |
| `Wipers.Enabled` | `true` | Enables wipers and their controls. `false` also removes windshield rain/snow |
| `Wipers.WeatherEffects` | `true` | Enables windshield rain/slush/snow buildup and wiping |
| `Wipers.StalkLength` / `StalkUpAngle` | `3.5` / `24` | Wiper stalk length (shortened automatically to clear the shifter) and upward angle in degrees (0–30) |
| `Wipers.IntermittentPause` | `2.5` | Seconds parked between wipes in mode I |
| `Wipers.RainObscuration` | `1` | Strength of windshield water obscuration |
| `Wipers.RefractionEnabled` | `true` | Water distortion; disabling it keeps the tint overlay |
| `Wipers.RefractionCaptureWidth` | `320` | Scene-copy width (320–1280). Higher values give finer detail at more cost |
| `Wipers.RefractionStrength` | `0.008` | Strength of the distortion |
| `Diagnostics.VerboseLogging` | `false` | Detailed binding, weather-provider, refraction, mirror and held-gun logs |
| `Diagnostics.RefractionDebugTint` | `false` | Magenta wet-mask diagnostic; leave off for normal play |

## Notes

- **Troubleshooting:** check `BepInEx\LogOutput.log` for `Loaded Slap Pack` and any warnings/errors. For weather problems, enable
  `Diagnostics.VerboseLogging`, restart, and share the log. [Development notes](docs/development.md) explain the diagnostics.
- **Tutorial:** it starts without a loadout from the race menu, so the game fits the stock car and Slap Pack works there.
- **Multiplayer:** turn signals are local visuals and are not replicated to other players' cars.
- **Limitations:** windows change the visible glass, not bullet collision or sound. There is no persistent ice/frost, washer-fluid
  consumption, automatic rain sensing or hazard-light control. Unsupported door artwork is skipped with a warning.
- **Removing the mod:** close the game and delete `SlapPack` from `BepInEx\HalfGripMods\`, or use the installer.
- **Speedrun mode:** HalfGripTools does not load gameplay mods in speedrun mode.
- **For developers:** see [build, validation and rendering notes](docs/development.md) and the [public weather API contract](docs/public-weather-api.md).
