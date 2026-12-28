Shader "EmoReg/StylizedFoliageURP"
{
    Properties
    {
        // Preserved original properties (100% backwards compatible with existing materials)
        _BaseMap("Base Map (RGBA)", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(0.05, 0.95)) = 0.45
        _RootColor("Root / Base Tint", Color) = (0.38, 0.68, 0.46, 1)
        _TipColor("Tip / Sunlit Tint", Color) = (0.78, 0.96, 0.66, 1)
        _GradHeight("Gradient Height", Float) = 1.2
        _ShadowTint("Stylized Shadow Tint", Color) = (0.40, 0.62, 0.68, 1)
        _UpNormalBlend("Upward Normal Blend", Range(0, 1)) = 0.65
        _RimColor("Backlit / Translucency Color", Color) = (0.95, 1.0, 0.72, 1)
        _RimStrength("Translucency Strength", Range(0, 1.5)) = 0.35
        _WindStrength("Wind Strength", Range(0, 1)) = 0.14
        _WindSpeed("Wind Speed", Range(0, 5)) = 1.8
        _WindScale("Wind Wave Scale", Range(0.02, 1.0)) = 0.12
        _WindHeight("Wind Mask Height", Float) = 1.0

        // Upgraded interactive meadow, shockwave & aerial perspective controls
        _PlayerBendStrength("Player Parting Strength", Range(0, 2.5)) = 0.95
        _PulseBendStrength("Magic Pulse Wave Strength", Range(0, 2.5)) = 0.88
        _PulseGlowColor("Magic Pulse Crest Shimmer", Color) = (0.42, 0.98, 0.92, 1)
        _GustTintColor("Wind Gust Highlight Tint", Color) = (0.94, 1.02, 0.60, 1)
        _GustTintStrength("Wind Gust Band Strength", Range(0, 1.0)) = 0.24
        _VertexAOStrength("Vertex AO Strength (R)", Range(0, 1.0)) = 0.55
        _AerialHazeScale("Aerial Haze Multiplier", Range(0, 2.0)) = 1.0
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

            // Global interaction & atmosphere uniforms MUST stay outside UnityPerMaterial
            float4 _EmoPlayerPos;        // xyz = feet WS, w = radius (default 1.55)
            float4 _EmoPlayerVel;        // xyz = horizontal vel WS, w = normalized speed 0..1
            float4 _EmoPulse0;           // xyz = origin WS, w = current radius
            float4 _EmoPulse1;           // xyz = origin WS, w = current radius
            float4 _EmoPulseParams;      // x = ring width (2.8), y = pulse0 intensity, z = pulse1 intensity, w = glow tint strength
            float4 _EmoAerialHazeColor;  // rgb = #B4CEF0 default, a = strength 0..1
            float4 _EmoAerialHazeParams; // x = start dist (65), y = end dist (340), z = height falloff (0.015), w = 0
            float4 _EmoWakePoints[12];   // xyz = wake sample WS, w = decaying strength 0..1
            float4 _EmoWakeParams;       // x = active count (0..12), y = radius, z = bendScale, w = reserved

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Cutoff;
                half4 _RootColor;
                half4 _TipColor;
                float _GradHeight;
                half4 _ShadowTint;
                half _UpNormalBlend;
                half4 _RimColor;
                half _RimStrength;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _WindHeight;
                float _PlayerBendStrength;
                float _PulseBendStrength;
                half4 _PulseGlowColor;
                half4 _GustTintColor;
                half _GustTintStrength;
                half _VertexAOStrength;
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
                float4 extraData : TEXCOORD3; // x = gradFactor, y = gustWave, z = pulseGlow, w = vertexAO
                float fogCoord : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float2 ComputePlayerFallbackDir()
            {
                float2 velXZ = _EmoPlayerVel.xz;
                float velLen = length(velXZ);
                if (velLen > 0.05)
                {
                    float2 velDir = velXZ / velLen;
                    float2 lateralDir = float2(-velDir.y, velDir.x);
                    return normalize(velDir * 0.55 + lateralDir * 0.835);
                }
                return float2(1.0, 0.0);
            }

            float2 ComputeSafePushDir(float2 horiz, float dist, float2 fallbackDir)
            {
                float2 radialDir = (dist > 1e-4) ? (horiz / dist) : fallbackDir;
                float disambigT = smoothstep(0.0, 0.08, dist);
                float2 perpFallback = float2(-fallbackDir.y, fallbackDir.x);
                float antiBias = 1.0 - saturate(dot(radialDir, fallbackDir) * 0.5 + 0.5);
                float midWeight = 4.0 * disambigT * (1.0 - disambigT);
                float2 blended = fallbackDir * (1.0 - disambigT)
                               + radialDir * disambigT
                               + perpFallback * (antiBias * midWeight * 0.35);
                float lenSq = dot(blended, blended);
                return (lenSq > 1e-6) ? (blended * rsqrt(lenSq)) : fallbackDir;
            }

            float3 ApplyInstancePivotRigidBend(float3 posWS, float3 pivotWS, float2 bendXZ, float bendMask)
            {
                float3 relPos = posWS - pivotWS;
                float origLen = length(relPos);
                float rawAngle = length(bendXZ);
                if (origLen <= 1e-5 || rawAngle <= 1e-5 || bendMask <= 1e-5)
                    return posWS;

                // Cap rigid rotation at <= 1.08 rad (~62 deg) so petals stay intact and never pancake
                float angle = min(rawAngle, 1.08) * saturate(bendMask);
                float2 pushDirXZ = bendXZ / rawAngle;
                float3 pushDir = float3(pushDirXZ.x, 0.0, pushDirXZ.y);
                float3 axisRaw = cross(float3(0.0, 1.0, 0.0), pushDir);
                float axisLenSq = dot(axisRaw, axisRaw);
                if (axisLenSq <= 1e-6)
                    return posWS;
                float3 axis = axisRaw * rsqrt(axisLenSq);

                float s, c;
                sincos(angle, s, c);

                float3 rotRel = relPos * c
                              + cross(axis, relPos) * s
                              + axis * (dot(axis, relPos) * (1.0 - c));

                // Guard non-uniform scale / numerical drift by preserving exact original length(relPos)
                float rotLen = length(rotRel);
                if (rotLen > 1e-5)
                    rotRel *= (origLen / rotLen);

                return pivotWS + rotRel;
            }

            void EvaluateWakeTrailBend(float3 pivotWS, float2 fallbackDir, inout float2 netBendXZ)
            {
                int wakeCount = (int)clamp(_EmoWakeParams.x + 0.5, 0.0, 12.0);
                float wakeRadius = max(0.001, _EmoWakeParams.y);
                float wakeBendScale = _EmoWakeParams.z;
                if (wakeCount <= 0 || wakeBendScale <= 0.001)
                    return;

                for (int wi = 0; wi < 12; wi++)
                {
                    if (wi >= wakeCount)
                        break;

                    float4 wp = _EmoWakePoints[wi];
                    float wStrength = saturate(wp.w);
                    if (wStrength <= 0.001)
                        continue;

                    float3 toWake = pivotWS - wp.xyz;
                    float wVertMask = 1.0 - smoothstep(1.8, 4.8, abs(toWake.y));
                    if (wVertMask <= 0.001)
                        continue;

                    float2 wHoriz = toWake.xz;
                    float wDist = length(wHoriz);
                    if (wDist < wakeRadius)
                    {
                        float wt = saturate(1.0 - wDist / wakeRadius);
                        float wFalloff = wt * wt * (3.0 - 2.0 * wt) * wStrength * wVertMask;
                        float2 wPushDir = ComputeSafePushDir(wHoriz, wDist, fallbackDir);
                        netBendXZ += wPushDir * (wFalloff * wakeBendScale * _PlayerBendStrength * 0.82);
                    }
                }
            }

            void EvaluatePulseRingBend(float3 pivotWS, float4 pulse, float intensity, float ringWidth, float2 fallbackDir,
                                       inout float2 netBendXZ, inout float glowAccum)
            {
                if (intensity <= 0.001 || pulse.w <= 0.001)
                    return;

                float3 delta = pivotWS - pulse.xyz;
                float verticalMask = 1.0 - smoothstep(4.0, 10.0, abs(delta.y));
                float dist = length(delta.xz);
                float halfWidth = max(0.35, ringWidth * 0.5);
                float ringDist = abs(dist - pulse.w);

                if (ringDist < halfWidth && verticalMask > 0.001)
                {
                    float norm = 1.0 - saturate(ringDist / halfWidth);
                    float crest = norm * norm * (3.0 - 2.0 * norm) * intensity * verticalMask;
                    float2 outwardDir = ComputeSafePushDir(delta.xz, dist, fallbackDir);

                    float bendAngle = crest * _PulseBendStrength * 0.85;
                    netBendXZ += outwardDir * bendAngle;
                    glowAccum += crest * saturate(_EmoPulseParams.w);
                }
            }

            float3 ApplyFoliageDynamicsWS(float3 posWS, float3 pivotWS, float localY, float4 vColor, out float gustWave, out float pulseGlow)
            {
                // Works seamlessly on both Blender painted grass (G = 0..1) and legacy white-vertex-color meshes (G = 1)
                float heightMask = saturate(localY / max(0.05, _WindHeight));
                float rawMask = min(heightMask, saturate(vColor.g));
                float bendMask = rawMask * (0.35 + 0.65 * rawMask);

                // 1. Large-scale rolling wind gust bands (for sunlit albedo highlight) + cohesive pivot wind sway
                float gustPhase = _Time.y * (_WindSpeed * 0.52) + (posWS.x * 0.085 + posWS.z * 0.062);
                float gustBand = sin(gustPhase) * 0.5 + 0.5;
                float gustDetail = sin(_Time.y * (_WindSpeed * 0.31) + (posWS.x * 0.041 - posWS.z * 0.053)) * 0.5 + 0.5;
                gustWave = smoothstep(0.26, 0.86, gustBand * 0.68 + gustDetail * 0.32);

                float pivotGustPhase = _Time.y * (_WindSpeed * 0.52) + (pivotWS.x * 0.085 + pivotWS.z * 0.062);
                float pivotGustBand = sin(pivotGustPhase) * 0.5 + 0.5;
                float pivotGustDetail = sin(_Time.y * (_WindSpeed * 0.31) + (pivotWS.x * 0.041 - pivotWS.z * 0.053)) * 0.5 + 0.5;
                float pivotGustWave = smoothstep(0.26, 0.86, pivotGustBand * 0.68 + pivotGustDetail * 0.32);

                float wave = sin(_Time.y * _WindSpeed + pivotWS.x * _WindScale + pivotWS.z * _WindScale * 0.7);
                float windAngle = (wave * 0.60 + (pivotGustWave * 2.0 - 1.0) * 0.40) * _WindStrength * 1.45;
                float2 netBendXZ = float2(windAngle, windAngle * 0.55);

                // 2. Real-time GPU player parting around instance pivot (zero per-vertex petal tearing!)
                float2 fallbackDir = ComputePlayerFallbackDir();
                float playerRadius = _EmoPlayerPos.w;
                if (playerRadius > 0.001)
                {
                    float3 toPivot = pivotWS - _EmoPlayerPos.xyz;
                    float verticalMask = 1.0 - smoothstep(1.5, 4.2, abs(toPivot.y));
                    float2 horiz = toPivot.xz;
                    float dist = length(horiz);
                    if (dist < playerRadius && verticalMask > 0.001)
                    {
                        float t = saturate(1.0 - dist / max(0.001, playerRadius));
                        float falloff = t * t * (3.0 - 2.0 * t) * verticalMask;
                        float2 pushDir = ComputeSafePushDir(horiz, dist, fallbackDir);

                        float speedNorm = saturate(_EmoPlayerVel.w);
                        float2 velXZ = _EmoPlayerVel.xz;
                        float velLen = length(velXZ);
                        float2 velDir = (velLen > 0.05) ? (velXZ / velLen) : float2(0.0, 0.0);

                        float2 combinedDir = pushDir + velDir * (speedNorm * 0.45);
                        float combinedLenSq = dot(combinedDir, combinedDir);
                        combinedDir = (combinedLenSq > 1e-6) ? (combinedDir * rsqrt(combinedLenSq)) : pushDir;

                        float pushAngle = falloff * _PlayerBendStrength * (0.76 + 0.28 * speedNorm);
                        netBendXZ += combinedDir * pushAngle;
                    }
                }

                // 3. Decaying Petalwake / sprint wake trail bending (12-sample ring buffer)
                EvaluateWakeTrailBend(pivotWS, fallbackDir, netBendXZ);

                // 4. 360-degree magic shockwave ripples (up to 2 concurrent pulses)
                pulseGlow = 0.0;
                float ringWidth = max(0.5, _EmoPulseParams.x);
                EvaluatePulseRingBend(pivotWS, _EmoPulse0, _EmoPulseParams.y, ringWidth, fallbackDir, netBendXZ, pulseGlow);
                EvaluatePulseRingBend(pivotWS, _EmoPulse1, _EmoPulseParams.z, ringWidth, fallbackDir, netBendXZ, pulseGlow);
                pulseGlow = saturate(pulseGlow);

                return ApplyInstancePivotRigidBend(posWS, pivotWS, netBendXZ, bendMask);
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

                float3 pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float gustWave = 0.0;
                float pulseGlow = 0.0;
                posWS = ApplyFoliageDynamicsWS(posWS, pivotWS, IN.positionOS.y, IN.color, gustWave, pulseGlow);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);

                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                float3 blendedN = lerp(nWS, float3(0.0, 1.0, 0.0), _UpNormalBlend);
                OUT.normalWS = (dot(blendedN, blendedN) > 0.0001) ? normalize(blendedN) : float3(0.0, 1.0, 0.0);

                float gradFactor = saturate(IN.positionOS.y / max(0.05, _GradHeight));
                float ao = saturate(IN.color.r);
                OUT.extraData = float4(gradFactor, gustWave, pulseGlow, ao);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half gradFactor = (half)IN.extraData.x;
                half gustWave = (half)IN.extraData.y;
                half pulseGlow = (half)IN.extraData.z;
                half vertexAO = lerp(1.0h, (half)IN.extraData.w, _VertexAOStrength);

                half3 tint = lerp(_RootColor.rgb, _TipColor.rgb, gradFactor);
                // Rolling wind gust albedo highlight band along upper grass tips
                half gustHighlight = gustWave * _GustTintStrength * (0.25h + 0.75h * gradFactor);
                tint = lerp(tint, tint * _GustTintColor.rgb, saturate(gustHighlight));
                half3 albedo = tex.rgb * tint * lerp(0.58h, 1.0h, vertexAO);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 N = (half3)normalize(IN.normalWS);
                half3 L = (half3)normalize(mainLight.direction);
                half3 V = (half3)normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Soft wrapped painterly shading (clamped to prevent neon highlight blowout)
                half ndl = dot(N, L) * 0.5h + 0.5h;
                half litBand = smoothstep(0.22h, 0.78h, ndl) * lerp(0.32h, 1.0h, (half)mainLight.shadowAttenuation);
                half3 sunCol = min((half3)mainLight.color, half3(1.12h, 1.10h, 1.06h));
                half3 shaded = lerp(_ShadowTint.rgb, sunCol, litBand);

                // Soft sky/ground ambient bounce
                half3 ambient = SampleSH(N) * 0.28h;

                // Subtle backlit subsurface translucency boosted gently on rolling wind gust crests
                half backDot = saturate(dot(V, -L));
                half gustTransBoost = 1.0h + gustWave * _GustTintStrength * 1.15h;
                half sss = pow(max(0.0001h, backDot), 3.5h) * _RimStrength * gustTransBoost
                         * (0.30h + 0.70h * gradFactor) * (0.35h + 0.65h * (half)mainLight.shadowAttenuation);
                half3 translucency = _RimColor.rgb * sunCol * sss;

                half3 color = albedo * (shaded + ambient) + albedo * translucency;

                // Luminous cyan-gold shimmer sweeping along magic shockwave crest
                if (pulseGlow > 0.001h)
                {
                    half3 dawnGold = half3(1.0h, 0.88h, 0.48h);
                    half3 crestTint = lerp(_PulseGlowColor.rgb, dawnGold, gradFactor * 0.38h);
                    half crestMask = pulseGlow * (0.35h + 0.65h * gradFactor);
                    color += crestTint * (crestMask * 0.95h);
                }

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

            // Global interaction uniforms kept outside UnityPerMaterial
            float4 _EmoPlayerPos;
            float4 _EmoPlayerVel;
            float4 _EmoPulse0;
            float4 _EmoPulse1;
            float4 _EmoPulseParams;
            float4 _EmoWakePoints[12];
            float4 _EmoWakeParams;

            // Identical UnityPerMaterial CBUFFER for SRP Batcher compatibility
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Cutoff;
                half4 _RootColor;
                half4 _TipColor;
                float _GradHeight;
                half4 _ShadowTint;
                half _UpNormalBlend;
                half4 _RimColor;
                half _RimStrength;
                float _WindStrength;
                float _WindSpeed;
                float _WindScale;
                float _WindHeight;
                float _PlayerBendStrength;
                float _PulseBendStrength;
                half4 _PulseGlowColor;
                half4 _GustTintColor;
                half _GustTintStrength;
                half _VertexAOStrength;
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

            float2 ComputePlayerFallbackDirShadow()
            {
                float2 velXZ = _EmoPlayerVel.xz;
                float velLen = length(velXZ);
                if (velLen > 0.05)
                {
                    float2 velDir = velXZ / velLen;
                    float2 lateralDir = float2(-velDir.y, velDir.x);
                    return normalize(velDir * 0.55 + lateralDir * 0.835);
                }
                return float2(1.0, 0.0);
            }

            float2 ComputeSafePushDirShadow(float2 horiz, float dist, float2 fallbackDir)
            {
                float2 radialDir = (dist > 1e-4) ? (horiz / dist) : fallbackDir;
                float disambigT = smoothstep(0.0, 0.08, dist);
                float2 perpFallback = float2(-fallbackDir.y, fallbackDir.x);
                float antiBias = 1.0 - saturate(dot(radialDir, fallbackDir) * 0.5 + 0.5);
                float midWeight = 4.0 * disambigT * (1.0 - disambigT);
                float2 blended = fallbackDir * (1.0 - disambigT)
                               + radialDir * disambigT
                               + perpFallback * (antiBias * midWeight * 0.35);
                float lenSq = dot(blended, blended);
                return (lenSq > 1e-6) ? (blended * rsqrt(lenSq)) : fallbackDir;
            }

            float3 ApplyInstancePivotRigidBendShadow(float3 posWS, float3 pivotWS, float2 bendXZ, float bendMask)
            {
                float3 relPos = posWS - pivotWS;
                float origLen = length(relPos);
                float rawAngle = length(bendXZ);
                if (origLen <= 1e-5 || rawAngle <= 1e-5 || bendMask <= 1e-5)
                    return posWS;

                float angle = min(rawAngle, 1.08) * saturate(bendMask);
                float2 pushDirXZ = bendXZ / rawAngle;
                float3 pushDir = float3(pushDirXZ.x, 0.0, pushDirXZ.y);
                float3 axisRaw = cross(float3(0.0, 1.0, 0.0), pushDir);
                float axisLenSq = dot(axisRaw, axisRaw);
                if (axisLenSq <= 1e-6)
                    return posWS;
                float3 axis = axisRaw * rsqrt(axisLenSq);

                float s, c;
                sincos(angle, s, c);

                float3 rotRel = relPos * c
                              + cross(axis, relPos) * s
                              + axis * (dot(axis, relPos) * (1.0 - c));

                float rotLen = length(rotRel);
                if (rotLen > 1e-5)
                    rotRel *= (origLen / rotLen);

                return pivotWS + rotRel;
            }

            void EvaluateWakeTrailBendShadow(float3 pivotWS, float2 fallbackDir, inout float2 netBendXZ)
            {
                int wakeCount = (int)clamp(_EmoWakeParams.x + 0.5, 0.0, 12.0);
                float wakeRadius = max(0.001, _EmoWakeParams.y);
                float wakeBendScale = _EmoWakeParams.z;
                if (wakeCount <= 0 || wakeBendScale <= 0.001)
                    return;

                for (int wi = 0; wi < 12; wi++)
                {
                    if (wi >= wakeCount)
                        break;

                    float4 wp = _EmoWakePoints[wi];
                    float wStrength = saturate(wp.w);
                    if (wStrength <= 0.001)
                        continue;

                    float3 toWake = pivotWS - wp.xyz;
                    float wVertMask = 1.0 - smoothstep(1.8, 4.8, abs(toWake.y));
                    if (wVertMask <= 0.001)
                        continue;

                    float2 wHoriz = toWake.xz;
                    float wDist = length(wHoriz);
                    if (wDist < wakeRadius)
                    {
                        float wt = saturate(1.0 - wDist / wakeRadius);
                        float wFalloff = wt * wt * (3.0 - 2.0 * wt) * wStrength * wVertMask;
                        float2 wPushDir = ComputeSafePushDirShadow(wHoriz, wDist, fallbackDir);
                        netBendXZ += wPushDir * (wFalloff * wakeBendScale * _PlayerBendStrength * 0.82);
                    }
                }
            }

            void EvaluatePulseRingShadow(float3 pivotWS, float4 pulse, float intensity, float ringWidth, float2 fallbackDir,
                                         inout float2 netBendXZ)
            {
                if (intensity <= 0.001 || pulse.w <= 0.001)
                    return;

                float3 delta = pivotWS - pulse.xyz;
                float verticalMask = 1.0 - smoothstep(4.0, 10.0, abs(delta.y));
                float dist = length(delta.xz);
                float halfWidth = max(0.35, ringWidth * 0.5);
                float ringDist = abs(dist - pulse.w);

                if (ringDist < halfWidth && verticalMask > 0.001)
                {
                    float norm = 1.0 - saturate(ringDist / halfWidth);
                    float crest = norm * norm * (3.0 - 2.0 * norm) * intensity * verticalMask;
                    float2 outwardDir = ComputeSafePushDirShadow(delta.xz, dist, fallbackDir);
                    float bendAngle = crest * _PulseBendStrength * 0.85;
                    netBendXZ += outwardDir * bendAngle;
                }
            }

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                // Keep ShadowCaster wind + player parting + wake trail + magic pulse strictly in sync with ForwardLit
                float heightMask = saturate(IN.positionOS.y / max(0.05, _WindHeight));
                float rawMask = min(heightMask, saturate(IN.color.g));
                float bendMask = rawMask * (0.35 + 0.65 * rawMask);

                float pivotGustPhase = _Time.y * (_WindSpeed * 0.52) + (pivotWS.x * 0.085 + pivotWS.z * 0.062);
                float pivotGustBand = sin(pivotGustPhase) * 0.5 + 0.5;
                float pivotGustDetail = sin(_Time.y * (_WindSpeed * 0.31) + (pivotWS.x * 0.041 - pivotWS.z * 0.053)) * 0.5 + 0.5;
                float pivotGustWave = smoothstep(0.26, 0.86, pivotGustBand * 0.68 + pivotGustDetail * 0.32);

                float wave = sin(_Time.y * _WindSpeed + pivotWS.x * _WindScale + pivotWS.z * _WindScale * 0.7);
                float windAngle = (wave * 0.60 + (pivotGustWave * 2.0 - 1.0) * 0.40) * _WindStrength * 1.45;
                float2 netBendXZ = float2(windAngle, windAngle * 0.55);

                float2 fallbackDir = ComputePlayerFallbackDirShadow();
                float playerRadius = _EmoPlayerPos.w;
                if (playerRadius > 0.001)
                {
                    float3 toPivot = pivotWS - _EmoPlayerPos.xyz;
                    float verticalMask = 1.0 - smoothstep(1.5, 4.2, abs(toPivot.y));
                    float2 horiz = toPivot.xz;
                    float dist = length(horiz);
                    if (dist < playerRadius && verticalMask > 0.001)
                    {
                        float t = saturate(1.0 - dist / max(0.001, playerRadius));
                        float falloff = t * t * (3.0 - 2.0 * t) * verticalMask;
                        float2 pushDir = ComputeSafePushDirShadow(horiz, dist, fallbackDir);

                        float speedNorm = saturate(_EmoPlayerVel.w);
                        float2 velXZ = _EmoPlayerVel.xz;
                        float velLen = length(velXZ);
                        float2 velDir = (velLen > 0.05) ? (velXZ / velLen) : float2(0.0, 0.0);

                        float2 combinedDir = pushDir + velDir * (speedNorm * 0.45);
                        float combinedLenSq = dot(combinedDir, combinedDir);
                        combinedDir = (combinedLenSq > 1e-6) ? (combinedDir * rsqrt(combinedLenSq)) : pushDir;

                        float pushAngle = falloff * _PlayerBendStrength * (0.76 + 0.28 * speedNorm);
                        netBendXZ += combinedDir * pushAngle;
                    }
                }

                EvaluateWakeTrailBendShadow(pivotWS, fallbackDir, netBendXZ);

                float ringWidth = max(0.5, _EmoPulseParams.x);
                EvaluatePulseRingShadow(pivotWS, _EmoPulse0, _EmoPulseParams.y, ringWidth, fallbackDir, netBendXZ);
                EvaluatePulseRingShadow(pivotWS, _EmoPulse1, _EmoPulseParams.z, ringWidth, fallbackDir, netBendXZ);

                posWS = ApplyInstancePivotRigidBendShadow(posWS, pivotWS, netBendXZ, bendMask);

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
