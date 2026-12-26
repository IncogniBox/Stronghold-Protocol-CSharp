// unity/Port/Assets/Port/Shaders/PortBoardTerrain.shader
//
// 棋盘的动画地形覆盖层，逐项对 render/board3d/materials.js 的四个 ShaderMaterial（scene.js `_buildTerrain`）：
//   _Kind = 1 water      → `waterMaterial`（无官方场景记录的 WATER_DEFAULTS：两层水面法线滚动 + 焦散 + 菲涅尔高光，
//                          `uSkyStrength = 0` 所以天空项不参与；lit 已是显示值，直接输出）
//   _Kind = 2 mire       → `mireMaterial`（两层云噪声的褐绿淤泥 + 冒泡，四边 0.12 渐隐，alpha 0.86）
//   _Kind = 3 infection  → `infectionMaterial`（活性源石：两层噪声结壳 + 细噪声脉络 + 晶体颗粒 + 橙色脉冲；
//                          世界坐标噪声，没有逐格渐隐）
//   _Kind = 4 smog       → `smogMaterial`（两张交叉竖卡上的灰白烟）
// 三张噪声 / 法线 / 焦散贴图在 JS 里都是 `repeat: true`（世界坐标无限平铺）；片元在**棋盘坐标系**
// （x=列、y=行、z=高）里算，所以把 Unity 的世界坐标换回 (x, z, y)。`_TimeY` 与飘雪同一个战斗时钟。
// mire / infection / smog 的 JS 着色器最后经 `<colorspace_fragment>`（线性 → sRGB），本工程是 Gamma 空间，
// 所以最终颜色要 `pow(1/2.2)`；water 的 lit 已经是显示值（先 toLinear 再 colorspace 转回来，等于原值）。
Shader "Port/BoardTerrain"
{
    Properties
    {
        _WaterN ("Water Normal", 2D) = "bump" {}
        _Caustics ("Caustics", 2D) = "gray" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Kind ("Kind", Float) = 1
        _TimeY ("Time (s)", Float) = 0
        _Deep ("Deep", Vector) = (0.189748, 0.484529, 0.556393, 0.9)
        _Shallow ("Shallow", Vector) = (0.331830, 0.708370, 0.767376, 0.9)
        _SunDir ("Sun Dir (board)", Vector) = (-0.45, -0.3, 0.84, 0)
        _SkyStrength ("Sky Strength", Float) = 0
        // 水面参数（`waterParams`）：没有官方场景记录的 WATE_DEFAULTS 是这里的默认值；官方水面按记录覆盖
        _Tiling ("Tiling", Float) = 0.45
        _NormalTiling ("Normal Tiling", Float) = 0.765
        _BumpScale ("Bump Scale", Float) = 0.4545455
        _WaterSpeed ("Water Speed", Vector) = (0.03, 0.021, 0, 0)
        _FlowSpeed ("Flow Speed", Vector) = (-0.025, 0.017, 0, 0)
        _CausticsTiling ("Caustics Tiling", Float) = 0.6
        _CausticsSpeed ("Caustics Speed", Float) = 0.02
        _CausticsDistort ("Caustics Distortion", Float) = 0.08
        _SpecPower ("Spec Power", Float) = 40
        _ColorIntensity ("Color Intensity", Float) = 1
        _Wet ("Wet (near, n·l)", Vector) = (0.35, 0.45, 0, 0)
        _AlphaLift ("Alpha Lift", Float) = 0
        _UseCameraView ("Use Camera View", Float) = 0
        _ViewDir ("View Dir (board)", Vector) = (0, -0.5, 0.866, 0)
        // WATER_DEFAULTS（无官方场景记录）：causticsBrightness 1 × gain 1 = 1；specTint = (0.8, 0.65, 0.6)
        _CausticsGain ("Caustics Gain", Float) = 1
        _CausticsTint ("Caustics Tint", Color) = (0.28, 0.25, 0.23, 1)
        _SpecTint ("Spec Tint", Color) = (0.8, 0.65, 0.6, 1)
        // 世界坐标的视野矩形 (x0, z0, x1, z1)，与 `Port/BoardLit` 同一套
        _Focus ("Focus", Vector) = (-50, -50, 70, 70)
        _FocusDim ("Focus Dim", Float) = 1
        _FocusSoft ("Focus Soft", Float) = 2.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _WaterN;
            sampler2D _Caustics;
            sampler2D _NoiseTex;
            float4 _Deep;
            float4 _Shallow;
            float4 _SunDir;
            float4 _CausticsTint;
            float4 _SpecTint;
            float4 _Focus;
            float _Kind;
            float _TimeY;
            float _SkyStrength;
            float _CausticsGain;
            float _Tiling;
            float _NormalTiling;
            float _BumpScale;
            float4 _WaterSpeed;
            float4 _FlowSpeed;
            float _CausticsTiling;
            float _CausticsSpeed;
            float _CausticsDistort;
            float _SpecPower;
            float _ColorIntensity;
            float4 _Wet;
            float _AlphaLift;
            float _UseCameraView;
            float4 _ViewDir;
            float _FocusDim;
            float _FocusSoft;
            float _Cull;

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

            // materials.js 的 `focusMask(world.xy)`：Unity 的地面平面是 xz
            float FocusMask (float2 q)
            {
                float2 d = max(float2(0.0, 0.0), max(_Focus.xy - q, q - _Focus.zw));
                return lerp(_FocusDim, 1.0, 1.0 - smoothstep(0.0, max(_FocusSoft, 1e-4), length(d)));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 世界 (x=列, y=高, z=行) → 棋盘系 (x=列, y=行, z=高)
                float3 bp = float3(i.world.x, i.world.z, i.world.y);
                float focus = FocusMask(bp.xy);
                float4 outp;

                if (_Kind < 1.5)
                {
                    // waterMaterial（WATER_DEFAULTS / 官方场景记录）：两层法线 → 高光 + 焦散
                    float3 n1 = tex2D(_WaterN, bp.xy * _Tiling + _TimeY * _WaterSpeed.xy).xyz * 2.0 - 1.0;
                    float3 n2 = tex2D(_WaterN, bp.xy * _NormalTiling + _TimeY * _FlowSpeed.xy).xyz * 2.0 - 1.0;
                    float3 n = normalize(float3((n1.xy + n2.xy) * _BumpScale, 1.0));
                    // 程序化水面用固定视向；官方水面用真实相机（平移到棋盘坐标系）
                    float3 view = _UseCameraView > 0.5
                        ? normalize(bp - float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.z, _WorldSpaceCameraPos.y))
                        : -normalize(_ViewDir.xyz);
                    float diff = saturate(dot(n, _SunDir.xyz));
                    float spec = pow(saturate(dot(reflect(-_SunDir.xyz, n), -view)), _SpecPower);
                    float ca = tex2D(_Caustics, bp.xy * _CausticsTiling + n.xy * _CausticsDistort
                        + float2(_TimeY * _CausticsSpeed, 0.0)).r;
                    float3 rd = reflect(view, n);
                    float3 sky = lerp(float3(0.10, 0.12, 0.15), float3(0.30, 0.36, 0.44),
                        saturate(rd.z * 0.5 + 0.5));
                    float4 w = lerp(_Deep, _Shallow, saturate(_Wet.x + _Wet.y * diff));
                    float3 lit = lerp(w.rgb * _ColorIntensity, sky, saturate(_SkyStrength));
                    lit += ca * _CausticsGain * _CausticsTint.rgb + spec * _SpecTint.rgb;
                    outp = float4(saturate(lit) * focus, saturate(w.a + _AlphaLift));
                }
                else if (_Kind < 2.5)
                {
                    // mireMaterial：两层云噪声的淤泥 + 冒泡
                    float2 p = bp.xy * 0.35;
                    float a = tex2D(_NoiseTex, p + float2(_TimeY * 0.012, _TimeY * 0.008)).r;
                    float b = tex2D(_NoiseTex, p * 2.3 - float2(_TimeY * 0.01, -_TimeY * 0.014)).r;
                    float m = smoothstep(0.25, 0.75, a * 0.65 + b * 0.5);
                    float3 c = lerp(float3(0.16, 0.19, 0.08), float3(0.37, 0.4, 0.17), m);
                    float bub = smoothstep(0.82, 0.9, b) * (0.5 + 0.5 * sin(_TimeY * 3.0 + a * 20.0));
                    c += bub * float3(0.35, 0.4, 0.2);
                    float2 e = min(i.uv, 1.0 - i.uv);
                    float edge = smoothstep(0.0, 0.12, min(e.x, e.y));
                    outp = float4(pow(saturate(c * focus), 1.0 / 2.2), 0.86 * edge);
                }
                else if (_Kind < 3.5)
                {
                    // infectionMaterial（style.js ORIGINIUM）：结壳 + 细脉络 + 晶体颗粒 + 脉冲
                    float n = tex2D(_NoiseTex, bp.xy * 0.55).r;
                    float n2 = tex2D(_NoiseTex, bp.xy * 1.3 + 0.37).r;
                    float n3 = tex2D(_NoiseTex, bp.xy * 3.1 + 0.11).r;
                    float crust = smoothstep(0.38, 0.62, n * 0.7 + n2 * 0.45);
                    float vein = smoothstep(0.86, 0.98, 1.0 - abs(n2 * 2.0 - 1.0)) * (0.35 + 0.65 * crust);
                    float grain = smoothstep(0.93, 1.0, n3) * crust;
                    float pulse = 0.6 + 0.4 * sin(_TimeY * 2.2 + n * 9.0);
                    float3 base = lerp(float3(0.16, 0.05, 0.05), float3(0.3, 0.1, 0.07), n2);
                    float3 glow = float3(1.0, 0.46, 0.18) * (1.2 + 0.8 * pulse);
                    float3 c = lerp(base, glow, vein);
                    c = lerp(c, float3(1.0, 0.78, 0.52) * (1.0 + 0.6 * pulse), grain);
                    float a = saturate(crust * 0.72 + vein);
                    outp = float4(pow(saturate(c * focus), 1.0 / 2.2), a);
                }
                else
                {
                    // smogMaterial：竖卡上的灰白烟
                    float2 p = float2(i.uv.x * 0.8 + bp.x * 0.13, i.uv.y * 0.7 - _TimeY * 0.12);
                    float n = tex2D(_NoiseTex, p).r * 0.7
                        + tex2D(_NoiseTex, p * 2.1 + float2(_TimeY * 0.03, 0.0)).r * 0.5;
                    float fade = smoothstep(0.0, 0.25, i.uv.y) * (1.0 - smoothstep(0.55, 1.0, i.uv.y))
                        * smoothstep(0.0, 0.2, i.uv.x) * (1.0 - smoothstep(0.8, 1.0, i.uv.x));
                    float a = smoothstep(0.3, 0.9, n) * fade * 0.8;
                    float3 c = float3(0.74, 0.79, 0.78) * focus;
                    outp = float4(pow(saturate(c), 1.0 / 2.2), a);
                }
                return outp;
            }
            ENDCG
        }
    }
    Fallback Off
}
