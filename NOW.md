## Currently Playable

- Verified on Tardis: 2026-12-16; `main` includes the new **Unity 6000.7.0f1 (URP 17.7.0)** GameKit package (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- Open `unity/StarterProject` in Unity Hub, open `Assets/Scenes/Starter.unity`, press **Play**: wet stone floor, triplanar stone/wood blocks, swaying foliage, walking stand-in (WASD/arrows or click floor), follow camera, 3-node story (`1–9`), mood cycling (`M`), and `Esc` Pause / Save / Load / Journal.
- Legacy Godot 4.8 v0.3.0 starter (`starter/main.tscn`) remains intact as reference.

## Verified Systems

- **Unity 6000.7.0f1 (URP 17.7.0) on Tardis (`unity/foundation` merged):**
  - `GameKitStarterBuilder.BuildStarterScene`: exit 0, zero C#/shader errors, `com.unity.cloud.gltfast` `6.21.0` imported for `.glb` assets.
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **10/10 PASS** (21 s) covering `Mulberry32`, `SaveSlot`, `Journal`, `SocialMemory`, `ActivityPicker`, `WalkArea`, `MoodPresets`, `MaterialLibrary` (all 3 URP HLSL shaders), `CameraMoves`, and `PauseMenu`.
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`) against `story/example_story.json` and `tests/cast_scene.json`.
- **Godot 4.8 regression (`tests/run_all.sh`):** **13/13 PASS** (20 s; `new_game.sh` excludes `unity/`).
- **Common Dream Night Eleven Godot baseline:** 27,000/27,000 identical, 0 errors.

## Broken / Blockers

- No failing Unity or Godot tests on `main`.
- Unity `Starter.unity` has not yet been visually screenshot/video-checked windowed in Play Mode (batchmode compile + EditMode tests only).
- Common Dream (`common-dream-3d`) is still on Godot 4.8; not yet ported to Unity `com.riley.gamekit`.
- No Unity `AssetCheck` / humanoid rig validator or Cinemachine/rigged character demo yet.

## Parked / Archive Candidates

- Godot 4.8 kit (`story/`, `staging/`, `ui/`, `visuals/`, `starter/`) stays frozen as reference while Unity reaches full parity and Common Dream migrates.
- `tests/fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- Open `unity/StarterProject` in Unity 6000.7 on Tardis, drop in a real rigged `.glb`/Mixamo character (via `glTFast`) + a free CC0 Poly Haven PBR texture/HDRI sky, and visually verify `Starter.unity` in Play Mode; next code step is porting Common Dream's Night Eleven story runner to C# and verifying 27,000/27,000 replay parity.
