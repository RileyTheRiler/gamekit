# Claude Role Notes (Core, Story, Gameplay, Tests)

- **Owns:** `unity/Packages/com.riley.gamekit/Runtime/Core/`, `WalkArea.cs`, `CameraMoves.cs`, `CastDirector.cs`, gameplay/story logic, and C# tests on `mechanics/*` or `story/*` branches.
- **Do not edit:** `pipeline/`, `Shaders/`, `MaterialLibrary.cs`, `MoodPresets.cs`, `NOW.md`, or other roles' notes.

## Project Lessons
- `unity/run_core_tests.ps1` compiles `Runtime/Core/*.cs` with Windows .NET Framework 4.0 `csc.exe` (C# 5) and `/warnaserror`: keep `Runtime/Core/` free of `UnityEngine` references and avoid C# 7+ syntax (`out var`, pattern matching, `?.`, `$""` interpolation) in `Runtime/Core/` and `unity/Tests.DotNet/Program.cs`.
- Unity `6000.7.0f1` deprecates `FindFirstObjectByType` in favor of `FindAnyObjectByType`.
- `WalkArea.PlanPath` / `MoveActorAlongPath` are the multi-actor pathing entry points (used by `CastDirector` for group summons without clobbering the player's `_path`).
- `SocialMemory.TryCheckIn(a, b, topic)` stores `checkin:` and `topic:` entries inside `_people` so existing `Snapshot`/`Restore` saves stay backward-compatible.
- Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files; let Unity batchmode generate `.meta` files and wire scenes via `Editor/` builders.
- NPC personalities: `NpcLibrary` (profiles, rules), `NpcSim` (ticks, events), `NpcScenarioLab` (scenario runs). Copy `story/example_npcs.json` and `story/example_npc_scenarios.json` to start; after changing weights, read the odds with `dotnet run --project unity/Tests.DotNet/GameKit.Core.Tests.csproj -- npc-lab 1000`.
- An NPC rule's motive adds the same score to every action in that rule, so an action that serves or gives up a goal needs its own `goals` weight (without it, the autonomy-minded example NPC mostly obeyed unfair orders).
- Seeded `Runtime/Core/` choices must not use `Math.Exp` and similar: their last digit can differ between runtimes and break identical replays.
