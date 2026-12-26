// unity/Port/Assets/Port/Shaders/PortBoardLit.shader
//
// 棋盘主题的 lit 材质，逐项对 render/board3d/materials.js：
//   boardMaterial     → 主图 `atlas.d`（或主题的木板整图）× 顶点色（烘焙 AO / tint）× 法线图 `atlas.n` ×
//                       粗糙度图 `atlas.r`（绿通道，roughness 0.78）+ 自发光 `atlas.e`（强度 0.25）
//   glassMaterial     → 在上面再补「镜头方向天空反射窗格」：世界坐标里每格的内方块改成云图反射、粗糙度压平
//   decalMaterial     → 设备贴片：`atlas.common` 做 alpha test（0.408），自发光 `atlas.commonE`（0.559），
//                       金属度 `atlas.commonM`（蓝通道，标准材质的 metalnessMap）
//   pipeMaterial      → 纯色 0xf0922b、roughness 0.42、metalness 0.35（无贴图）
//   addFocus          → 视野矩形外的片元压向 `_FocusDim`（`_FocusSoft` 是过渡宽度）、光滑面的 sheen
//   environmentMap    → 演播室环境（垂直渐变 + 头顶灯板）的解析反射：镜面 IBL 的环境高光
//   scene.js LIGHTING → 半球光（sky/ground × 0.6）+ 单向主光（颜色 × 主题 mood 的 keyIntensity）+ 线性雾
//
// 光照在**线性空间**里算再转回 gamma：本工程是 Gamma 色彩空间（ProjectSettings 的 m_ActiveColorSpace = 0），
// 而 three.js 在输出前一直是线性的。`_Lit = 0` 退化成 unlit（主题背景球 / 地面底图的 `unlitMaterial`）。
Shader "Port/BoardLit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        // 线性空间的增益（JS 的 material.color：木板主题的 woodTint 是 (10,8,6)）
        _Color ("Tint (linear)", Color) = (1,1,1,1)
        _NormalTex ("Normal", 2D) = "bump" {}
        _RoughTex ("Roughness (G)", 2D) = "white" {}
        _EmissionTex ("Emission", 2D) = "black" {}
        _MetalTex ("Metalness (B)", 2D) = "black" {}
        _CloudTex ("Cloud", 2D) = "gray" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(Off,0,On,1)] _Lit ("Lit", Float) = 1
        _UseNormal ("Use Normal", Float) = 0
        _UseRough ("Use Roughness", Float) = 0
        _UseEmission ("Use Emission", Float) = 0
        _UseMetal ("Use Metalness", Float) = 0
        _VertexColor ("Vertex Color", Float) = 0
        _Glass ("Glass Pane", Float) = 0
        _AlphaTest ("Alpha Test", Float) = 0
        _NormalScale ("Normal Scale", Float) = 1
        _Roughness ("Roughness", Float) = 0.78
        _Emissive ("Emissive", Float) = 0.25
        _Metalness ("Metalness", Float) = 0
        // 表面 → 光的方向（scene.js LIGHTING.key.dir = [-5.2,-3.4,10]，z-up；这里是 Unity 的 (x, 高, 行)）
        _KeyDir ("Key Dir", Vector) = (-0.44, 0.85, -0.29, 0)
        _KeyColor ("Key Color", Color) = (1, 0.945, 0.874, 1)
        _KeyIntensity ("Key Intensity", Float) = 2.6
        _HemiSky ("Hemi Sky", Color) = (0.894, 0.925, 0.957, 1)
        _HemiGround ("Hemi Ground", Color) = (0.29, 0.314, 0.345, 1)
        _HemiIntensity ("Hemi Intensity", Float) = 0.6
        // 线性空间的 sheen（JS `uSheen` = Color(0.4, 0.45, 0.52)）
        _Sheen ("Sheen (linear)", Color) = (0.4, 0.45, 0.52, 1)
        // scene.environmentIntensity = LIGHTING.env（1.0）
        _EnvIntensity ("Environment Intensity", Float) = 1
        // PMREM 预过滤的环境（materials.js environmentMap → PortEnvProbe）；缺失时回退到解析式 EnvIRL
        _EnvTex ("Environment (PMREM)", 2D) = "white" {}
        _EnvIrr ("Environment Irradiance", 2D) = "white" {}
        _EnvUse ("Environment Probe", Float) = 0
        _EnvMips ("Environment Mips", Float) = 9
        _SkyLow ("Glass Sky Low", Color) = (0.4, 0.47, 0.54, 1)
        _SkyHigh ("Glass Sky High", Color) = (0.72, 0.77, 0.82, 1)
        // 世界坐标的视野矩形 (x0, z0, x1, z1)，即 JS 的 uFocus（棋盘的 x/y = Unity 的 x/z）
        _Focus ("Focus", Vector) = (-50, -50, 70, 70)
        _FocusDim ("Focus Dim", Float) = 1
        _FocusSoft ("Focus Soft", Float) = 2.2
        _FogColor ("Fog Color", Color) = (0.047, 0.067, 0.078, 1)
        _FogNear ("Fog Near", Float) = 17
        _FogFar ("Fog Far", Float) = 36
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            #define INV_PI 0.31830988618

            sampler2D _MainTex;
            sampler2D _NormalTex;
            sampler2D _RoughTex;
            sampler2D _EmissionTex;
            sampler2D _MetalTex;
            sampler2D _CloudTex;
            sampler2D _EnvTex;
            sampler2D _EnvIrr;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _KeyDir;
            float4 _KeyColor;
            float4 _HemiSky;
            float4 _HemiGround;
            float4 _Sheen;
            float _EnvIntensity;
            float _EnvUse;
            float _EnvMips;
            float4 _SkyLow;
            float4 _SkyHigh;
            float4 _Focus;
            float4 _FogColor;
            float _Cull;
            float _Lit;
            float _UseNormal;
            float _UseRough;
            float _UseEmission;
            float _UseMetal;
            float _VertexColor;
            float _Glass;
            float _AlphaTest;
            float _NormalScale;
            float _Roughness;
            float _Emissive;
            float _Metalness;
            float _KeyIntensity;
            float _HemiIntensity;
            float _FocusDim;
            float _FocusSoft;
            float _FogNear;
            float _FogFar;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 color : COLOR;
                float depth : TEXCOORD3;
                SHADOW_COORDS(4)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.depth = -mul(UNITY_MATRIX_MV, v.vertex).z;
                TRANSFER_SHADOW(o);
                return o;
            }

            // 切线空间法线：网格没有切线流，用屏幕导数（Mikkelsen 的 cotangent frame）现搭一套。
            float3 TangentNormal (float3 n, float3 wp, float2 uv)
            {
                float3 dp1 = ddx(wp);
                float3 dp2 = ddy(wp);
                float2 du1 = ddx(uv);
                float2 du2 = ddy(uv);
                float3 dp2perp = cross(dp2, n);
                float3 dp1perp = cross(n, dp1);
                float3 T = dp2perp * du1.x + dp1perp * du2.x;
                float3 B = dp2perp * du1.y + dp1perp * du2.y;
                float invmax = rsqrt(max(dot(T, T), dot(B, B)));
                float3 nt = tex2D(_NormalTex, uv).xyz * 2.0 - 1.0;
                nt.xy *= _NormalScale;
                return normalize(T * nt.x * invmax + B * nt.y * invmax + n * nt.z);
            }

            // materials.js `environmentMap`：256×128 的 equirect（垂直渐变 #dfe7ef → #b9c3cc → #6d757d
            // → #262b30 → #0c0e10，头顶 6 块白色灯板），PMREM 之后作为 scene.environment（强度 LIGHTING.env = 1）。
            // 正常路径走 `_EnvTex`（PortEnvProbe 预过滤的 mip 链，见 EnvRadiance）；这里是探针缺失时的解析回退：
            // 按同一渐变采样，粗糙度只把每段渐变加宽、把灯板糊掉（roughness 0 时与原线性分段完全相同）。
            // JS 把 Y-up 的环境转到棋盘的 z-up（environmentRotation = −π/2）；Unity 的棋盘铺在 xz 平面、y 就是
            // 天空方向，所以直接用世界 y 取仰角，不用再转。
            float EnvBand (float v, float centre, float halfW, float widen)
            {
                float h = max(halfW, widen);
                return saturate((v - (centre - h)) / (2.0 * h));
            }
            float3 EnvIRL (float3 r, float rough)
            {
                float v = acos(clamp(r.y, -1.0, 1.0)) * INV_PI;
                float widen = saturate(rough) * 0.22;              // 半球 0…1 的仰角里约 0.22 ≈ 40°
                float3 c = pow(saturate(float3(0.874, 0.906, 0.937)), 2.2);     // #dfe7ef
                c = lerp(c, pow(saturate(float3(0.725, 0.765, 0.800)), 2.2), EnvBand(v, 0.16, 0.16, widen));
                c = lerp(c, pow(saturate(float3(0.427, 0.459, 0.490)), 2.2), EnvBand(v, 0.41, 0.09, widen));
                c = lerp(c, pow(saturate(float3(0.149, 0.169, 0.188)), 2.2), EnvBand(v, 0.53, 0.03, widen));
                c = lerp(c, pow(saturate(float3(0.047, 0.055, 0.063)), 2.2), EnvBand(v, 0.78, 0.22, widen));
                // 头顶的泛光灯板：x = 8 + i·42 … 34 + i·42（共 256 px），y 两排交替（14 / 22，高 7 px，共 128 px）。
                // 预过滤后（粗糙度越高）灯板糊进天空、贡献趋零。
                float panelFade = 1.0 - smoothstep(0.15, 0.7, saturate(rough));
                if (panelFade > 0.0)
                {
                    float u = atan2(r.x, r.z) * 0.15915494 + 0.5;
                    for (int i = 0; i < 6; i++)
                    {
                        float x0 = (8.0 + i * 42.0) / 256.0;
                        float y0 = ((i - (i / 2) * 2) == 0 ? 14.0 : 22.0) / 128.0;
                        if (u >= x0 - widen && u <= x0 + 26.0 / 256.0 + widen
                            && v >= y0 - widen && v <= y0 + 7.0 / 128.0 + widen)
                            c = lerp(c, float3(1.0, 1.0, 1.0), 0.85 * panelFade);
                    }
                }
                return c;
            }

            // three 的 BSDF.glsl `envBRDFApprox`：环境镜面反射的解析 BRDF 积分（Karis）。
            float3 EnvBrdf (float3 F0, float rough, float NdV)
            {
                float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
                float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
                float4 r = rough * c0 + c1;
                float a004 = min(r.x * r.x, exp2(-9.28 * NdV)) * r.x + r.y;
                float2 AB = float2(-1.04, 1.04) * a004 + r.zw;
                return F0 * AB.x + AB.y;
            }

            // PMREM 预过滤的环境辐射：粗糙度映射到 mip（第 0 级原图、最后一级 1×1）。
            // 贴图行 0 是底部，仰角 v = 0 在天顶 ⇒ uv.y = 1 − v。探针缺失时回退解析式。
            float3 EnvRadiance (float3 r, float rough)
            {
                if (_EnvUse < 0.5) return EnvIRL(r, rough);
                float u = atan2(r.x, r.z) * 0.15915494 + 0.5;
                float v = acos(clamp(r.y, -1.0, 1.0)) * INV_PI;
                float lod = saturate(rough) * (_EnvMips - 1.0);
                return pow(saturate(tex2Dlod(_EnvTex, float4(u, 1.0 - v, 0.0, lod)).rgb), 2.2);
            }

            // 环境漫射（three 的 getIBLIrradiance：余弦加权的最粗一级，乘 BRDF_Lambert 的 1/π 后两者相消，
            // 剩「环境色 × 反照率」）。探针缺失时用解析式的平均天空近似。
            float3 EnvIrradiance (float3 n)
            {
                if (_EnvUse < 0.5) return EnvIRL(n, 1.0);
                float u = atan2(n.x, n.z) * 0.15915494 + 0.5;
                float v = acos(clamp(n.y, -1.0, 1.0)) * INV_PI;
                return pow(saturate(tex2D(_EnvIrr, float2(u, 1.0 - v)).rgb), 2.2);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                float alpha = tex.a * _Color.a;
                if (_VertexColor > 0.5) alpha *= i.color.a;
                clip(alpha - _AlphaTest);

                // 主图与顶点色都是 sRGB / 线性乘子：先把图线性化，再乘 _Color（JS 的 material.color 就在线性空间）。
                float3 alb = pow(saturate(tex.rgb), 2.2) * _Color.rgb;
                if (_VertexColor > 0.5) alb *= i.color.rgb;

                // three 的 roughness = material.roughness × roughnessMap.g（materials.js 的 0.78 / 0.7 标量）
                float g = _Roughness;
                if (_UseRough > 0.5) g = tex2D(_RoughTex, i.uv).g * _Roughness;
                if (_Glass > 0.5)
                {
                    // glassMaterial：每格的内方块（tile-local，随机旋转不影响）换成天空反射的玻璃窗格
                    float2 gq = abs(frac(i.world.xz + 0.5) - 0.5);
                    float glassK = 1.0 - smoothstep(0.355, 0.375, max(gq.x, gq.y));
                    float cl = tex2Dlod(_CloudTex, float4(i.world.xz * 0.06 + float2(0.13, 0.41), 0, 3.0)).r * 0.7
                             + tex2Dlod(_CloudTex, float4(i.world.xz * 0.17, 0, 2.0)).r * 0.3;
                    float3 sky = lerp(_SkyLow.rgb, _SkyHigh.rgb, smoothstep(0.2, 0.8, cl));
                    alb = lerp(alb, sky + (alb - 0.35) * 0.08, glassK);
                    // sheen 看到的是一块平整的窗格（JS 把 texelRoughness.g 混到 0.4）
                    g = lerp(g, 0.4, glassK);
                }

                float3 N = normalize(i.normal);
                if (_UseNormal > 0.5) N = TangentNormal(N, i.world, i.uv);

                float sm = saturate(1.0 - g);
                // decalMaterial 的 `atlas.commonM`（three 的 metalnessMap 取蓝通道，与标量 1 相乘）
                float metal = _Metalness;
                if (_UseMetal > 0.5) metal = tex2D(_MetalTex, i.uv).b;
                float tintk = 1.0;
                if (_VertexColor > 0.5)
                {
                    // 被压暗的方块发光也弱：自发光与 sheen 都跟着顶点色均值的平方走
                    float ek = (i.color.r + i.color.g + i.color.b) / 3.0;
                    tintk = ek * ek;
                }

                float3 outCol;
                if (_Lit > 0.5)
                {
                    float3 keyCol = pow(saturate(_KeyColor.rgb), 2.2) * _KeyIntensity;
                    float3 hemi = lerp(pow(saturate(_HemiGround.rgb), 2.2), pow(saturate(_HemiSky.rgb), 2.2),
                        N.y * 0.5 + 0.5) * _HemiIntensity;
                    float3 L = normalize(_KeyDir.xyz);
                    float ndl = saturate(dot(N, L));
                    // 主光的阴影贴图（scene.js `LIGHTING.shadow` / `_fitShadow`）：只有主光被挡，半球光 / 环境不算
                    float shadow = UNITY_SHADOW_ATTENUATION(i, i.world);
                    // three 的 BRDF_Lambert 带 1/π：明亮顶面 ≈ 主图本身，侧面只吃半球光
                    outCol = alb * (1.0 - metal) * (hemi + keyCol * ndl * shadow) * INV_PI;
                    // scene.environment 的漫射项：irradiance（余弦加权）× BRDF_Lambert，1/π 与 1/π 相消
                    outCol += EnvIrradiance(N) * alb * (1.0 - metal) * _EnvIntensity;
                    // 主光的 Blinn 高光 + 环境（PMREM）的镜面反射：F0 = mix(0.04, albedo, metalness)
                    float3 V = normalize(_WorldSpaceCameraPos - i.world);
                    float3 Hv = normalize(L + V);
                    float3 F0 = lerp(float3(0.04, 0.04, 0.04), alb, metal);
                    float spec = pow(saturate(dot(N, Hv)), exp2(sm * 8.0 + 1.0)) * sm * sm;
                    outCol += keyCol * spec * F0 * shadow * INV_PI;
                    float NdV = saturate(dot(N, V));
                    // scene.environment 的镜面项：PMREM 的辐射 × envBRDFApprox × environmentIntensity
                    outCol += EnvRadiance(reflect(-V, N), g) * EnvBrdf(F0, saturate(g), NdV) * _EnvIntensity;
                }
                else
                {
                    outCol = alb;
                }

                // addFocus 的 sheen：光滑面（玻璃 / 钢板 / 板心）按 smoothness² 叠一层高光
                outCol += _Sheen.rgb * sm * sm * tintk * alpha;
                // 自发光（JS 的 _EmissionMap · emissiveIntensity，再乘顶点色均值的平方）
                if (_UseEmission > 0.5)
                    outCol += pow(saturate(tex2D(_EmissionTex, i.uv).rgb), 2.2) * _Emissive * tintk;
                // 聚光压暗：视野矩形（xy 平面，Unity 里是 xz）外的片元压向 _FocusDim
                float2 fd = max(float2(0.0, 0.0), max(_Focus.xy - i.world.xz, i.world.xz - _Focus.zw));
                float fm = 1.0 - smoothstep(0.0, max(_FocusSoft, 1e-4), length(fd));
                outCol *= lerp(_FocusDim, 1.0, fm);
                // 线性雾（scene.js scene.fog：near 17 / far 36，按视深）
                float fogF = saturate((i.depth - _FogNear) / max(_FogFar - _FogNear, 1e-4));
                outCol = lerp(outCol, pow(saturate(_FogColor.rgb), 2.2), fogF * fogF * (3.0 - 2.0 * fogF));

                return fixed4(pow(saturate(outCol), 1.0 / 2.2), 1.0);
            }
            ENDCG
        }

        // 主光的阴影投射（three 里 board / wood / glass / pipe / decorWood / 装置都 castShadow；贴片不投）
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _AlphaTest;
            float _VertexColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv).a * _Color.a;
                if (_VertexColor > 0.5) a *= i.color.a;
                clip(a - _AlphaTest);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
