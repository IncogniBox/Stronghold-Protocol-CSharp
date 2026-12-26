// Stronghold.Sim / Render/VfxMaterials.cs
//
// 逐行移植自 public/js/render/vfx/materials.js：官方特效材质的编译（DESIGN §35.7）——着色器家族、uniform 值
// （float / 颜色 / 纹理及其 _ST）、第一 pass 的渲染状态（混合因子 / 混合运算 / ZTest / ZWrite / 剔除 / 颜色掩码）
// 与队列。精简档（lite）把 Rim 家族落到 basic，Distortion 家族不带着色查找。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一个编译后的材质描述。</summary>
    public sealed class VfxCompiledMaterial
    {
        public object name, shader;
        public string family;
        public bool defsCvs, defsWeight, defsLite;
        public string key;
        public readonly Dictionary<string, double> floats = new Dictionary<string, double>(StringComparer.Ordinal);
        public readonly Dictionary<string, List<double>> vecs = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        public readonly List<VfxTextureRef> textures = new List<VfxTextureRef>();
        public int src, dst, srcA, dstA;
        public string op, zTest, cull;
        public bool zWrite;
        public int colorMask;
        public double queue;
        public bool fallback;
    }

    /// <summary>材质里引用的一张纹理。</summary>
    public sealed class VfxTextureRef
    {
        public string name, key, def;
    }

    public static class VfxMaterials
    {
        public static readonly Dictionary<string, int> BLEND = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Zero"] = 0, ["One"] = 1, ["DstColor"] = 2, ["SrcColor"] = 3, ["OneMinusDstColor"] = 4, ["SrcAlpha"] = 5,
            ["OneMinusSrcColor"] = 6, ["DstAlpha"] = 7, ["OneMinusDstAlpha"] = 8, ["SrcAlphaSaturate"] = 9,
            ["OneMinusSrcAlpha"] = 10,
        };

        /// <summary>Unity CompareFunction 名 → 我们的深度测试（null 值 = 总是通过 / 关闭）。</summary>
        static readonly Dictionary<string, string> ZTEST = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Disabled"] = null, ["Never"] = "never", ["Less"] = "less", ["Equal"] = "equal", ["LessEqual"] = "lequal",
            ["Greater"] = "greater", ["NotEqual"] = "notequal", ["GreaterEqual"] = "gequal", ["Always"] = null,
        };

        static readonly Dictionary<string, string> BY_NAME = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Torappu/Particles/Additive"] = "basic", ["Torappu/Particles/AlphaBlend"] = "basic",
            ["Torappu/Particles-L2D/Additive"] = "basic", ["Torappu/Particles-L2D/AlphaBlend"] = "basic",
            ["Torappu/Particles/AlphaBlend(ZWrite)"] = "basic", ["Torappu/Particles/Bloom/Additive"] = "basic",
            ["Torappu/Particles/Bloom/AlphaBlend"] = "basic", ["Torappu/Particles/Bloom/Opaque"] = "basic",
            ["Torappu/Particles/Battle/AlphaBlend(TileBasedTintColor)"] = "basic", ["Torappu/Particles/ZDistort/Additive"] = "basic",
            ["Torappu/Particles/ZDistort/AlphaBlend"] = "basic", ["Torappu/Particles/Cutout"] = "basic",
            ["Torappu/Particles/Common"] = "basic",
            ["Legacy Shaders/Particles/Alpha Blended Premultiply"] = "legacyPremul",
            ["Legacy Shaders/Particles/Alpha Blended"] = "legacyAlpha",
            ["Particles/Standard Unlit"] = "stdUnlit",
            ["Torappu/Particles/Dissolve/Dissolve AB"] = "dissolve", ["Torappu/Particles/Dissolve/Dissolve Add"] = "dissolve",
            ["Torappu/Particles-L2D/Dissolve/Dissolve AB"] = "dissolve", ["Torappu/Particles-L2D/Dissolve/Dissolve Add"] = "dissolve",
            ["Torappu/Particles/Bloom/Dissolve/Dissolve Add"] = "dissolve", ["Torappu/Particles/Bloom/Dissolve/Dissolve AlphaBlend"] = "dissolve",
            ["Torappu/Particles/Dissolve/Dissolve Cutout"] = "dissolve",
            ["Torappu/Particles/Dissolve/Dissolve AB UVTween"] = "dissolveTween",
            ["Torappu/Particles/Dissolve/Dissolve Add UVTween"] = "dissolveTween",
            ["Torappu/Particles-L2D/Dissolve/Dissolve AB UVTween"] = "dissolveTween",
            ["Torappu/Particles-L2D/Dissolve/Dissolve Add UVTween"] = "dissolveTween",
            ["Torappu/Particles/Dissolve/Dissolve AB (VertexColor Major)"] = "dissolveVc",
            ["Torappu/Particles/Dissolve/Dissolve Add (VertexColor Major)"] = "dissolveVc",
            ["Torappu/Particles-L2D/Dissolve/Dissolve AB (VertexColor Major)"] = "dissolveVc",
            ["Torappu/Particles-L2D/Dissolve/Dissolve Add (VertexColor Major)"] = "dissolveVc",
            ["Torappu/Particles/Dissolve/Dissolve AB Double"] = "dissolveDouble",
            ["Torappu/Particles/Dissolve/Dissolve Add Double"] = "dissolveDouble",
            ["Torappu/Particles/Dissolve/Dissolve Double"] = "dissolveDouble",
            ["Torappu/Particles-L2D/Dissolve/Dissolve AB Double"] = "dissolveDouble",
            ["Torappu/Particles-L2D/Dissolve/Dissolve Add Double"] = "dissolveDouble",
            ["Torappu/Particles-L2D/Dissolve/Dissolve AB Double edge"] = "dissolveDouble",
            ["Torappu/Particles-L2D/Dissolve/Dissolve Add Double edge"] = "dissolveDouble",
            ["Torappu/Particles/Dissolve/Dissolve(CustomData)"] = "dissolveCd",
            ["Torappu/Particles-L2D/Dissolve/Dissolve(CustomData)"] = "dissolveCd",
            ["Torappu/Particles/ZDistort/Dissolve(CustomData)"] = "dissolveCd",
            ["Torappu/Particles/Disturb/Disturb Origin"] = "disturbOrigin",
            ["Torappu/Particles-L2D/Disturb/Disturb (Add)"] = "disturbOrigin",
            ["Torappu/Particles-L2D/Disturb/Disturb (AlphaBlend)"] = "disturbOrigin",
            ["Torappu/Particles-L2D/Disturb/Disturb2 (Add)"] = "disturbOrigin",
            ["Torappu/Particles-L2D/Disturb/Disturb2 (AlphaBlend)"] = "disturbOrigin",
            ["Torappu/Particles/Disturb/Disturb Anchor"] = "disturbAnchor",
            ["Torappu/Particles/Disturb/Disturb Anchor (Add)"] = "disturbAnchor",
            ["Torappu/Particles-L2D/Disturb/Disturb Anchor (AlphaBlend)"] = "disturbAnchor",
            ["Torappu/Particles/Disturb/Disturb(CustomData)"] = "disturbCd",
            ["Torappu/Particles-L2D/Disturb/Disturb(CustomData)"] = "disturbCd",
            ["Torappu/Particles/ZDistort/Disturb(CustomData)"] = "disturbCd",
            ["Torappu/Particles/Disturb/Disturb(CustomData-RT)"] = "disturbCd",
            ["Torappu/Particles/Ram/Disturb(CustomData)"] = "ramDisturbCd",
            ["Torappu/Particles-L2D/Ram/Disturb(CustomData)"] = "ramDisturbCd",
            ["Torappu/Particles/Ram/VertexDisturb(CustomData)"] = "ramDisturbCd",
            ["Torappu/Particles-L2D/Ram/VertexDisturb(CustomData)"] = "ramDisturbCd",
            ["Torappu/Particles/Ram/Add"] = "ram", ["Torappu/Particles/Ram/AlphaBlend"] = "ram",
            ["Torappu/Particles-L2D/Ram/Add"] = "ram", ["Torappu/Particles-L2D/Ram/AlphaBlend"] = "ram",
            ["Torappu/Particles/Mask/Mask (Add)"] = "mask", ["Torappu/Particles/Mask/Mask (AlphaBlend)"] = "mask",
            ["Torappu/Particles-L2D/Mask/Mask (Add)"] = "mask", ["Torappu/Particles-L2D/Mask/Mask (AlphaBlend)"] = "mask",
            ["Torappu/Particles/Rim/Rim Texture (Add)"] = "rimTex", ["Torappu/Particles/Rim/Rim Texture (AlphaBlend)"] = "rimTex",
            ["Torappu/Particles-L2D/Rim/Rim Texture (Add)"] = "rimTex",
            ["Torappu/Particles-L2D/Rim/Rim Texture (AlphaBlend)"] = "rimTex",
            ["Torappu/Particles/Rim/Rim Tint (Add)"] = "rimTint", ["Torappu/Particles/Rim/Rim Tint (AlphaBlend)"] = "rimTint",
            ["Torappu/Particles-L2D/Rim/Rim Tint (Add)"] = "rimTint",
            ["Torappu/Particles-L2D/Rim/Rim Tint (AlphaBlend)"] = "rimTint",
            ["Torappu/Particles/Flipbook(Add)"] = "flipbook", ["Torappu/Particles/Flipbook(Blend)"] = "flipbook",
            ["Torappu/Particles/Multiply"] = "multiply", ["Torappu/Particles-L2D/Multiply"] = "multiply",
        };

        static readonly List<KeyValuePair<string, string>> _fallbacks = new List<KeyValuePair<string, string>>();
        static readonly HashSet<string> _fallbackSeen = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>着色器名 → 家族（未移植 / 未知的按名字落到最近的简单家族）。</summary>
        public static string FamilyOf(object name, out bool fallback)
        {
            string s = name == null ? "" : Convert.ToString(name, CultureInfo.InvariantCulture) ?? "";
            fallback = false;
            if (BY_NAME.TryGetValue(s, out var exact)) return exact;
            string family = "basic";
            if (Regex.IsMatch(s, "Dissolve"))
                family = Regex.IsMatch(s, "CustomData") ? "dissolveCd" : Regex.IsMatch(s, "Double") ? "dissolveDouble" : "dissolve";
            if (_fallbackSeen.Add(s)) _fallbacks.Add(new KeyValuePair<string, string>(s, family));
            fallback = true;
            return family;
        }

        /// <summary>到目前为止回落过的着色器：[[名字, 家族]]（插入顺序）。</summary>
        public static List<object> FallbackLog()
        {
            var outp = new List<object>();
            foreach (var kv in _fallbacks) outp.Add(new List<object> { kv.Key, kv.Value });
            return outp;
        }

        static double Num(object v, double d) => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        public static readonly Dictionary<string, double> UNIFORM_DEFAULTS = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["_PremultiplyAlpha"] = 5, ["_Opacity"] = 1, ["_DisturbScale"] = 1, ["_MainColorACtrl"] = 1,
            ["_AlphaIntensity"] = 1, ["_RimPower"] = 3, ["_AddFactor"] = 0.5, ["_BorderWidth"] = 0.1, ["_Amount"] = 0.5,
        };

        static readonly Dictionary<string, double[]> DEFAULT_VEC = new Dictionary<string, double[]>(StringComparer.Ordinal)
        {
            ["_Rotation0"] = new[] { 1.0, 0, 0, 1 }, ["_Rotation1"] = new[] { 1.0, 0, 0, 1 },
            ["_Rotation2"] = new[] { 1.0, 0, 0, 1 }, ["_Rotation3"] = new[] { 1.0, 0, 0, 1 },
            ["_Color"] = new[] { 1.0, 1, 1, 1 },
        };

        static Dictionary<string, object> Dict(object v) => v as Dictionary<string, object>;

        /// <summary>编译一个 descriptor 材质。</summary>
        public static VfxCompiledMaterial CompileMaterial(Dictionary<string, object> m, bool lite = false)
        {
            var outp = new VfxCompiledMaterial { name = JsOr(m, "name"), shader = JsOr(m, "shader") };
            outp.family = FamilyOf(outp.shader, out var fallback);
            if (lite && (outp.family == "rimTex" || outp.family == "rimTint")) { outp.family = "basic"; fallback = true; }
            var kw = new HashSet<string>(StringComparer.Ordinal);
            if (m != null && m.TryGetValue("keywords", out var kws) && kws is List<object> kwl)
                foreach (var k in kwl) if (k is string ks) kw.Add(ks);
            if (m != null && m.TryGetValue("floats", out var fl) && fl is Dictionary<string, object> fld)
                foreach (var kv in fld)
                    if (kv.Value is double d && !double.IsNaN(d) && !double.IsInfinity(d)) outp.floats[kv.Key] = d;
            if (m != null && m.TryGetValue("colors", out var cl) && cl is Dictionary<string, object> cld)
                foreach (var kv in cld)
                    if (kv.Value is List<object> arr)
                        outp.vecs[kv.Key] = new List<double>
                        {
                            Num(arr.Count > 0 ? arr[0] : null, 0), Num(arr.Count > 1 ? arr[1] : null, 0),
                            Num(arr.Count > 2 ? arr[2] : null, 0), Num(arr.Count > 3 ? arr[3] : null, 1),
                        };
            foreach (var kv in DEFAULT_VEC)
                if (!outp.vecs.ContainsKey(kv.Key)) outp.vecs[kv.Key] = new List<double>(kv.Value);
            if (outp.family == "stdUnlit") outp.floats["_EmissionEnabled"] = kw.Contains("_EMISSION") ? 1 : 0;
            if (m != null && m.TryGetValue("textures", out var tx) && tx is Dictionary<string, object> txd)
            {
                foreach (var kv in txd)
                {
                    var t = kv.Value as Dictionary<string, object>;
                    List<double> st = null;
                    if (t != null && t.TryGetValue("st", out var stv) && stv is List<object> stl)
                    {
                        st = new List<double>();
                        foreach (var x in stl) st.Add(x is double dd ? dd : 0);
                    }
                    if (st == null) st = new List<double> { 1, 1, 0, 0 };
                    outp.vecs[kv.Key + "_ST"] = new List<double>
                    {
                        Num(st.Count > 0 ? st[0] : null, 1), Num(st.Count > 1 ? st[1] : null, 1),
                        Num(st.Count > 2 ? st[2] : null, 0), Num(st.Count > 3 ? st[3] : null, 0),
                    };
                    string tex = t != null && t.TryGetValue("tex", out var tv) ? tv as string : null;
                    string key = tex != null && !tex.StartsWith("builtin:", StringComparison.Ordinal) ? tex : null;
                    string def = t != null && t.TryGetValue("default", out var dv) ? dv as string : null;
                    if (def == null) def = Regex.IsMatch(kv.Key, "Distur|Disturb|Add|Mask") ? "black" : "white";
                    outp.textures.Add(new VfxTextureRef { name = kv.Key, key = key, def = def });
                }
            }
            var p = m != null && m.TryGetValue("passes", out var ps) && ps is List<object> pl && pl.Count > 0
                ? Dict(pl[0]) : null;
            List<object> blend = p != null && p.TryGetValue("blend", out var bv) && bv is List<object> bl ? bl : null;
            string B(int i, string dflt)
            {
                var v = blend != null && blend.Count > i ? blend[i] as string : null;
                return v != null && BLEND.ContainsKey(v) ? v : dflt;
            }
            outp.src = BLEND[B(0, "SrcAlpha")];
            outp.dst = BLEND[B(1, "OneMinusSrcAlpha")];
            outp.srcA = BLEND[B(2, "Zero")];
            outp.dstA = BLEND[B(3, "OneMinusSrcAlpha")];
            string opv = p != null && p.TryGetValue("blendOp", out var opo) ? Convert.ToString(opo, CultureInfo.InvariantCulture) : null;
            outp.op = !string.IsNullOrEmpty(opv) ? opv : "Add";
            object zt = p != null && p.TryGetValue("zTest", out var ztv) ? ztv : null;
            string zts = zt == null ? null : Convert.ToString(zt, CultureInfo.InvariantCulture);
            if (zts != null && ZTEST.ContainsKey(zts)) outp.zTest = ZTEST[zts];
            else outp.zTest = "lequal";
            object zw = p != null && p.TryGetValue("zWrite", out var zwv) ? zwv : null;
            outp.zWrite = (zw is bool zb && zb) || (zw is double zd && zd == 1);
            string cull = p != null && p.TryGetValue("cull", out var cu) ? cu as string : null;
            outp.cull = cull == "Back" || cull == "Front" ? cull : "Off";
            double cm = p != null && p.TryGetValue("colorMask", out var cmv) ? Num(cmv, 15) : 15;
            outp.colorMask = unchecked((int)cm);
            object q = m != null && m.TryGetValue("queue", out var qv) ? qv : null;
            outp.queue = q is double qd ? qd
                : q as string == "Geometry" ? 2000
                : q as string == "AlphaTest" ? 2450
                : q as string == "Overlay" ? 4000 : 3000;
            bool cvs = kw.Contains("_HGCUSTOMVERTEXSTREAM_ON") || (outp.floats.TryGetValue("_HGCustomVertexStream", out var hcv) && hcv > 0.5);
            bool weight = kw.Contains("_WEIGHT_ON") || (outp.floats.TryGetValue("_Weight", out var wt) && wt > 0.5);
            outp.defsCvs = cvs; outp.defsWeight = weight; outp.defsLite = lite;
            outp.key = outp.family + "|" + (cvs ? "1" : "0") + (weight ? "1" : "0") + (lite ? "1" : "0");
            outp.fallback = fallback;
            return outp;
        }

        /// <summary>JS 的 `m.k || ''`（保留非字符串的真值）。</summary>
        static object JsOr(Dictionary<string, object> m, string key)
        {
            object v = m != null && m.TryGetValue(key, out var vv) ? vv : null;
            if (v == null) return "";
            if (v is string s) return s.Length > 0 ? s : (object)"";
            if (v is double d) return d != 0 && !double.IsNaN(d) ? v : (object)"";
            if (v is int i) return i != 0 ? v : (object)"";
            if (v is bool b) return b ? v : (object)"";
            return v;
        }
    }
}
