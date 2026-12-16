using System;
using System.Collections.Generic;
using System.IO;
using GameKit.Core;
using UnityEditor;
using UnityEngine;

namespace GameKit.Editor
{
    /// <summary>
    /// Validates imported .glb/.fbx character rigs and props against GameKit budgets,
    /// supported humanoid bone sets (Mixamo or kit autorig), bounds, materials, clips, and provenance.
    /// Unity Editor port of testing/asset_check.gd.
    /// </summary>
    public static class AssetCheck
    {
        public sealed class Rules
        {
            public bool IsProp = false;
            public int MaxTriangles = 20000;
            public int MaxTextureSize = 2048;
            public float MinHeight = 0.5f;
            public float MaxHeight = 2.3f;
            public float MaxFloorOffset = 0.08f;
            public string[] RequiredClips = new[] { "idle", "walk" };
            public bool RequireProvenance = true;
            public bool RequireLicense = true;
        }

        public sealed class Report
        {
            public string AssetPath;
            public int Triangles;
            public float Height;
            public float MinY;
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public bool Passed { get { return Errors.Count == 0; } }
        }

        private static readonly string[][] RequiredBoneSlots =
        {
            new[] { "hips" },
            new[] { "spine" },
            new[] { "neck" },
            new[] { "head" },
            new[] { "leftarm", "leftupperarm" },
            new[] { "leftforearm", "leftlowerarm" },
            new[] { "lefthand" },
            new[] { "rightarm", "rightupperarm" },
            new[] { "rightforearm", "rightlowerarm" },
            new[] { "righthand" },
            new[] { "leftupleg", "leftupperleg" },
            new[] { "leftleg", "leftlowerleg" },
            new[] { "leftfoot" },
            new[] { "rightupleg", "rightupperleg" },
            new[] { "rightleg", "rightlowerleg" },
            new[] { "rightfoot" }
        };

        public static Report CheckAsset(string assetPath, Rules rules = null)
        {
            rules = rules ?? new Rules();
            var report = new Report { AssetPath = assetPath };

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                report.Errors.Add("could not load GameObject at " + assetPath);
                return report;
            }

            CheckProvenance(assetPath, rules, report);

            var instance = UnityEngine.Object.Instantiate(prefab);
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            try
            {
                // Collect triangles, bounds, materials, textures
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    report.Errors.Add("no renderers found");
                    return report;
                }

                bool hasBounds = false;
                Bounds combined = new Bounds();
                int totalTris = 0;
                var seenTextures = new HashSet<Texture>();

                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    Mesh mesh = null;
                    var smr = r as SkinnedMeshRenderer;
                    if (smr != null)
                    {
                        smr.updateWhenOffscreen = true;
                        var baked = new Mesh();
                        smr.BakeMesh(baked);
                        mesh = smr.sharedMesh;
                        var localBounds = baked.bounds;
                        var worldBounds = TransformBounds(r.transform, localBounds);
                        if (!hasBounds) { combined = worldBounds; hasBounds = true; }
                        else combined.Encapsulate(worldBounds);
                        UnityEngine.Object.DestroyImmediate(baked);
                    }
                    else
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        mesh = mf != null ? mf.sharedMesh : null;
                        if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                        else combined.Encapsulate(r.bounds);
                    }

                    if (mesh != null)
                        totalTris += mesh.triangles.Length / 3;

                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        report.Errors.Add("renderer '" + r.name + "' has no material");
                    }
                    else
                    {
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var mat = mats[m];
                            if (mat == null)
                            {
                                report.Errors.Add("renderer '" + r.name + "' has null material slot " + m);
                                continue;
                            }
                            var texIds = mat.GetTexturePropertyNameIDs();
                            for (int t = 0; t < texIds.Length; t++)
                            {
                                var tex = mat.GetTexture(texIds[t]);
                                if (tex != null && seenTextures.Add(tex))
                                {
                                    if (tex.width > rules.MaxTextureSize || tex.height > rules.MaxTextureSize)
                                        report.Errors.Add("texture '" + tex.name + "' exceeds max size " + rules.MaxTextureSize + " (" + tex.width + "x" + tex.height + ")");
                                }
                            }
                        }
                    }
                }

                report.Triangles = totalTris;
                if (totalTris > rules.MaxTriangles)
                    report.Errors.Add("triangle count " + totalTris + " exceeds budget " + rules.MaxTriangles);

                if (hasBounds)
                {
                    report.Height = combined.size.y;
                    report.MinY = combined.min.y;
                    if (!rules.IsProp)
                    {
                        if (report.Height < rules.MinHeight || report.Height > rules.MaxHeight)
                            report.Errors.Add(string.Format("height {0:F2}m outside {1:F2}..{2:F2}m", report.Height, rules.MinHeight, rules.MaxHeight));
                    }
                    if (Mathf.Abs(report.MinY) > rules.MaxFloorOffset)
                        report.Errors.Add(string.Format("lowest point y={0:F3}m exceeds floor tolerance {1:F3}m", report.MinY, rules.MaxFloorOffset));
                }

                if (!rules.IsProp)
                {
                    CheckCharacterRigAndClips(assetPath, instance, rules, report);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }

            return report;
        }

        private static void CheckCharacterRigAndClips(string assetPath, GameObject instance, Rules rules, Report report)
        {
            var skinned = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned.Length == 0)
            {
                report.Errors.Add("character has no SkinnedMeshRenderer");
            }

            var boneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var transforms = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                boneNames.Add(NormalizeBone(transforms[i].name));
            }
            for (int s = 0; s < RequiredBoneSlots.Length; s++)
            {
                bool found = false;
                for (int alt = 0; alt < RequiredBoneSlots[s].Length; alt++)
                {
                    if (boneNames.Contains(RequiredBoneSlots[s][alt])) { found = true; break; }
                }
                if (!found)
                    report.Errors.Add("missing required bone: " + string.Join(" or ", RequiredBoneSlots[s]));
            }

            // Collect clips from sub-assets (FBX/glTFast) and any Legacy Animation component
            var clipNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                var clip = subAssets[i] as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    clipNames.Add(StripLoopSuffix(clip.name));
            }
            var anim = instance.GetComponentInChildren<Animation>(true);
            if (anim != null)
            {
                foreach (AnimationState state in anim)
                    clipNames.Add(StripLoopSuffix(state.name));
            }

            if (rules.RequiredClips != null)
            {
                for (int i = 0; i < rules.RequiredClips.Length; i++)
                {
                    string req = rules.RequiredClips[i];
                    if (!clipNames.Contains(req))
                        report.Errors.Add("missing required clip '" + req + "'");
                }
            }
        }

        private static void CheckProvenance(string assetPath, Rules rules, Report report)
        {
            if (!rules.RequireProvenance) return;
            string sidecar = assetPath + ".asset.json";
            if (!File.Exists(sidecar))
            {
                report.Errors.Add("missing provenance sidecar " + sidecar);
                return;
            }
            object parsed;
            string err;
            if (!StoryJson.TryParse(File.ReadAllText(sidecar), out parsed, out err) || !(parsed is Dictionary<string, object> dict))
            {
                report.Errors.Add("invalid provenance JSON: " + err);
                return;
            }
            if (!dict.ContainsKey("source") || string.IsNullOrWhiteSpace(StoryJson.FormatValue(dict["source"])))
                report.Errors.Add("provenance missing 'source'");
            if (rules.RequireLicense && (!dict.ContainsKey("license") || string.IsNullOrWhiteSpace(StoryJson.FormatValue(dict["license"]))))
                report.Warnings.Add("provenance missing 'license'");
        }

        private static string NormalizeBone(string name)
        {
            string n = name.ToLowerInvariant();
            int colon = n.LastIndexOf(':');
            if (colon >= 0) n = n.Substring(colon + 1);
            return n.Replace("_", "").Replace(".", "").Replace(" ", "");
        }

        private static string StripLoopSuffix(string name)
        {
            return name.EndsWith("-loop", StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - 5)
                : name;
        }

        private static Bounds TransformBounds(Transform t, Bounds local)
        {
            Vector3 c = t.TransformPoint(local.center);
            Vector3 ext = local.extents;
            Vector3 ax = t.TransformVector(ext.x, 0f, 0f);
            Vector3 ay = t.TransformVector(0f, ext.y, 0f);
            Vector3 az = t.TransformVector(0f, 0f, ext.z);
            Vector3 worldExt = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, worldExt * 2f);
        }
    }
}
