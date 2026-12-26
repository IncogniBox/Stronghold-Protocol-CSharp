// unity/Port/Assets/Port/Shaders/PortBoardFade.shader
//
// 岛缘渐隐（board3d/scene.js 的 fadeMaterial）：棋盘下方一张径向蒙版，把岛外整个背景压进同一层雾色。
// 蒙版的 alpha 是「中心 0、边缘 ~0.95」，所以透明度直接取 alpha × `_Strength`；四边形的外圈再按半径削掉，
// 免得自己的方形边界留下硬直线。`_GlowTex` 是同一材质的发光图（`atlas.fadeE`），只在不透明区（`inside`）叠加。
// `_Center` / `_Half` 是世界坐标（Unity 的地面是 xz 平面）里蒙版白心的中心与半边长（格）。
Shader "Port/BoardFade"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _GlowTex ("Glow", 2D) = "black" {}
        _Color ("Fog", Color) = (0.047, 0.067, 0.078, 1)
        _Strength ("Strength", Float) = 0.94
        _Glow ("Glow", Float) = 0.7
        _Center ("Center", Vector) = (0, 0, 0, 0)
        _Half ("Half", Float) = 36
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Lighting Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _GlowTex;
            float4 _Color;
            float _Strength, _Glow, _Half;
            float4 _Center;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 raw = (i.world.xz - _Center.xy) / (2.0 * _Half) + 0.5;
                float inside = step(0.0, raw.x) * step(raw.x, 1.0) * step(0.0, raw.y) * step(raw.y, 1.0);
                float2 uv = clamp(raw, 0.0, 1.0);
                float a = tex2D(_MainTex, uv).a * _Strength;
                a *= 1.0 - smoothstep(0.94, 1.0, length(i.uv - 0.5) * 2.0);
                float3 c = _Color.rgb + tex2D(_GlowTex, uv).rgb * _Glow * inside;
                return fixed4(c, a);
            }
            ENDCG
        }
    }
}
