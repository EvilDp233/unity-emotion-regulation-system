Shader "UniEmoReg/ForestDayNight" {
Properties {
_Dusk("Dusk",Range(0,1))=0
_Night("Night",Range(0,1))=0
_DayFront("Day Front",2D)="grey"{}
_DuskFront("Dusk Front",2D)="grey"{}
_NightFront("Night Front",2D)="grey"{}
_DayBack("Day Back",2D)="grey"{}
_DuskBack("Dusk Back",2D)="grey"{}
_NightBack("Night Back",2D)="grey"{}
_DayLeft("Day Left",2D)="grey"{}
_DuskLeft("Dusk Left",2D)="grey"{}
_NightLeft("Night Left",2D)="grey"{}
_DayRight("Day Right",2D)="grey"{}
_DuskRight("Dusk Right",2D)="grey"{}
_NightRight("Night Right",2D)="grey"{}
_DayUp("Day Up",2D)="grey"{}
_DuskUp("Dusk Up",2D)="grey"{}
_NightUp("Night Up",2D)="grey"{}
_DayDown("Day Down",2D)="grey"{}
_DuskDown("Dusk Down",2D)="grey"{}
_NightDown("Night Down",2D)="grey"{}
}
SubShader {Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"} Cull Off ZWrite Off
CGINCLUDE
#include "UnityCG.cginc"
struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
float _Dusk,_Night;
v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
sampler2D _DayFront;
sampler2D _DuskFront;
sampler2D _NightFront;
half4 fragFront(v2f i):SV_Target {half3 day=tex2D(_DayFront,i.uv).rgb;half3 dusk=tex2D(_DuskFront,i.uv).rgb;half3 night=tex2D(_NightFront,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
sampler2D _DayBack;
sampler2D _DuskBack;
sampler2D _NightBack;
half4 fragBack(v2f i):SV_Target {half3 day=tex2D(_DayBack,i.uv).rgb;half3 dusk=tex2D(_DuskBack,i.uv).rgb;half3 night=tex2D(_NightBack,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
sampler2D _DayLeft;
sampler2D _DuskLeft;
sampler2D _NightLeft;
half4 fragLeft(v2f i):SV_Target {half3 day=tex2D(_DayLeft,i.uv).rgb;half3 dusk=tex2D(_DuskLeft,i.uv).rgb;half3 night=tex2D(_NightLeft,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
sampler2D _DayRight;
sampler2D _DuskRight;
sampler2D _NightRight;
half4 fragRight(v2f i):SV_Target {half3 day=tex2D(_DayRight,i.uv).rgb;half3 dusk=tex2D(_DuskRight,i.uv).rgb;half3 night=tex2D(_NightRight,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
sampler2D _DayUp;
sampler2D _DuskUp;
sampler2D _NightUp;
half4 fragUp(v2f i):SV_Target {half3 day=tex2D(_DayUp,i.uv).rgb;half3 dusk=tex2D(_DuskUp,i.uv).rgb;half3 night=tex2D(_NightUp,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
sampler2D _DayDown;
sampler2D _DuskDown;
sampler2D _NightDown;
half4 fragDown(v2f i):SV_Target {half3 day=tex2D(_DayDown,i.uv).rgb;half3 dusk=tex2D(_DuskDown,i.uv).rgb;half3 night=tex2D(_NightDown,i.uv).rgb;return half4(lerp(lerp(day,dusk,_Dusk),night,_Night),1);}
ENDCG
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragFront
ENDCG
}
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragBack
ENDCG
}
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragLeft
ENDCG
}
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragRight
ENDCG
}
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragUp
ENDCG
}
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment fragDown
ENDCG
}
}
Fallback Off
}
