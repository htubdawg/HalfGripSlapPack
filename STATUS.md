# Frame-locked glass weather and distance-sorted overlay — 0.8.22

Player report on 0.8.21 (Procedural Mountain, vanilla snowy-night profile): solid snow now blocks the arches and exhaust, and the depth mask works (verbose log: ~4,000–4,500 packed pixels, one depth submission per frame). But car exhaust still drew over the light dusting, and the windshield snow felt as if it ran at an incompatible frame rate.

**Cadence.** `WindshieldWeatherClock` stepped the field whenever 1/20 s had built up. At 144 FPS that falls on every 7th or 8th frame in an irregular pattern, and the cleared area trailed the blade by up to 50 ms. The clock now steps on every Nth rendered frame. N is the whole number of frames nearest to 1/40 s, computed from a smoothed frame time with ±0.75 hysteresis so it never alternates between two values: every frame at 30–60 FPS, 2 at 75, 3 at 120, 4 at 144–165, 6 at 240. A frame with no recorded time (paused, or a second call in the same frame) never steps. The hitch cap (0.25 s, no catch-up), washer fraction and directed wipe path are unchanged. `WindowWeatherInstaller` (side/rear glass) now uses the same clock instead of its own 0.05 s timer.

**Cost.** With up to twice as many updates, each one is cheaper. Wiping and plowing only visit pixels within either blade's reach (precomputed lists) instead of the whole field in every pass: 0.37 → 0.22 ms per update in the CPU bench, with identical results. The depth mask's index upload is skipped when the packed set has not changed. One update (deposit 0.21, wipe 0.22, mask 0.09 ms on the bench, which is faster than Unity's Mono) now costs about the same CPU per second as before, spread evenly over frames.

**Exhaust over the dusting.** The overlay material (`WindowMaterials.Precipitation`, windshield and side/rear) moves from queue 2999 to 3000. URP sorts that queue back to front by distance, so transparent surfaces beyond the glass (exhaust, `IceTile` arches, tree sprites, rain) draw first and are covered by thin snow and water, while nearer cockpit surfaces (hands, gun sprites, stalks, indicators) draw after it. 2999 had drawn it before every transparent surface; 0.8.10's original 3001 drew it after all of them, over the hands. The packed-snow depth mask is unchanged. Distance sorting uses each renderer's bounds centre, so a transparent object with a custom sorting layer/order or a centre nearer than the glass's centre can still draw over the dusting.

Validation: compile check against HalfGripRefs 0.419 passes with zero warnings/errors. All 181 tests pass. The clock test now checks seven frame rates (30–240 FPS, with ±8 % frame-time wobble) for a single constant frame stride and 28–62 updates per second, and that a frame with no time does not step. The plow, melt, mask and other field tests are unchanged and pass with the reachability lists. These checks do not validate GPU ordering or frame pacing in the game.

Runtime checks: on Procedural Mountain in snow, smoke from cars ahead should look covered by thin snow, not drawn over it. Hands, the hanging gun, stalks and dash arrows must still draw over the snow, including when the hand is raised in front of the windshield. Snow and the wiped area should move smoothly with the blade at your frame rate. Compare smoothness with `Wipers.WeatherEffects` off and on. Confirm the log shows Slap Pack 0.8.22.

---

# Snow show-through on transparent scenery — 0.8.21

Reported on 0.8.20 (Procedural Mountain, snow): the ice arches showed through the windshield snow completely, and trees had a jagged, very visible outline.

Cause: the arches are the game's `Arch1`–`Arch3` with the `IceTile` material (URP Lit, base alpha 0.86, so transparent), and the backdrop trees are sprites, which also draw in the transparent queue. Both draw after the snow overlay (queue 2999). 0.8.20 masked only pixels at cover ≥ 0.9, while snow at 0.6–0.9 cover still looked nearly solid. Transparent scenery drew over those pixels at full strength: the arch appeared through the snow, and trees appeared through the unmasked pixels between masked ones, giving the jagged outline.

Fix: `WindshieldWeatherOptics.Cover` now makes every frozen pixel either packed or a dusting. Packed means cover at or above a fixed per-pixel threshold between 0.35 and 0.6 (`Threshold(k)`, from the shared grain hash): the pixel is exactly opaque and in the depth mask. A dusting is drawn at 0.55 × cover, at most about 0.33. The overlay colors and `PackedTriangles` use the same per-pixel threshold, so whatever looks solid is masked and whatever is not masked is faint. Spreading the threshold makes accumulating snow fill in as hard pixel speckles instead of smooth waves following the deposition pattern. Simulation, slush and plowing are unchanged from 0.8.20.

Still possible: a transparent object behind an unwiped water film (rain, not snow) or a light dusting draws at full strength there, because a translucent overlay cannot dim things drawn after it.

Validation: compile check against HalfGripRefs 0.419 passes with zero warnings/errors. All 181 tests pass. The new test simulates snow with intermittent wipers and checks every pixel: each solid pixel is in the mask, no see-through pixel is, and unmasked cover stays ≤ 0.35. The thin-slush assertion is tightened to < 0.25 opacity. The scene dumps confirm `IceTile`'s alpha and the arch hierarchy. These checks do not validate GPU rendering.

Runtime checks: on Procedural Mountain in snow, the arches and trees must not show through solid snow, and no jagged tree outlines should appear inside snow-covered areas. With `VerboseLogging`, the packed-snow depth mask line should report non-zero packed pixels and depth submissions while the glass is snowy; if submissions stay at 0, report it. Confirm the log shows Slap Pack 0.8.21.

---

# Windshield snow and slush rework — 0.8.20

Reported: the snow cover on the windshield let some models show through unnaturally; asked for a general snow improvement with slush.

**Show-through cause.** The windshield overlay draws in transparent queue 2999 without writing depth (0.8.10 chose that queue so transparent gun/hand surfaces still draw over it). Any transparent surface behind the glass that draws later, such as the game's rain particles, other cars' glass, alpha-blended foliage or effects, therefore passed the depth test and painted over the snow at full strength. Snow also topped out at 95 % opacity, so opaque scenery always showed faintly.

**Fix: packed-snow depth mask.** `WindshieldSnowOcclusion` builds a fixed grid of field-pixel corners on the real glass (`WiperWindshield.Surface`, 7.5 mm outside it: behind the overlay at 6 mm and the refraction surface at 4 mm as seen from the cabin). At each 20 Hz field change it indexes two triangles per packed pixel (`WindshieldWeatherState.PackedTriangles`). A RenderGraph raster pass on the existing cockpit camera, after sky and before transparents (the same event as the held-gun mask), draws that mesh with URP Lit's keyword-free `DepthOnly` pass (culling off) into the active camera depth. Transparent surfaces behind packed snow then fail the depth test. Cockpit models, the held gun, the refraction surface and the overlay itself are nearer the camera and are unaffected. No camera, shared material, mesh or camera setting changes. The pass is queued only when some pixel is packed. If URP Lit or its DepthOnly pass is missing, a warning is logged and the overlay works as before. Verbose logging reports packed pixels, graph records and depth submissions every five seconds.

**Optics.** `WindshieldWeatherOptics.Cover(snow, slush)` covers quickly with snow (×1.4) and more slowly with slush (up to 0.9). At or above 0.9 cover it returns exactly 1 ("packed"): the overlay pixel is fully opaque and is masked in depth. Water alone and thin slush stay translucent and are never masked. The refraction floor keeps full snow/slush cover.

**Slush.** New `Slush` layer in `WindshieldWeatherState`:
- Snow melts into slush at 0.004/s everywhere plus up to 0.03/s from the defroster at the bottom edge (falling off upward). Wet glass or falling rain adds 0.03/s.
- Slush thaws into runoff water at 0.02/s and sags with a quarter of the water's runoff (snow moves at 0.07).
- Snow film and flakes that land on a wet patch (water > 0.3) become slush directly. Flake size now varies (radius 1.3–2.8 field pixels).
- The overlay draws snow white with fixed per-pixel grain, a lit upper rim and shaded lower rim. Slush is grey-blue, darker where waterlogged, with wet glints. Point filtering is unchanged.

**Plowing.** The blades still squeegee water and relief from their swept area, but snow and slush are carried, not deleted. Each blade's reach is split into 48 radial bands. The load swept in a band lands in the unswept strip just ahead of the rubber (2.5 blade half-widths). What a full pixel cannot hold spills into a second strip, and beyond that it falls off, as does anything pushed past the edge of the glass. The next push picks the load up again, so it travels with the blade and stays where the stroke turns: below the parked blades and at the top of the sweep. To know the direction, `WindshieldWeatherClock` now reports each 50 ms blade path as start → turnaround → end (a stroke is far longer than one step). `WindshieldWeather` wipes the two legs in order. If a hitch packs several reversals into one step, it covers the whole range. The old min/max form remains for tests.

Side and rear windows are unchanged (their snow is capped at 40 % opacity and self-clears).

Validation: compile check against HalfGripRefs 0.419 (`tools/check-mod.sh`, HalfGripTools built from source) passes with zero warnings/errors. All 180 tests pass. Three tests are new: plowing leaves ridges and keeps over 20 % of the swept snow on the glass after one full stroke (26 % on the test glass; the rest goes off the pillar/top edge); defroster/rain melting and snow-on-water slush; packed cover is opaque and masked, water and thin slush are not, and the mask's triangles match the packed pixels. The wipe test now expects snow to be plowed, not deleted, and the clock test checks the kept direction. A CPU render of the field (snow with wipers off, medium snow, rain/snow mix on intermittent) showed the ridges and slush as intended. None of this validates Unity/GPU rendering, depth precision or live Open World weather.

Runtime checks: in heavy snow (Open World) with the wipers off, confirm that nothing behind fully covered glass shows through, especially rain particles, other cars and trees. Confirm the gun, hands, stalks and wiper blades still draw normally in front of the snow and that there is no flicker at the edges of packed areas. With wipers on, check that ridges build up below the parked blades and at the top of the stroke, that the swept area stays clear, and that slush forms at the bottom of the glass and in rain/snow mixes. Check the log for the depth-mask warning, and with `VerboseLogging` for non-zero packed pixels and depth submissions. Confirm the log/manager shows Slap Pack 0.8.20.

---

# Geometry report removed — 0.8.19

The development-only cabin geometry report (`WindowDiagnostics`, setting `[Windows] WriteGeometryReport`) is removed. When enabled it wrote the car's hierarchy, meshes and texture previews to `BepInEx/SlapPack/WindowDiagnostics/` on every player-car spawn, so a forgotten setting filled the folder with game-asset dumps and made asset extraction trivial. Release builds always defaulted to `false`; only the 0.2.0/0.2.1 test builds defaulted to `true`, and BepInEx keeps an existing value, so those testers could still have it on. The stale `WriteGeometryReport` line left in an existing `halfgrip.slappack.cfg` is now ignored. Existing report folders are not deleted; remove `BepInEx\SlapPack\WindowDiagnostics` by hand. `MeshSnapshot` stays, because the window, weather and wiper code still use it. Window, weather and wiper behavior is unchanged.

Validation: compile check against HalfGripRefs 0.419 (`tools/check-mod.sh`, HalfGripTools built from source) passes with zero warnings/errors. All 177 tests pass. These do not validate Unity/GPU rendering.

Runtime checks: start a race with an old config that still has `WriteGeometryReport = true` and confirm no new `WindowDiagnostics` folder appears and the log shows Slap Pack 0.8.19.

---

# Articulated wipers — 0.8.18

Reported: the blades still came straight out of the pivot as single sticks. Each wiper is now an arm plus a blade. The straight arm runs from the pivot to a joint at 0.58 × the wiper scale. The blade is attached at that joint, extending 0.42 outward and 0.36 inward, and sits 11° back from the arm toward the parked side, as in the supplied reference (mirrored, because these blades park toward the passenger side). The rubber, support and hinge are drawn in the blade's own frame (`WiperGeometry.BladePoint`). The arm, its edge and the hub follow the arm as before. The frame fit now checks the joint and both blade ends through the whole sweep. The arm parks at 8° and travels 88°, so the blade's outer end parks at about 3.5° and its inner end leads the arm by about 17°.

Rain/snow clearing uses `WiperGeometry.SweepAt`, which finds the one blade point at a given distance from the pivot and the arm angle that puts it over the pixel. The cleared area therefore follows the angled blade, and the uncleared patch near each pivot ends at the blade's inner end. On the stock glass about 60 % is cleared and about 13 % is cleared by both blades.

Validation: compile check against HalfGripRefs 0.419 passes with zero warnings/errors. All 177 tests pass. The frame-clearance sweep now covers the pivot, joint and both blade ends. A new test checks the blade's angle to the arm and that `SweepAt` returns the drawn blade's sweep. The overlap check uses the parked blade's real outer end. These do not validate Unity/GPU rendering.

Player confirmed in game (Tokyo, rain) that the parked and sweeping wipers look right; their two screenshots are in the README (`docs/images/`).

Release: `.github/workflows/release.yml` publishes `v<version>` with `SlapPack-<version>.zip` (the tracked `SlapPack/` folder only) when `SlapPack/mod.json` changes on `main`, or when run by hand. It skips versions that already have a release. It checks that the manifest, project and README versions agree and that `SlapPack/` holds only the icon, manifest and `src/`, and it runs the model tests. The notes are the STATUS.md sections newer than the previous `main` version. It cannot run the compile check, because the game DLLs are private.

Runtime checks: in addition to those below, confirm that the arm visibly meets the blade near its middle at an angle, that neither blade end leaves the glass at park or at full travel on both bodies, and that wet glass clears under the blade rather than beside it.

---

# Wiper scroll control and tandem sweep — 0.8.17 (0.8.16)

**Speed by mouse wheel.** With the free hand hovering any part of the right-hand wiper stalk, each wheel notch moves the sleeve one detent (up = faster: 0 → I → II → III), with the detent click and the dial art updating as before. `WiperScrollDetents` (Unity-free) accumulates fractional trackpad deltas to one notch, drops the partial notch on reversal or when the hand leaves the stalk, and does not bank scrolling past off/fast. It reads `GameInput.mouseScrollDelta`, so a muted game ignores it; nothing in the cockpit used the wheel before (the game's other wheel users are the outside camera, menus and the dev console). Scrolling is ignored while the hand holds anything. The right-button drag (`WiperKnobGrab`/`WiperKnobRotation`) is unchanged and still available to everyone, mouse and controller alike (0.8.16 had wrongly gated it on `GameInput.PadActive`; 0.8.17 removes that gate). The washer pull (left button) is unchanged.

**Tandem sweep.** Both blades still park pointing toward the passenger side and share one angle, but the layout now follows a tandem pattern: pivots at 18 % / 48 % of the opening width (were 17 % / 61 %), radius cap `min(0.55 width, 0.9 height)` (was `min(0.4 width, 0.8 height)`) still limited by the whole-sweep frame fit, park 5° and travel 90° (was 7° / 83°), so the driver blade leans slightly past vertical toward the left pillar. On the stock glass the driver blade (≈1.36) reaches past the passenger pivot; the swept areas overlap in the middle (≈12 % of the glass is wiped by both) and the total cleared area rises from ≈35 % to ≈58 %. The frame-fit loop now uses `TravelDegrees` instead of a literal 83. Because the parked blades stack, the passenger blade is drawn 0.014 further from the glass than the driver blade so the opaque quads never share a depth. Weather clearing reads the same geometry, so the cleared areas follow automatically.

Validation: compile check against HalfGripRefs 0.419 (`tools/check-mod.sh`, HalfGripTools built from source) passes with zero warnings/errors. All 176 tests pass: three new scroll-detent tests, and an overlap check on both test windshields (overlap, each blade keeps its own area, ≥50 % cleared, parked driver blade reaches past the passenger pivot) on top of the existing frame-clearance sweep. These do not validate Unity/GPU rendering, input in the live game or Open World weather.

Runtime checks: hover the stalk and scroll both ways with a mouse wheel and a trackpad; confirm one detent per notch, the click, the dial art and that scrolling with nothing hovered (or while holding the wheel, mirror, crank or a gun) changes nothing. Confirm the right-click drag still works with both a mouse and a controller. Watch both blades through a full sweep on both bodies: they should stay inside the frame, cross cleanly in the middle, stack without flicker when parked, and the hub/arm should not collide visibly with the dash or wheel. Check that rain and snow clear in the overlapping pattern, and that the washer jets still land on the glass. Confirm the log/manager shows Slap Pack 0.8.17.

---

# Cockpit lighting fix — 0.8.15

Reported on the dark EurekaMine track: its cabin lamp (a point light on the INTERIOR layer only) lit the washer stalk and the stock cockpit, but the turn-signal stalk and dash indicators stayed black.

Cause: `WindowMaterials.Transparent` asks for `Universal Render Pipeline/Unlit` and falls back to `.../Lit`. Unlit is not in the game's build (no scene in the 0.418/0.419 dumps uses it; the cockpit sprites use URP/Lit), so these parts render with Lit. Their generated quads were wound counter-clockwise in local XY, so `RecalculateNormals` pointed them at +Z, away from the cockpit camera and lamp (the game's sprites face −Z). Culling is off, so they still drew, but Lit does not flip back-face normals and they got no direct light. The wiper stalk shares `SignalStalkArtwork.Attach`, but its mirrored X reversed the winding, which is the only reason it faced −Z and lit correctly. In daylight the problem only showed as the signal parts missing the sun's direct light, on top of the ambient light.

Fix:
- New `CockpitFacing` (Unity-free) orients triangles toward −Z. `SignalStalkArtwork` orients both stalks with it, and `TurnSignalVisuals.Polygon` (indicator bezel, lens, highlight, arrow, glow) fans with it. The wiper stalk's winding is unchanged.
- `SignalDashLamp`: the lit arrow and its glow get `_EMISSION` with their own colour, so a flashing indicator glows without cabin light. The unlit arrow, bezel and lens are lit normally. Shaders without `_EmissionColor` are left unchanged.
- The exterior amber lamps and the window crank (`CrankArtwork.CreateVisual`, built from the door's own axes) are unchanged.

Validation: compile check against HalfGripRefs 0.419 (`tools/check-mod.sh`, HalfGripTools built from source) passes with zero warnings/errors. All 173 tests pass, including two new winding tests. These do not validate Unity/GPU lighting.

Runtime checks: on EurekaMine underground, the signal stalk and both indicators should be lit by the cabin lamp like the washer stalk, and the active arrow should glow green. In daylight on a stock map, check that the stalk and indicators are no darker than before and the lit arrow is not distractingly bright. Check the stalk still draws in front of the gauge needles and behind the wheel. Confirm the log/manager shows Slap Pack 0.8.15.

---

# Icon — 0.8.14

Adds `SlapPack/icon.png` (128×128 pixel art at 2×, like the other jMods icons: a red windshield in the rain with the wiper's swept arc, the rear-view mirror and a lit turn-signal arrow) and `"icon": "icon.png"` in `mod.json`, so the HalfGripTools mod manager shows a picture for Slap Pack. Manifest, README and project version are 0.8.14. README layout and CLAUDE.md's installable-folder rule list the icon. No code change, so the compile check and tests were not rerun; check in game that the picture shows in the mod manager.

---

# Maintenance update 0.8.13 — game 0.419

jMods audit. `gameVersion` 0.419 (was 0.418); `tools` stays 1.0.6. Manifest, README and project version are 0.8.13.

Fixed:
- **Tutorial:** `ChassisCompatibility.AllowsAdditions` returned false while `PlayerLoadout.Known` was false, and the tutorial clears it (`TutorialGate.Play` calls `PlayerLoadout.Forget`), so every addition stayed off there. (The Playground is only opened by a dev command, which sets the loadout.) With an unknown loadout the game fits no chassis item (`LoadoutSpawner.ResolveLoadout` returns its editor list or nothing; `CarSkinController` uses the stock skin), so an unknown loadout now counts as the stock car. An unavailable original catalog still disables everything. Tests updated (one new).
- **Held-gun occlusion:** the per-frame scan reuses renderer and material lists (`GetComponentsInChildren(false, list)`, `GetSharedMaterials(list)`) instead of allocating while the glass is wet. The draw array handed to the render pass is still a fresh snapshot.
- **Weather source:** a bound WeatherView that reports inactive (outside Open World) is kept, not looked up and re-bound every two seconds. The missing-API warning now says to update Open World (0.24.0+) instead of pointing at the old API test branch.
- **Config comments:** `Windows.Enabled` no longer says "prototype"; `Wipers.Enabled` says it also removes windshield weather; `VerboseLogging` lists the mirror and held-gun diagnostics; `WriteGeometryReport` says where the report goes and that it holds game assets.
- **README:** Open World's WeatherView is in its releases since 0.24.0 (the test-branch link is gone, also from docs/public-weather-api.md); the settings table lists every setting (`StalkLength`, the turn-signal timing/cancel/stalk settings, `WriteGeometryReport`).

Checked against game 0.419: every member named by string still exists (`SmartMirror.baseLocalRotation`; `Grabber.Update`, `LateUpdate`, `BeginHeldLook`, `UpdateIndicators`, `TryInteract(bool)`; `GameInput.HandUp(int)`). The wiper-knob transpiler also rewrites `Grabber.Update`'s second `HandUp(0)` (the `suppressSweep` reset); that one runs with nothing held, so it behaves as before. `ItemCatalog.Instance` loads from Resources, so the chassis snapshot taken in `Mod.Load` is available before HalfGripTools injects items (that happens at scene load / `UpgradeMapper.Awake`). The rear camera's stock FOV in the 0.419 dumps is 28.07°, as the `MirrorFOV` comment says.

Validation: compile check against HalfGripRefs 0.419 / Unity 6000.3.22f1 passes with zero warnings/errors. The first pass used HalfGripTools 1.0.6 built from source; after the fixes, building HalfGripTools was refused in this session, so it ran against a stand-in `HalfGripTools` assembly with the `HalfGripMod`/`ModContext` members Slap Pack uses (signatures copied from HalfGripTools 1.0.6). All 171 tests pass.

Runtime checks: everything listed for 0.8.12 below, plus start the tutorial from the main menu and confirm the mirror, cranks, stalks, wipers and weather attach; then equip Helicopter/Dacia from the race menu and confirm they are still excluded.

---

# Test update 0.8.12 — held 3D gun depth occlusion

The player confirmed the prior transparent-queue change did not fix the held 3D weapon and supplied a screenshot. The aim model is distinct from the hanging cockpit sprite and its authored geometry can extend beyond the windshield. An opaque model rendered before the glass still loses the depth test to nearer glass, so queue 2999 alone cannot solve this case.

HeldGunWeatherOcclusion selects only active Gun.aimModel mesh/skinned renderers belonging to the current player's fpvCamera, with enabled renderers, included layers and solid/cutout materials. It queues a depth-only RenderGraph pass after sky, immediately before the existing refraction pass. The native material's enabled DepthOnly pass retains its cutout texture, material properties and vertex deformation. Transparent attachments, sprites, world weapons and inactive models are excluded. A missing/disabled depth pass warns once per material rather than masking a bounding rectangle.

The pass preserves projection X/Y/W, compressing only Z about the original near plane by 0.001. This retains the exact projected silhouette and near clipping while putting the depth silhouette in front of the glass. The gun's existing color remains untouched. Both the later refraction mesh and ordinary tint/slush overlays then fail depth inside that silhouette. It also works when refraction is disabled: attachment eligibility is based on actual owned windshield or side/rear weather, independent of refraction. Uses the existing camera and depth attachment, with explicit read/write dependency and scoped command-matrix restoration in finally. No camera properties, gun transforms/fire points, shared materials/meshes, shader keywords or light settings are changed, and there is no extra camera or previous-frame copy. Unload unsubscribes the callback before tearing down weather; custom chassis remain excluded.

Manifest, README and project version are 0.8.12. Compile check against HalfGripRefs 0.419 / Unity 6000.3.22f1 and HalfGripTools 1.0.6 passes with zero warnings/errors. All 170 tests pass, including new perspective/off-axis silhouette, near clipping and ordinary/reversed GPU depth conversion checks. Inspected the supplied URP RenderGraph camera setup to use the same CPU projection convention for SetViewProjectionMatrices. CPU tests and command submission do not establish final GPU pixels.

Runtime checks: reproduce the supplied held-shotgun overlap in rain and snow, refraction enabled and disabled; test all stock 3D guns, aiming at screen edges, recoil/spin, moving parts, release and gun swaps. Include custom guns exposing Gun.aimModel and enabled DepthOnly materials, both stock bodies, side glass, camera changes, foreground particles and any depth-based postprocessing. Verify water refraction near weapon edges does not smear sampled weapon color outward. Preserve ceiling sprites, crosshair and muzzle flashes. Custom materials without a native enabled depth pass are not supported by this mask and report a warning. Verbose diagnostics report selected submesh draws, graph records and depth submissions every five seconds; these do not prove rasterization. No live game runtime is available in this environment, so the screenshot's exact GPU result remains unverified.

---

# Test update 0.8.11 — exclude custom chassis

Every installer now checks a shared chassis gate before attachment and before retaining an existing binding. Mirror interaction, window cranks/moving glass, turn signals/relay/lamps, wipers/washer and all precipitation are removed when a custom chassis is equipped. Geometry diagnostics also skip custom chassis. Late-update weather/control work and refraction camera submission check eligibility too. Returning to an original chassis allows normal rebinding, including resetting the window installer's attempted-model latch so the same cabin can be fitted again.

During Mod.Load, before HalfGripTools 1.0.6 injects registered mod items, ChassisCompatibility captures original ChassisUpgrade IDs from ItemCatalog.Instance. Runtime DontSave clones are excluded from this snapshot (including on reload). It never refreshes from the later expanded catalog. Each known PlayerLoadout is checked against those IDs, including chassis-category items not subclassing ChassisUpgrade. Thus Helicopter (`helicopter.heli`), Dacia Body (`daciabody.legendary`) and other unrecognized chassis are excluded without dependencies on their assemblies, names, skins or cockpit hierarchy. Other categories of mod item remain supported. An unknown loadout waits; an unavailable/empty original catalog disables additions with a warning. This targets chassis items; unrelated mods that directly mutate original vehicle geometry without equipping a chassis item have no identity this gate can inspect.

Manifest, README and project version are 0.8.11. Compile check: zero warnings/errors. All 167 tests pass, including eight new tests linking the actual compatibility gate against narrow catalog/loadout/Unity object stubs. They cover base/stock/copy support, Helicopter/Dacia/future custom rejection, catalog injection and reload, refit transitions, non-chassis items, category-only chassis and unavailable metadata. They do not execute Unity installers or verify object destruction/restoration in-game.

Runtime checks: with both mods installed but not equipped, confirm stock additions still work. Equip Helicopter and Dacia before race start and during garage refits, confirm all Slap Pack visuals, interactions, relay audio and weather are absent, then refit stock and confirm reattachment. Repeat with both stock bodies, stock chassis upgrades, scene changes and mod disable/reload. Check original mirror hierarchy/camera state, glass materials and cockpit controls restore cleanly, particularly when changing chassis while holding a Slap Pack control. Retest the 0.8.10 gun/weather overlap correction below.

---

# Test update 0.8.10 — weather/gun draw order

The player reports windshield weather drawing over guns. Windshield and side/rear tint/slush materials previously used queue 3001, after ordinary transparent materials (3000). Because transparent gun surfaces can render without writing depth, this forces the weather over those surfaces even when the gun should be in front.

Both owned precipitation paths now use `WindowMaterials.Precipitation`, with queue `RenderQueue.Transparent - 1` (2999). This remains inside URP's transparent range, keeps alpha blending and the stock depth test with depth writes off, and draws before ordinary transparent guns/hands. The same-frame refraction pass already runs after sky and before transparents and is unchanged. Original game materials, gun transforms, camera settings, mirror layer selection and weather simulation remain unchanged.

Manifest, README and development project version are 0.8.10. Validation: compile against HalfGripRefs 0.419 / Unity 6000.3.22f1 and HalfGripTools 1.0.6 passes with zero warnings/errors; all 159 existing model/control tests pass. These checks do not execute Unity/GPU ordering or prove the visual fix.

Runtime checks: compare wet windshield overlap with guns resting, held, aimed, firing, reloading and spinning; include stock guns and optional gun mods. Check rain and snow with refraction on/off, look sideways through wet glass, inspect rear weather in the mirror and try both bodies. Confirm opaque weapon parts still occlude the glass according to depth. If an aimed model physically extends past the glass or uses a custom earlier render queue, this queue correction may not resolve that overlap; inspect that case in-game before changing weapon placement or rendering.

---

# Maintenance update 0.8.9 — author credit and clean mod package

Corrects SlapPack/mod.json author to `Codex - Oretsej`, retaining the creator credit used by the other mods while naming the assistant actually used for Slap Pack. Adds the exact established credit to CLAUDE.md so future work preserves it.

Moves the compile-check project from SlapPack/SlapPack.csproj to repository-root SlapPack.csproj. Explicit source includes restrict compilation to SlapPack/src/**/*.cs; the default HalfGripRefs path and build documentation follow the move. Build outputs are generated outside the installable mod directory. SlapPack/ now contains only mod.json and runtime src/.

Manifest, README and project version are 0.8.9. Compile check passes with zero warnings/errors; all 159 existing model/control tests pass. Package layout and manifest/project/README version consistency are checked. No gameplay/rendering code changed.

---

# Test update 0.8.7 — default wiper stalk angle

Changes the new-config default for [Wipers] StalkUpAngle from 18 to 24 degrees, as requested. Existing saved config values are preserved; set StalkUpAngle = 24 explicitly to apply it to an existing config. Manifest, README and development project version are 0.8.7. The existing PR to main includes this update.

Validation: compile check passes with zero warnings/errors; all 159 model/control tests pass. No weather or mirror behavior is changed. Live stalk placement/shifter clearance at the new default still needs an in-game check.

---

# Test update 0.8.6 — stronger rear weather and mirror visibility checks

The user reports improved side streaks but weak rear activity and requests a look closer to the front windshield, including visibility in the mirror. This update adds a shallow, spatially varying rain layer with continuous natural drainage/drying, stronger individual beads and broader trails. The rear is no longer reduced at every stage: impact rate, head probability, active-head capacity, trail width and flow are increased. Both surfaces retain bounded water and natural clearing without wipers; rear tangential flow remains slower than side flow.

- At most 14 water heads per patch. Side/rear rain rates are 24/20 times precipitation exposure; rear flow uses 0.060 gravity projection and 0.0008 relative-air coupling, compared with 0.10/0.0045 on the sides.
- Combined local opacity caps are 40% side / 36% rear. Wet detail is stronger, while the shallow base layer remains bounded by drying. Snow retains its separate light, edge-biased layer. No scene-copy/refraction pass is added to these surfaces; the windshield optics remain as before.
- Existing point filtering, moving-window clipping and native-renderer-independent cockpit visibility remain. Manifest, README and development project version are all 0.8.6. AGENTS.md / CLAUDE.md were read before changes.

Mirror verification: inspected the existing RearViewCamera path and stock scene reference. Overlays are two-sided ordinary transparent world geometry, not a cockpit-only pass. They can render into the mirror's existing target. Source activation is used instead of the native glass renderer flag. Owned overlays now choose a layer included by both actual camera masks, rechecking immediately before URP camera culling, without changing either camera or source layer. A missing common layer emits a warning. Tests verify the common-layer fallback and incompatible masks.

With Diagnostics.VerboseLogging=true, five-second mirror-render callbacks report active rear patches, layer-included patches, wet source-triangle samples projected inside the actual mirror frustum (including lowered-glass clipping and near/far planes), and render-target dimensions. These are CPU eligibility/projection checks; they do not prove GPU fragments survived depth occlusion or appeared in the final mirror image. No live Unity game runtime is available here, so final pixel-level mirror visibility remains a playtest requirement.

Validation: compile check passes with zero warnings/errors; all 159 model/control tests pass. Vanilla side sample: longest connected trail 26 texels, 17.7% of samples above 8% opacity, mean opacity 4.8%. Vanilla rear sample: longest trail 12 texels, 12.5% above 8%, mean opacity 3.8%. Ten-minute stationary/moving storm tests enforce local caps and mean opacity below 14%. These are deterministic CPU field measurements, not in-game screenshots or performance measurements.

Runtime checks: install 0.8.6 on test/side-rear-weather; inspect rear weather directly and in the mirror in stationary rain and at speed, both stock bodies, mirror adjustment/Smart Mirror and IncludeCarInterior on/off, camera transitions, snow and drying. Check diagnostic wet samples > 0 when the mirror aims through wet rear glass; visually confirm depth sorting/occlusion and rendering cost. Main remains unchanged.

---

# Test update 0.8.5 — visible runoff streaks

The user reported that 0.8.4 droplets were barely visible. Bilinear water transport spread isolated small splats into faint patches; it did not retain a distinct runoff path. 0.8.5 adds bounded moving water heads that rasterize continuous narrow trails onto the glass. Those trails fade in place rather than diffusing with the bead field.

- Side heads follow stronger gravity and signed tangential airflow, leaving longer streaks while parked and slanted trails at speed. Rear glass retains fewer, slower heads and shorter trails.
- Brighter highlights and dark rims improve contrast against scenery. Rain impact density is increased. Combined local opacity caps are now 32% side / 24% rear, restricted to wet details; no blanket film is added. At most 12 side / 8 rear heads are active per patch.
- Natural drying, short trail lifetime, edge-biased snow, crank clipping and the 0.8.4 cockpit-visibility correction remain. Snow-only weather creates no liquid trails. No new camera, refraction pass or shared asset mutation is introduced.
- Root AGENTS.md explicitly directs Codex to read and follow CLAUDE.md as the shared repository instructions. Manifest, README and development project all identify this test build as 0.8.5.

Validation: compile passes with zero warnings/errors; all 155 model/control tests pass. New checks cover connected streak length/visible coverage in vanilla rain, ten-minute moving downpours, signed airflow reversal, drying of trails, open apertures, snow-only behavior and shorter rear paths. The vanilla side simulation produced a longest connected trail of 21 texels on the 64×32 grid, about 6.7% of samples above 8% opacity and about 1.7% mean opacity. Tested prolonged moving storms stay below 6% mean opacity with the local caps enforced. These are simulation measurements, not screenshots or in-game visibility claims.

Runtime checks: install 0.8.5 from test/side-rear-weather and check stationary rain, acceleration, reversing and crosswind; compare side and rear streak length/contrast; lower/raise each window; inspect both bodies, mirror view, camera swaps and snow/dry transitions. Measure Unity frame time and confirm that stronger localized detail remains comfortable. Main remains unchanged.

---

# Test update 0.8.4 — cockpit visibility and version identification

The initial side/rear test commit retained manifest 0.8.3 and incorrectly gated the precipitation renderer on `Source.enabled`. Decompiling HalfGripRefs 0.419 `CameraSwitch.UpdateCameraView` confirms the game calls `SetWindshields(false)` in cockpit view, disabling the original glass MeshRenderers while leaving their GameObjects active. As a result the new overlays were hidden from inside.

0.8.4 gates the owned weather renderer on source GameObject activation and window opening only, matching the existing windshield overlay. The stock renderer flag, original materials and camera settings remain unchanged. Per-pixel opacity caps, sparse deposition, natural clearing and moving-window clipping are retained.

Manifest, README and development assembly version are now 0.8.4. Future player-facing test updates must bump them together. Confirm `Loaded Slap Pack 0.8.4` or mod-manager version 0.8.4 after installation. This update is only on `test/side-rear-weather`; main is unchanged.

Validation: compile check passes with zero warnings/errors; all 149 model/control tests pass. Static inspection confirms the former gate contradicted the game's cockpit visibility behavior. Live Unity/GPU appearance, both bodies and mirror/camera transitions still need a playtest; no in-game visual verification is claimed.

---

# Side/rear window weather — implementation for playtesting

Work is on `test/side-rear-weather`, based on the GitHub main snapshot retrieved on November 4, 2026. Main and the earlier wiper test branch remain unchanged; this feature is prepared for playtesting on the test branch.

- `[Windows] WeatherEffects = true` adds precipitation to active side, quarter and rear glass independently of the wiper/crank enable switches. Uses the existing vanilla/Open World public weather source once per weather tick.
- Coplanar connected patches are discovered from stock glass triangles in car coordinates, excluding front glass. Opposite-winding duplicate faces are removed. Owned meshes, point-filtered 64×32 textures and materials follow source body activation; originals remain unchanged.
- Side glass receives sparse droplets, gravity runoff and signed airflow streaks. Sheltered rear glass receives fewer, slower-moving beads; normal incidence increases exposure when reversing or in wind. No blanket film or wiper clearing is applied.
- Snow consists of sparse patches biased toward actual aperture edges. Water dries and snow sheds naturally even during storms. Combined local added opacity cannot exceed 20% side / 16% rear; this is independent of windshield RainObscuration. The windshield simulation/refraction remains unchanged.
- Crank-controlled glass shares its open fraction with weather. Every source triangle moves downward and clips to the fixed opening, with UVs anchored to the glass. Hidden glass receives no fresh impacts; fully lowered glass has no weather geometry. Fixed quarter/rear panes remain in place.
- Runs at up to 20 Hz. Rebuilds geometry only on window travel, rebinds on car/body/mesh changes and cleans up on scene changes, disable and unload. Adds no cameras or scene-copy work.

Validation: compile against HalfGripRefs 0.419 / Unity 6000.3.22f1 and HalfGripTools 1.0.6: zero warnings/errors. All 149 model/control tests pass (138 existing plus 11 new). New tests cover ten-minute stationary mixed storms and per-pixel/mean opacity, natural drying/shedding, rear shelter, incidence, signed transport, edge snow, fully/partly open glass, invalid inputs and sloping-aperture clipping. These checks do not execute Unity/GPU rendering.

Runtime checks still required: both stock bodies, all side/quarter/rear panes, mirror view, shader alpha/brightness and depth sorting, prolonged rain/snow while parked/driving/reversing, crosswind, independently lowering/raising each door during weather, dry transitions, camera/body swaps, pause/resume, scene changes and mod unload. Check with window cranks disabled, wipers disabled and optional Open World weather. Confirm that visual density is noticeable but comfortable and profile the extra overlays in-game.

---

# SlapPack handover — 0.8.3

The user authorized merging the completed feature branch into main. PR #2 targets `main` directly, incorporating the stacked signal/wiper/weather work without updating the wiper test branch. Release 0.8.3 changes the default mirror FOV to 16°, retaining existing saved config values, and replaces the player README with features, controls, simplified installer/manual steps and common settings. Build/rendering/diagnostic details are in `docs/development.md`.

## Performance pass (0.8.2)

The user confirmed the 0.8.1 appearance. Preserve all optical/simulation settings, density and same-frame scene-copy behavior.
Cached field-neighbor stencils remove repeated coordinate conversions/clamps. Both blades share sweep trigonometry and skip identical
local geometry while parked; washer animation remains independent. An owned generated mesh uses separate static position/normal and
dynamic UV/color streams without format compression, preserving indices and bounds. Guarded layout setup retains the previous upload
path if unsupported. Projected UVs still update every visible rendered frame; an upload is skipped only on exact equality, with pending
changes retained while off-screen.

Baseline comparison: 13,041 offset/color samples plus wet ordering and 57,176 wiper points are bit-identical. Five-run CPU-only medians:
400 field refreshes 232.26 → 136.71 ms; 100,000 blade-point frames 121.26 → 23.05 ms. This excludes Unity native uploads, simulation,
RenderGraph and GPU work; it does not measure game FPS. Native stream layout and live frame times still need playtesting. Verbose logs
report original/optimized upload strides when setup changes the layout. No Open World API behavior changed.

## Current implementation

- The existing `car.fpvCamera` queues a RenderGraph pass after opaque objects and sky. A point-sampled built-in Blitter downsample feeds a dependent water-mesh draw before transparent rain/cockpit/UI rendering.
- No auxiliary camera, render request, renderer-index reflection, capture timer, manual flip config, persistent scene image, renderer-feature mutation or CPU image readback remains.
- The graph owns the temporary scene texture. Copy/draw resources and depth are explicitly declared; callbacks are removed on disable/rebuild/unload. Missing resources/materials/graph execution retain tint.
- The 160×80 water field drives a grid-resolution mesh through cached water/relief/impact gradients. Relief survives the water cap and short flash, advects with water, relaxes gradually, and is cleared by the blades. Point-visible offsets are quantized/cached in copy texels. Camera projection updates each rendered frame; no free-running wave animation remains. Visible wet samples gate work. The simulation remains capped at 20 Hz.
- Scene copy and weather overlay are point filtered. Refraction retains at least half of normal water tint, plus normal snow opacity. A loaded compatible stock transparent particle material is required; its keywords are preserved.
- Smart Mirror is suspended on first manual movement/reset, rather than attachment. Until then, SlapPack does not override auto-aim rotation. Only components actually suspended by SlapPack are re-enabled on unload.
- Routine logs use the verbose gate. The existing explicitly enabled geometry-report diagnostic still prints its requested output location.

## Validation

Compiled against HalfGripRefs 0.419 / Unity 6000.3.22f1 and HalfGripTools 1.0.6. Model/control tests cover field-driven offsets, visible-area gating, orientation scale/bias, tint floor, field revisions, buildup, wiping, runoff and existing controls. The final compile check passes with zero warnings/errors, and all 138 model/control tests pass. These checks do not execute the GPU or live Smart Mirror integration.

The supplied URP assembly's render loop executes RenderGraph; compatibility `Execute` methods are stubs. The new pass implements `RecordRenderGraph` and detects a missing execution rather than showing an old image.

## Runtime checks still required

Unity/GPU execution, image orientation on the player's backend, stock material eligibility/vertex alpha, postprocess color matching, depth/occlusion, dry/off-screen gating, camera/body transitions and cleanup need a live game test. Compare frame times with refraction off/on at 320 and 640, in vanilla and Open World. Test Helicopter integration and Smart Mirror attach/grab/adjust/reset/unload. No measured game-FPS improvement is claimed.

## Public Open World integration

The user-provided `claude/nifty-babbage-6o4kay` branch (0.24.0+) publishes WeatherView v1. SlapPack binds its public version getter and TryGetLocalWeather method to delegates; no private weather fields, reflected argument arrays, height corrections or rain/snow recomputation remain. It retries discovery for load order and falls back to vanilla on an inactive/absent/unsupported API. No Open World code or branch was changed or merged.

The integration harness compiles the actual upstream WeatherView.cs linked from that branch and stubs only Origin.Active. It verifies mixed precipitation, wind, activation/origin transitions, clear/restart and 10,000 allocation-free delegate reads. This proves the public contract binding, not live game rendering. See docs/public-weather-api.md for the reproducible command.

## New diagnostic workflow

Enable VerboseLogging and RefractionEnabled for the next test. Five-second snapshots show submitted callback/queue/graph/copy/draw counts, visible wet samples and offsets measured in copy texels. RefractionDebugTint optionally draws the wet mask in solid magenta, independent of scene alpha, to test visible mesh/shader output. Command counts do not prove rasterized pixels. The user reports the relief/texel result looks good; GPU visibility counters remain diagnostics, not a profiling measurement.

The shader path is mesh-based; it does not provide a new per-pixel normal-map shader. Finer normals now follow the water-grid resolution, with corresponding projection/vertex cost to measure in-game.
