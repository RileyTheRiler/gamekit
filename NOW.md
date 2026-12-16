## Currently Playable

- Verified on Tardis: 2026-12-16; `main` ships **Unity 6000.7.0f1 (URP 17.7.0)** GameKit (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- Open `unity/StarterProject` in Unity Hub, open `Assets/Scenes/Starter.unity`, press **Play**: wet stone floor, triplanar stone/wood blocks, tapered swaying grass tufts, procedural URP sky + ACES/Bloom Volume, CC0 `glTFast` rigged actor (`figure_ok.glb`) & crate (`crate_ok.glb`), WASD/click-floor `WalkArea`, follow camera, story (`1–9`), mood cycling (`M`), and `Esc` Pause/Save/Journal.
- Legacy Godot 4.8 v0.3.0 starter (`starter/main.tscn`) remains intact as reference.

## Verified Systems

- **Unity 6000.7.0f1 (URP 17.7.0) on Tardis (RTX 5050 D3D12):**
  - `GameKitStarterBuilder.BuildStarterScene`: exit 0, zero C#/shader errors, `com.unity.cloud.gltfast` `6.21.0` imports CC0 `.glb` fixtures cleanly.
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **11/11 PASS** (~21 s) covering Core, `WalkArea`, `MoodPresets` (sky + ACES/Bloom Volume), `MaterialLibrary` (3 URP HLSL shaders), `CameraMoves`, `PauseMenu`, and `AssetCheck` (validates `figure_ok.glb` + `crate_ok.glb` prop; rejects `figure_bad_bone`, `figure_giant`, `figure_floating`).
  - `powershell -ExecutionPolicy Bypass -File unity/verify_starter_visuals.ps1`: exit 0; inspected 1280×720 RTX 5050 renders across `golden_hour`, `overcast_rain`, and `moonlit_night` (fixed URP `renderPostProcessing`, horizon ground skirt, and multi-blade grass meshes).
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`).
- **Godot 4.8 regression (`tests/run_all.sh`):** **13/13 PASS** (20 s).
- **Common Dream Night Eleven Godot baseline:** 27,000/27,000 identical, 0 errors.

## Broken / Blockers

- No failing Unity or Godot tests on `main`.
- `Starter.unity` uses the CC0 box rig fixture (`figure_ok.glb`); a real Mixamo/Hunyuan character + Poly Haven CC0 textures will come in the game repo (`common-dream-3d`), not inside `com.riley.gamekit`.
- Common Dream (`common-dream-3d`) is still on Godot 4.8; not yet ported to Unity `com.riley.gamekit`.

## Parked / Archive Candidates

- Godot 4.8 kit (`story/`, `staging/`, `ui/`, `visuals/`, `starter/`) stays frozen as reference while Common Dream migrates to Unity.
- `tests/fixtures/*.glb` and `unity/StarterProject/Assets/Fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- Port Common Dream's Night Eleven story runner to Unity `GameKit.Core` (`StoryRunner` C# subclass in `common-dream-3d`) and verify **27,000/27,000** seeded replay parity against the Godot baseline before migrating Common Dream's 3D rooms to Unity URP.
