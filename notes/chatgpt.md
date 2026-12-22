# ChatGPT Role Notes (Pipeline, Shaders, Materials, Moods, UI)

- **Owns:** `pipeline/`, `unity/Packages/com.riley.gamekit/Shaders/`, `MaterialLibrary.cs`, `MoodPresets.cs`, UI styling, and Blender scripts on `visuals/*` or `assets/*` branches.
- **Do not edit:** `Runtime/Core/`, `WalkArea.cs`, `CameraMoves.cs`, `CastDirector.cs`, `story/`, `staging/`, `NOW.md`, or other roles' notes.

## Project Lessons
- Unity `6000.7.0f1` + URP `17.7.0` on Tardis (RTX 5050 D3D12) uses Forward+: HLSL shaders supporting additional lights must include `_CLUSTER_LIGHT_LOOP` and `_ADDITIONAL_LIGHT_SHADOWS`, and unpack normal maps via `UnpackNormal` for DX12 BC5/DXT5nm textures.
- Keep shaders as plain-text URP HLSL (`Shaders/*.shader`), never visual Shader/VFX graphs, so diffs stay clean and reviewable.
- Follow the 3-pass room build order in `pipeline/README.md`: Empty Architecture + Walkmask -> Ambient Life Pass (2–3 living cues) -> Cast.
- `AssetCheck.cs` enforces `<= 20,000` tris (`cleanup_mesh.py` targets `14,500`), `<= 2048 px` textures, `0.5–2.3 m` height, `<= 0.08 m` floor offset, 16 required humanoid bone slots (Mixamo or `autorig.py`), `idle`/`walk` clips, and `.asset.json` provenance + license sidecars.
- Zero paid APIs or media credits: stick to local Blender, local Hunyuan3D-2mv, free Mixamo, and CC0 Poly Haven / ambientCG.
