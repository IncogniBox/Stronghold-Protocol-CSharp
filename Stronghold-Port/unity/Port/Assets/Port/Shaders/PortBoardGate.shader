// unity/Port/Assets/Port/Shaders/PortBoardGate.shader
//
// 起点 / 终点盒的材质，逐行对 render/board3d/materials.js `gateMaterial`（客户端 Torappu/Particles/Additive 与
// /AlphaBlend）：颜色 = 2 · 顶点色(白) · `_TintColor` · 贴图，alpha 夹到 [0,1]；Additive 写 `vec4(c·a, 1)` 并
// SrcAlpha One 混合（在 three 里等价于 One One），AlphaBlend 写 `vec4(c, a)` 并 SrcAlpha OneMinusSrcAlpha。
// 目标点被漏怪时的闪光（`uFlash`）照 JS 混进颜色，本工程暂不驱动（恒 0）。
// 贴图是非 sRGB 的 `[opt]merged_textures`（客户端在 gamma 空间画），所以颜色直接输出、不做色彩空间转换。
Shader "Port/BoardGate"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Alpha ("Alpha", Float) = 1
        _Flash ("Flash", Vector) = (0,0,0,0)
        _Additive ("Additive", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Tint;
            float4 _Flash;
            float _Alpha;
            float _Additive;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                float3 c = 2.0 * _Tint.rgb * t.rgb;
                float a = saturate(2.0 * _Alpha * t.a);
                // 漏怪的闪光：`uFlash · max(r,g,b) · 1.6`（按 |flash| 混合）
                float fl = saturate(length(_Flash.xyz));
                c = lerp(c, _Flash.xyz * max(max(t.r, t.g), t.b) * 1.6, fl);
                if (_Additive > 0.5) return fixed4(c * a, 1.0);
                return fixed4(c, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
