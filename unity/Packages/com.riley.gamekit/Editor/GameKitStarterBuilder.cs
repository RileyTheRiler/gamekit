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

            // URP-safe Lit shader fallback
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material floorMat = CreateMaterial("Assets/Materials/Floor.mat", litShader, new Color(0.28f, 0.30f, 0.33f, 1f), 0.25f);
            Material blockMat = CreateMaterial("Assets/Materials/Block.mat", litShader, new Color(0.62f, 0.56f, 0.49f, 1f), 0.15f);
            Material actorMat = CreateMaterial("Assets/Materials/Actor.mat", litShader, new Color(0.24f, 0.56f, 0.72f, 1f), 0.35f);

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
            camGo.transform.position = new Vector3(0f, 5.5f, -7.5f);
            camGo.transform.LookAt(Vector3.zero);
            camGo.AddComponent<AudioListener>();

            // 10m floor + two obstacle blocks
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = Vector3.one;
            ApplyMaterial(floor, floorMat);

            var blockA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockA.name = "BlockA";
            blockA.transform.position = new Vector3(-2f, 0.5f, 1f);
            ApplyMaterial(blockA, blockMat);

            var blockB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockB.name = "BlockB";
            blockB.transform.position = new Vector3(2f, 0.5f, -1f);
            ApplyMaterial(blockB, blockMat);

            // WalkArea with obstacle footprints
            var walkGo = new GameObject("WalkArea");
            var walk = walkGo.AddComponent<WalkArea>();
            walk.Limits = new Rect(-4.6f, -4.6f, 9.2f, 9.2f);
            walk.Obstacles.Add(new Rect(-2.7f, 0.3f, 1.4f, 1.4f));
            walk.Obstacles.Add(new Rect(1.3f, -1.7f, 1.4f, 1.4f));

            // Stand-in actor capsule (height 2m -> center at y=1)
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            actor.name = "PlayerStandIn";
            actor.transform.position = new Vector3(0f, 1f, -3f);
            ApplyMaterial(actor, actorMat);

            // Dialogue + Controller
            var controllerGo = new GameObject("StarterController");
            var dialogue = controllerGo.AddComponent<DialogueBox>();
            var controller = controllerGo.AddComponent<StarterController>();
            controller.WalkArea = walk;
            controller.Actor = actor.transform;
            controller.Mood = mood;
            controller.Dialogue = dialogue;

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

        private static Material CreateMaterial(string assetPath, Shader shader, Color color, float smoothness)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static void ApplyMaterial(GameObject go, Material mat)
        {
            if (mat == null) return;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = mat;
        }
    }
}
