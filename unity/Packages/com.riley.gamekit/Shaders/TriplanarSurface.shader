Shader "GameKit/TriplanarSurface"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.56, 0.53, 0.49, 1.0)
        _Roughness ("Roughness", Range(0, 1)) = 0.78
        _Detail ("Detail", Range(0, 1)) = 0.28
        _GrainScale ("Grain Scale", Vector) = (3.0, 3.0, 3.0, 0.0)
        _TilesPerMeter ("Tiles Per Meter", Float) = 1.0
        _AlbedoTex ("Albedo", 2D) = "white" {}
        _NormalTex ("Normal", 2D) = "bump" {}
        _OrmTex ("ORM", 2D) = "white" {}
        _UseAlbedo ("Use Albedo", Float) = 0
        _UseNormal ("Use Normal", Float) = 0
        _UseOrm ("Use ORM", Float) = 0
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.85
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GameKitNoise.hlsl"

            TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_OrmTex); SAMPLER(sampler_OrmTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Roughness;
                float _Detail;
                float4 _GrainScale;
                float _TilesPerMeter;
                float _UseAlbedo;
                float _UseNormal;
                float _UseOrm;
                float _NormalStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float3 ProjectMap(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w)
            {
                return SAMPLE_TEXTURE2D(tex, samp, p.zy).rgb * w.x
                     + SAMPLE_TEXTURE2D(tex, samp, p.xz).rgb * w.y
                     + SAMPLE_TEXTURE2D(tex, samp, p.xy).rgb * w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 w = n * n;
                w *= w;
                w /= max(dot(w, float3(1.0, 1.0, 1.0)), 0.0001);

                float3 p = IN.positionWS * _TilesPerMeter;
                float grain = SurfaceNoise(IN.positionWS * _GrainScale.xyz) - 0.5;
                float grit = SurfaceNoise(IN.positionWS * 48.0) - 0.5;
                float relief = _Detail * (grain + 0.45 * grit);

                float3 baseCol = _Tint.rgb;
                if (_UseAlbedo > 0.5)
                {
                    baseCol *= ProjectMap(TEXTURE2D_ARGS(_AlbedoTex, sampler_AlbedoTex), p, w);
                }
                float3 orm = float3(1.0, _Roughness, 0.0);
                if (_UseOrm > 0.5)
                {
                    orm = ProjectMap(TEXTURE2D_ARGS(_OrmTex, sampler_OrmTex), p, w);
                }

                float3 slope = float3(grit, -grain, grain - grit) * _Detail * 0.32;
                if (_UseNormal > 0.5)
                {
                    float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.zy));
                    float3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.xz));
                    float3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, p.xy));
                    slope.zy += nx.xy * w.x * _NormalStrength;
                    slope.xz += ny.xy * w.y * _NormalStrength;
                    slope.xy += nz.xy * w.z * _NormalStrength;
                }
                n = normalize(n + slope - n * dot(n, slope));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseCol * (1.0 + relief);
                surfaceData.alpha = 1.0;
                surfaceData.metallic = orm.b;
                float rough = clamp(orm.g + relief * 0.35, 0.04, 1.0);
                surfaceData.smoothness = saturate(1.0 - rough);
                surfaceData.occlusion = orm.r;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogFactor;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, IN.fogFactor);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
