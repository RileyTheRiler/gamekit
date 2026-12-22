# gamekit: instructions for an AI starting a new game

You are building one of Riley's games on gamekit, a reusable game-neutral layer targeting
**Unity 6 (`6000.7.0f1`, C#, URP `17.7.0`)** under `unity/Packages/com.riley.gamekit` (with the
frozen Godot 4.8 v0.3.0 baseline kept at repo root as reference). Read `NOW.md` and `unity/README.md`
first. Common Dream 3D is the reference game: https://github.com/RileyTheRiler/common-dream-3d
(local copy: C:\Users\riley\Documents\common-dream-3d).

## Start a new Unity 6 (URP) game
0. Copy `templates/AGENTS.md` and `templates/NOW.md` to the new game's repo root and fill every
   `{{...}}` placeholder (lanes, test commands, owner). Keep `templates/CLIP_DECONSTRUCTION.md` for
   polish passes. These carry the team lanes, zero-trust verification and human-owned gates.
1. Copy `unity/StarterProject` (excluding `Library/`, `Temp/`, `Logs/`) or create a Unity 6 URP
   project referencing `"com.riley.gamekit": "file:.../unity/Packages/com.riley.gamekit"` and
   `"com.unity.cloud.gltfast": "6.21.0"` in `Packages/manifest.json`.
2. Put game content inside the game's `Assets/` (`Assets/Data/`, `Assets/Scripts/`, `Assets/Art/`).
   Make shared kit changes only in `RileyTheRiler/gamekit` (`unity/Packages/com.riley.gamekit/`).
3. Keep pure story/simulation logic in `Runtime/Core/` (no UnityEngine references) so agents can
   verify changes offline in ~1 s via `powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1`,
   and verify Unity runtime/shaders via `powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1`.
4. Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files — generate/wire scenes and materials
   through C# Editor scripts in `Editor/` (e.g., `GameKitStarterBuilder.BuildStarterScene`).
5. Prefer plain-text **URP HLSL shaders** (`Shaders/*.shader`) and code-driven UI over visual
   Shader/VFX graphs so every change is cleanly diffable and reviewable.

## Rules
- Spend nothing: free local tools and legally clean CC0/permissive assets only (Unity Personal,
  Blender, local Hunyuan3D, free Mixamo, Poly Haven / ambientCG CC0), unless Riley records a budget.
  Keep `python tests/check_zero_spend.py` green (zero paid API keys or paid endpoints).
- Nothing in `unity/Packages/com.riley.gamekit/` (or legacy `addons/gamekit/`) may name a specific
  game's characters, places, or rules.
- Rigs use Mixamo / Unity Humanoid names or the kit autorig's names (`pipeline/README.md`). Record
  provenance and license (`FILE.asset.json` or `asset_log.csv`) for every external asset.
- Edit `templates/` only with `sh tests/templates_test.sh` passing: it keeps them game-neutral and
  NOW.md under 60 lines (it also runs inside `tests/run_all.sh`).
- Record durable role-specific lessons in `notes/claude.md`, `notes/chatgpt.md`, or
  `notes/integrator.md` so each builder stops re-learning project quirks.
- Check every step with seeded replays for story logic, real Unity EditMode/PlayMode checks, and a
  commit per finished step recording how it was checked.

## Status (2026-12-18)
GameKit is transitioning to **Unity 6000.7.0f1 (URP 17.7.0)**. `com.riley.gamekit` ships verified
`GameKit.Core` (`Mulberry32`, `StoryRunner`, `StoryExpression`, `StoryJson`, `SaveSlot`, `Journal`,
`ActivityPicker`, `SocialMemory` with daily check-ins/topic spread, `StoryWalk`), `GameKit.Unity`
(`WalkArea` with green/red walkmask overlay + PNG export, `CastDirector` for player awareness and
group summons, `CameraMoves`, `MoodPresets`, `MaterialLibrary`, `CharacterRigPlayer`, `DialogueBox`,
`PauseMenu`, `StarterController`), 3 URP HLSL shaders (`WetGround`, `TriplanarSurface`,
`FoliageSway`), and `GameKitStarterBuilder`. Legacy Godot 4.8 checks (`sh tests/run_all.sh <godot>`)
remain green as the reference baseline.
