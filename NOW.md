## Currently Playable

- Verified on Tardis: 2026-12-16; `main` ships **Unity 6000.7.0f1 (URP 17.7.0)** GameKit (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- **Common Dream (`C:\Users\riley\Documents\common-dream-3d`, merged on `main`):** Open `common-dream-3d/unity` in Unity Hub -> `Assets/Scenes/NightEleven.unity` (or `Bakery.unity`) -> **Play**: Fishmarket Quay + Lamplight Dream Bakery (with scene switcher), 7 real rigged cast `.glb`s, 33 Lamplight speaker portraits, 14 painted chapter/ending cards, playable Night Eleven & Days 12–14 UI, and `Esc` Pause/Save/Journal.
- Legacy Godot 4.8 v0.3.0 starter (`starter/main.tscn`) remains intact as reference.

## Verified Systems

- **GameKit Unity 6000.7.0f1 (URP 17.7.0) on Tardis (RTX 5050 D3D12):**
  - Forward+ `_CLUSTER_LIGHT_LOOP` / `_ADDITIONAL_LIGHT_SHADOWS` enabled on all 3 URP HLSL shaders (`WetGround`, `TriplanarSurface`, `FoliageSway`) so point lights & harbor lanterns cast shadows and reflect in puddles.
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **11/11 PASS** (~21–33 s).
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`).
- **Common Dream Unity 6000.7 (`common-dream-3d` `main`):**
  - `unity/run_replay_check.ps1`: **27,000/27,000 IDENTICAL** (transcript SHA-256) in **15.87 s**, 0 errors; **4,096/4,096** Days 12–14 continuation replays PASS.
  - `unity/run_unity_checks.ps1`: `BuildAllScenes` exit 0, **5/5** EditMode PASS (all 7 cast `.glb`s pass `AssetCheck`, portraits/cards load from `Resources`), and inspected RTX 5050 renders (`quay_night`, `quay_dawn`, `quay_rain`, `bakery_lamplight`).
- **Godot 4.8 regression (`tests/run_all.sh`):** **13/13 PASS** (20 s).

## Broken / Blockers

- No failing Unity or Godot tests in `gamekit` or `common-dream-3d`.
- Unity batchmode on Tardis requires Unity Hub open once after reboot for Personal license IPC.
- Common Dream's remaining Godot-only rooms (net shed interior, lean-to, beach fire/camp) and character expression swaps during dialogue can be added incrementally on `common-dream-3d/unity`.

## Parked / Archive Candidates

- Godot 4.8 kit (`story/`, `staging/`, `ui/`, `visuals/`, `starter/`) stays frozen as reference while Unity expands.
- `tests/fixtures/*.glb` and `unity/StarterProject/Assets/Fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- Playtest `NightEleven.unity` and `Bakery.unity` in Unity 6000.7 on Tardis, push `common-dream-3d` `main` if you're happy with the merge, and optionally pull in free CC0 Poly Haven PBR textures/HDRI skies to push the Quay and Bakery materials from procedural stone/wood to detailed PBR art.
