Shader "CamTuzagi/MitigationOverlay"
{
    Properties
    {
        _Color("Desen rengi", Color) = (1, 1, 1, 1)
        _Pattern("Desen (0 nokta, 1 şerit, 2 tek çıkartma)", Float) = 0
        _Tiling("Hücre sayısı (x, y)", Vector) = (10, 10, 0, 0)
        _Size("Desen boyu (hücreye oran)", Range(0, 1)) = 0.25
        _UvOnly("UV çıkartma (kuş gözünde parlar)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Pattern;
            float4 _Tiling;
            float _Size;
            float _UvOnly;
        CBUFFER_END

        float _BirdEyeView;

        static const float FadeStart = 0.3;
        static const float FadeEnd = 0.6;

        float PixelFootprint(float2 p)
        {
            return max(length(float2(ddx(p.x), ddy(p.x))), length(float2(ddx(p.y), ddy(p.y)))) + 1e-5;
        }

        float PatternCoverage(float2 uv)
        {
            float2 p = uv * _Tiling.xy;
            float px = PixelFootprint(p);
            float fade = saturate((px - FadeStart) / (FadeEnd - FadeStart));

            if (_Pattern < 0.5)
            {
                float r = _Size * 0.5;
                float d = length(frac(p) - 0.5) - r;
                float a = saturate(0.5 - d / px);
                return lerp(a, PI * r * r, fade);
            }
            if (_Pattern < 1.5)
            {
                float pxX = length(float2(ddx(p.x), ddy(p.x))) + 1e-5;
                float fadeX = saturate((pxX - FadeStart) / (FadeEnd - FadeStart));
                float d = abs(frac(p.x) - 0.5) - _Size * 0.5;
                float a = saturate(0.5 - d / pxX);
                return lerp(a, _Size, fadeX);
            }
            float2 q = p - 0.5 * _Tiling.xy;
            float wy = q.y - 0.3 * abs(q.x);
            float wing = q.x * q.x / 0.25 + wy * wy / 0.0064;
            float body = q.x * q.x / 0.0049 + (q.y + 0.05) * (q.y + 0.05) / 0.09;
            float e = min(wing, body);
            return saturate(0.5 - (e - 1.0) / (fwidth(e) + 1e-5));
        }

        float BayerThreshold(float2 positionCS)
        {
            static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 i = uint2(positionCS) & 3;
            return (bayer[i.y * 4 + i.x] + 0.5) / 16.0;
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };
        ENDHLSL

        Pass
        {
            Name "ForwardOverlay"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                clip(PatternCoverage(i.uv) - BayerThreshold(i.positionCS.xy));

                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction));
                half3 col = _Color.rgb * light;
                if (_UvOnly > 0.5)
                    col = lerp(col, half3(0.85, 0.65, 1.0) * 1.6, _BirdEyeView);
                return half4(MixFog(col, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                clip(PatternCoverage(i.uv) - BayerThreshold(i.positionCS.xy));
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
