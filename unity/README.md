# GameKit for Unity 6 (URP)

Reusable narrative, staging, save, and testing package (`com.riley.gamekit`) for Unity 6 (`6000.7.0f1`) + Universal Render Pipeline (URP `17.7.0`).

## Layout
- `Packages/com.riley.gamekit/Runtime/Core/` — Engine-agnostic C# core (`Mulberry32`, `StoryRunner`, `StoryExpression`, `StoryJson`, `SaveSlot`, `Journal`, `ActivityPicker`, `SocialMemory`, `StoryWalk`). Zero Unity dependencies; runs identically inside Unity and offline CLI tests.
- `Packages/com.riley.gamekit/Runtime/Unity/` — Unity URP runtime (`WalkArea`, `CastDirector`, `CameraMoves`, `CharacterRigPlayer`, `MoodPresets`, `MaterialLibrary`, `DialogueBox`, `PauseMenu`, `StarterController`).
- `Packages/com.riley.gamekit/Editor/` — Code-driven Editor builders (`GameKitStarterBuilder`), the model check (`AssetCheck`) and GPU captures (`GameKitVisualVerify`).
- `Packages/com.riley.gamekit/Tests/EditMode/` — NUnit EditMode tests (`CoreParityTests`).
- `StarterProject/` — Playable Unity 6 URP starter project referencing `com.riley.gamekit` locally (`Assets/Scenes/Starter.unity` + `Assets/Data/story.json`).
- `run_core_tests.ps1` — ~1-second offline C# parity tests against `story/example_story.json` and `tests/cast_scene.json` (works even while Unity Editor is open).
- `run_unity_tests.ps1` — Full Unity 6000.7 batchmode EditMode test runner (~23 s once `Library/` is built).

## Play the Starter Now
1. In **Unity Hub -> Projects -> Add -> Add project from disk**, choose:
   `C:\Users\riley\Documents\gamekit\unity\StarterProject`
2. Open `Assets/Scenes/Starter.unity` and press **Play**.
3. Controls: **WASD / Arrow keys** or **Click floor** to walk around the blocks, **1–9** (or click buttons) for story choices, **M** to cycle all 4 lighting moods (`golden_hour`, `overcast_rain`, `moonlit_night`, `warm_interior`).

## Run Automated Tests
```powershell
# Fast offline GameKit.Core parity tests (~1 s, works with Unity open):
powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1

# Real Unity 6000.7 EditMode tests (~23 s, close Unity Editor first):
powershell -ExecutionPolicy Bypass -File unity/run_unity_tests.ps1
```

On Linux or macOS, and in CI, `dotnet run --project unity/Tests.DotNet` runs the same core tests with the .NET 9 SDK.

## Model Check
`GameKit.Editor.AssetCheck.CheckAsset("Assets/.../model.glb")` returns a report with `Errors` and `Warnings`. Pass `new AssetCheck.Rules { IsProp = true }` for props, which skips the skeleton, clip and height checks.

| Check | Default |
| --- | --- |
| 16 humanoid bones, by Mixamo or kit autorig names | always for characters |
| A `SkinnedMeshRenderer` | always for characters |
| Clips (a `-loop` ending is ignored) | `idle`, `walk` |
| Triangles in all meshes | 20,000 |
| Largest texture side | 2048 px |
| Height | 0.5 to 2.3 m |
| Lowest point from y = 0 | 0.08 m |
| Every renderer has a material | always |
| `FILE.asset.json` beside it with `source` and `license` | error with no source, warning with no license |

The CC0 box figures in `StarterProject/Assets/Fixtures` are test models: `figure_ok` and `crate_ok` pass, and each other one breaks one rule.

## Rebuild Starter Scene from Code
```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe' -batchmode -nographics -quit `
  -projectPath 'c:\Users\riley\Documents\gamekit\unity\StarterProject' `
  -executeMethod GameKit.Editor.GameKitStarterBuilder.BuildStarterScene
```

## AI-Friendly Unity Rules
- Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files — generate/wire scenes via C# Editor scripts in `Editor/`.
- Prefer **UI Toolkit** / code-driven UI and hand-written **URP HLSL shaders** over visual Shader/VFX graphs.
- Keep pure story/simulation logic in `Runtime/Core/` so agents can verify changes in ~1 second via `unity/run_core_tests.ps1`.
