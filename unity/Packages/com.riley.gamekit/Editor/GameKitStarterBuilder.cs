using System.IO;
using GameKit.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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

            // Mood lighting (golden_hour URP preset)
            var moodGo = new GameObject("MoodPresets");
            var mood = moodGo.AddComponent<MoodPresets>();
            mood.InitialPreset = "golden_hour";

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.28f, 0.43f, 0.62f, 1f);
            CameraMoves.Shot(camGo.transform, new Vector3(0f, 5.2f, -9.8f), new Vector3(0f, 0.8f, -3f));
            camGo.AddComponent<AudioListener>();

            // 10m wet stone floor + triplanar stone & wood obstacle blocks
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

            // Decorative swaying foliage tufts along the courtyard border
            var foliageRoot = new GameObject("Foliage");
            Vector3[] tuftSpots =
            {
                new Vector3(-4.2f, 0.4f, 4.1f),
                new Vector3(-3.5f, 0.35f, 4.3f),
                new Vector3(3.9f, 0.4f, 4.0f),
                new Vector3(4.3f, 0.35f, 3.3f),
                new Vector3(-4.3f, 0.35f, -3.6f),
                new Vector3(4.2f, 0.4f, -3.8f)
            };
            for (int i = 0; i < tuftSpots.Length; i++)
            {
                var tuft = GameObject.CreatePrimitive(PrimitiveType.Quad);
                tuft.name = "Tuft_" + i;
                tuft.transform.SetParent(foliageRoot.transform, false);
                tuft.transform.position = tuftSpots[i];
                tuft.transform.localScale = new Vector3(0.7f, 0.8f, 1f);
                tuft.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                Object.DestroyImmediate(tuft.GetComponent<Collider>());
                ApplyMaterial(tuft, foliageMat);
            }

            // WalkArea with obstacle footprints
            var walkGo = new GameObject("WalkArea");
            var walk = walkGo.AddComponent<WalkArea>();
            walk.Limits = new Rect(-4.6f, -4.6f, 9.2f, 9.2f);
            walk.Obstacles.Add(new Rect(-2.7f, 0.3f, 1.4f, 1.4f));
            walk.Obstacles.Add(new Rect(1.3f, -1.7f, 1.4f, 1.4f));

            // Stand-in actor capsule
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            actor.name = "PlayerStandIn";
            actor.transform.position = new Vector3(0f, 1f, -3f);
            ApplyMaterial(actor, actorMat);

            // Dialogue + PauseMenu + Controller
            var controllerGo = new GameObject("StarterController");
            var dialogue = controllerGo.AddComponent<DialogueBox>();
            var pause = controllerGo.AddComponent<PauseMenu>();
            var controller = controllerGo.AddComponent<StarterController>();
            controller.WalkArea = walk;
            controller.Actor = actor.transform;
            controller.CameraRig = camGo.transform;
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
