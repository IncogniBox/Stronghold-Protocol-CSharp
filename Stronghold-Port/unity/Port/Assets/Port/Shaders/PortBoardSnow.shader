// unity/Port/Assets/Port/Shaders/PortBoardSnow.shader
//
// 主题飘雪（board3d/scene.js 的 `_buildSnow` / `_stepSnow`）：一层点精灵，每帧下落 + 轻微横向摆动，落到脚下就回到顶上。
// 这里把「下落 / 摆动」放进顶点着色器：`_TimeY` 是战斗秒，每个雪花的初速度与相位来自 uv2，
// 位置只在对象空间里算，再用视图空间里的 `uv`（0…1 的角点）扩成面向相机的四边形。
// 轴向照 JS 原样：世界是 z-up（x=列、y=行、z=高度），所以「下落」沿**行**轴、高度在 −14…−1（棋盘下面那层）。
Shader "Port/BoardSnow"
{
    Properties
    {
        _MainTex ("Soft", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 0.9)
        _Size ("Size", Float) = 0.16
        _TimeY ("Time (s)", Float) = 0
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
            float4 _Color;
            float _Size, _TimeY;

            struct appdata
            {
                float3 vertex : POSITION;   // 雪花的初位置 (x, 高度, 行)
                float2 uv : TEXCOORD0;      // 角点 0…1
                float2 uv2 : TEXCOORD1;     // (速度, 相位)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                // 沿行轴的“下落”：JS 里 y 递减、掉到 −12 以下就回到 +12
                float row = v.vertex.z - v.uv2.x * _TimeY;
                row = fmod(row + 12.0, 24.0) - 12.0;
                // 横向摆动：JS 每帧 x += sin(t·0.8 + phase) · dt · 0.35 的积分
                float sway = 0.35 / 0.8 * (cos(v.uv2.y) - cos(_TimeY * 0.8 + v.uv2.y));
                float3 local = float3(v.vertex.x + sway, v.vertex.y, row);
                // 顶点是局部坐标（JS 的雪花局部 ±16 / ±12，整层挂在 boardCenter 上），所以要走对象矩阵
                float4 vp = mul(UNITY_MATRIX_V, mul(unity_ObjectToWorld, float4(local, 1.0)));
                vp.xy += (v.uv - 0.5) * _Size;
                v2f o;
                o.pos = mul(UNITY_MATRIX_P, vp);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                return c;
            }
            ENDCG
        }
    }
}
