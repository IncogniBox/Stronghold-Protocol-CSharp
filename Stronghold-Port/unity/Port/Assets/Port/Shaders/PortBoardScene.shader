// unity/Port/Assets/Port/Shaders/PortBoardScene.shader
//
// 官方场景的材质（board3d/materials.js `sceneMaterial` 的非 PBS 分支）：棋盘换成 stage 自己的烘焙网格后，
// 每个「材质 × lightmap 页」一个绘制。逐项：
//   a = _Color × 主图（显示值，`_Color` 是 scene.json `colors._Color`）；
//   `_Cutoff` 以上才留（cutout）；
//   light = 环境项 + lightmap（`_LmScale` 按 range/编码换算；`_LmV1` 是旧版提取的读回近似）+ 主光 N·L × lightmap 的 A（烘焙阴影）；
//   自发光（只有 `_EMISSION` 关键字 + 自发光图时加）；
//   视野矩形外压向 `_FocusDim`（`_FocusSoft` 是过渡宽度，与 `Port/BoardLit` 同一套）。
// JS 在显示（gamma）空间里算，最后 `toLinear` + `<colorspace_fragment>` 转回来 — 本工程是 Gamma 色彩空间，
// 纹理读出来就是显示值、输出也不再转换，所以最终颜色等于 `clamp(lit, 0, 1)`。
// 场景网格在 JS 里 `castShadow = receiveShadow = false`（阴影全在 lightmap 里），这里同样不投不收。
Shader "Port/BoardScene"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        // scene.json `colors._Color`（显示值）
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Float) = 0
        _Lightmap ("Lightmap", 2D) = "white" {}
        _LmScale ("Lightmap Scale", Float) = 0
        _LmV1 ("Lightmap v1", Float) = 0
        _Ambient ("Ambient", Float) = 0.5
        // scene.json `light`（棋盘系方向，换到 Unity 的 (x, 高, 行)）
        _LightDir ("Light Dir", Vector) = (0.36, 0.82, 0.45, 0)
        _LightColor ("Light Color", Color) = (1, 0.931, 0.871, 1)
        _EmissionTex ("Emission", 2D) = "black" {}
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        // 世界坐标的视野矩形 (x0, z0, x1, z1)，与 `Port/BoardLit` 同一套
        _Focus ("Focus", Vector) = (-50, -50, 70, 70)
        _FocusDim ("Focus Dim", Float) = 1
        _FocusSoft ("Focus Soft", Float) = 2.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile __ SCENE_LM SCENE_EMIS
            #pragma multi_compile __ SCENE_LM_V1
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _Lightmap;
            sampler2D _EmissionTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _LightDir;
            float4 _LightColor;
            float4 _EmissionColor;
            float4 _Focus;
            float _Cutoff;
            float _LmScale;
            float _LmV1;
            float _Ambient;
            float _FocusDim;
            float _FocusSoft;
            float _Cull;
            float _SrcBlend;
            float _DstBlend;
            float _ZWrite;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 lm : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 normal : TEXCOORD3;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.lm = v.uv1;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                float4 a = float4(_Color.rgb * t.rgb, _Color.a * t.a);
                if (a.a < _Cutoff) discard;

                float3 light = float3(_Ambient, _Ambient, _Ambient);
                float shade = 1.0;
                #ifdef SCENE_LM
                    float4 lm = tex2D(_Lightmap, i.lm);
                    #ifdef SCENE_LM_V1
                        // 旧版提取：线性读法的近似读回（materials.js SCENE_LIGHT 的注释）
                        float mx = max(max(lm.r, lm.g), max(lm.b, 1e-4));
                        lm.rgb = mx * pow(lm.rgb / mx, 2.2);
                    #endif
                    light += lm.rgb * _LmScale;
                    shade = lm.a;
                #endif

                float3 N = normalize(i.normal);
                float ndl = saturate(dot(N, normalize(_LightDir.xyz)));
                float3 lit = a.rgb * (light + _LightColor.rgb * ndl * shade);
                #ifdef SCENE_EMIS
                    lit += tex2D(_EmissionTex, i.uv).rgb * _EmissionColor.rgb;
                #endif

                // 聚光压暗：视野矩形（xy 平面，Unity 里是 xz）外的片元压向 _FocusDim
                float2 fd = max(float2(0.0, 0.0), max(_Focus.xy - i.world.xz, i.world.xz - _Focus.zw));
                float fm = 1.0 - smoothstep(0.0, max(_FocusSoft, 1e-4), length(fd));
                lit *= lerp(_FocusDim, 1.0, fm);

                return fixed4(saturate(lit), a.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
