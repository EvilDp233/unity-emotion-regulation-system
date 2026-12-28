Shader "EmoReg/StylizedWaterURP"
{
    Properties
    {
        _ShallowColor("Shallow Shore Color", Color) = (0.20, 0.74, 0.76, 0.84)
        _DeepColor("Deep Water Color", Color) = (0.08, 0.30, 0.54, 0.96)
        _SkyReflectColor("Sky Reflection Tint", Color) = (0.74, 0.88, 0.99, 1.0)
        _FoamColor("Shore Foam Color", Color) = (0.95, 0.98, 1.0, 1.0)
        _CausticColor("Shallow Caustic Tint", Color) = (0.68, 0.96, 0.96, 1.0)
        _DepthMax("Depth Gradient Distance", Float) = 4.6
        _FoamDepth("Shore Foam Width", Float) = 0.62
        _WaveSpeed("Wave Speed", Float) = 0.45
        _WaveScale("Wave Scale", Float) = 0.16
        _SunSparkle("Sun Sparkle Strength", Range(0, 2)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyReflectColor;
                half4 _FoamColor;
                half4 _CausticColor;
                float _DepthMax;
                float _FoamDepth;
                float _WaveSpeed;
                float _WaveScale;
                half _SunSparkle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            // Hash-based smooth value noise (completely organic, zero periodic grid artifacts)
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Rotated 3-octave fBM to break up axis alignment
            float WaterFbm(float2 p)
            {
                static const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                float sum = 0.0;
                float amp = 0.52;
                sum += amp * ValueNoise(p);
                p = mul(rot, p) * 2.07 + float2(13.7, 7.1);
                amp *= 0.5;
                sum += amp * ValueNoise(p);
                p = mul(rot, p) * 2.03 + float2(5.3, 19.4);
                amp *= 0.5;
                sum += amp * ValueNoise(p);
                return sum;
            }

            float SampleRippleHeight(float2 xz, float t)
            {
                float2 uv1 = xz * _WaveScale + float2(t * 0.36, t * 0.22);
                float2 uv2 = xz * (_WaveScale * 1.48) + float2(-t * 0.28, t * 0.31) + float2(41.2, 17.8);
                return (WaterFbm(uv1) + WaterFbm(uv2)) * 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float swell = (ValueNoise(posWS.xz * 0.09 + float2(t * 0.3, t * 0.2)) - 0.5) * 0.06;
                posWS.y += swell;
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float depthDiff = max(0.0, sceneEyeZ - waterEyeZ);

                float depthFactor = saturate(depthDiff / max(0.2, _DepthMax));
                depthFactor = pow(depthFactor, 0.78);
                half4 waterCol = lerp(_ShallowColor, _DeepColor, (half)depthFactor);

                // Smooth organic fBM ripple normal via finite differences
                float t = _Time.y * _WaveSpeed;
                float2 xz = IN.positionWS.xz;
                float eps = 0.35;
                float hC = SampleRippleHeight(xz, t);
                float hX = SampleRippleHeight(xz + float2(eps, 0.0), t);
                float hZ = SampleRippleHeight(xz + float2(0.0, eps), t);
                float dX = (hX - hC) / eps;
                float dZ = (hZ - hC) / eps;

                half3 N = normalize(half3((half)(-dX * 0.55), 1.0h, (half)(-dZ * 0.55)));
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 3.0h);

                // Subtle painterly caustics visible only in shallow clear water
                float causticNoise = WaterFbm(xz * 0.42 + float2(t * 0.24, -t * 0.19));
                float causticLine = 1.0 - abs(causticNoise * 2.0 - 1.0);
                half causticMask = pow(saturate((half)causticLine), 6.0h) * (1.0h - (half)depthFactor) * 0.38h;

                // Stylized sky reflection + soft sun specular ribbon + crisp glint
                Light mainLight = GetMainLight();
                half3 L = normalize(mainLight.direction);
                half3 H = normalize(L + V);
                half specBroad = pow(saturate(dot(N, H)), 42.0h) * 0.22h * _SunSparkle;
                half specSharp = pow(saturate(dot(N, H)), 240.0h) * 1.15h * _SunSparkle;

                // Subtle sweeping wind shimmer bands (organic, non-grid)
                float shimmerN = WaterFbm(xz * float2(0.08, 0.22) + float2(t * 0.18, 0.0));
                half shimmerBand = smoothstep(0.60h, 0.78h, (half)shimmerN) * 0.07h;

                half3 col = lerp(waterCol.rgb, _SkyReflectColor.rgb, fresnel * 0.58h);
                col += _CausticColor.rgb * causticMask;
                col += mainLight.color * (specBroad + specSharp) + _SkyReflectColor.rgb * shimmerBand;

                // Organic stylized shoreline foam with gentle wave break-up
                float foamNoise = WaterFbm(xz * 0.55 + float2(t * 0.25, -t * 0.18));
                float edgeDist = depthDiff + (foamNoise - 0.5) * 0.34;
                half primaryFoam = 1.0h - smoothstep(0.04h, (half)(_FoamDepth * 0.65), (half)edgeDist);
                float rippleRing = sin(depthDiff * 7.5 - t * 2.2 + foamNoise * 3.5);
                half secondaryFoam = smoothstep(0.55h, 0.90h, (half)rippleRing)
                                   * (1.0h - smoothstep(0.15h, (half)(_FoamDepth * 1.45), (half)depthDiff)) * 0.45h;
                half foamMask = saturate(smoothstep(0.32h, 0.68h, primaryFoam) + secondaryFoam);

                col = lerp(col, _FoamColor.rgb, foamMask * 0.86h);

                half alpha = saturate(lerp(0.68h, 0.95h, (half)depthFactor) + foamMask * 0.28h);
                col = MixFog(col, IN.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
