// unity/Port/Assets/Port/Shaders/PortBoardTrap.shader
//
// 官方装置材质（Torappu/Scene/Trap/Shadow），逐行对 render/board3d/materials.js `trapMaterial`：
//   albedo × (_Ambient + _Diffuse · N·L)，全部在**显示值**里算（客户端是 gamma 空间），最后乘聚光蒙版。
// 用于射击台 `trap_1106_achplat`（`mesh/trap_110/materials.json` 的 MT_trap_1106_achplat：_Ambient 0.895、
// _Diffuse 0.197）；箱子 / 炮台没有本地模型，走棋盘 lit 材质的盒投影，不经过这个着色器。
// 片元法线按 VFACE 翻到正面（JS 的 `gl_FrontFacing ? vN : -vN`）。
Shader "Port/BoardTrap"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Ambient ("Ambient", Float) = 0.9
        _Diffuse ("Diffuse", Float) = 0.2
        // 棋盘系的主光方向（LIGHTING.key.dir = [-5.2,-3.4,10] → Unity 的 (x, 高, 行)）
        _LightDir ("Light Dir", Vector) = (-5.2, 10, -3.4, 0)
        _Focus ("Focus", Vector) = (-50, -50, 70, 70)
        _FocusDim ("Focus Dim", Float) = 1
        _FocusSoft ("Focus Soft", Float) = 2.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _LightDir;
            float4 _Focus;
            float _Ambient;
            float _Diffuse;
            float _FocusDim;
            float _FocusSoft;
            float _Cull;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                float3 a = tex2D(_MainTex, i.uv).rgb;
                float3 n = normalize(i.normal) * sign(facing);
                float3 lit = a * (_Ambient + _Diffuse * saturate(dot(n, normalize(_LightDir.xyz))));
                // 聚光蒙版（materials.js 的 focusMask，用的是棋盘坐标 = Unity 的 xz）
                float2 q = i.world.xz;
                float2 d = max(float2(0.0, 0.0), max(_Focus.xy - q, q - _Focus.zw));
                float focus = lerp(_FocusDim, 1.0, 1.0 - smoothstep(0.0, max(_FocusSoft, 1e-4), length(d)));
                return fixed4(saturate(lit) * focus, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
