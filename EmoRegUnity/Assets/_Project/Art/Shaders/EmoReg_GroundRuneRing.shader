Shader "EmoReg/GroundRuneRingURP"
{
    Properties
    {
        [HDR] _Color("Primary Rune Glow (HDR)", Color) = (0.404, 0.973, 0.910, 1.0)
        [HDR] _AccentColor("Botanical Petal Accent (HDR)", Color) = (1.0, 0.855, 0.510, 1.0)
        _SpinSpeed("Rotation Speed", Float) = 0.30
        _BreathPhase("Breath Cycle Phase (0..1)", Range(0.0, 1.0)) = 0.5
        _Opacity("Opacity Multiplier", Range(0.0, 2.0)) = 1.0
        _BandMode("Projection Mode (0=Mandala Disc, 1=Upright Rune Collar)", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundRuneRing"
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
                half4 _AccentColor;
                float _SpinSpeed;
                float _BreathPhase;
                half _Opacity;
                half _BandMode;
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

            // Crisp-yet-soft glowing ring band helper
            half RingLine(float r, float radius, float halfWidth, float haloWidth)
            {
                half d = (half)abs(r - radius);
                half hw = (half)max(0.001, halfWidth);
                half hlw = (half)max(0.002, haloWidth);
                half core = 1.0h - smoothstep(hw * 0.35h, hw, d);
                half halo = (1.0h - smoothstep(0.0h, hlw, d)) * 0.42h;
                return saturate(core + halo);
            }

            // Distance to a 2D line segment (for clean botanical glyph strokes)
            float SegmentDist(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / max(0.0001, dot(ba, ba)));
                return length(pa - ba * h);
            }

            // Bold, peaceful botanical nature-rune sigil SDF in local cell space (-1..1, -1..1)
            float EvaluateBotanicalGlyphDist(float2 p, float variant)
            {
                // Variant 0: Sprout Leaf Sigil (stem + upward leaf pair + top seed)
                if (variant < 0.5)
                {
                    float d = SegmentDist(p, float2(0.0, -0.62), float2(0.0, 0.36));
                    d = min(d, SegmentDist(p, float2(0.0, -0.10), float2(-0.46, 0.32)));
                    d = min(d, SegmentDist(p, float2(0.0, -0.10), float2(0.46, 0.32)));
                    d = min(d, SegmentDist(p, float2(0.0, -0.42), float2(-0.32, -0.18)));
                    d = min(d, SegmentDist(p, float2(0.0, -0.42), float2(0.32, -0.18)));
                    d = min(d, length(p - float2(0.0, 0.62)) - 0.08);
                    return d;
                }
                // Variant 1: Crescent Blossom Chalice (upward arc + center vein + flanking dewdrops)
                if (variant < 1.5)
                {
                    float arcR = abs(length(p - float2(0.0, 0.22)) - 0.46);
                    float arcClip = (p.y < 0.24) ? arcR : length(float2(abs(p.x) - 0.46, p.y - 0.24));
                    float d = arcClip;
                    d = min(d, SegmentDist(p, float2(0.0, -0.62), float2(0.0, 0.48)));
                    d = min(d, length(float2(abs(p.x) - 0.34, p.y - 0.42)) - 0.06);
                    return d;
                }
                // Variant 2: Pointed Lotus Petal Sigil (botanical diamond + center rib + lower calyx)
                if (variant < 2.5)
                {
                    float d = SegmentDist(p, float2(0.0, 0.64), float2(-0.42, 0.04));
                    d = min(d, SegmentDist(p, float2(0.0, 0.64), float2(0.42, 0.04)));
                    d = min(d, SegmentDist(p, float2(-0.42, 0.04), float2(0.0, -0.58)));
                    d = min(d, SegmentDist(p, float2(0.42, 0.04), float2(0.0, -0.58)));
                    d = min(d, SegmentDist(p, float2(0.0, -0.36), float2(0.0, 0.38)));
                    return d;
                }
                // Variant 3: Flowing Wind-Vine Sigil (graceful S-stem + alternating leaf spurs + pearl)
                {
                    float d = SegmentDist(p, float2(-0.18, -0.60), float2(0.18, 0.02));
                    d = min(d, SegmentDist(p, float2(0.18, 0.02), float2(-0.14, 0.56)));
                    d = min(d, SegmentDist(p, float2(0.06, -0.22), float2(0.48, -0.06)));
                    d = min(d, SegmentDist(p, float2(-0.02, 0.24), float2(-0.46, 0.40)));
                    d = min(d, length(p - float2(0.28, 0.52)) - 0.07);
                    return d;
                }
            }

            half4 EvaluateUprightRuneCollar(Varyings IN)
            {
                float breath01 = saturate(_BreathPhase);
                float t = _Time.y * _SpinSpeed;

                // Seamless 360-degree scrolling around cylindrical UV.x (16 evenly spaced 4-variant botanical sigils)
                float scrollU = frac(IN.uv.x - t * 0.14);
                float glyphCount = 16.0;
                float cellPos = scrollU * glyphCount;
                float cellIndex = floor(cellPos);
                float variant = cellIndex - 4.0 * floor(cellIndex / 4.0);

                float2 localP = float2(frac(cellPos) * 2.0 - 1.0, (IN.uv.y - 0.5) * 2.0);
                // Slight breathing vertical lift
                localP.y -= (breath01 - 0.5) * 0.08;

                // Soft vertical fade at top & bottom of collar
                half vFade = smoothstep(0.0h, 0.16h, (half)IN.uv.y) * (1.0h - smoothstep(0.84h, 1.0h, (half)IN.uv.y));

                float glyphD = max(0.0, EvaluateBotanicalGlyphDist(localP, variant));
                half glyphCore = 1.0h - smoothstep(0.06h, 0.155h, (half)glyphD);
                half glyphHalo = (1.0h - smoothstep(0.0h, 0.42h, (half)glyphD)) * 0.55h;

                // Delicate flowing vine wave border along lower collar
                float vineWave = -0.68 + 0.09 * sin(IN.uv.x * 6.2831853 * 7.0 + t * 2.2);
                half vineLine = RingLine(localP.y, vineWave, 0.055, 0.18) * 0.72h;

                // Subtle shimmering pulse sweeping sequentially around glyphs
                half shimmer = (half)(0.82 + 0.24 * sin(IN.uv.x * 6.2831853 * 3.0 - _Time.y * 2.6 + breath01 * 3.14159));
                half breathPulse = (half)(0.88 + 0.34 * breath01);

                half3 whiteCore = half3(0.94h, 1.0h, 0.99h);
                half3 glyphCol = lerp(_Color.rgb * 1.45h, whiteCore * 1.85h, glyphCore * 0.72h);
                half3 accentCol = _AccentColor.rgb * 1.40h;

                half primaryMask = saturate(glyphCore * 1.25h + glyphHalo);
                half3 finalCol = (glyphCol * primaryMask + accentCol * vineLine) * breathPulse * shimmer * IN.vColor.rgb;
                half alpha = saturate((primaryMask * 0.96h + vineLine * 0.58h) * vFade * _Opacity * IN.vColor.a);

                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, alpha);
            }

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

                if (_BandMode > 0.5h)
                    return EvaluateUprightRuneCollar(IN);

                float2 centered = IN.uv * 2.0 - 1.0;
                float r = length(centered);
                // Clean outer disc fade so disc edges are completely invisible
                half discMask = 1.0h - smoothstep(0.90h, 0.99h, (half)r);
                if (discMask <= 0.001h)
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);

                float baseAngle = atan2(centered.y, centered.x);
                float t = _Time.y * _SpinSpeed;
                float breath01 = saturate(_BreathPhase);
                float breathExpand = (breath01 - 0.5) * 0.045;

                // 1. Soft breathing luminous sanctuary ground wash
                half centerWash = (half)(exp(-r * r * 3.6) * (0.28 + 0.16 * breath01));

                // 2. Bold concentric peaceful mandala rings (crisp in bright daylight meadow)
                half outerRing = RingLine(r, 0.84 + breathExpand * 0.45, 0.022, 0.078);
                half outerSubRing = RingLine(r, 0.76 + breathExpand * 0.35, 0.011, 0.040) * 0.82h;
                half midRing = RingLine(r, 0.54 + breathExpand * 0.70, 0.016, 0.052) * 0.92h;
                half innerRing = RingLine(r, 0.31 + breathExpand, 0.020, 0.068);

                // 3. 8-fold stylized botanical lotus petal arcs (slow clockwise drift)
                float aPetal = baseAngle + t;
                float petalWave = max(0.0001, abs(sin(aPetal * 4.0)));
                float petalRadius = 0.33 + (0.42 + breathExpand * 0.6) * pow(petalWave, 0.72);
                half petalOutline = RingLine(r, petalRadius, 0.020, 0.062)
                                  * smoothstep(0.28h, 0.36h, (half)r)
                                  * (1.0h - smoothstep(0.75h, 0.85h, (half)r));

                // Offset 8-petal delicate botanical accent filigree
                float aPetalSub = baseAngle - t * 0.55 + 0.392699; // PI / 8
                float petalSubWave = max(0.0001, abs(sin(aPetalSub * 4.0)));
                float petalSubRadius = 0.35 + (0.30 + breathExpand * 0.4) * pow(petalSubWave, 0.85);
                half petalAccent = RingLine(r, petalSubRadius, 0.015, 0.046) * 0.92h;

                // 4. Inner luminous botanical glyph ring (12 symmetric nature sigils between r = 0.56..0.75)
                float aGlyph = baseAngle - t * 0.75;
                float sectorCount = 12.0;
                float sectorAngle = 6.2831853 / sectorCount;
                float wrappedA = aGlyph + 3.14159265;
                float sectorIndex = floor(wrappedA / sectorAngle);
                float variant = sectorIndex - 4.0 * floor(sectorIndex / 4.0);
                float localA = (wrappedA - (sectorIndex + 0.5) * sectorAngle) / (sectorAngle * 0.5);
                float localR = (r - 0.655) / 0.105;

                half glyphBandMask = smoothstep(0.54h, 0.58h, (half)r) * (1.0h - smoothstep(0.74h, 0.78h, (half)r));
                float gDist = max(0.0, EvaluateBotanicalGlyphDist(float2(localA, localR), variant));
                half glyphSig = (1.0h - smoothstep(0.07h, 0.20h, (half)gDist)) * glyphBandMask;
                half glyphHalo = (1.0h - smoothstep(0.0h, 0.42h, (half)gDist)) * 0.45h * glyphBandMask;

                // 5. Outer orbiting luminous dewdrop pearl nodes (12 dots at r = 0.885)
                float aNodes = baseAngle + t * 0.45;
                float nodeSector = floor((aNodes + 3.14159265) / sectorAngle);
                float nodeLocalA = ((aNodes + 3.14159265) - (nodeSector + 0.5) * sectorAngle) / (sectorAngle * 0.5);
                float nodeDist = length(float2(nodeLocalA * 0.55, (r - (0.885 + breathExpand * 0.35)) * 12.0));
                half nodeGlow = 1.0h - smoothstep(0.20h, 0.58h, (half)nodeDist);

                // Combine peaceful primary cyan-mint + warm dawn-gold botanical accents
                half breathPulse = (half)(0.88 + 0.34 * breath01);
                half primaryMask = saturate(outerRing + outerSubRing + midRing + innerRing + petalOutline + (glyphSig * 1.35h + glyphHalo) + centerWash);
                half accentMask = saturate(petalAccent + nodeGlow * 1.05h + innerRing * 0.42h);

                half3 whiteCore = half3(0.94h, 1.0h, 0.99h);
                half3 colPrimary = lerp(_Color.rgb * 1.45h, whiteCore * 1.85h, saturate(glyphSig * 0.72h + outerRing * 0.52h));
                half3 colAccent = _AccentColor.rgb * 1.50h;

                half3 finalCol = (colPrimary * primaryMask + colAccent * accentMask) * breathPulse * IN.vColor.rgb;
                half alpha = saturate((primaryMask * 0.94h + accentMask * 0.72h) * discMask * _Opacity * IN.vColor.a);

                finalCol = MixFog(finalCol, IN.fogCoord);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
}
