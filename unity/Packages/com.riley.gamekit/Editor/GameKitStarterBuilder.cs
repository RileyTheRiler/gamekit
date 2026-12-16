using System.IO;
using GameKit.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameKit.Editor
{
    /// <summary>
    /// Code-driven starter scene builder. Keeps AI workflows 100% out of raw .unity YAML:
    /// run from the Unity menu (GameKit -> Build Starter Scene) or CLI:
    ///   Unity.exe -batchmode -quit -projectPath &lt;proj&gt; -executeMethod GameKit.Editor.GameKitStarterBuilder.BuildStarterScene
    /// </summary>
    public static class GameKitStarterBuilder
    {
        [MenuItem("GameKit/Build Starter Scene")]
        public static void BuildStarterScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lib = new MaterialLibrary();
            Material floorMat = SaveMaterial("Assets/Materials/WetStoneFloor.mat", lib.Get("wet_stone"));
            Material stoneMat = SaveMaterial("Assets/Materials/TriplanarStone.mat", lib.Get("stone"));
            Material woodMat = SaveMaterial("Assets/Materials/TriplanarWood.mat", lib.Get("wood"));
            Material foliageMat = SaveMaterial("Assets/Materials/FoliageSway.mat", lib.Get("foliage"));
            Material actorMat = SaveMaterial("Assets/Materials/ActorMetal.mat", lib.Get("metal"));

            var surroundMat = new Material(lib.Get("stone"));
            surroundMat.SetColor("_Tint", new Color(0.24f, 0.25f, 0.23f, 1f));
            surroundMat.SetFloat("_Roughness", 0.92f);
            surroundMat.SetFloat("_Detail", 0.45f);
            surroundMat = SaveMaterial("Assets/Materials/OuterGround.mat", surroundMat);

            // Mood lighting (golden_hour URP preset + procedural skybox + ACES/Bloom Volume)
            var moodGo = new GameObject("MoodPresets");
            var mood = moodGo.AddComponent<MoodPresets>();
            mood.InitialPreset = "golden_hour";
            mood.EnsureRig();
            mood.BlendTo("golden_hour", 0f);

            // Camera with URP post-processing enabled (ACES Tonemapping + Bloom + Vignette)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            CameraMoves.Shot(camGo.transform, new Vector3(0f, 2.35f, -7.2f), new Vector3(0f, 1.15f, 0.5f));
            camGo.AddComponent<AudioListener>();

            // Broad outer horizon terrain plane so the courtyard never floats over a void
            var outerGround = GameObject.CreatePrimitive(PrimitiveType.Plane);
            outerGround.name = "OuterGround";
            outerGround.transform.position = new Vector3(0f, -0.025f, 0f);
            outerGround.transform.localScale = new Vector3(12f, 1f, 12f);
            Object.DestroyImmediate(outerGround.GetComponent<Collider>());
            ApplyMaterial(outerGround, surroundMat);

            // 10m wet stone courtyard floor + triplanar stone & wood obstacle blocks
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = Vector3.one;
            ApplyMaterial(floor, floorMat);

            var blockA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockA.name = "StoneBlock";
            blockA.transform.position = new Vector3(-2f, 0.5f, 1f);
            ApplyMaterial(blockA, stoneMat);

            var blockB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockB.name = "WoodBlock";
            blockB.transform.position = new Vector3(2f, 0.5f, -1f);
            ApplyMaterial(blockB, woodMat);

            // CC0 glTF crate prop imported via glTFast
            var cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Fixtures/crate_ok.glb");
            if (cratePrefab != null)
            {
                var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab);
                crate.name = "CrateProp";
                crate.transform.position = new Vector3(-1.35f, 0f, 1.95f);
                crate.transform.rotation = Quaternion.Euler(0f, 22f, 0f);
            }

            // Tapered multi-blade grass tufts driven by GameKit/FoliageSway
            Mesh tuftMesh = BuildGrassTuftMesh("Assets/Materials/GrassTuft.asset");
            var foliageRoot = new GameObject("Foliage");
            Vector3[] tuftSpots =
            {
                new Vector3(-4.2f, 0f, 4.1f),
                new Vector3(-3.6f, 0f, 4.3f),
                new Vector3(-2.9f, 0f, 4.0f),
                new Vector3(3.9f, 0f, 4.0f),
                new Vector3(4.3f, 0f, 3.2f),
                new Vector3(3.1f, 0f, 4.2f),
                new Vector3(-4.3f, 0f, -3.4f),
                new Vector3(-3.8f, 0f, -4.0f),
                new Vector3(4.2f, 0f, -3.6f),
                new Vector3(3.6f, 0f, -4.1f)
            };
            for (int i = 0; i < tuftSpots.Length; i++)
            {
                var tuft = new GameObject("Tuft_" + i);
                tuft.transform.SetParent(foliageRoot.transform, false);
                tuft.transform.position = tuftSpots[i];
                tuft.transform.rotation = Quaternion.Euler(0f, i * 41f, 0f);
                float s = 0.85f + (i % 3) * 0.18f;
                tuft.transform.localScale = new Vector3(s, s, s);
                var mf = tuft.AddComponent<MeshFilter>();
                mf.sharedMesh = tuftMesh;
                var mr = tuft.AddComponent<MeshRenderer>();
                mr.sharedMaterial = foliageMat;
            }

            // WalkArea with obstacle footprints
            var walkGo = new GameObject("WalkArea");
            var walk = walkGo.AddComponent<WalkArea>();
            walk.Limits = new Rect(-4.6f, -4.6f, 9.2f, 9.2f);
            walk.Obstacles.Add(new Rect(-2.7f, 0.3f, 1.4f, 1.4f));
            walk.Obstacles.Add(new Rect(1.3f, -1.7f, 1.4f, 1.4f));

            // Player actor: CC0 rigged glTFast prefab if present, else fallback capsule
            GameObject actor;
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Fixtures/figure_ok.glb");
            if (rigPrefab != null)
            {
                actor = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                actor.name = "PlayerActor";
                actor.transform.position = new Vector3(0f, 0f, -2.5f);
                actor.AddComponent<CharacterRigPlayer>();
            }
            else
            {
                actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                actor.name = "PlayerStandIn";
                actor.transform.position = new Vector3(0f, 1f, -2.5f);
                ApplyMaterial(actor, actorMat);
            }

            // Dialogue + PauseMenu + Controller
            var controllerGo = new GameObject("StarterController");
            var dialogue = controllerGo.AddComponent<DialogueBox>();
            var pause = controllerGo.AddComponent<PauseMenu>();
            var controller = controllerGo.AddComponent<StarterController>();
            controller.WalkArea = walk;
            controller.Actor = actor.transform;
            controller.CameraRig = camGo.transform;
            controller.CameraOffset = new Vector3(0f, 2.35f, -4.7f);
            controller.Mood = mood;
            controller.Dialogue = dialogue;
            controller.Pause = pause;

            var storyAsset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/story.json");
            if (storyAsset != null)
                controller.StoryJsonAsset = storyAsset;

            Directory.CreateDirectory("Assets/Scenes");
            const string scenePath = "Assets/Scenes/Starter.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("GameKitStarterBuilder: built " + scenePath);
        }

        private static Mesh BuildGrassTuftMesh(string assetPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;

            var mesh = new Mesh { name = "GrassTuft" };
            const int bladeCount = 7;
            var verts = new Vector3[bladeCount * 5];
            var norms = new Vector3[bladeCount * 5];
            var uvs = new Vector2[bladeCount * 5];
            var tris = new int[bladeCount * 9];

            for (int b = 0; b < bladeCount; b++)
            {
                float angle = b * (Mathf.PI * 2f / bladeCount) + 0.3f;
                float radius = (b == 0) ? 0f : 0.16f;
                Vector3 baseCenter = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Vector3 right = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 0.06f;
                Vector3 lean = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.12f + (b % 2) * 0.06f);
                float h = 0.55f + (b % 3) * 0.14f;

                int v = b * 5;
                verts[v + 0] = baseCenter - right;
                verts[v + 1] = baseCenter + right;
                verts[v + 2] = baseCenter - right * 0.55f + Vector3.up * (h * 0.52f) + lean * 0.35f;
                verts[v + 3] = baseCenter + right * 0.55f + Vector3.up * (h * 0.52f) + lean * 0.35f;
                verts[v + 4] = baseCenter + Vector3.up * h + lean;

                Vector3 n = Vector3.Cross(right, Vector3.up).normalized;
                for (int k = 0; k < 5; k++) norms[v + k] = (n + Vector3.up * 0.6f).normalized;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(0.15f, 0.5f);
                uvs[v + 3] = new Vector2(0.85f, 0.5f);
                uvs[v + 4] = new Vector2(0.5f, 1f);

                int t = b * 9;
                tris[t + 0] = v + 0; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
                tris[t + 6] = v + 2; tris[t + 7] = v + 4; tris[t + 8] = v + 3;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Material SaveMaterial(string assetPath, Material mat)
        {
            if (mat == null) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                existing.shader = mat.shader;
                existing.CopyPropertiesFromMaterial(mat);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var clone = new Material(mat);
            AssetDatabase.CreateAsset(clone, assetPath);
            return clone;
        }

        private static void ApplyMaterial(GameObject go, Material mat)
        {
            if (mat == null) return;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = mat;
        }
    }
}
