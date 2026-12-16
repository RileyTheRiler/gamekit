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

            // Mood lighting (golden_hour URP preset)
            var moodGo = new GameObject("MoodPresets");
            var mood = moodGo.AddComponent<MoodPresets>();
            mood.InitialPreset = "golden_hour";

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            camGo.transform.position = new Vector3(0f, 5.5f, -7.5f);
            camGo.transform.LookAt(Vector3.zero);
            camGo.AddComponent<AudioListener>();

            // 10m floor + two blocks matching Godot starter/main.tscn
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = Vector3.one; // Plane is 10m x 10m

            var blockA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockA.name = "BlockA";
            blockA.transform.position = new Vector3(-2f, 0.5f, 1f);

            var blockB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockB.name = "BlockB";
            blockB.transform.position = new Vector3(2f, 0.5f, -1f);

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

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            const string scenePath = "Assets/Scenes/Starter.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.Refresh();
            Debug.Log("GameKitStarterBuilder: built " + scenePath);
        }
    }
}
