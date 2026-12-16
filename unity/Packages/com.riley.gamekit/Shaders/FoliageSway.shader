Shader "GameKit/FoliageSway"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.37, 0.53, 0.23, 1.0)
        _BaseY ("Base Y", Float) = 0.0
        _PlantHeight ("Plant Height", Float) = 1.0
        _Wind ("Wind XZ", Vector) = (0.09, 0.04, 0.0, 0.0)
        _Speed ("Speed", Float) = 1.7
        _AlbedoTex ("Albedo", 2D) = "white" {}
        _UseAlbedo ("Use Albedo", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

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

            TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _BaseY;
                float _PlantHeight;
                float4 _Wind;
                float _Speed;
                float _UseAlbedo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float mask = saturate((posOS.y - _BaseY) / max(_PlantHeight, 0.001));
                float3 objOrigin = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float phase = _Time.y * _Speed + dot(objOrigin.xz, float2(0.73, 0.41));
                float gust = sin(phase) + 0.3 * sin(phase * 2.3);
                float2 offset = _Wind.xy * gust * mask * mask;
                float3 posWS = TransformObjectToWorld(posOS) + float3(offset.x, 0.0, offset.y);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float4 leaf = _Tint;
                if (_UseAlbedo > 0.5)
                {
                    leaf *= SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, IN.uv);
                }
                clip(leaf.a - 0.5);

                float3 n = normalize(IN.normalWS);
                if (!isFrontFace) n = -n;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = leaf.rgb;
                surfaceData.alpha = 1.0;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = 0.16;
                surfaceData.occlusion = 1.0;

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
    }
}
