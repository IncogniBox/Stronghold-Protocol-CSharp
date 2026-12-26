// Stronghold.Sim / Render/VfxSkills.cs
//
// public/js/render/vfx/skills.js 里可独立搬的公共部分：能力事件表 / 事件号 / 挂点类型。
// skills.js 本体（115KB 的技能计划）按导出切片后续推进。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxSkills
    {
        /// <summary>能力事件名 → 编号（index.json 的原样写法）。</summary>
        public static readonly Dictionary<string, double> ABILITY_EVENTS = new Dictionary<string, double>
        {
            ["ON_ATTACHED"] = 0, ["ON_DETACHED"] = 1, ["ON_CAST_START"] = 2, ["ON_CAST_END"] = 3,
            ["ON_SPELL_ON"] = 4, ["ON_SPELL_END"] = 5, ["ON_ATTACK_FINISH"] = 6,
            ["ON_ATTACK_CHECK_POINT"] = 7, ["ON_OVERLOAD"] = 8,
        };

        static readonly Regex SPECIAL_RE = new Regex("^SPECIAL_(\\d+)$", RegexOptions.CultureInvariant);

        static readonly Dictionary<string, double> FIXED = new Dictionary<string, double>
        {
            ["FOOT"] = 0, ["HIT"] = 1, ["MUZZLE"] = 2, ["HEAD"] = 3, ["UI"] = 4,
            ["SPECIAL_0"] = 5, ["SPECIAL_1"] = 6, ["GROUND"] = 7, ["SPECIAL_2"] = 8, ["SPECIAL_3"] = 9,
        };

        /// <summary>能力事件（ABILITY_EVENTS 的名字或数字）→ 编号；缺失或未知 null。</summary>
        public static double? EventNum(object e)
        {
            if (e is double d && !double.IsNaN(d) && !double.IsInfinity(d) && System.Math.Floor(d) == d) return d;
            if (e is string s && ABILITY_EVENTS.TryGetValue(s, out var n)) return n;
            return null;
        }

        /// <summary>挂点名 → MountPointType 数字（SPECIAL_4…SPECIAL_23 → 10…29）；未知 null。</summary>
        public static double? MountPointType(object name)
        {
            if (!(name is string s) || s.Length == 0) return null;
            if (FIXED.TryGetValue(s, out var fixedVal)) return fixedVal;
            var m = SPECIAL_RE.Match(s);
            if (!m.Success) return null;
            double n = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            return n >= 4 && n <= 23 ? n + 6 : null;
        }

        /// <summary>一个空的技能计划（skills.js emptyPlan）。</summary>
        public static Dictionary<string, object> EmptyPlan(object unitKey, object skillId)
        {
            List<object> L() => new List<object>();
            return new Dictionary<string, object>(System.StringComparer.Ordinal)
            {
                ["unitKey"] = unitKey, ["skillId"] = skillId, ["mode"] = null, ["modeName"] = null, ["kind"] = null,
                ["rootClass"] = null, ["projectiles"] = L(),
                ["start"] = L(), ["loop"] = L(), ["end"] = L(), ["ready"] = L(), ["range"] = L(), ["attacks"] = L(),
                ["each"] = new Dictionary<string, object>(System.StringComparer.Ordinal)
                {
                    ["cast"] = L(), ["hit"] = new List<object> { L() },
                },
                ["trigger"] = L(), ["triggers"] = L(), ["targets"] = L(), ["pulse"] = L(), ["unmapped"] = L(), ["cond"] = L(),
            };
        }

        /// <summary>计划能播的每个效果键（含 slots）——预载用。</summary>
        public static List<object> PlanKeys(Dictionary<string, object> plan)
        {
            var outp = new List<object>();
            void Add(object entry)
            {
                if (!Truthy(entry)) return;
                var e = entry as Dictionary<string, object>;
                if (!outp.Contains(Get(e, "key"))) outp.Add(Get(e, "key"));
                if (Get(e, "slots") is List<object> slots)
                    foreach (var s in slots) if (Truthy(s) && !outp.Contains(s)) outp.Add(s);
            }
            foreach (var g in new[] { "start", "loop", "end", "ready", "range", "trigger", "targets" })
                foreach (var e in Get(plan, g) as List<object> ?? new List<object>()) Add(e);
            foreach (var aRaw in Get(plan, "attacks") as List<object> ?? new List<object>())
            {
                var a = aRaw as Dictionary<string, object>;
                foreach (var listKey in new[] { "cast", "range", "aim" })
                    foreach (var e in Get(a, listKey) as List<object> ?? new List<object>()) Add(e);
                foreach (List<object> g in Get(a, "hit") as List<object> ?? new List<object>())
                    foreach (var e in g) Add(e);
            }
            var each = Get(plan, "each") as Dictionary<string, object>;
            foreach (var e in Get(each, "cast") as List<object> ?? new List<object>()) Add(e);
            foreach (List<object> g in Get(each, "hit") as List<object> ?? new List<object>())
                foreach (var e in g) Add(e);
            foreach (var e in Get(plan, "pulse") as List<object> ?? new List<object>()) Add(e);
            foreach (var e in Get(plan, "cond") as List<object> ?? new List<object>()) Add(e);
            return outp;
        }

        internal static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        internal static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        internal static bool IsObj(object v) => v is Dictionary<string, object>;

        internal static string Lc(object k) => k is string s && s.Length > 0 ? s.ToLowerInvariant() : null;

        internal static int? IntOf(object v)
        {
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && System.Math.Floor(d) == d) return (int)d;
            return null;
        }

        /// <summary>JS 的 String(v)（用作对象键时）：null → "null"、数字按不变文化、布尔小写。</summary>
        internal static string StrKey(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is double d) return d == System.Math.Floor(d) && !double.IsInfinity(d)
                ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            if (v is bool b) return b ? "true" : "false";
            return System.Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }

        static readonly System.Text.RegularExpressions.Regex SUFFIX_RE =
            new System.Text.RegularExpressions.Regex("_\\d+$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        static readonly System.Text.RegularExpressions.Regex BRACKET_RE =
            new System.Text.RegularExpressions.Regex("\\[\\d+\\]$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        static readonly System.Text.RegularExpressions.Regex CHAR_RE =
            new System.Text.RegularExpressions.Regex("^char_\\d+_(.+)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>候选 id 里的 index 单位键（去重、丢掉 `_&lt;n&gt;` 后缀），或 null。</summary>
        public static string UnitKeyOf(Dictionary<string, object> idx, object cands)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            if (units == null) return null;
            IEnumerable<object> list = cands is List<object> l ? l : new List<object> { cands };
            foreach (var cRaw in list)
            {
                if (!(cRaw is string c) || c.Length == 0) continue;
                if (units.ContainsKey(c)) return c;
                var baseK = SUFFIX_RE.Replace(c, "");
                if (baseK != c && units.ContainsKey(baseK)) return baseK;
            }
            return null;
        }

        /// <summary>技能记录可能的 index 技能 id（prefabId、skillId；小写、去掉 [n] 后缀）。</summary>
        public static List<string> SkillIdsOf(Dictionary<string, object> srec)
        {
            var outp = new List<string>();
            foreach (var raw in new[] { Get(srec, "prefabId"), Get(srec, "skillId") })
            {
                var k = Lc(raw);
                if (k == null) continue;
                foreach (var x in new[] { k, BRACKET_RE.Replace(k, "") })
                    if (!outp.Contains(x)) outp.Add(x);
            }
            return outp;
        }

        /// <summary>token 记录从 owners' variants 里取完整技能记录；拿不到 null。</summary>
        public static Dictionary<string, object> TokenSkillRecord(Dictionary<string, object> rec, double? skillIndex)
        {
            var all = new List<Dictionary<string, object>>();
            if (Get(rec, "variants") is Dictionary<string, object> variants)
                foreach (var vRaw in variants.Values)
                {
                    var v = vRaw as Dictionary<string, object>;
                    if (!IsObj(v)) continue;
                    if (Get(v, "skill") is Dictionary<string, object> sk) all.Add(sk);
                    if (Get(v, "bySkill") is Dictionary<string, object> bySkill)
                        foreach (var bRaw in bySkill.Values)
                        {
                            var b = bRaw as Dictionary<string, object>;
                            if (Get(b, "skill") is Dictionary<string, object> bs) all.Add(bs);
                        }
                }
            var typed = all.Where(s => Get(s, "skillType") is string).ToList();
            var want = IntOf(skillIndex);
            if (want.HasValue)
            {
                var hit = typed.FirstOrDefault(x => IntOf(Get(x, "index")) == want.Value);
                if (hit != null) return hit;
            }
            var top = Get(rec, "skill") as Dictionary<string, object>;
            if (top == null) return null;
            var ids = SkillIdsOf(top);
            var same = typed.FirstOrDefault(x => SkillIdsOf(x).Any(k => ids.Contains(k)));
            if (same == null) return null;
            var outp = new Dictionary<string, object>(top, System.StringComparer.Ordinal);
            foreach (var k in new[] { "skillType", "durationType", "duration", "spType" })
                outp[k] = Get(same, k);
            return outp;
        }

        /// <summary>单位作战用的技能记录：rec.skills[index]，否则 rec.skill（token 记录先走 variants）。</summary>
        public static Dictionary<string, object> SkillRecordOf(Dictionary<string, object> rec, double? skillIndex)
        {
            if (!IsObj(rec)) return null;
            if (IsObj(Get(rec, "variants")) && Get(rec, "skill") is Dictionary<string, object> sk0
                && !(Get(sk0, "skillType") is string))
            {
                var t = TokenSkillRecord(rec, skillIndex);
                if (t != null) return t;
            }
            var list = Get(rec, "skills") as List<object> ?? new List<object>();
            var want = IntOf(skillIndex);
            if (want.HasValue)
            {
                var s = list.Select(x => x as Dictionary<string, object>)
                    .FirstOrDefault(x => x != null && IntOf(Get(x, "index")) == want.Value);
                if (s != null) return s;
                var own = Get(rec, "skill") as Dictionary<string, object>;
                var ownIndex = Get(own, "index");
                if (own != null && (ownIndex == null || IntOf(ownIndex) == want.Value)) return own;
                return null;
            }
            var single = Get(rec, "skill") as Dictionary<string, object>;
            if (single != null) return single;
            return list.Select(x => x as Dictionary<string, object>)
                .FirstOrDefault(x => x != null && Truthy(Get(x, "isDefault")));
        }

        /// <summary>resolveSkill 的入参。</summary>
        public sealed class ResolveOpts
        {
            public Dictionary<string, object> info, rec;
            public string unitKey;
            public double? skillIndex;
        }

        /// <summary>一个作战单位的官方技能（resolveSkill）。</summary>
        public static Dictionary<string, object> ResolveSkill(Dictionary<string, object> idx, ResolveOpts o)
        {
            o = o ?? new ResolveOpts();
            var outd = new Dictionary<string, object>(System.StringComparer.Ordinal)
            {
                ["unitKey"] = null, ["skillId"] = null, ["skill"] = null, ["via"] = null, ["reason"] = null,
            };
            var units = Get(idx, "units") as Dictionary<string, object>;
            var requested = Get(Get(o.rec, "fx") as Dictionary<string, object>, "unit");
            var mappedUnit = requested is string rs && units != null && units.ContainsKey(rs) ? rs : null;
            object charId = Get(o.rec, "charId");
            object diyCharId = Get(Get(o.info, "diy") as Dictionary<string, object>, "charId");
            if (!Truthy(charId)) charId = diyCharId;
            string pluginUnit = null;
            var pluginUnits = Get(idx, "pluginUnits") as Dictionary<string, object>;
            if (pluginUnits != null && pluginUnits.TryGetValue(StrKey(charId), out var pu) && pu is string pus) pluginUnit = pus;
            var key = mappedUnit;
            if (key == null && Truthy(pluginUnit)) key = pluginUnit;
            if (key == null && !string.IsNullOrEmpty(o.unitKey)) key = o.unitKey;
            if (key == null)
                key = UnitKeyOf(idx, new List<object> { diyCharId, Get(o.info, "spine"), Get(o.rec, "charId"), Get(o.info, "defId") });
            outd["unitKey"] = key;
            if (key == null) { outd["reason"] = "no-unit"; return outd; }
            var unit = units != null && units.TryGetValue(key, out var uv) ? uv as Dictionary<string, object> : null;
            var kind = Get(unit, "kind") as string;
            var index = o.skillIndex.HasValue ? IntOf(o.skillIndex)
                : IntOf(Get(Get(o.info, "diy") as Dictionary<string, object>, "skillIndex")) is int di ? di
                : IntOf(Get(o.info, "skillIndex"));
            var unitSkills = Get(unit, "skills") as Dictionary<string, object>;
            var idxSkills = Get(idx, "skills") as Dictionary<string, object>;
            Dictionary<string, object> Find(string id)
            {
                if (id == null) return null;
                if (unitSkills != null && unitSkills.TryGetValue(id, out var a) && Truthy(a)) return a as Dictionary<string, object>;
                if (idxSkills != null && idxSkills.TryGetValue(id, out var b) && Truthy(b)) return b as Dictionary<string, object>;
                return null;
            }
            var srec = SkillRecordOf(o.rec, index);
            var mapping = mappedUnit != null && mappedUnit == key ? Get(o.rec, "fx") is Dictionary<string, object> fx0
                ? Get(fx0, "skills") as Dictionary<string, object> : null : null;
            object mapped = null;
            if (mapping != null)
            {
                var key1 = index.HasValue ? StrKey((double)index.Value) : StrKey(Get(srec, "index"));
                if (!mapping.TryGetValue(key1, out mapped))
                {
                    if (!mapping.TryGetValue(StrKey(Get(srec, "skillId")), out mapped))
                        mapping.TryGetValue(StrKey(Get(srec, "prefabId")), out mapped);
                }
            }
            if (mapped is string ms && Find(ms) != null)
            {
                outd["skillId"] = ms; outd["skill"] = Find(ms); outd["via"] = "plugin";
                return outd;
            }
            var ns = key.StartsWith("plugin:", StringComparison.Ordinal) ? key.Substring(0, key.LastIndexOf(':') + 1) : "";
            foreach (var id0 in SkillIdsOf(srec).SelectMany(id => ns.Length > 0 ? new[] { ns + id, id } : new[] { id }))
            {
                var s = Find(id0);
                if (s != null) { outd["skillId"] = id0; outd["skill"] = s; outd["via"] = "record"; return outd; }
            }
            var m = CHAR_RE.Match(key);
            if (srec == null && m.Success && index.HasValue)
            {
                var id = "skchr_" + m.Groups[1].Value + "_" + (index.Value + 1);
                var s = Find(id);
                if (s != null) { outd["skillId"] = id; outd["skill"] = s; outd["via"] = "name"; return outd; }
            }
            var ownKeys = unitSkills?.Keys.ToList() ?? new List<string>();
            if (srec == null && kind == "token" && ownKeys.Count == 1)
            {
                outd["skillId"] = ownKeys[0]; outd["skill"] = unitSkills[ownKeys[0]]; outd["via"] = "only";
                return outd;
            }
            outd["skillId"] = SkillIdsOf(srec).FirstOrDefault();
            outd["reason"] = kind == "enemy" || Get(o.info, "side") as string == "enemy" ? "enemy-skill"
                : kind == "token" ? "token-skill" : srec != null ? "not-in-index" : "no-skill";
            return outd;
        }
    }
}
