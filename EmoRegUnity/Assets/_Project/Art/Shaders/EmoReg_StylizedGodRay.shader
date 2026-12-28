Shader "EmoReg/StylizedGodRayURP"
{
    Properties
    {
        _Color("Beam Color (HDR)", Color) = (1.0, 0.94, 0.72, 0.24)
        _FresnelPower("Edge Softness", Range(0.5, 6.0)) = 2.6
        _TopFade("Top Fade Start", Range(0.0, 0.5)) = 0.22
        _BottomFade("Bottom Fade Height", Range(0.05, 0.6)) = 0.30
        _DustSpeed("Dust Shimmer Speed", Float) = 0.25
        _AlphaScale("Global Alpha Multiplier", Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedGodRay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _FresnelPower;
                half _TopFade;
                half _BottomFade;
                float _DustSpeed;
                half _AlphaScale;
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
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                // Smooth silhouette fade so cylinder edges vanish completely
                half ndv = abs(dot(N, V));
                half edgeFade = pow(saturate(ndv), _FresnelPower);

                // Vertical gradient fade at top & ground contact
                half v = (half)IN.uv.y;
                half bottomFade = smoothstep(0.0h, max(0.05h, _BottomFade), v);
                half topFade = 1.0h - smoothstep(1.0h - max(0.05h, _TopFade), 1.0h, v);

                // Gentle sunlit dust-streak shimmer along the shaft
                float t = _Time.y * _DustSpeed;
                float streak = 0.76 + 0.24 * sin(IN.uv.x * 18.8495 + t) * cos(IN.uv.y * 6.283 - t * 0.6);

                half alpha = _Color.a * _AlphaScale * edgeFade * bottomFade * topFade * (half)streak;
                half3 col = _Color.rgb;
                col = MixFog(col, IN.fogCoord);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
