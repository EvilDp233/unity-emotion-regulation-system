Shader "UniEmoReg/QuietWater"
{
    Properties { _Shallow("Shallow water",Color)=(0.16,0.53,0.60,1) _Deep("Deep water",Color)=(0.035,0.24,0.36,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Shallow;
            float4 _Deep;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float fog:TEXCOORD1; };
            V Vert(A v)
            {
                V o;float3 w=TransformObjectToWorld(v.positionOS.xyz);
                w.y+=.025*sin(w.x*.6+_Time.y*.4)*cos(w.z*.45+_Time.y*.3);
                o.world=w;o.positionCS=TransformWorldToHClip(w);o.fog=ComputeFogFactor(o.positionCS.z);return o;
            }
            half4 Frag(V i):SV_Target
            {
                float ripple=.5+.5*sin(i.world.x*1.3+i.world.z*.7+sin(i.world.z*2)*.2+_Time.y*.5);
                float band=smoothstep(.94,1,ripple)*.15;
                float3 eye=normalize(GetCameraPositionWS()-i.world);
                float fresnel=pow(1-saturate(eye.y),3);
                half3 col=lerp(_Shallow.rgb,_Deep.rgb,fresnel*.7)+band*half3(.52,.65,.64);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
