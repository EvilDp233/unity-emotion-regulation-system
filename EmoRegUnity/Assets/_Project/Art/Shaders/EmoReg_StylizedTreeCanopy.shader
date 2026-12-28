Shader "EmoReg/StylizedTreeCanopyURP"
{
    Properties
    {
        _BaseMap("Leaf Cluster Map (RGBA)", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(0.05, 0.95)) = 0.42
        _ShadowTint("Cool Shadow Tint", Color) = (0.180, 0.373, 0.431, 1)
        _MidColor("Mid Canopy Color", Color) = (0.329, 0.651, 0.337, 1)
        _SunTipColor("Sunlit Tip Color", Color) = (0.784, 0.902, 0.333, 1)
        _ShadowSmoothMin("Shadow Ramp Min", Range(0.0, 0.6)) = 0.26
        _ShadowSmoothMax("Shadow Ramp Max", Range(0.4, 1.0)) = 0.72
        _VertexAOStrength("Vertex AO Strength (R)", Range(0.0, 1.0)) = 0.78
        _HeightGradStrength("Height Gradient Bias (B)", Range(0.0, 0.8)) = 0.32
        _RimColor("Backlit SSS Rim Color", Color) = (0.94, 1.0, 0.64, 1)
        _RimStrength("Backlit SSS Strength", Range(0.0, 1.5)) = 0.46
        _RimPower("Backlit SSS Power", Range(1.0, 8.0)) = 3.2
        _WindStrength("Wind Sway Strength", Range(0.0, 1.0)) = 0.14
        _WindSpeed("Wind Sway Speed", Range(0.0, 5.0)) = 1.65
        _WindScale("Wind Wave Scale", Range(0.02, 1.0)) = 0.11
        _LeafFlutter("Leaf Flutter Amplitude", Range(0.0, 0.5)) = 0.055
        _AerialHazeScale("Aerial Haze Multiplier", Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 200
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Global uniforms MUST stay outside UnityPerMaterial for SRP Batcher safety
            float4 _EmoAerialHazeColor;  // rgb = #B4CEF0 default, a = strength 0..1
            float4 _EmoAerialHazeParams; // x = start dist (65), y = end dist (340), z = height falloff (0.015), w = 0

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Cutoff;
                half4 _ShadowTint;
                half4 _MidColor;
                half4 _SunTipColor;
                half _ShadowSmoothMin;
                half _ShadowSmoothMax;
                half _VertexAOStrength;
                half _HeightGradStrength;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _LeafFlutter;
                half _AerialHazeScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 vColor : TEXCOORD3;
                float fogCoord : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 ApplyCanopyWindWS(float3 posWS, float3 posOS, float windWeight)
            {
                float w = saturate(windWeight);
                // Low-frequency canopy sway aligned with meadow wind wave phase
                float phaseLow = _Time.y * _WindSpeed + posWS.x * _WindScale + posWS.z * _WindScale * 0.7;
                float swayLow = sin(phaseLow) * 0.65
                              + sin(_Time.y * (_WindSpeed * 0.45) + (posWS.x - posWS.z) * (_WindScale * 0.35)) * 0.35;

                // High-frequency outer leaf-card flutter
                float phaseHigh = _Time.y * (_WindSpeed * 2.65)
                                + dot(posOS, float3(3.7, 5.1, 4.3))
                                + (posWS.x + posWS.z) * 0.85;
                float flutter = sin(phaseHigh) * _LeafFlutter;

                posWS.x += (swayLow * _WindStrength + flutter) * w;
                posWS.y += cos(phaseHigh * 0.85) * (_LeafFlutter * 0.45) * w;
                posWS.z += (swayLow * _WindStrength * 0.55 + flutter * 0.75) * w;
                return posWS;
            }

            half3 ApplyAerialHaze(half3 color, float3 posWS)
            {
                half hazeStrength = saturate((half)_EmoAerialHazeColor.a * _AerialHazeScale);
                if (hazeStrength <= 0.0001h)
                    return color;

                float3 camPos = GetCameraPositionWS();
                float dist = distance(camPos, posWS);
                float startDist = _EmoAerialHazeParams.x;
                float endDist = max(startDist + 1.0, _EmoAerialHazeParams.y);
                float distFactor = smoothstep(startDist, endDist, dist);
                distFactor = pow(max(0.0001, distFactor), 0.85);

                float heightFalloff = max(0.0, _EmoAerialHazeParams.z);
                float relHeight = max(0.0, posWS.y - camPos.y);
                float heightFactor = lerp(1.0, exp(-relHeight * heightFalloff), 0.35);

                half blend = saturate((half)(distFactor * heightFactor) * hazeStrength);
                return lerp(color, (half3)_EmoAerialHazeColor.rgb, blend);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                // Clean fallback when vertex color defaults to white (1,1,1,1)
                float4 vCol = IN.color;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCanopyWindWS(posWS, IN.positionOS.xyz, vCol.g);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                // Preserve baked spherical/conical custom normals without flipping backfaces
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.vColor = (half4)saturate(vCol);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float3 nRaw = IN.normalWS;
                half3 N = (dot(nRaw, nRaw) > 0.0001) ? (half3)normalize(nRaw) : half3(0.0h, 1.0h, 0.0h);
                half3 L = (half3)normalize(mainLight.direction);
                half3 V = (half3)normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Wrapped Ghibli painterly lighting (smoothstep 0.26..0.72)
                half ndl = dot(N, L) * 0.5h + 0.5h;
                half heightBias = (IN.vColor.b - 0.5h) * _HeightGradStrength;
                half shadowAtten = lerp(0.38h, 1.0h, (half)mainLight.shadowAttenuation);
                half lightTerm = saturate((ndl + heightBias) * shadowAtten);

                half minRamp = min(_ShadowSmoothMin, _ShadowSmoothMax - 0.02h);
                half maxRamp = max(_ShadowSmoothMax, minRamp + 0.02h);
                half litBand = smoothstep(minRamp, maxRamp, lightTerm);

                // 3-stop painterly canopy palette: Cool Teal Shadow -> Lush Mid -> Warm Chartreuse Sunlit Tip
                half3 shadowToMid = lerp(_ShadowTint.rgb, _MidColor.rgb, smoothstep(0.0h, 0.58h, litBand));
                half3 canopyRamp = lerp(shadowToMid, _SunTipColor.rgb, smoothstep(0.46h, 1.0h, litBand));

                // Preserve hand-painted leaf detail from _BaseMap without muddying cool teal shadows
                half texLuma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half texVal = lerp(0.76h, 1.10h, saturate(texLuma));
                half3 texDetail = lerp(half3(texVal, texVal, texVal), tex.rgb * 1.12h, 0.35h);

                // Vertex R AO (inner cavity blends gently toward cool teal shadow instead of dead black)
                half ao = lerp(1.0h, saturate(IN.vColor.r), _VertexAOStrength);
                half3 color = canopyRamp * texDetail;
                color = lerp(_ShadowTint.rgb * 0.76h, color, ao);

                // Subtle directional sun mood integration + soft sky bounce
                half3 sunCol = clamp((half3)mainLight.color, half3(0.48h, 0.48h, 0.52h), half3(1.14h, 1.10h, 1.04h));
                half3 sunTint = lerp(half3(0.88h, 0.93h, 0.99h), sunCol, 0.45h + 0.55h * litBand);
                color *= sunTint;
                color += color * (SampleSH(N) * 0.18h);

                // Backlit subsurface scattering & painterly sunlit silhouette rim
                half backDot = saturate(dot(V, -L));
                half oneMinusNdv = saturate(1.0h - saturate(abs(dot(N, V))));
                half rimFresnel = pow(max(0.0001h, oneMinusNdv), _RimPower);
                half backGlow = pow(max(0.0001h, backDot), 3.0h);
                half sss = (backGlow * 0.72h + rimFresnel * 0.42h * saturate(ndl))
                         * _RimStrength * ao * (0.35h + 0.65h * (half)mainLight.shadowAttenuation);
                color += _RimColor.rgb * sunCol * sss;

                // Layer Unity fog + pastel periwinkle aerial perspective haze
                color = MixFog(color, IN.fogCoord);
                color = ApplyAerialHaze(color, IN.positionWS);
                return half4(color, 1.0h);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float3 _LightDirection;

            // Identical UnityPerMaterial CBUFFER for SRP Batcher compatibility
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Cutoff;
                half4 _ShadowTint;
                half4 _MidColor;
                half4 _SunTipColor;
                half _ShadowSmoothMin;
                half _ShadowSmoothMax;
                half _VertexAOStrength;
                half _HeightGradStrength;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _LeafFlutter;
                half _AerialHazeScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 ApplyCanopyWindWS(float3 posWS, float3 posOS, float windWeight)
            {
                float w = saturate(windWeight);
                float phaseLow = _Time.y * _WindSpeed + posWS.x * _WindScale + posWS.z * _WindScale * 0.7;
                float swayLow = sin(phaseLow) * 0.65
                              + sin(_Time.y * (_WindSpeed * 0.45) + (posWS.x - posWS.z) * (_WindScale * 0.35)) * 0.35;

                float phaseHigh = _Time.y * (_WindSpeed * 2.65)
                                + dot(posOS, float3(3.7, 5.1, 4.3))
                                + (posWS.x + posWS.z) * 0.85;
                float flutter = sin(phaseHigh) * _LeafFlutter;

                posWS.x += (swayLow * _WindStrength + flutter) * w;
                posWS.y += cos(phaseHigh * 0.85) * (_LeafFlutter * 0.45) * w;
                posWS.z += (swayLow * _WindStrength * 0.55 + flutter * 0.75) * w;
                return posWS;
            }

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCanopyWindWS(posWS, IN.positionOS.xyz, IN.color.g);

                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                OUT.positionCS = positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
