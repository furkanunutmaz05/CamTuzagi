Shader "CamTuzagi/Glass"
{
    Properties
    {
        _Tint("Renk tonu", Color) = (0.85, 0.92, 0.95, 1)
        _Smoothness("Pürüzsüzlük", Range(0, 1)) = 0.95
        _MinReflection("Dik bakıştaki yansıma (F0)", Range(0, 1)) = 0.15
        _Reflectivity("Yansıtıcılık", Range(0, 1)) = 0.8
        _FresnelPower("Fresnel üssü", Range(1, 8)) = 5
        _SunSpecular("Güneş parlaması", Range(0, 4)) = 1
        _EdgeWidth("Kenar çizgisi (piksel)", Range(0, 8)) = 2.5
        _EdgeStrength("Kenar çizgisi gücü (insan gözü)", Range(0, 1)) = 0.5
        _BirdF0("Kuş gözünde dik bakış yansıması (F0)", Range(0, 1)) = 0.9

        [HideInInspector] _PlanarReflectionTex("Planar yansıma", 2D) = "black" {}
        [HideInInspector] _PlanarWeight("Planar ağırlığı", Range(0, 1)) = 0

        [HideInInspector] _RiskColor("Risk rengi", Color) = (0, 1, 0, 1)
        [HideInInspector] _RiskWeight("Risk rengi ağırlığı", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardGlass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define _SCREENSPACEREFLECTIONS_OFF

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_PlanarReflectionTex);
            SAMPLER(sampler_PlanarReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Smoothness;
                half _MinReflection;
                half _Reflectivity;
                half _FresnelPower;
                half _SunSpecular;
                half _EdgeWidth;
                half _EdgeStrength;
                half _BirdF0;
                float4x4 _PlanarMatrix;
                half _PlanarWeight;
                half4 _RiskColor;
                half _RiskWeight;
            CBUFFER_END

            float _PlanarMainCamera;
            float _BirdEyeView;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half frontFace : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                output.uv = input.uv;
                output.frontFace = step(0.5, abs(input.normalOS.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half b = (half)_BirdEyeView;

                half nDotV = saturate(dot(normalWS, viewDirWS));
                half f0 = lerp(_MinReflection, _BirdF0, b);
                half fresnel = lerp(f0, 1.0h, pow(1.0h - nDotV, _FresnelPower));

                float2 edgeDist = min(input.uv, 1.0 - input.uv) / max(fwidth(input.uv), 1e-5);
                half rim = (1.0h - saturate(min(edgeDist.x, edgeDist.y) / max(_EdgeWidth, 1e-3))) * _EdgeStrength * (1.0h - b) * input.frontFace;

                half3 reflectDirWS = reflect(-viewDirWS, normalWS);
                half perceptualRoughness = 1.0h - _Smoothness;
                half3 reflection = GlossyEnvironmentReflection(reflectDirWS, input.positionWS, perceptualRoughness, 1.0h, screenUV);

                float4 planarCS = mul(_PlanarMatrix, float4(input.positionWS, 1.0));
                float2 planarUV = planarCS.xy / max(planarCS.w, 1e-4) * 0.5 + 0.5;
                half3 planar = SAMPLE_TEXTURE2D_LOD(_PlanarReflectionTex, sampler_PlanarReflectionTex, planarUV, 0).rgb;
                float2 edge = saturate(min(planarUV, 1.0 - planarUV) / 0.02);
                half planarWeight = _PlanarWeight * _PlanarMainCamera * edge.x * edge.y * step(1e-4, planarCS.w);
                reflection = lerp(reflection, planar, planarWeight);

                Light mainLight = GetMainLight();
                half3 halfDir = normalize(mainLight.direction + viewDirWS);
                half specularPower = exp2(10.0h * _Smoothness + 1.0h);
                half3 sun = mainLight.color * pow(saturate(dot(normalWS, halfDir)), specularPower) * _SunSpecular * (1.0h - b);

                half alpha = saturate(fresnel * _Reflectivity + Luminance(sun) + rim);
                alpha = lerp(alpha, max(alpha, 0.95h), b);
                half3 tint = lerp(_Tint.rgb, 1.0h, b);
                half3 color = reflection * tint + sun + rim;
                color = MixFog(color, input.fogFactor);

                color = lerp(color, _RiskColor.rgb, _RiskWeight);
                alpha = lerp(alpha, 0.85h, _RiskWeight);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
