# GameKit for Unity 6 (URP)

Reusable narrative, staging, save, and testing package (`com.riley.gamekit`) for Unity 6 LTS + Universal Render Pipeline (URP).

## Layout
- `Packages/com.riley.gamekit/Runtime/Core/` — Engine-agnostic C# core (`Mulberry32`, `StoryRunner`, `StoryExpression`, `StoryJson`, `SaveSlot`, `Journal`, `ActivityPicker`, `SocialMemory`, `StoryWalk`). Zero Unity dependencies; runs identically inside Unity 6 and offline CLI tests.
- `Packages/com.riley.gamekit/Runtime/Unity/` — Unity 6 URP runtime (`MoodPresets`, `WalkArea`).
- `Packages/com.riley.gamekit/Editor/` — Code-driven Editor builders (`GameKitStarterBuilder`).
- `Packages/com.riley.gamekit/Tests/EditMode/` — NUnit EditMode tests for Unity Test Runner.
- `Tests.DotNet/` + `run_core_tests.ps1` — 1-second offline C# parity tests against `story/example_story.json` and `tests/cast_scene.json`.

## Run Core Tests Now (No Unity Required)
```powershell
powershell -ExecutionPolicy Bypass -File unity/run_core_tests.ps1
```

## Finish Unity 6 LTS Setup on Tardis
1. Open **Unity Hub** (already installed) and sign in with your Unity Personal account.
2. Go to **Installs -> Install Editor -> Unity 6 (6000.0 LTS)** with the **Windows Build Support** module (optional: **Visual Studio Community** for C# IntelliSense).
3. Create a new **3D (Universal Render Pipeline)** project (e.g. `C:\Users\riley\Documents\gamekit-unity-demo`).
4. In **Window -> Package Manager -> + -> Add package from disk...**, select:
   `C:\Users\riley\Documents\gamekit\unity\Packages\com.riley.gamekit\package.json`
5. Also add Unity's free **glTFast** (`com.unity.cloud.gltfast`) via Package Manager to import `.glb` models from `pipeline/` directly.
6. Run **GameKit -> Build Starter Scene** (or CLI `-batchmode -executeMethod GameKit.Editor.GameKitStarterBuilder.BuildStarterScene`).

## AI-Friendly Unity Rules
- Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files — generate/wire scenes via C# Editor scripts in `Editor/`.
- Prefer **UI Toolkit** (UXML/USS + C#) and hand-written **URP HLSL shaders** over visual Shader/VFX graphs.
- Keep all pure story/simulation logic in `Runtime/Core/` so agents can verify changes in ~1 second via `unity/run_core_tests.ps1` even while Unity Editor is open.
