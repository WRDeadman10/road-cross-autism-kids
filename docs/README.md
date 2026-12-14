# Road-Crossing Practice (VR + Desktop FPS)

Calm, sensory-friendly road-crossing practice scene for autistic children (~2 minutes).
Meta Quest (OpenXR + XRI 3.x) is the primary build; desktop FPS is the fallback from **one codebase**.

## Architecture

```
                     +-------------------+
                     |  CrossingConfig   |
                     | (ScriptableObject)|
                     +---------+---------+
                               |
                               v
+--------------+     +-------------------+     +-----------------------+
| RigBootstrap | --> | CrossingSession   | --> | SignalController      |
| (Auto/VR/FPS)|     | Controller        |     | (Ped + Car lights)    |
+------+-------+     | (StateMachine)    |     +-----------------------+
       |             +---+----+----+-----+
       v                 |    |    |
+--------------+         |    |    +---------> HintPresenter (30s #1)
|  IPlayerRig  |         |    +--------------> EarlyStepPresenter
| VrPlayerRig  |         +-------------------> CompletionPresenter
| FpsPlayerRig |                               CrossingAudioController
+------+-------+                               TrafficController (optional)
       |
       v (shared Press() path)
+--------------+
|  IPressable  |  <-- PedestrianButton (VR XRPokeFilter + FPS SphereCast)
+--------------+
```

### Flow
`WaitingForPress` (Red Ped / Green Car) -> press button by reaching/touching -> `SignalChanging` (Car Amber -> Red, `WAIT` lamp steady) -> `Walk` (Ped green steady, no flashing) -> cross to `GoalZone` -> `Completed` (`Well done! You crossed safely.`).

Stepping onto `RoadZone` before `Walk` sets `IsPaused = true` (no `Time.timeScale = 0`), gently dims to 40% with a calm message, and auto-resumes when stepping back onto `SidewalkStartZone` (or exiting `RoadZone` backward toward the start side).

## Mode Switching (VR vs FPS)
- **Auto (default)**: `RigBootstrap` on `_Rigs` checks `XRGeneralSettings.Instance.Manager.activeLoader` and a running `XRDisplaySubsystem`. If active -> spawns `Rig_VR.prefab`; otherwise -> spawns `Rig_FPS.prefab`.
- **Inspector override**: Set `RigBootstrap.modeOverride` to `Auto`, `ForceVR`, or `ForceFPS`.
- **Command-line**: Pass `-mode vr` or `-mode fps`.

## Where Tunables Live
All scenario tunables live in `Assets/_Project/Settings/CrossingConfig.asset` (`RoadCross.Core.CrossingConfig`).
To test a live change on the review call: **edit the value in Edit Mode, then press Play**.

### 3 Live-Change Candidates (< 2 minutes on review call)
1. **Hint delay**: Change `CrossingConfig.hintDelaySeconds` (default `30` -> e.g. `5` for quick live verification, or `20`).
2. **Calm messages**: Edit `CrossingConfig.earlyStepMessage`, `hintMessage`, or `completeMessage`.
3. **Traffic / Hint appearance**: Adjust `CrossingConfig.carSpeedMetersPerSecond` (default `3`), or `HintPresenter.glowColor` on `Anchors/HintArrowAnchor`.

## Builds & Quest Install
- **Quest APK**: `Builds/RoadCross_Quest.apk`
  ```bash
  adb install -r Builds/RoadCross_Quest.apk
  ```
- **Windows FPS Fallback**: `Builds/Windows/RoadCross.exe`

## Controls & Play Area
- **VR (Quest)**: Physical room-scale walking only (no joystick/teleport). Because the road is `5.0 m` wide (`~5.8 m` total walk), a **2.5 m x 7 m** play area is recommended. Reach out to poke the button. Menu button recenters; Right A restarts.
- **Desktop FPS**: `WASD`/Arrows walk (`1.2 m/s`), Mouse look (`Esc` unlocks cursor), `E` or Left-Click within `0.9 m` presses button, `H` forces hint (debug), `R` restarts.

## Testing in the editor
1. Open `Assets/_Project/Scenes/Crossing.unity` and press **Play** (with no XR headset connected, `RigBootstrap` in `Auto` mode spawns the Desktop FPS rig automatically).
2. **Controls**: Move with `WASD` or Arrow keys, look with the Mouse (`Esc` unlocks the cursor, Left-Click locks it again), and press `E` or Left-Click within `0.9 m` of the pedestrian button on the pole to press it.
3. **14 s Guide & 30 s Hint**: At `14 s` (synced with `vo_02_find_button`), Stage 1 fades in the 3D arrow + `"Press the button on the pole."` label. At `30 s` without a press, Stage 2 adds the glowing button cap + off-screen edge arrow (when looking > 50 deg away). Press **`H`** at any time while waiting to force full Stage 2 immediately.
4. **Early-step pause**: Step onto the road before `Walk` turns green to see the calm `"Let's wait on the sidewalk. Please step back."` panel; step back onto the sidewalk to auto-resume.
5. **Restart**: Press **`R`** at any time (or after reaching the far sidewalk) to reset to `PlayerStart`.
