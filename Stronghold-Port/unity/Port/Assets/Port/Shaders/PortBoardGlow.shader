// unity/Port/Assets/Port/Shaders/PortBoardGlow.shader
//
// 场边的青色光带，对 render/board3d/materials.js `glowMaterial`：MeshBasicMaterial（虚线贴图 × 颜色、additive、
// 不写深度、polygonOffset −3）。贴图是 JS `dashTexture` 的离线替身（128×8：竖直 alpha 渐变 0→1→0，
// 每 32px 一条 26px 宽的横杠）。颜色直接输出（客户端在 gamma 空间画）。
Shader "Port/BoardGlow"
{
    Properties
    {
        _MainTex ("Dash", 2D) = "white" {}
        _Color ("Tint", Color) = (0.224, 0.839, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]
            Offset -3, -3

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color;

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
                return fixed4(t.rgb * _Color.rgb, t.a * _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
