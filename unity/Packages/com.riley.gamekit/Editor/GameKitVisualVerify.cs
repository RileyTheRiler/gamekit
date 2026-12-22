using System;
using System.IO;
using GameKit.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameKit.Editor
{
    /// <summary>
    /// Renders real GPU screenshots of Starter.unity across lighting moods via URP camera
    /// (run WITHOUT -nographics so the RTX 5050 renders real pixels for visual inspection).
    /// </summary>
    public static class GameKitVisualVerify
    {
        public static void CaptureMoodScreenshots()
        {
            string outDir = Environment.GetEnvironmentVariable("GAMEKIT_CAPTURE_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Path.GetTempPath(), "gamekit-unity-captures");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene("Assets/Scenes/Starter.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            var mood = UnityEngine.Object.FindAnyObjectByType<MoodPresets>();
            if (cam == null || mood == null)
            {
                Debug.LogError("GameKitVisualVerify: missing Main Camera or MoodPresets in Starter.unity");
                EditorApplication.Exit(1);
                return;
            }

            string[] moods = { "golden_hour", "overcast_rain", "moonlit_night" };
            const int width = 1280;
            const int height = 720;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                for (int i = 0; i < moods.Length; i++)
                {
                    mood.BlendTo(moods[i], 0f);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    string pngPath = Path.Combine(outDir, "starter_" + moods[i] + ".png");
                    File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                    Debug.Log("GameKitVisualVerify: wrote " + pngPath);
                }

                var walk = UnityEngine.Object.FindAnyObjectByType<WalkArea>();
                if (walk != null)
                {
                    string maskPath = Path.Combine(outDir, "starter_walkmask.png");
                    walk.ExportWalkmaskPng(maskPath, 8, false, null);
                    Debug.Log("GameKitVisualVerify: wrote " + maskPath);
                }
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [MenuItem("GameKit/Export Walkmask PNG")]
        public static void ExportWalkmask()
        {
            var walk = UnityEngine.Object.FindAnyObjectByType<WalkArea>();
            if (walk == null)
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Starter.unity", OpenSceneMode.Single);
                walk = UnityEngine.Object.FindAnyObjectByType<WalkArea>();
            }
            if (walk == null)
            {
                Debug.LogError("GameKitVisualVerify: no WalkArea found in scene.");
                return;
            }

            string outDir = Environment.GetEnvironmentVariable("GAMEKIT_CAPTURE_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Path.GetTempPath(), "gamekit-unity-captures");
            Directory.CreateDirectory(outDir);

            string sceneName = string.IsNullOrEmpty(walk.gameObject.scene.name) ? "scene" : walk.gameObject.scene.name;
            string pngPath = Path.Combine(outDir, sceneName + "_walkmask.png");
            walk.ExportWalkmaskPng(pngPath, 8, true, null);
            Debug.Log("GameKitVisualVerify: exported walkmask to " + pngPath);
        }
    }
}
