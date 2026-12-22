# Claude Role Notes (Core, Story, Gameplay, Tests)

- **Owns:** `unity/Packages/com.riley.gamekit/Runtime/Core/`, `WalkArea.cs`, `CameraMoves.cs`, `CastDirector.cs`, gameplay/story logic, and C# tests on `mechanics/*` or `story/*` branches.
- **Do not edit:** `pipeline/`, `Shaders/`, `MaterialLibrary.cs`, `MoodPresets.cs`, `NOW.md`, or other roles' notes.

## Project Lessons
- `unity/run_core_tests.ps1` compiles `Runtime/Core/*.cs` with Windows .NET Framework 4.0 `csc.exe` (C# 5) and `/warnaserror`: keep `Runtime/Core/` free of `UnityEngine` references and avoid C# 7+ syntax (`out var`, pattern matching, `?.`, `$""` interpolation) in `Runtime/Core/` and `unity/Tests.DotNet/Program.cs`.
- Unity `6000.7.0f1` deprecates `FindFirstObjectByType` in favor of `FindAnyObjectByType`.
- `WalkArea.PlanPath` / `MoveActorAlongPath` are the multi-actor pathing entry points (used by `CastDirector` for group summons without clobbering the player's `_path`).
- `SocialMemory.TryCheckIn(a, b, topic)` stores `checkin:` and `topic:` entries inside `_people` so existing `Snapshot`/`Restore` saves stay backward-compatible.
- Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files; let Unity batchmode generate `.meta` files and wire scenes via `Editor/` builders.
