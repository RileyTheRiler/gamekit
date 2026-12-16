## Currently Playable

- Verified on Tardis: 2026-12-16; `main` ships **Unity 6000.7.0f1 (URP 17.7.0)** GameKit (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- Open `unity/StarterProject` in Unity Hub, open `Assets/Scenes/Starter.unity`, press **Play**: wet stone floor, triplanar stone/wood blocks, tapered swaying grass tufts, procedural URP sky + ACES/Bloom Volume, CC0 `glTFast` rigged actor (`figure_ok.glb`) & crate (`crate_ok.glb`), WASD/click-floor `WalkArea`, follow camera, story (`1–9`), mood cycling (`M`), and `Esc` Pause/Save/Journal.
- Legacy Godot 4.8 v0.3.0 starter (`starter/main.tscn`) remains intact as reference.

## Verified Systems

- **Unity 6000.7.0f1 (URP 17.7.0) on Tardis (RTX 5050 D3D12):**
  - `GameKitStarterBuilder.BuildStarterScene`: exit 0, zero C#/shader errors, `com.unity.cloud.gltfast` `6.21.0` imports CC0 `.glb` fixtures cleanly.
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **11/11 PASS** (~21 s) covering Core, `WalkArea`, `MoodPresets`, `MaterialLibrary` (3 URP HLSL shaders), `CameraMoves`, `PauseMenu`, and `AssetCheck`.
  - `powershell -ExecutionPolicy Bypass -File unity/verify_starter_visuals.ps1`: exit 0; inspected 1280×720 RTX 5050 renders across `golden_hour`, `overcast_rain`, and `moonlit_night`.
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`).
- **Common Dream Night Eleven C# parity (`common-dream-3d` branch `unity/night-eleven-core`):**
  - `unity/run_replay_check.ps1`: **27,000/27,000 IDENTICAL** (ending, steps, spends, state summary, verbatim transcript SHA-256) in **11.64 s**, 0 errors; **4,096/4,096** Days 12–14 continuation replays PASS.
- **Godot 4.8 regression (`tests/run_all.sh`):** **13/13 PASS** (20 s).

## Broken / Blockers

- No failing Unity or Godot tests on `main`.
- Common Dream's 3D rooms (`shore`, `bakery`, `linnet`, `night_eleven_play` UI) are still on Godot 4.8; only its story rules core + Unity 6 URP project scaffold are on `unity/night-eleven-core` so far.

## Parked / Archive Candidates

- Godot 4.8 kit (`story/`, `staging/`, `ui/`, `visuals/`, `starter/`) stays frozen as reference while Common Dream migrates to Unity.
- `tests/fixtures/*.glb` and `unity/StarterProject/Assets/Fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- Build Common Dream's first playable Unity 6 URP scene (`Shore` + `NightElevenPlay` UI + Delphine `.glb` imported via `glTFast` & validated by `AssetCheck`) on `common-dream-3d`'s `unity/night-eleven-core` branch and visually verify it on Tardis.
