// unity/Port/Assets/Port/Shaders/PortBoardLitFade.shader
//
// 装置盒子死亡时的淡出材质（`units.js DeviceView` 的 `box.update(..., { alpha: k })`）。
// `Port/BoardLit` 是不透明通道（Queue Geometry、ZWrite On、没有混合），没法按 k 淡出；
// 这里只保留「主题图集 × 顶点色 × `_Color`」一条路，混合改成 SrcAlpha OneMinusSrcAlpha。
// 只在 0.45 秒的收缩窗口里替换上去：盒子同时缩到 0.6×，光照差异在这个时长里看不出来。
Shader "Port/BoardLitFade"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color;
            float _Cull;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
