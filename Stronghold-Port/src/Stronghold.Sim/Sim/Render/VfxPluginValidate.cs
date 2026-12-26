// Stronghold.Sim / Render/VfxPluginValidate.cs
//
// 逐行移植自 public/js/render/vfx/pluginFormat.js 的下一步 public/js/render/vfx/pluginValidate.js：
// 插件作者 prefab 的纯校验（服务端读取与浏览器合并共用，不进 sim 身份）。任何一条不合格都抛异常，
// 异常消息与原工程完全一致（对拍按消息比较）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class VfxPluginValidate
    {
        static readonly string[] MATERIAL_KEYS = { "name", "shader", "passes", "queue", "keywords", "floats", "colors", "textures" };
        static readonly string[] SHADERS = { "Torappu/Particles/Additive", "Torappu/Particles/Alpha Blended" };
        static readonly string[] PASS_KEYS = { "blend", "blendOp", "zTest", "zWrite", "cull", "colorMask" };
        static readonly string[] BLEND_NAMES =
        {
            "Zero", "One", "DstColor", "SrcColor", "OneMinusDstColor", "SrcAlpha", "OneMinusSrcColor",
            "DstAlpha", "OneMinusDstAlpha", "SrcAlphaSaturate", "OneMinusSrcAlpha",
        };
        static readonly string[] BLEND_OPS = { "Add", "Subtract", "ReverseSubtract", "Min", "Max" };
        static readonly string[] ZTESTS = { "Disabled", "Never", "Less", "Equal", "LessEqual", "Greater", "NotEqual", "GreaterEqual", "Always" };
        static readonly string[] CULLS = { "Off", "Front", "Back" };
        static readonly string[] NODE_KEYS =
        {
            "id", "name", "parent", "children", "active", "pos", "rot", "scale", "particleSystem",
            "particleSystemRenderer", "meshFilter", "meshRenderer", "behaviours",
        };
        static readonly string[] BEHAVIOUR_KEYS = { "class", "enabled", "fields" };
        static readonly string[] PE_FIELDS = { "_isLoop", "_maxLifetime", "_spawnLocation", "_delayToPlay", "_delayToFinish", "_rotateType" };
        static readonly string[] RENDERER_KEYS = { "m_Enabled", "renderMode", "renderAlignment", "materials", "m_SortingOrder", "m_SortingLayer" };
        static readonly string[] RENDER_MODES = { "billboard", "horizontal", "vertical" };
        static readonly string[] ALIGNS = { "view", "world", "local", "facing", "velocity" };
        static readonly string[] PS_KEYS =
        {
            "lengthInSec", "looping", "prewarm", "startDelay", "playOnAwake", "simulationSpeed",
            "moveWithTransform", "scalingMode", "InitialModule", "EmissionModule",
        };
        static readonly string[] INIT_KEYS = { "startLifetime", "startSpeed", "startSize", "startColor", "maxNumParticles" };
        static readonly string[] EM_KEYS = { "rateOverTime", "m_Bursts" };
        static readonly string[] BURST_KEYS = { "time", "countCurve", "cycleCount", "repeatInterval", "probability" };

        struct Jv
        {
            public bool has;
            public object v;
        }

        static Jv J(Dictionary<string, object> d, string k)
        {
            var j = new Jv();
            if (d != null && d.TryGetValue(k, out var v)) { j.has = true; j.v = v; }
            return j;
        }

        static bool Obj(object v) => v is Dictionary<string, object>;

        static bool Allowed(object v, string[] names)
            => v is Dictionary<string, object> d && d.Keys.All(k => Array.IndexOf(names, k) >= 0);

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static bool Scalar(object v, double lo, double hi) => Finite(v) && (double)v >= lo && (double)v <= hi;

        static bool IsInt(object v) => Finite(v) && Math.Floor((double)v) == (double)v;

        static bool Flag(Jv x)
            => !x.has || x.v is bool || (x.v is double d && (d == 0 || d == 1));

        static bool Optional(Jv x, double lo, double hi) => !x.has || Scalar(x.v, lo, hi);

        static bool OneOf(Jv x, string[] values) => !x.has || (x.v is string s && Array.IndexOf(values, s) >= 0);

        static bool ArrayOf(object v, int len, Func<object, bool> each)
            => v is List<object> l && (len <= 0 || l.Count == len) && l.All(each);

        /// <summary>先拒绝无界递归、越界数字、原型键与超长字符串。</summary>
        public static void BoundedFxJson(object value)
        {
            int left = 100000;
            void Walk(object v, int depth)
            {
                left--;
                Check(left >= 0 && depth <= 24, "effect JSON complexity limit");
                if (v is double d) Check(Finite(d) && Math.Abs(d) <= 10000, "effect number outside ±10000");
                if (v is string s) Check(s.Length <= 256, "effect string too long");
                if (v is Dictionary<string, object> o)
                {
                    foreach (var kv in o)
                    {
                        Check(kv.Key != "__proto__" && kv.Key != "prototype" && kv.Key != "constructor", "unsafe effect key");
                        Walk(kv.Value, depth + 1);
                    }
                }
                else if (v is List<object> arr)
                {
                    foreach (var x in arr) Walk(x, depth + 1);
                }
            }
            Walk(value, 0);
        }

        /// <summary>校验一个作者 prefab（不合格抛异常，消息即原因）。</summary>
        public static object ValidateFxPrefab(object dObj, Dictionary<string, object> textures)
        {
            BoundedFxJson(dObj);
            var d = dObj as Dictionary<string, object>;
            var cap = VfxPluginFormat.PLUGIN_FX_LIMITS;
            Check(Allowed(dObj, new[] { "format", "version", "key", "root", "nodes", "materials", "textures", "meshes", "refs", "clips", "stats", "bundle" })
                  && d != null && EqStr(J(d, "format"), "fx-prefab") && EqNum(J(d, "version"), 1) && VfxPluginFormat.FxId(J(d, "key").v),
                "fx-prefab version 1 required");
            var nodesJ = J(d, "nodes");
            var nodes = nodesJ.v as List<object>;
            var root = J(d, "root");
            double rootV = root.has && root.v != null ? (root.v is double rv ? rv : double.NaN) : 0;
            Check(nodes != null && nodes.Count > 0 && nodes.Count <= (int)cap["nodes"] && rootV == 0, "prefab node/root limit");
            // [ASSUMED] 第一个作者格式：只有粒子与内置 quad，没有链式效果、自定义网格或动画剪辑。
            foreach (var k in new[] { "refs", "meshes", "clips" })
            {
                var j = J(d, k);
                Check(!j.has || (j.v is List<object> l && l.Count == 0), k + " are unsupported in plugin prefabs");
            }
            var texJ = J(d, "textures");
            Check(texJ.v is List<object> tl && tl.All(t => t is string ts && textures != null && textures.ContainsKey(ts)),
                "undeclared prefab texture");
            var matsJ = J(d, "materials");
            var mats = matsJ.v as List<object>;
            Check(mats != null && mats.Count <= 16, "material limit");
            foreach (var mRaw in mats)
            {
                var m = mRaw as Dictionary<string, object>;
                Check(Allowed(mRaw, MATERIAL_KEYS) && m != null && m.TryGetValue("shader", out var sh) && sh is string shs && Array.IndexOf(SHADERS, shs) >= 0,
                    "only built-in additive/alpha particle materials");
                var mt = J(m, "textures");
                Check(Obj(mt.v) && ((Dictionary<string, object>)mt.v).Values.All(t =>
                {
                    var td = t as Dictionary<string, object>;
                    if (!Allowed(t, new[] { "tex", "st" }) || td == null) return false;
                    var tex = J(td, "tex");
                    if (!(tex.v is string texs) || textures == null || !textures.ContainsKey(texs)) return false;
                    var st = J(td, "st");
                    return !st.has || (st.v is List<object> sl && sl.Count == 4 && sl.All(Finite));
                }), "invalid material texture");
                var passes = J(m, "passes");
                Check(!passes.has || (passes.v is List<object> pl && pl.Count <= 2), "material pass limit");
                if (passes.v is List<object> passList)
                    foreach (var pRaw in passList)
                    {
                        var p = pRaw as Dictionary<string, object>;
                        var blend = J(p, "blend");
                        Check(Allowed(pRaw, PASS_KEYS)
                              && (!blend.has || (blend.v is List<object> bl && bl.Count == 4 && bl.All(v => v is string vs && Array.IndexOf(BLEND_NAMES, vs) >= 0)))
                              && OneOf(J(p, "blendOp"), BLEND_OPS) && OneOf(J(p, "zTest"), ZTESTS) && Flag(J(p, "zWrite"))
                              && OneOf(J(p, "cull"), CULLS) && Optional(J(p, "colorMask"), 0, 15),
                            "invalid material pass");
                    }
                var kw = J(m, "keywords");
                Check(!kw.has || (kw.v is List<object> kl && kl.Count <= 32 && kl.All(k => k is string)), "invalid material keywords");
                var fl = J(m, "floats");
                Check(!fl.has || (fl.v is Dictionary<string, object> fd && fd.Count <= 64 && fd.Values.All(Finite)), "invalid material floats");
                var cols = J(m, "colors");
                Check(!cols.has || (cols.v is Dictionary<string, object> cd && cd.Count <= 16
                                    && cd.Values.All(v => ArrayOf(v, 4, Finite))), "invalid material colors");
            }
            int systems = 0, particles = 0, emitters = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i] as Dictionary<string, object>;
                Check(Allowed(n, NODE_KEYS), "unsupported prefab node field");
                var id = J(n, "id");
                var parent = J(n, "parent");
                Check(EqNum(id, i)
                      && (i == 0 ? !parent.has || parent.v == null
                                 : IsInt(parent.v) && (double)parent.v >= 0 && (double)parent.v < i),
                    "nodes must be a parent-first tree");
                var children = J(n, "children");
                Check(!children.has || (children.v is List<object> cl && cl.All(c =>
                {
                    if (!IsInt(c) || (double)c <= i || (double)c >= nodes.Count) return false;
                    var cn = nodes[(int)(double)c] as Dictionary<string, object>;
                    return cn != null && EqNum(J(cn, "parent"), i);
                })), "invalid child reference");
                Check(Flag(J(n, "active")), "invalid node active flag");
                foreach (var (k, size) in new[] { ("pos", 3), ("rot", 4), ("scale", 3) })
                {
                    var j = J(n, k);
                    Check(!j.has || ArrayOf(j.v, size, Finite), "invalid " + k);
                }
                var behs = J(n, "behaviours");
                Check(!behs.has || (behs.v is List<object> bl && bl.Count <= 1 && bl.All(b =>
                {
                    var bd = b as Dictionary<string, object>;
                    return Allowed(b, BEHAVIOUR_KEYS) && bd != null && EqStr(J(bd, "class"), "ParticleEffect")
                        && Allowed(J(bd, "fields").v, PE_FIELDS);
                })), "unsupported behaviour");
                if (behs.v is List<object> behList)
                    foreach (var bRaw in behList)
                    {
                        var b = bRaw as Dictionary<string, object>;
                        var f = J(b, "fields").v as Dictionary<string, object>;
                        Check(Flag(J(b, "enabled")) && Flag(J(f, "_isLoop"))
                              && Optional(J(f, "_maxLifetime"), -1, 30) && Optional(J(f, "_delayToPlay"), 0, 30)
                              && Optional(J(f, "_delayToFinish"), 0, 30) && Optional(J(f, "_spawnLocation"), 0, 20)
                              && Optional(J(f, "_rotateType"), 0, 20), "invalid ParticleEffect fields");
                    }
                var mf = J(n, "meshFilter");
                if (mf.has)
                {
                    var mfd = mf.v as Dictionary<string, object>;
                    Check(mfd != null && EqStr(J(mfd, "builtin"), "Quad") && mfd.Count == 1, "only builtin Quad meshes");
                }
                foreach (var rRaw in new[] { J(n, "meshRenderer").v, J(n, "particleSystemRenderer").v })
                {
                    if (!Truthy(rRaw)) continue;
                    var r = rRaw as Dictionary<string, object>;
                    var rm = J(r, "materials");
                    Check(Allowed(rRaw, RENDERER_KEYS) && rm.v is List<object> rml && rml.Count <= 4 && rml.All(m2 =>
                    {
                        if (!IsInt(m2) || (double)m2 < 0 || (double)m2 >= mats.Count) return false;
                        return true;
                    }), "invalid renderer/material reference");
                    var mode = J(r, "renderMode");
                    Check(!mode.has || (mode.v is string ms && Array.IndexOf(RENDER_MODES, ms) >= 0), "unsupported particle render mode");
                    var align = J(r, "renderAlignment");
                    Check(Flag(J(r, "m_Enabled")) && (!align.has || (align.v is string als && Array.IndexOf(ALIGNS, als) >= 0))
                          && Optional(J(r, "m_SortingOrder"), -100, 100) && Optional(J(r, "m_SortingLayer"), 0, 100),
                        "invalid renderer fields");
                }
                var psJ = J(n, "particleSystem");
                if (psJ.has && Truthy(psJ.v))
                {
                    var p = psJ.v as Dictionary<string, object>;
                    var init = J(p, "InitialModule").v as Dictionary<string, object>;
                    var em = J(p, "EmissionModule").v as Dictionary<string, object>;
                    Check(Allowed(psJ.v, PS_KEYS), "unsupported particle module");
                    var pw = J(p, "prewarm");
                    var len = J(p, "lengthInSec");
                    Check((!pw.has || (pw.v is bool pb && !pb) || (pw.v is double pd && pd == 0))
                          && Finite(len.v) && (double)len.v > 0 && (double)len.v <= 30,
                        "particle duration 0–30; no prewarm");
                    Check(Flag(J(p, "looping")) && Flag(J(p, "playOnAwake")) && Optional(J(p, "startDelay"), 0, 30)
                          && Optional(J(p, "simulationSpeed"), 0, 8) && Optional(J(p, "moveWithTransform"), 0, 2)
                          && Optional(J(p, "scalingMode"), 0, 2), "invalid particle main fields");
                    var maxNum = J(init, "maxNumParticles");
                    Check(Allowed(init, INIT_KEYS) && IsInt(maxNum.v) && (double)maxNum.v >= 1 && (double)maxNum.v <= 256,
                        "particle capacity 1–256");
                    foreach (var k in new[] { "startLifetime", "startSpeed", "startSize" })
                    {
                        var s = J(init, k);
                        Check(s.has && s.v is double sv && sv >= 0 && sv <= (k == "startLifetime" ? 30 : 8),
                            "bounded scalar " + k + " required");
                    }
                    var sc = J(init, "startColor");
                    Check(ArrayOf(sc.v, 4, v => Finite(v) && (double)v >= 0 && (double)v <= 1), "RGBA color required");
                    var rate = J(em, "rateOverTime");
                    var bursts = J(em, "m_Bursts");
                    Check(Allowed(em, EM_KEYS) && Finite(rate.v) && (double)rate.v >= 0 && (double)rate.v <= 256
                          && bursts.v is List<object> brl && brl.Count <= 16, "invalid emission");
                    foreach (var bRaw in (List<object>)bursts.v)
                    {
                        var b = bRaw as Dictionary<string, object>;
                        var cc = J(b, "countCurve");
                        Check(Allowed(bRaw, BURST_KEYS) && Finite(cc.v) && (double)cc.v >= 0 && (double)cc.v <= 256
                              && (!J(b, "cycleCount").has || (IsInt(J(b, "cycleCount").v) && (double)J(b, "cycleCount").v >= 1 && (double)J(b, "cycleCount").v <= 16))
                              && Optional(J(b, "time"), 0, 30) && Optional(J(b, "repeatInterval"), 0.01, 30)
                              && Optional(J(b, "probability"), 0, 1), "invalid burst");
                    }
                    systems++;
                    particles += (int)(double)maxNum.v;
                    emitters += ((List<object>)bursts.v).Count + ((double)rate.v > 0 ? 1 : 0);
                }
            }
            Check(systems <= (int)cap["systems"] && particles <= (int)cap["particles"] && emitters <= (int)cap["emitters"],
                "particle systems/particles/emitters exceed cap");
            return dObj;
        }

        static bool EqStr(Jv x, string s) => x.has && x.v is string v && v == s;

        static bool EqNum(Jv x, double n) => x.has && x.v is double v && v == n;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }
    }
}
