// Stronghold.Sim / Render/VfxPluginFormat.cs
//
// 逐行移植自 public/js/render/vfx/pluginFormat.js：官方特效插件（表现层，§36.18）的契约限制、
// operator.fx / flipbook / plugin.fx 的校验，以及 flipbook 的帧推进（只认战斗秒，左上角图集顺序）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxPluginFormat
    {
        /// <summary>插件的规模上限（[ASSUMED]：原工程按客户端实测定的）。</summary>
        public static readonly Dictionary<string, double> PLUGIN_FX_LIMITS = new Dictionary<string, double>
        {
            ["files"] = 256, ["bytes"] = 32 * 1024 * 1024, ["jsonBytes"] = 1024 * 1024,
            ["units"] = 64, ["effects"] = 128, ["nodes"] = 64, ["systems"] = 16, ["particles"] = 1024,
            ["emitters"] = 32, ["textureSize"] = 2048, ["frames"] = 256,
        };

        /// <summary>技能 / 攻击 / 命中 / 投射物这些可以绑定的阶段。</summary>
        public static readonly string[] FX_PHASES = { "skillStart", "skillLoop", "skillEnd", "attack", "hit", "projectile" };

        static readonly string[] RESERVED = { "constructor", "prototype", "__proto__" };

        static readonly Regex ID_RE = new Regex("^[a-z0-9][a-z0-9_-]{0,95}$", RegexOptions.CultureInvariant);
        static readonly Regex PATH_RE = new Regex(@"^fx/[A-Za-z0-9_-]+(?:/[A-Za-z0-9_-]+)*\.(json|png)$", RegexOptions.CultureInvariant);
        static readonly Regex PHASE_RE = new Regex("^[A-Za-z][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);

        public static bool FxObject(object v) => v is Dictionary<string, object>;

        public static bool FxId(object v) => v is string s && ID_RE.IsMatch(s) && !RESERVED.Contains(s);

        public static bool FxPath(object v) => v is string s && PATH_RE.IsMatch(s);

        static bool Keys(Dictionary<string, object> v, string[] allowed)
            => v != null && v.Keys.All(k => Array.IndexOf(allowed, k) >= 0);

        static bool Num(object v, double min, double max)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= min && d <= max;

        static bool Integer(object v, double min, double max)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && Num(v, min, max);

        public static string FxNamespace(string id) => "plugin:" + id + ":";

        /// <summary>这个 id 是不是 owners 里某个插件的 char_x_&lt;owner&gt;_ 单位。</summary>
        public static bool OwnsFxUnit(string id, IEnumerable<string> owners)
            => owners != null && owners.Any(owner => id != null
                && id.StartsWith("char_x_" + (owner ?? "").Replace('-', '_') + "_", StringComparison.Ordinal)
                && FxId(id));

        /// <summary>record.operator.fx 的问题（空数组 = 通过）。</summary>
        public static List<string> OperatorFxProblems(Dictionary<string, object> fx)
        {
            var outp = new List<string>();
            if (fx == null) return outp;
            var allowed = new[] { "unit", "skills" };
            if (!Keys(fx, allowed) || !FxId(Get(fx, "unit")))
            {
                outp.Add("fx needs a unit key and optional skills map");
                return outp;
            }
            if (fx.TryGetValue("skills", out var skills) && skills != null)
            {
                if (!(skills is Dictionary<string, object> sm) || sm.Count > 10
                    || sm.Any(kv => !FxId(kv.Key) || !FxId(kv.Value)))
                    outp.Add("fx.skills must map at most 10 skill indices/ids to effect skill ids");
            }
            return outp;
        }

        /// <summary>一个 flipbook 的问题。</summary>
        public static List<string> FlipbookProblems(Dictionary<string, object> b)
        {
            var outp = new List<string>();
            var allowed = new[] { "image", "frames", "cols", "fps", "anchor", "scale", "blend", "loop" };
            if (!Keys(b, allowed) || !FxPath(Get(b, "image")) || !((string)Get(b, "image")).EndsWith(".png", StringComparison.Ordinal))
            {
                outp.Add("flipbook needs a PNG under fx/; unknown fields are refused");
                return outp;
            }
            if (!Integer(Get(b, "frames"), 1, 256) || !Integer(Get(b, "cols"), 1, AsNum(Get(b, "frames")))
                || !Num(Get(b, "fps"), 0.1, 60))
            {
                outp.Add("frames 1–256, cols 1–frames and fps 0.1–60 required");
            }
            if (b.TryGetValue("anchor", out var anchor))
            {
                if (!(anchor is List<object> al) || al.Count != 2 || al.Any(v => !Num(v, 0, 1)))
                    outp.Add("anchor must be [x,y] in 0–1");
            }
            var badScale = b.TryGetValue("scale", out var sc) && !Num(sc, 0.01, 8);
            var badBlend = b.TryGetValue("blend", out var bl) && !(bl is string bs && (bs == "normal" || bs == "add"));
            var badLoop = b.TryGetValue("loop", out var lp) && !(lp is bool);
            if (badScale || badBlend || badLoop) outp.Add("invalid scale, blend or loop");
            return outp;
        }

        /// <summary>plugin.fx 的问题。</summary>
        public static List<string> PluginFxProblems(Dictionary<string, object> fx, IList<string> owners)
        {
            var outp = new List<string>();
            var allowed = new[] { "index", "flipbooks", "bind", "silentPhases" };
            if (!Keys(fx, allowed)) { outp.Add("unknown fx field"); return outp; }
            if (fx.TryGetValue("index", out var index)
                && !(index is string si && si == "fx/index.json"))
                outp.Add("compiled index must be fx/index.json");
            if (fx.TryGetValue("flipbooks", out var flipbooks))
            {
                if (!(flipbooks is Dictionary<string, object> fb) || fb.Count > 128) outp.Add("at most 128 flipbooks");
                else
                    foreach (var kv in fb)
                    {
                        if (!FxId(kv.Key)) outp.Add("invalid flipbook id");
                        outp.AddRange(FlipbookProblems(kv.Value as Dictionary<string, object>).Select(s => kv.Key + ": " + s));
                    }
            }
            if (fx.TryGetValue("bind", out var bind))
            {
                if (!(bind is Dictionary<string, object> bd) || bd.Count > 64) outp.Add("at most 64 bound units");
                else
                    foreach (var kv in bd)
                    {
                        if (!OwnsFxUnit(kv.Key, owners) || !(kv.Value is Dictionary<string, object> skills) || skills.Count > 10)
                        {
                            outp.Add("invalid bound unit " + kv.Key);
                            continue;
                        }
                        foreach (var sk in skills)
                        {
                            if (!FxId(sk.Key) || !Keys(sk.Value as Dictionary<string, object>, FX_PHASES)
                                || !((Dictionary<string, object>)sk.Value).Values.All(FxId))
                                outp.Add("invalid skill binding " + kv.Key + "." + sk.Key);
                        }
                    }
            }
            if (fx.TryGetValue("silentPhases", out var silent))
            {
                if (!(silent is List<object> sl) || sl.Count > 128
                    || sl.Any(v => !(v is string s) || !PHASE_RE.IsMatch(s)))
                    outp.Add("silentPhases needs at most 128 phase names");
            }
            return outp;
        }

        /// <summary>flipbook 的精确帧边界（左上角图集顺序；尾部多余格永不显示）。</summary>
        public static Dictionary<string, object> FlipbookFrame(Dictionary<string, object> b, double seconds)
        {
            double fps = AsNum(Get(b, "fps"));
            double frames = AsNum(Get(b, "frames"));
            double cols = AsNum(Get(b, "cols"));
            bool loop = Truthy(Get(b, "loop"));
            double tick = Math.Floor(Math.Max(0, seconds) * fps + 1e-9);
            if (!loop && tick >= frames) return null;
            double frame = tick % frames;
            double rows = Math.Ceiling(frames / cols);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["frame"] = frame, ["col"] = frame % cols, ["row"] = Math.Floor(frame / cols), ["rows"] = rows,
                ["u"] = (frame % cols) / cols, ["v"] = Math.Floor(frame / cols) / rows,
            };
        }

        /// <summary>这份格式贡献的能力表面（工具 / 文档用）。</summary>
        public static List<object> PluginFxSurface()
            => new[]
            {
                "record.operator.fx", "overlay.fx.index", "overlay.fx.flipbooks", "overlay.fx.bind",
                "overlay.fx.silentPhases", "dsl.fx.plugin",
            }.Select(name => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = name, ["group"] = "effects", ["stability"] = "stable", ["since"] = "0.3.1",
                ["anchor"] = "public/js/render/vfx/pluginFormat.js#pluginFxProblems",
            }).ToList();

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static double AsNum(object v) => v is double d ? d : 0;

        /// <summary>JS 的真值判断（数字 0/NaN、空字符串、null/false 为假，其余为真）。</summary>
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
