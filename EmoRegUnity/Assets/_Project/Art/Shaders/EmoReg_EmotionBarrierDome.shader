Shader "EmoReg/EmotionBarrierDomeURP"
{
    Properties
    {
        _CoreColor("Core Translucent Cyan Tint", Color) = (0.14, 0.84, 0.96, 0.32)
        [HDR] _HexColor("Hex Lattice & Rim Glow (HDR)", Color) = (0.32, 0.98, 1.0, 1.0)
        _FresnelPower("Fresnel Rim Power", Range(0.5, 8.0)) = 2.6
        _HexScale("Hex Honeycomb Scale", Float) = 8.5
        _BreathPhase("Breath Cycle Phase (0..1)", Range(0.0, 1.0)) = 0.5
        _Opacity("Overall Opacity", Range(0.0, 1.5)) = 1.0
        _IntersectGlow("Ground Intersection Glow", Range(0.0, 4.0)) = 1.75
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "EmotionBarrierDome"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _HexColor;
                half _FresnelPower;
                float _HexScale;
                float _BreathPhase;
                half _Opacity;
                half _IntersectGlow;
            CBUFFER_END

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
                float3 positionOS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogCoord : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // Procedural 2D regular hexagonal honeycomb distance field (zero texture needed)
            // Returns: x = sharp edge wire, y = soft hex halo, z = per-cell hash 0..1
            float3 EvaluateHex2D(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                const float2 h = s * 0.5;

                // Positive floor-modulo works seamlessly across all quadrants
                float2 a = p - s * floor(p / s) - h;
                float2 b = (p - h) - s * floor((p - h) / s) - h;
                float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
                float2 cellId = floor((p - gv) * 2.0 + 0.5);

                float2 ag = abs(gv);
                float hexCenterDist = max(dot(ag, float2(0.5, 0.8660254)), ag.x);
                float edgeDist = saturate(0.5 - hexCenterDist);

                // Crisp glowing lattice wire + soft crystalline inner edge aura
                float sharpLine = 1.0 - smoothstep(0.014, 0.068, edgeDist);
                float softAura = 1.0 - smoothstep(0.0, 0.19, edgeDist);
                float cellHash = frac(sin(dot(cellId, float2(127.1, 311.7))) * 43758.5453);
                return float3(sharpLine, softAura, cellHash);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionOS = IN.positionOS.xyz;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 nRaw = IN.normalWS;
                half3 N = (dot(nRaw, nRaw) > 0.0001) ? (half3)normalize(nRaw) : half3(0.0h, 1.0h, 0.0h);
                half faceSign = IS_FRONT_VFACE(isFrontFace, 1.0h, -1.0h);
                N *= faceSign;

                half3 V = (half3)normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndv = saturate(dot(N, V));
                half oneMinusNdv = max(0.0001h, 1.0h - ndv);
                half fresnel = pow(oneMinusNdv, _FresnelPower);
                half rimTight = pow(oneMinusNdv, max(1.0h, _FresnelPower * 1.9h));

                // Spherical triplanar hexagonal lattice in normalized object space (zero polar pinching)
                float posLen = max(0.0001, length(IN.positionOS));
                float3 dir = IN.positionOS / posLen;
                float3 triW = pow(max(abs(dir), float3(0.0001, 0.0001, 0.0001)), 8.0);
                triW /= max(0.0001, triW.x + triW.y + triW.z);

                float scale = max(1.0, _HexScale);
                float3 hexX = EvaluateHex2D(dir.yz * scale);
                float3 hexY = EvaluateHex2D(dir.xz * scale);
                float3 hexZ = EvaluateHex2D(dir.xy * scale);

                half hexLine = (half)(hexX.x * triW.x + hexY.x * triW.y + hexZ.x * triW.z);
                half hexAura = (half)(hexX.y * triW.x + hexY.y * triW.y + hexZ.y * triW.z);
                float cellHash = hexX.z * triW.x + hexY.z * triW.y + hexZ.z * triW.z;

                // Upward-flowing breathing energy waves driven by _BreathPhase (0 = exhale, 1 = inhale)
                half breath01 = (half)saturate(_BreathPhase);
                float height01 = saturate(dir.y * 0.5 + 0.5);
                float bandCenter = frac(_Time.y * 0.22 + _BreathPhase * 0.35);
                float bandDist = abs(height01 - bandCenter);
                bandDist = min(bandDist, 1.0 - bandDist);
                half breathBand = smoothstep(0.24h, 0.0h, (half)bandDist);

                float secondaryCenter = frac(_Time.y * 0.14 + 0.5 + _BreathPhase * 0.20);
                float secDist = abs(height01 - secondaryCenter);
                secDist = min(secDist, 1.0 - secDist);
                half secondaryBand = smoothstep(0.18h, 0.0h, (half)secDist) * 0.45h;

                half cellShimmer = (half)(0.74 + 0.26 * sin(_Time.y * 2.1 + cellHash * 6.2831 + _BreathPhase * 3.14159));
                half breathIntensity = lerp(0.82h, 1.24h, breath01);

                // Soft ground / water depth intersection luminous ring via SampleSceneDepth
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float depthDiff = sceneEyeZ - surfaceEyeZ;
                half rawIntersect = saturate(1.0h - smoothstep(0.0h, 0.95h, (half)max(0.0, depthDiff)));
                half intersectMask = (depthDiff >= -0.08 && rawIntersect > 0.0001h)
                    ? pow(rawIntersect, 1.55h)
                    : 0.0h;
                half intersectGlow = intersectMask * _IntersectGlow;

                // Keep central view over hero clean & airy while amplifying hex lattice toward rim & breath wave
                half rimVisibility = saturate(0.24h + 0.76h * pow(oneMinusNdv, 1.25h) + breathBand * 0.48h + intersectMask * 0.85h);
                half faceWeight = IS_FRONT_VFACE(isFrontFace, 1.0h, 0.68h);

                half3 whiteCyan = half3(0.88h, 0.99h, 1.0h);
                half3 coreShell = _CoreColor.rgb * (0.45h + 0.55h * fresnel + 0.22h * breathBand);
                half3 hexContrib = _HexColor.rgb * (hexLine * 1.45h + hexAura * 0.34h) * rimVisibility * cellShimmer;
                half3 rimContrib = lerp(_HexColor.rgb, whiteCyan, 0.45h) * (fresnel * 1.35h + rimTight * 1.10h);
                half3 waveContrib = lerp(_HexColor.rgb, whiteCyan, 0.55h) * (breathBand * 0.65h + secondaryBand * 0.35h) * (0.35h + 0.65h * hexLine);
                half3 intersectContrib = lerp(_HexColor.rgb, whiteCyan, 0.62h) * intersectGlow * 1.35h;

                half3 finalCol = (coreShell + hexContrib + rimContrib + waveContrib + intersectContrib) * breathIntensity;

                half alphaCore = _CoreColor.a * (0.18h + 0.72h * fresnel);
                half alphaHex = (hexLine * 0.62h + hexAura * 0.16h) * rimVisibility;
                half alphaRim = fresnel * 0.58h + rimTight * 0.30h;
                half alphaBand = breathBand * 0.18h + intersectGlow * 0.48h;
                half alpha = saturate((alphaCore + alphaHex + alphaRim + alphaBand) * faceWeight * _Opacity);

                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}
