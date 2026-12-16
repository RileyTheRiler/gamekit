## Currently Playable

- Verified on Tardis: 2026-12-16; `main` ships **Unity 6000.7.0f1 (URP 17.7.0)** GameKit (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- **Common Dream (`C:\Users\riley\Documents\common-dream-3d`, branch `unity/night-eleven-core`):** Open `common-dream-3d/unity` in Unity Hub -> `Assets/Scenes/NightEleven.unity` -> **Play**: Fishmarket Quay (`WetGround`, `HarborWater`, lanterns, net shed, *The Linnet*, 6 real rigged cast `.glb`s) + playable Night Eleven & Days 12–14 UI + `Esc` Pause/Save/Journal.
- Legacy Godot 4.8 v0.3.0 starter (`starter/main.tscn`) remains intact as reference.

## Verified Systems

- **GameKit Unity 6000.7.0f1 (URP 17.7.0) on Tardis (RTX 5050 D3D12):**
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **11/11 PASS** (~21 s) covering Core, `WalkArea`, `MoodPresets`, `MaterialLibrary` (3 URP HLSL shaders), `CameraMoves`, `PauseMenu`, and `AssetCheck`.
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`).
  - `powershell -ExecutionPolicy Bypass -File unity/verify_starter_visuals.ps1`: exit 0; inspected 1280×720 RTX 5050 renders.
- **Common Dream Unity 6000.7 (`common-dream-3d` branch `unity/night-eleven-core`):**
  - `unity/run_replay_check.ps1`: **27,000/27,000 IDENTICAL** (transcript SHA-256) in **11.64 s**, 0 errors; **4,096/4,096** Days 12–14 continuation replays PASS.
  - `unity/run_unity_checks.ps1`: `BuildNightElevenScene` exit 0, **4/4** EditMode PASS (all 6 real cast `.glb`s pass `AssetCheck`), and inspected 1280×720 RTX 5050 renders (`quay_night`, `quay_dawn`, `quay_rain`).
- **Godot 4.8 regression (`tests/run_all.sh`):** **13/13 PASS** (20 s).

## Broken / Blockers

- No failing Unity or Godot tests on `main` or `common-dream-3d`'s `unity/night-eleven-core`.
- Common Dream's remaining rooms (`bakery`, interior shed/lean-to) and Lamplight character portraits are still only in `godot/`; `NightEleven.unity` currently uses Fishmarket Quay as the shared 3D stage.
- Unity batchmode on Tardis requires Unity Hub open once after reboot for Personal license IPC.

## Parked / Archive Candidates

- Godot 4.8 kit (`story/`, `staging/`, `ui/`, `visuals/`, `starter/`) stays frozen as reference while Common Dream completes its Unity migration.
- `tests/fixtures/*.glb` and `unity/StarterProject/Assets/Fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- Playtest `common-dream-3d/unity/Assets/Scenes/NightEleven.unity` in Unity 6000.7 on Tardis, then merge `unity/night-eleven-core` into Common Dream's `main` and add Lamplight portraits + the Bakery interior scene.
