using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Atmospheric lighting and fog mood presets for Unity 6 URP,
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
        }

        public static readonly Dictionary<string, Preset> Presets = new Dictionary<string, Preset>
        {
            {
                "golden_hour", new Preset
                {
                    Zenith = Hex("#476d9e"), Horizon = Hex("#ffbd80"), Ground = Hex("#564036"),
                    KeyColor = Hex("#ffbb79"), KeyIntensity = 2.4f, PitchDegrees = 18.0f,
                    AmbientIntensity = 0.65f, FogDensity = 0.004f
                }
            },
            {
                "overcast_rain", new Preset
                {
                    Zenith = Hex("#667a90"), Horizon = Hex("#b0bec6"), Ground = Hex("#404851"),
                    KeyColor = Hex("#d0e1f7"), KeyIntensity = 0.65f, PitchDegrees = 53.0f,
                    AmbientIntensity = 0.85f, FogDensity = 0.018f
                }
            },
            {
                "moonlit_night", new Preset
                {
                    Zenith = Hex("#09132e"), Horizon = Hex("#3a507e"), Ground = Hex("#101526"),
                    KeyColor = Hex("#98bcff"), KeyIntensity = 0.34f, PitchDegrees = 32.0f,
                    AmbientIntensity = 0.42f, FogDensity = 0.009f
                }
            },
            {
                "warm_interior", new Preset
                {
                    Zenith = Hex("#715950"), Horizon = Hex("#d79b6a"), Ground = Hex("#493029"),
                    KeyColor = Hex("#ffd09a"), KeyIntensity = 1.2f, PitchDegrees = 62.0f,
                    AmbientIntensity = 0.8f, FogDensity = 0.002f
                }
            }
        };

        public Light KeyLight;
        public string InitialPreset = "golden_hour";

        private Preset _from;
        private Preset _to;
        private float _duration;
        private float _elapsed;
        private bool _blending;

        private void Awake()
        {
            if (KeyLight == null)
            {
                var go = new GameObject("KeyLight");
                go.transform.SetParent(transform, false);
                KeyLight = go.AddComponent<Light>();
                KeyLight.type = LightType.Directional;
                KeyLight.shadows = LightShadows.Soft;
            }
            BlendTo(InitialPreset, 0f);
        }

        public void BlendTo(string presetName, float duration = 1.0f)
        {
            Preset target;
            if (!Presets.TryGetValue(presetName, out target))
            {
                Debug.LogError("MoodPresets: unknown lighting preset '" + presetName + "'");
                return;
            }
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
                FogDensity = RenderSettings.fogDensity
            };
        }

        private void Apply(Preset p)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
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
            }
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
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t)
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
