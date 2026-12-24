## Currently Playable

- Verified on Tardis: 2026-12-16; `main` ships **Unity 6000.7.0f1 (URP 17.7.0)** GameKit (`unity/Packages/com.riley.gamekit`) and playable starter (`unity/StarterProject/Assets/Scenes/Starter.unity`).
- **Common Dream (`C:\Users\riley\Documents\common-dream-3d`, pushed on `main`):** Open `common-dream-3d/unity` in Unity Hub (auto-opens `Assets/Scenes/NightEleven.unity`) -> **Play**: Fishmarket Quay + Lamplight Dream Bakery (with scene switcher), 4 CC0 Poly Haven PBR texture sets (wet cobblestones, weathered planks, red brick, plaster), 7 real rigged cast `.glb`s with looping idle/walk playback, dual Lamplight portraits with emotional node expressions, 14 painted chapter/ending cards, playable Night Eleven & Days 12–14 UI, and `Esc` Pause/Save/Journal.

## Verified Systems

- **GameKit Unity 6000.7.0f1 (URP 17.7.0) on Tardis (RTX 5050 D3D12):**
  - Forward+ `_CLUSTER_LIGHT_LOOP` / `_ADDITIONAL_LIGHT_SHADOWS` + `UnpackNormal` DX12 normal-map unpacking on `WetGround` and `TriplanarSurface`; zero compiler warnings.
  - `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`: **11/11 PASS** (~14–21 s).
  - `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`: **7/7 PASS** (~1 s offline, `/warnaserror`).
- **NPC personalities (PR #12, merged 2026-12-23):** 14/14 core suites PASS in the cloud (.NET and Mono at C# 5). Not run in Unity yet: on Tardis, run `unity/run_core_tests.ps1` and `unity/run_unity_tests.ps1` (2 new EditMode tests), then commit the `.meta` files Unity generates for the 7 new `.cs` files.
- **Audit fixes (PR #14, merged 2026-12-24):** stuck walkers, summons that never finish, endless NPC reactions, picker saves, story decimals. 17/17 core suites PASS in the cloud (.NET and Mono at C# 5). Not run in Unity yet: `unity/run_unity_tests.ps1` should now list 17 EditMode tests. Also run Common Dream's `unity/run_replay_check.ps1` against this kit, in case its story file has decimals.
- **Common Dream Unity 6000.7 (`common-dream-3d` `main`):**
  - `unity/run_replay_check.ps1`: **27,000/27,000 IDENTICAL** (transcript SHA-256) in **6.63 s**, 0 errors; **4,096/4,096** Days 12–14 continuation replays PASS.
  - `unity/run_unity_checks.ps1`: `BuildAllScenes` exit 0, **5/5** EditMode PASS (all 7 cast `.glb`s pass `AssetCheck`, portraits/cards load from `Resources`), and inspected RTX 5050 renders (`quay_night`, `quay_dawn`, `quay_rain`, `bakery_lamplight`).
- **Shell checks:** `tests/templates_test.sh` and `tests/unity_only_test.sh` PASS (cloud and CI). CI also runs the core suites with .NET 9.
- **AI-team templates (PR #9, merged 2026-12-22):** `templates/AGENTS.md`, `templates/NOW.md`, `templates/CLIP_DECONSTRUCTION.md` for new games to copy (see root `AGENTS.md` step 0).

## Broken / Blockers

- No failing Unity tests in `gamekit` or `common-dream-3d`.
- Unity batchmode on Tardis requires Unity Hub open once after reboot for Personal license IPC.
- Common Dream's remaining rooms not yet in Unity (net shed interior, lean-to, beach fire/camp) can be added incrementally on `common-dream-3d/unity`.

## Parked / Archive Candidates

- The old Godot kit was removed 2026-12-22 (last present at `e640d07`). Its features with no Unity version yet: reach, kneel and hold-prop poses, graybox set builder, mechanics lab, WASD wall sliding, dialogue portraits, save-overwrite prompts, `AssetCheck` facing check.
- `unity/StarterProject/Assets/Fixtures/*.glb` are CC0 test fixtures, not game art.

## Recommended Single Next Step

- In the open Common Dream Unity Editor, run **Common Dream -> Build All Scenes** to regenerate `NightEleven.unity` and `Bakery.unity` with the new CC0 PBR materials and animated cast, then expand into the remaining Night Eleven rooms (net shed interior, lean-to, beach camp) or branch parallel Claude/ChatGPT Unity tasks.
