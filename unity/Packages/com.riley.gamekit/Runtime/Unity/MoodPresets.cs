using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameKit.Unity
{
    /// <summary>
    /// Atmospheric lighting, procedural skybox, URP Volume (ACES + Bloom + Vignette), and fog mood presets
    /// matching GameKit's golden_hour, overcast_rain, moonlit_night, and warm_interior palettes.
    /// </summary>
    public sealed class MoodPresets : MonoBehaviour
    {
        public struct Preset
        {
            public Color Zenith;
            public Color Horizon;
            public Color Ground;
            public Color KeyColor;
            public float KeyIntensity;
            public float PitchDegrees;
            public float AmbientIntensity;
            public float FogDensity;
            public float BloomIntensity;
            public float ExposureOffset;
        }

        public static readonly Dictionary<string, Preset> Presets = new Dictionary<string, Preset>
        {
            {
                "golden_hour", new Preset
                {
                    Zenith = Hex("#476d9e"), Horizon = Hex("#ffbd80"), Ground = Hex("#564036"),
                    KeyColor = Hex("#ffbb79"), KeyIntensity = 2.4f, PitchDegrees = 18.0f,
                    AmbientIntensity = 0.72f, FogDensity = 0.008f, BloomIntensity = 0.35f, ExposureOffset = 0.05f
                }
            },
            {
                "overcast_rain", new Preset
                {
                    Zenith = Hex("#667a90"), Horizon = Hex("#b0bec6"), Ground = Hex("#404851"),
                    KeyColor = Hex("#d0e1f7"), KeyIntensity = 0.75f, PitchDegrees = 53.0f,
                    AmbientIntensity = 0.85f, FogDensity = 0.020f, BloomIntensity = 0.18f, ExposureOffset = 0.0f
                }
            },
            {
                "moonlit_night", new Preset
                {
                    Zenith = Hex("#09132e"), Horizon = Hex("#3a507e"), Ground = Hex("#101526"),
                    KeyColor = Hex("#98bcff"), KeyIntensity = 0.45f, PitchDegrees = 32.0f,
                    AmbientIntensity = 0.48f, FogDensity = 0.014f, BloomIntensity = 0.42f, ExposureOffset = -0.2f
                }
            },
            {
                "warm_interior", new Preset
                {
                    Zenith = Hex("#715950"), Horizon = Hex("#d79b6a"), Ground = Hex("#493029"),
                    KeyColor = Hex("#ffd09a"), KeyIntensity = 1.35f, PitchDegrees = 62.0f,
                    AmbientIntensity = 0.82f, FogDensity = 0.005f, BloomIntensity = 0.28f, ExposureOffset = 0.0f
                }
            }
        };

        public Light KeyLight;
        public Volume PostVolume;
        public Material SkyboxMaterial;
        public string InitialPreset = "golden_hour";

        private Preset _from;
        private Preset _to;
        private float _duration;
        private float _elapsed;
        private bool _blending;
        private Bloom _bloom;
        private ColorAdjustments _colorAdj;

        private void Awake()
        {
            EnsureRig();
            BlendTo(InitialPreset, 0f);
        }

        public void EnsureRig()
        {
            if (KeyLight == null)
            {
                var existing = transform.Find("KeyLight");
                if (existing != null) KeyLight = existing.GetComponent<Light>();
            }
            if (KeyLight == null)
            {
                var go = new GameObject("KeyLight");
                go.transform.SetParent(transform, false);
                KeyLight = go.AddComponent<Light>();
                KeyLight.type = LightType.Directional;
                KeyLight.shadows = LightShadows.Soft;
                KeyLight.shadowStrength = 0.85f;
                KeyLight.shadowBias = 0.03f;
                KeyLight.shadowNormalBias = 0.4f;
            }

            if (SkyboxMaterial == null)
            {
                Shader skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    SkyboxMaterial = new Material(skyShader);
                    SkyboxMaterial.name = "GameKitProceduralSky";
                    if (SkyboxMaterial.HasProperty("_SunSize")) SkyboxMaterial.SetFloat("_SunSize", 0.04f);
                    if (SkyboxMaterial.HasProperty("_SunSizeConvergence")) SkyboxMaterial.SetFloat("_SunSizeConvergence", 6f);
                    if (SkyboxMaterial.HasProperty("_AtmosphereThickness")) SkyboxMaterial.SetFloat("_AtmosphereThickness", 1.15f);
                }
            }

            if (PostVolume == null)
            {
                PostVolume = GetComponent<Volume>();
                if (PostVolume == null) PostVolume = gameObject.AddComponent<Volume>();
            }
            PostVolume.isGlobal = true;
            if (PostVolume.sharedProfile == null)
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "GameKitMoodVolume";
                var tonemap = profile.Add<Tonemapping>(true);
                tonemap.mode.Override(TonemappingMode.ACES);

                _bloom = profile.Add<Bloom>(true);
                _bloom.threshold.Override(0.95f);
                _bloom.intensity.Override(0.35f);
                _bloom.scatter.Override(0.65f);

                _colorAdj = profile.Add<ColorAdjustments>(true);
                _colorAdj.postExposure.Override(0.0f);

                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.18f);
                vignette.smoothness.Override(0.35f);

                PostVolume.sharedProfile = profile;
            }
            else
            {
                PostVolume.sharedProfile.TryGet(out _bloom);
                PostVolume.sharedProfile.TryGet(out _colorAdj);
            }
        }

        public void BlendTo(string presetName, float duration = 1.0f)
        {
            Preset target;
            if (!Presets.TryGetValue(presetName, out target))
            {
                Debug.LogError("MoodPresets: unknown lighting preset '" + presetName + "'");
                return;
            }
            EnsureRig();
            if (duration <= 0f)
            {
                _from = target;
                _to = target;
                _blending = false;
                Apply(target);
                return;
            }
            _from = CaptureCurrent();
            _to = target;
            _duration = duration;
            _elapsed = 0f;
            _blending = true;
        }

        private void Update()
        {
            if (!_blending) return;
            _elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(_elapsed / _duration);
            float t = u * u * (3f - 2f * u);
            Apply(Lerp(_from, _to, t));
            if (u >= 1f) _blending = false;
        }

        private Preset CaptureCurrent()
        {
            return new Preset
            {
                Zenith = RenderSettings.ambientSkyColor,
                Horizon = RenderSettings.fogColor,
                Ground = RenderSettings.ambientGroundColor,
                KeyColor = KeyLight != null ? KeyLight.color : Color.white,
                KeyIntensity = KeyLight != null ? KeyLight.intensity : 1f,
                PitchDegrees = KeyLight != null ? KeyLight.transform.eulerAngles.x : 30f,
                AmbientIntensity = RenderSettings.ambientIntensity,
                FogDensity = RenderSettings.fogDensity,
                BloomIntensity = _bloom != null ? _bloom.intensity.value : 0.3f,
                ExposureOffset = _colorAdj != null ? _colorAdj.postExposure.value : 0.0f
            };
        }

        private void Apply(Preset p)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.Zenith;
            RenderSettings.ambientEquatorColor = p.Horizon;
            RenderSettings.ambientGroundColor = p.Ground;
            RenderSettings.ambientIntensity = p.AmbientIntensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.Horizon;
            RenderSettings.fogDensity = p.FogDensity;

            if (KeyLight != null)
            {
                KeyLight.color = p.KeyColor;
                KeyLight.intensity = p.KeyIntensity;
                KeyLight.transform.rotation = Quaternion.Euler(p.PitchDegrees, -35f, 0f);
                RenderSettings.sun = KeyLight;
            }

            if (SkyboxMaterial != null)
            {
                if (SkyboxMaterial.HasProperty("_SkyTint")) SkyboxMaterial.SetColor("_SkyTint", p.Zenith);
                if (SkyboxMaterial.HasProperty("_GroundColor")) SkyboxMaterial.SetColor("_GroundColor", p.Ground);
                if (SkyboxMaterial.HasProperty("_Exposure")) SkyboxMaterial.SetFloat("_Exposure", Mathf.Clamp(0.75f + p.KeyIntensity * 0.22f, 0.55f, 1.35f));
                RenderSettings.skybox = SkyboxMaterial;
            }

            if (_bloom != null) _bloom.intensity.Override(p.BloomIntensity);
            if (_colorAdj != null) _colorAdj.postExposure.Override(p.ExposureOffset);
        }

        private static Preset Lerp(Preset a, Preset b, float t)
        {
            return new Preset
            {
                Zenith = Color.Lerp(a.Zenith, b.Zenith, t),
                Horizon = Color.Lerp(a.Horizon, b.Horizon, t),
                Ground = Color.Lerp(a.Ground, b.Ground, t),
                KeyColor = Color.Lerp(a.KeyColor, b.KeyColor, t),
                KeyIntensity = Mathf.Lerp(a.KeyIntensity, b.KeyIntensity, t),
                PitchDegrees = Mathf.Lerp(a.PitchDegrees, b.PitchDegrees, t),
                AmbientIntensity = Mathf.Lerp(a.AmbientIntensity, b.AmbientIntensity, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                BloomIntensity = Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, t),
                ExposureOffset = Mathf.Lerp(a.ExposureOffset, b.ExposureOffset, t)
            };
        }

        private static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }
    }
}
