Shader "GameKit/WetGround"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.45, 0.44, 0.43, 1.0)
        _Wetness ("Wetness", Range(0, 1)) = 0.52
        _PuddleScale ("Puddle Scale", Float) = 0.85
        _Roughness ("Roughness", Range(0, 1)) = 0.76
        _TilesPerMeter ("Tiles Per Meter", Float) = 1.0
        _AlbedoTex ("Albedo", 2D) = "white" {}
        _NormalTex ("Normal", 2D) = "bump" {}
        _OrmTex ("ORM (R=AO, G=Roughness, B=Metallic)", 2D) = "white" {}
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
                float _Wetness;
                float _PuddleScale;
                float _Roughness;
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
                float2 uv = IN.positionWS.xz * _TilesPerMeter;
                float3 p = float3(IN.positionWS.xz * _PuddleScale, 0.0);
                float basin = lerp(SurfaceNoise(p), SurfaceNoise(p * 4.7), 0.23);
                float pool = smoothstep(0.0, 0.09, _Wetness * 1.09 - basin) * smoothstep(0.75, 0.98, n.y);
                float grit = SurfaceNoise(IN.positionWS * 35.0) - 0.5;

                float3 baseCol = _Tint.rgb;
                if (_UseAlbedo > 0.5)
                {
                    baseCol *= SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, uv).rgb;
                }
                float3 orm = float3(1.0, _Roughness, 0.0);
                if (_UseOrm > 0.5)
                {
                    orm = SAMPLE_TEXTURE2D(_OrmTex, sampler_OrmTex, uv).rgb;
                }

                float2 slope = float2(grit, -grit) * 0.12;
                if (_UseNormal > 0.5)
                {
                    float3 nTex = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv));
                    slope += nTex.xy * _NormalStrength;
                }
                n.xz += slope * (1.0 - pool);
                n = normalize(n);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseCol * (1.0 + 0.24 * grit) * lerp(1.0, 0.52, pool);
                surfaceData.alpha = 1.0;
                surfaceData.metallic = orm.b;
                float rough = lerp(clamp(orm.g + grit * 0.16, 0.04, 1.0), 0.075, pool);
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
