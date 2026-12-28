Shader "EmoReg/EnergyRibbonURP"
{
    Properties
    {
        [HDR] _Color("Ribbon Glow Color (HDR)", Color) = (0.46, 0.98, 1.0, 1.0)
        _FlowSpeed("Energy Flow Speed", Float) = 1.15
        _Opacity("Opacity Multiplier", Range(0.0, 2.0)) = 1.0
        _EdgeSoftness("Lateral Edge Softness", Range(0.05, 1.0)) = 0.45
        [HDR] _CoreTint("White-Cyan Core Tint", Color) = (0.94, 1.0, 1.0, 1.0)
        _TailLength("Flow Pulse Tail Length", Range(0.15, 1.5)) = 0.78
        _ShimmerStrength("Shimmer Strength", Range(0.0, 1.0)) = 0.22
        _LoopUV("Seamless Loop Mode (0=Strand, 1=Ring)", Range(0.0, 1.0)) = 0.0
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
            Name "EnergyRibbon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _FlowSpeed;
                half _Opacity;
                half _EdgeSoftness;
                half4 _CoreTint;
                float _TailLength;
                half _ShimmerStrength;
                half _LoopUV;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 vColor : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.vColor = (half4)IN.color;
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                // Soft lateral UV.y edge feathering + crisp ethereal white-hot center spine
                half edgeDist = (half)(abs(IN.uv.y - 0.5) * 2.0);
                half soft = clamp(_EdgeSoftness, 0.05h, 1.0h);
                half outerRaw = saturate(1.0h - smoothstep(1.0h - soft, 1.0h, edgeDist));
                half outerFeather = (outerRaw > 0.0001h) ? pow(outerRaw, 1.35h) : 0.0h;

                half coreWidth = lerp(0.24h, 0.52h, soft);
                half coreRaw = saturate(1.0h - smoothstep(0.0h, coreWidth, edgeDist));
                half coreSpine = (coreRaw > 0.0001h) ? pow(coreRaw, 1.75h) : 0.0h;

                // Smooth entry at UV.x = 0 and feathery taper at UV.x = 1 (seamless when _LoopUV = 1)
                half uFrac = (half)saturate(IN.uv.x);
                half baseFade = smoothstep(0.0h, 0.14h, uFrac);
                half tipFade = 1.0h - smoothstep(0.68h, 1.0h, uFrac);
                half lengthEnv = lerp(baseFade * tipFade, 1.0h, saturate(_LoopUV));

                // Scrolling luminous head + feathered tail traveling along UV.x (0 -> 1)
                float uvScale = lerp(0.85, 1.0, (float)saturate(_LoopUV));
                float flowPhase = frac(_Time.y * _FlowSpeed * 0.48 - IN.uv.x * uvScale);
                float tailLen = max(0.15, _TailLength);
                half leadRamp = smoothstep(0.0h, 0.11h, (half)flowPhase);
                half trailRaw = saturate(1.0h - (half)(flowPhase / tailLen));
                half trailDecay = (trailRaw > 0.0001h) ? pow(trailRaw, 1.65h) : 0.0h;
                half headPulse = leadRamp * trailDecay;

                // Keep a continuous graceful luminous base strand so still frames always read vibrantly
                half energyFlow = 0.54h + 1.08h * headPulse;

                // Subtle iridescent shimmer ripples along the ribbon
                half shimmer = 1.0h + _ShimmerStrength * (half)sin(IN.uv.x * 20.0 - _Time.y * (_FlowSpeed * 3.6) + IN.uv.y * 6.2831);

                half3 baseTint = _Color.rgb * IN.vColor.rgb;
                half3 coreCol = _CoreTint.rgb * (1.35h + 0.55h * headPulse);
                half3 finalCol = lerp(baseTint * 1.15h, coreCol, coreSpine * 0.80h) * shimmer;

                half alpha = saturate((outerFeather * 0.62h + coreSpine * 0.68h) * lengthEnv * energyFlow * _Opacity * IN.vColor.a);
                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}
