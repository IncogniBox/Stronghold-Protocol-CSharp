// unity/Port/Assets/Port/Shaders/PortFxBasic.shader
//
// 官方特效的统一着色器：可开关的混合因子 / 深度测试 / 深度写入 / 剔除，纹理通道选择，
// 以及 glsl.js 里 basic / legacyAlpha / 各 Dissolve 家族的片元（溶解蒙版 + `_Opacity`）。
// 材质的 blend / zTest / zWrite / cull / 通道都来自 prefab 编译结果（VfxMaterials）；
// `_ST` 变换、UV 旋转、滚动、tint、家族 ×2、`_Opacity` 都在 CPU（PortFxOfficialView）逐帧算好：
// 顶点色 = tint × 2 × opacity，uv = 主纹理的变换结果，uv2 = 溶解纹理的变换结果。
Shader "Port/FxBasic"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _DissolveTex ("Dissolve", 2D) = "white" {}
        _DissolveTex2 ("Dissolve 2", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 8
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _MainTexChannel ("Texture Channel", Float) = 0
        // 0 关 / 1 AB·Add / 2 VertexColor Major / 3 Double / 4 CustomData
        _EnableDissolve ("Dissolve Kind", Float) = 0
        _Amount ("Amount", Float) = 0
        _BorderWidth ("Border", Float) = 0.1
        _Amount2 ("Amount 2", Float) = 0
        _BorderWidth2 ("Border 2", Float) = 0.1
        _DissolveChannel ("Dissolve Channel", Float) = 0
        _UseDissolveTex ("Use Dissolve", Float) = 1
        _DissolveIntensity ("Dissolve Intensity", Float) = 0
        // Disturb 家族（glsl.js 的 disturbOrigin / disturbAnchor）：0 关 / 1 Origin / 2 Anchor
        // 这两个家族在片元里按**原始 UV** 重新采样（`_MainTex_ST` / `_DisturTex_ST` / … 由 CPU 逐条目写），
        // 所以顶点里的 uv 是没变换过的
        _Family ("Disturb Family", Float) = 0
        _DisturTex ("Distur", 2D) = "black" {}
        _DisturTex2 ("Distur 2", 2D) = "black" {}
        _WeightTex ("Weight", 2D) = "white" {}
        _MainTex_ST ("Main ST", Vector) = (1,1,0,0)
        _DisturTex_ST ("Distur ST", Vector) = (1,1,0,0)
        _DisturTex2_ST ("Distur 2 ST", Vector) = (1,1,0,0)
        _WeightTex_ST ("Weight ST", Vector) = (1,1,0,0)
        _DissolveTex_ST ("Dissolve ST", Vector) = (1,1,0,0)
        _IntensityU ("Intensity U", Float) = 0
        _IntensityV ("Intensity V", Float) = 0
        _AnchorU ("Anchor U", Float) = 0.5
        _AnchorV ("Anchor V", Float) = 0.5
        _IntensityU2 ("Intensity U 2", Float) = 0
        _IntensityV2 ("Intensity V 2", Float) = 0
        _AnchorU2 ("Anchor U 2", Float) = 0.5
        _AnchorV2 ("Anchor V 2", Float) = 0.5
        _UseDisturb2 ("Use Disturb 2", Float) = 0
        _UseWeight ("Use Weight", Float) = 0
        _UseDissolve2 ("Use Dissolve (anchor)", Float) = 0
        _ACtrl ("Main Color A Ctrl", Float) = 1
        _TweenXY ("Tween XY", Vector) = (0,0,0,0)
        _TweenZW ("Tween ZW", Vector) = (0,0,0,0)
        // Disturb(CustomData) / Ram Disturb(CustomData)：滚动的 UV + 权重图扭曲 + 溶解（自定义顶点流在 uv3 / uv4）
        _DisturbTex ("Disturb", 2D) = "black" {}
        _RamTex ("Ram", 2D) = "white" {}
        _DisturbTex_ST ("Disturb ST", Vector) = (1,1,0,0)
        _RamTex_ST ("Ram ST", Vector) = (1,1,0,0)
        _DisturbTexChannel ("Disturb Channel", Float) = 0
        _DissolvTexChannel ("Dissolve Tex Channel", Float) = 0
        _RamTexChannel ("Ram Channel", Float) = 0
        _MainUSpeed ("Main U Speed", Float) = 0
        _MainVSpeed ("Main V Speed", Float) = 0
        _DissolveUSpeed ("Dissolve U Speed", Float) = 0
        _DissolveVSpeed ("Dissolve V Speed", Float) = 0
        _DisturbUSpeed ("Disturb U Speed", Float) = 0
        _DisturbVSpeed ("Disturb V Speed", Float) = 0
        _DisturbScale ("Disturb Scale", Float) = 1
        _DisturbInfluenceDissolveUV ("Disturb → Dissolve UV", Float) = 0
        _DisturbInfluenceMainUV ("Disturb → Main UV", Float) = 0
        _HG_UV_ROTATION ("UV Rotation", Float) = 0
        _Rotation0 ("Rotation 0", Vector) = (1,0,0,1)
        _Rotation1 ("Rotation 1", Vector) = (1,0,0,1)
        _Rotation2 ("Rotation 2", Vector) = (1,0,0,1)
        _Rotation3 ("Rotation 3", Vector) = (1,0,0,1)
        _Cvs ("Custom Vertex Streams", Float) = 0
        _PremultiplyAlpha ("Premultiply", Float) = 5
        _TimeY ("Time (s)", Float) = 0
        // Ram / Mask / Rim / Flipbook / Multiply（glsl.js 335-410）
        _AddTex ("Add", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _AddTex_ST ("Add ST", Vector) = (1,1,0,0)
        _AddFactor ("Add Factor", Float) = 0.5
        _RimPower ("Rim Power", Float) = 3
        _TintA ("Tint Alpha", Float) = 1
        _Rows ("Rows", Float) = 1
        _Columns ("Columns", Float) = 1
        _Speed ("Speed", Float) = 1
        _AlphaIntensity ("Alpha Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Cull [_Cull]
        Lighting Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _DissolveTex;
            sampler2D _DissolveTex2;
            sampler2D _DisturTex;
            sampler2D _DisturTex2;
            sampler2D _WeightTex;
            float _MainTexChannel;
            float _EnableDissolve, _Amount, _BorderWidth, _Amount2, _BorderWidth2;
            float _DissolveChannel, _UseDissolveTex, _DissolveIntensity;
            float4 _MainTex_ST, _DisturTex_ST, _DisturTex2_ST, _WeightTex_ST, _DissolveTex_ST;
            float _Family, _IntensityU, _IntensityV, _AnchorU, _AnchorV;
            float _IntensityU2, _IntensityV2, _AnchorU2, _AnchorV2;
            float _UseDisturb2, _UseWeight, _UseDissolve2, _ACtrl;
            float4 _TweenXY, _TweenZW;
            sampler2D _DisturbTex;
            sampler2D _RamTex;
            float4 _RamTex_ST;
            // Disturb(CustomData) / Ram Disturb(CustomData) 的滚动 / 旋转 UV 用（CPU 每帧写；与 `_DisturTex_ST`
            // 是两张不同的图，`b` 不能省）
            float4 _DisturbTex_ST;
            float _DisturbTexChannel, _DissolvTexChannel, _RamTexChannel;
            float _MainUSpeed, _MainVSpeed, _DissolveUSpeed, _DissolveVSpeed;
            float _DisturbUSpeed, _DisturbVSpeed, _DisturbScale;
            float _DisturbInfluenceDissolveUV, _DisturbInfluenceMainUV;
            float _HG_UV_ROTATION, _Cvs, _PremultiplyAlpha, _TimeY;
            float4 _Rotation0, _Rotation1, _Rotation2, _Rotation3;
            sampler2D _AddTex;
            sampler2D _MaskTex;
            float4 _AddTex_ST;
            float _AddFactor, _RimPower, _TintA, _Rows, _Columns, _Speed, _AlphaIntensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float4 uv3 : TEXCOORD2;   // 自定义顶点流：t0.xy + t1.xy
                float4 uv4 : TEXCOORD3;   // 自定义顶点流：t1.zw + t2.xy
                float3 normal : NORMAL;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float4 uv3 : TEXCOORD2;
                float4 uv4 : TEXCOORD3;
                float3 wpos : TEXCOORD4;
                float3 nrm : TEXCOORD5;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.uv2 = v.uv2;
                o.uv3 = v.uv3;
                o.uv4 = v.uv4;
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.nrm = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }

            float chan1 (float4 c, float ch)
            {
                return ch < 0.5 ? c.r : ch < 1.5 ? c.g : ch < 2.5 ? c.b : c.a;
            }

            float4 chan4 (float4 c, float ch)
            {
                return ch < 0.5 ? c : ch < 1.5 ? c.rrrr : ch < 2.5 ? c.gggg : ch < 3.5 ? c.bbbb : c.aaaa;
            }

            float2 st2 (float2 uv, float4 s) { return uv * s.xy + s.zw; }

            // glsl.js 的 uvRot：绕 0.5 旋转（`_HG_UV_ROTATION` 关时原样返回）
            float2 uvRot (float2 uv, float4 r, float on)
            {
                float2 c = uv - 0.5;
                return on > 0.5 ? float2(dot(c, r.xz), dot(c, r.yw)) + 0.5 : uv;
            }

            float2 fract2 (float2 v) { return v - floor(v); }

            // glsl.js 的 premul：源因子为 One 时颜色再乘 alpha ×2
            float4 premul (float3 rgb, float a, float pm) { return pm < 1.5 ? float4(rgb * a * 2.0, a) : float4(rgb, a); }

            // glsl.js 的 dissolveMask：amount 按 JS 的 round 取整（0/1），border 是软边
            float dissolveMask (float d, float amount, float border)
            {
                float r = 1.0 - floor(amount + 0.5);
                return saturate((d - amount + border * r) / max(border, 1e-4));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Ram：主纹理 × Ram 纹理（两路 _ST），颜色 ×2 已烘进顶点色
                if (_Family > 4.5 && _Family < 5.5)
                {
                    float4 ram = tex2D(_RamTex, i.uv * _RamTex_ST.xy + _RamTex_ST.zw);
                    float4 tm = tex2D(_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw);
                    float4 c = ram * tm * i.color;
                    c.a = saturate(c.a);
                    return c;
                }
                // Mask：主纹理 + 2 ×（附加纹理 × 蒙版 alpha × _AddFactor），整体再 × 顶点色（含 ×2 的 tint）
                if (_Family > 5.5 && _Family < 6.5)
                {
                    float2 muv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                    float4 add = tex2D(_AddTex, i.uv * _AddTex_ST.xy + _AddTex_ST.zw)
                        * tex2D(_MaskTex, muv).a * _AddFactor;
                    float4 c = (add * 2.0 + tex2D(_MainTex, muv)) * i.color;
                    c.a = saturate(c.a);
                    return c;
                }
                // Rim Texture / Rim Tint：菲涅尔环 × tint（alpha 用材质里的 _TintA，不看顶点 alpha）
                if (_Family > 6.5 && _Family < 8.5)
                {
                    float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                    float3 nrm = dot(i.nrm, i.nrm) > 1e-8 ? normalize(i.nrm) : float3(0.0, 0.0, -1.0);
                    float rim = pow(max(1.0 - saturate(dot(v, nrm)), 1e-5), _RimPower);
                    if (_Family > 7.5)
                        return float4(rim * i.color.rgb, saturate(rim * _TintA));
                    float4 tr = tex2D(_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw);
                    return float4(rim * i.color.rgb * tr.rgb * 2.0, saturate(rim * _TintA * 2.0 * tr.a));
                }
                // Flipbook：片元里按 _Rows × _Columns 取帧（相邻两帧插值），alpha × _AlphaIntensity
                if (_Family > 8.5 && _Family < 9.5)
                {
                    float n = max(1.0, _Rows * _Columns), tt = _TimeY * _Speed;
                    float f = frac(tt) * n, f0 = floor(f), f1 = fmod(f0 + 1.0, n), k = frac(f);
                    float2 cell = float2(1.0 / max(_Rows, 1.0), 1.0 / max(_Columns, 1.0));
                    float2 c0 = float2(fmod(f0, _Rows), _Columns - 1.0 - floor(f0 / _Rows));
                    float2 c1 = float2(fmod(f1, _Rows), _Columns - 1.0 - floor(f1 / _Rows));
                    float4 c = lerp(tex2D(_MainTex, (c0 + i.uv) * cell), tex2D(_MainTex, (c1 + i.uv) * cell), k);
                    c.a = saturate(c.a * _AlphaIntensity);
                    return c * i.color;
                }
                // Multiply：lerp(1, 纹理 × 顶点色, 纹理 alpha × 顶点 alpha)，alpha = 1 − 亮度
                if (_Family > 9.5)
                {
                    float4 tm = tex2D(_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw);
                    float4 cl = saturate(i.color);
                    float3 m = lerp(float3(1.0, 1.0, 1.0), tm.rgb * cl.rgb, tm.a * cl.a);
                    return float4(m, 1.0 - dot(m, float3(0.299, 0.587, 0.114)));
                }
                // Disturb(CustomData) / Ram Disturb(CustomData)：滚动 + 旋转的 UV、权重图扭曲、自定义顶点流加的
                // UV 偏移 / 强度 / 边框，最后按溶解蒙版收 alpha（glsl.js 的 disturbCd / ramDisturbCd）
                if (_Family > 2.5)
                {
                    float2 o0 = float2(0, 0), o1 = float2(0, 0), o3 = float2(0, 0);
                    float addA = 0, addI = 0;
                    if (_Cvs > 0.5)
                    {
                        o0 = i.uv3.xy; o1 = i.uv3.zw; addA = i.uv4.x; addI = i.uv4.y; o3 = i.uv4.zw;
                    }
                    float2 muv = uvRot(st2(i.uv, _MainTex_ST) + o0, _Rotation0, _HG_UV_ROTATION)
                        + fract2(_TimeY * float2(_MainUSpeed, _MainVSpeed));
                    float2 duv = uvRot(st2(i.uv, _DissolveTex_ST) + o1, _Rotation1, _HG_UV_ROTATION)
                        + fract2(_TimeY * float2(_DissolveUSpeed, _DissolveVSpeed));
                    float2 tuv = uvRot(st2(i.uv, _DisturbTex_ST) + o3, _Rotation3, _HG_UV_ROTATION)
                        + fract2(_TimeY * float2(_DisturbUSpeed, _DisturbVSpeed));
                    float nd = chan1(tex2D(_DisturbTex, tuv), _DisturbTexChannel);
                    if (_Family < 3.5)
                    {
                        float2 wuv = uvRot(st2(i.uv, _WeightTex_ST), _Rotation2, _HG_UV_ROTATION);
                        float2 w = tex2D(_WeightTex, wuv).rg;
                        float2 dist = (addI + float2(_IntensityU, _IntensityV)) * nd * w;
                        float sc = _DisturbScale > 0.0 ? _DisturbScale : 1.0;
                        float4 t = chan4(tex2D(_MainTex, muv + dist * sc), _MainTexChannel) * i.color;
                        float a = clamp(t.a, 0.0, 1.0);
                        float dv = chan1(tex2D(_DissolveTex, duv + _DisturbInfluenceDissolveUV * dist), _DissolvTexChannel);
                        a = saturate(dissolveMask(dv, _Amount + addA, _BorderWidth) * a);
                        return premul(t.rgb, a, _PremultiplyAlpha);
                    }
                    float2 ruv = uvRot(st2(i.uv, _RamTex_ST), _Rotation2, _HG_UV_ROTATION);
                    float4 ram = chan4(tex2D(_RamTex, ruv), _RamTexChannel);
                    float4 dist4 = (addI + float4(_IntensityU, _IntensityV, _IntensityU, _IntensityV)) * nd;
                    float2 muv2 = muv + dist4.xy * _DisturbInfluenceMainUV;
                    float2 duv2 = duv + dist4.zw * _DisturbInfluenceDissolveUV;
                    float4 t2 = chan4(tex2D(_MainTex, muv2), _MainTexChannel) * i.color * ram;
                    float a2 = clamp(t2.a, 0.0, 1.0);
                    float dv2 = chan1(tex2D(_DissolveTex, duv2), _DissolvTexChannel);
                    a2 = saturate(dissolveMask(dv2, _Amount + addA, _BorderWidth) * a2);
                    return premul(t2.rgb, a2, _PremultiplyAlpha);
                }
                // Disturb Origin：主 UV 被扭曲图（`_DisturTex.r`）× (_IntensityU, _IntensityV) 推一下
                if (_Family > 0.5 && _Family < 1.5)
                {
                    float n = tex2D(_DisturTex, i.uv * _DisturTex_ST.xy + _DisturTex_ST.zw).r;
                    float2 duv = i.uv + n * float2(_IntensityU, _IntensityV);
                    fixed4 t2 = tex2D(_MainTex, duv * _MainTex_ST.xy + _MainTex_ST.zw);
                    return t2 * i.color;
                }
                // Disturb Anchor：绕锚点（_AnchorU/V）的扭曲，可带第二张扭曲图 / 权重图 / 溶解；
                // 中心值 0.5 时 d = 0，所以锚点外的像素才被推开
                if (_Family > 1.5)
                {
                    float n1 = tex2D(_DisturTex, i.uv * _DisturTex_ST.xy + _DisturTex_ST.zw + _TweenZW.xy).r;
                    float2 d1 = float2(n1, n1) - float2(_AnchorU, _AnchorV);
                    float2 d2 = float2(0, 0);
                    if (_UseDisturb2 > 0.5)
                    {
                        float n2 = tex2D(_DisturTex2, i.uv * _DisturTex2_ST.xy + _DisturTex2_ST.zw).r;
                        d2 = float2(n2, n2) - float2(_AnchorU2, _AnchorV2);
                    }
                    if (_UseWeight > 0.5)
                    {
                        float2 w = tex2D(_WeightTex, i.uv * _WeightTex_ST.xy + _WeightTex_ST.zw).rg;
                        d1 *= w; d2 *= w;
                    }
                    float2 duv = i.uv + d1 * float2(_IntensityU, _IntensityV) + d2 * float2(_IntensityU2, _IntensityV2);
                    fixed4 t2 = tex2D(_MainTex, duv * _MainTex_ST.xy + _MainTex_ST.zw + _TweenXY.xy);
                    fixed4 c2 = t2 * i.color;
                    if (_UseDissolve2 > 0.5)
                    {
                        float d = tex2D(_DissolveTex, duv * _DissolveTex_ST.xy + _DissolveTex_ST.zw).r;
                        c2.a = saturate(c2.a * dissolveMask(d, _Amount, _BorderWidth));
                    }
                    return c2;
                }
                fixed4 t = tex2D(_MainTex, i.uv);
                // 0 原色 / 1 R / 2 G / 3 B / 4 A（客户端 _MainTexChannel 的取值）
                fixed4 c = t;
                if (_MainTexChannel > 0.5 && _MainTexChannel < 1.5) c = t.rrrr;
                else if (_MainTexChannel > 1.5 && _MainTexChannel < 2.5) c = t.gggg;
                else if (_MainTexChannel > 2.5 && _MainTexChannel < 3.5) c = t.bbbb;
                else if (_MainTexChannel > 3.5) c = t.aaaa;
                c *= i.color;
                float a = saturate(c.a);
                if (_EnableDissolve > 0.5)
                {
                    float d = chan1(tex2D(_DissolveTex, i.uv2), _DissolveChannel);
                    float m;
                    if (_EnableDissolve < 1.5)
                        m = dissolveMask(d, _Amount, _BorderWidth);
                    else if (_EnableDissolve < 2.5)
                        m = saturate((d - (1.0 - i.color.a) + i.color.a * _BorderWidth) / max(_BorderWidth, 1e-4));
                    else if (_EnableDissolve < 3.5)
                    {
                        float d2 = chan1(tex2D(_DissolveTex2, i.uv2), _DissolveChannel);
                        m = dissolveMask(d, _Amount, _BorderWidth) * dissolveMask(d2, _Amount2, _BorderWidth2);
                    }
                    else
                        m = lerp(1.0, dissolveMask(d, _DissolveIntensity, _BorderWidth), _UseDissolveTex);
                    a = saturate(a * m);
                }
                c.a = a;
                return c;
            }
            ENDCG
        }
    }
}
