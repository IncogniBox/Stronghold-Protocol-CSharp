// Stronghold.Sim / Content/PluginSkillSpec.cs
//
// 逐行移植自原工程 shared/plugins/skillSpec.js + dataUtils.js 的 JSON 子集（P1b）：
// JSON SkillSpec 的模式校验与 JSON → SkillSpec 转换。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class PluginProblem
    {
        public string code;
        public string path;
        public string message;
    }

    public static class PluginData
    {
        public static bool Object(object v) => v is Dictionary<string, object>;
        public static bool Own(object v, string k) => v is Dictionary<string, object> d && d.ContainsKey(k);
        public static bool Forbidden(string k) => k == "__proto__" || k == "prototype" || k == "constructor";
        public static PluginProblem Problem(string code, string path, string message)
            => new PluginProblem { code = code, path = path, message = message };

        public static string Namespace(string id) => (id ?? "").Replace("-", "_");

        /// <summary>检查一遍 JSON：函数 / 原型键 / 过深嵌套 / 非有限数都不是数据。</summary>
        public static List<PluginProblem> JsonProblems(object value, string path = "", bool bounded = true)
        {
            var outp = new List<PluginProblem>();
            var stack = new Stack<(object v, string p, int depth, bool leave)>();
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            stack.Push((value, path, 0, false));
            while (stack.Count > 0 && outp.Count < 32)
            {
                var (v, p, depth, leave) = stack.Pop();
                if (leave) { seen.Remove(v); continue; }
                if (depth > 64) { outp.Add(Problem("PLUGIN_DATA_LIMIT", p, "JSON nesting exceeds 64")); continue; }
                if (v is double d)
                {
                    if (double.IsNaN(d) || double.IsInfinity(d) || (bounded && Math.Abs(d) > 1e9))
                        outp.Add(Problem("PLUGIN_DATA_NUMBER", p, "number must be finite and within ±1e9"));
                }
                else if (v != null && v is Dictionary<string, object> || v is List<object>)
                {
                    if (seen.Contains(v)) { outp.Add(Problem("PLUGIN_DATA_TYPE", p, "cyclic or shared object; JSON required")); continue; }
                    seen.Add(v);
                    stack.Push((v, p, depth, true));
                    if (v is Dictionary<string, object> dict)
                        foreach (var k in dict.Keys)
                        {
                            if (Forbidden(k)) outp.Add(Problem("PLUGIN_DATA_PATH", p + "." + k, "prototype keys are forbidden"));
                            else stack.Push((dict[k], p + "." + k, depth + 1, false));
                        }
                    else if (v is List<object> list)
                        for (int i = 0; i < list.Count; i++)
                            stack.Push((list[i], p + "." + i, depth + 1, false));
                }
                else if (!(v is string) && !(v is bool) && !(v is int) && v != null)
                    outp.Add(Problem("PLUGIN_DATA_TYPE", p, "JSON value required"));
            }
            return outp;
        }

        sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }

    public static class PluginSkillSpec
    {
        public static readonly string[] MOD_KEYS =
        {
            "atkFlat", "atkPct", "atkFinal", "defFlat", "defPct", "hpFlat", "hpPct", "resFlat", "aspd", "batPct", "blockCnt",
            "rangeExtend", "defIgnoreFlat", "defIgnorePct", "resIgnoreFlat", "resIgnorePct", "dodgePhys", "dodgeArts",
            "spRecoveryFlat", "maxTargets", "taunt", "hpRegen", "hpRegenRatio", "spCostFlat", "moveFlat", "massFlat",
            "blockRadiusScale", "atkMul", "defMul", "hpMul", "resMul", "moveMul", "dmgDealtMul", "dmgTakenMul", "physTakenMul",
            "artsTakenMul", "trueTakenMul", "elemTakenMul", "elementalTakenMul", "healingDealtMul", "healingTakenMul",
            "spRecoveryMul", "costMul", "redeployMul", "atkScaleMul", "physDealtMul", "artsDealtMul",
        };

        public static readonly string[] FLAG_KEYS =
        {
            "stun", "freeze", "sleep", "silence", "disarm", "stealth", "invulnerable", "unblockable", "levitate", "fear",
            "cold", "reveal", "bind", "noHeal", "untargetable", "blockFly", "noMove", "noSp", "burstLock", "hidden",
            "noBlock", "tremble", "hitCount", "hitCountArts", "attract", "float", "noDisplace", "isolated", "camou", "liftoff",
            "selfBound", "healFree", "stealthOff", "exile", "groundbind",
        };

        static Dictionary<string, object> S(params object[] kv) => KitShared.M(kv);
        static List<object> L(params object[] xs) => KitShared.L(xs);

        static Dictionary<string, object> Enums(string s)
            => S("enum", s.Split(' ').Select(x => (object)x).ToList());

        static Dictionary<string, object> Shape(Dictionary<string, object> properties, params string[] required)
            => S("type", "object", "properties", properties, "required", required.Cast<object>().ToList(), "additionalProperties", false);

        static Dictionary<string, object> Num(double min, double max) => S("type", "number", "minimum", min, "maximum", max);
        static Dictionary<string, object> CountSchema() => S("type", "integer", "minimum", 1.0, "maximum", 100.0);
        static Dictionary<string, object> Bool() => S("type", "boolean");

        public static readonly Dictionary<string, object> GRID_SCHEMA = S(
            "type", "array", "maxItems", 1024.0,
            "items", S("type", "array", "minItems", 2.0, "maxItems", 2.0,
                "items", S("type", "integer", "minimum", -64.0, "maximum", 64.0)));

        public static readonly Dictionary<string, object> MODS_SCHEMA = Shape(
            MOD_KEYS.ToDictionary(k => k, _ => (object)Num(-1e9, 1e9), StringComparer.Ordinal));

        static Dictionary<string, object> FlagsSchema()
            => Shape(FLAG_KEYS.ToDictionary(k => k, _ => (object)Bool(), StringComparer.Ordinal));

        static Dictionary<string, object> RuleSchema()
            => Enums("DEFAULT SKILL_RANGE ACTIVE_RANGE TAKE_DAMAGE SP_FULL ALWAYS CUSTOM_RANGE SEARCH MLYSS_WTRMAN GDGLOW_SKILL_2 AUTO_STOP NEVER MANUAL");

        static Dictionary<string, object> TriggerSchema()
            => S("anyOf", L(RuleSchema(), Shape(S(
                "rule", RuleSchema(), "grid", GRID_SCHEMA, "allies", Bool(),
                "hpAtMost", S("type", "number", "minimum", 0.0, "maximum", 1.0), "enemies", Bool()), "rule")));

        static Dictionary<string, object> TargetingSchema()
            => Shape(S(
                "maxTargets", CountSchema(), "rangeGrid", GRID_SCHEMA,
                "rangeExtend", S("type", "integer", "minimum", 0.0, "maximum", 64.0),
                "priority", Enums("default fly ranged lowDef highDef lowestHp highestHp lowestHpRatio highestAtk boss elite notBurst ground heaviest nearest farthest"),
                "allInRange", Bool(), "canHitFly", Bool(), "noRangeExtend", Bool(), "showOwnRange", Bool()));

        static Dictionary<string, object> OnHitStatusSchema()
            => Shape(S(
                "key", Enums("stun freeze cold sleep slow sluggish bind fragile artsFragile physFragile elemFragile silence fear tremble disarm stealth camou reveal invulnerable levitate groundbind palsy taunt weaken resist"),
                "duration", Num(0, 1e9), "value", Num(-1e9, 1e9)), "key", "duration");

        static Dictionary<string, object> AttackSchema()
            => Shape(S(
                "dmgType", Enums("phys arts true heal elemental"),
                "atkScale", Num(0, 1e9), "healScale", Num(0, 1e9),
                "splashRadius", Num(0, 1e9), "splashScale", Num(0, 1e9),
                "hits", CountSchema(), "funnelMul", Num(0, 1e9), "funnelBodyHits", CountSchema(),
                "projectile", Enums("none beam arrow bolt bomb lob orb drone boomerang"),
                "maxTargets", CountSchema(), "dmgMul", Num(0, 1e9),
                "chain", Shape(S("count", CountSchema(),
                    "falloff", S("type", "number", "minimum", 0.0, "maximum", 1.0),
                    "radius", Num(0, 1e9), "sluggish", Num(0, 1e9))),
                "heal", Shape(S("mode", Enums("single multi chain all"), "count", CountSchema(),
                    "falloff", S("type", "number", "minimum", 0.0, "maximum", 1.0),
                    "hpAtMost", S("type", "number", "minimum", 0.0, "maximum", 1.0))),
                "onHitStatus", OnHitStatusSchema()));

        public static readonly Dictionary<string, object> SKILL_SPEC_SCHEMA = Shape(S(
            "kind", Enums("duration ammo instant charges passive toggle"),
            "activateOnDeploy", Bool(),
            "duration", Num(0, 1e9), "ammo", CountSchema(), "spCost", Num(0, 1e9), "initSp", Num(0, 1e9),
            "charges", CountSchema(), "spType", Enums("time attack hurt none"),
            "trigger", TriggerSchema(),
            "heal", Bool(), "mods", MODS_SCHEMA, "flags", FlagsSchema(),
            "targeting", TargetingSchema(),
            "attack", AttackSchema()), "kind");

        static bool Fin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static double D(object v, double d) => v is double x ? x : d;

        /// <summary>
        /// JS `Object.prototype` 的自有属性名。模式里的 `s.properties?.[k]` 在 k 是这些名字时会命中原型链上的
        /// 函数/访问器（真值），`matchesSchema(v[k], fn)` 又因为对方没有 `type` 而恒为 true —— 所以这些键在
        /// JS 的 additionalProperties:false 判断里被**放行**（jsonProblems 仍会点名 prototype 键）。照搬。
        /// </summary>
        static readonly HashSet<string> JS_OBJECT_PROTO = new HashSet<string>(StringComparer.Ordinal)
        {
            "constructor", "__defineGetter__", "__defineSetter__", "hasOwnProperty",
            "__lookupGetter__", "__lookupSetter__", "isPrototypeOf", "propertyIsEnumerable",
            "toString", "valueOf", "__proto__", "toLocaleString",
        };

        /// <summary>这个 JSON 子集的模式解释器。</summary>
        public static bool MatchesSchema(object v, Dictionary<string, object> s)
        {
            if (s == null) return true;
            if (s.TryGetValue("anyOf", out var anyOf) && anyOf is List<object> al)
                return al.OfType<Dictionary<string, object>>().Any(x => MatchesSchema(v, x));
            if (s.TryGetValue("enum", out var en) && en is List<object> el) return el.Any(x => Equals(x, v));
            string type = s.TryGetValue("type", out var tv) ? tv as string : null;
            if (type == "object")
            {
                if (!(v is Dictionary<string, object> obj)) return false;
                if (s.TryGetValue("required", out var req) && req is List<object> rl)
                    foreach (var k in rl) if (!obj.ContainsKey(Convert.ToString(k) ?? "")) return false;
                double minP = D(s.TryGetValue("minProperties", out var mp) ? mp : null, 0);
                if (obj.Count < minP) return false;
                var props = s.TryGetValue("properties", out var pv) ? pv as Dictionary<string, object> : null;
                bool extraForbidden = s.TryGetValue("additionalProperties", out var av) && av is bool ab && !ab;
                foreach (var kv in obj)
                {
                    if (props != null && props.TryGetValue(kv.Key, out var ps))
                    {
                        if (!(ps is Dictionary<string, object> psd) || !MatchesSchema(kv.Value, psd)) return false;
                    }
                    else if (extraForbidden && !JS_OBJECT_PROTO.Contains(kv.Key)) return false;
                }
                return true;
            }
            if (type == "array")
            {
                if (!(v is List<object> list)) return false;
                double minI = D(s.TryGetValue("minItems", out var mi) ? mi : null, 0);
                double maxI = D(s.TryGetValue("maxItems", out var ma) ? ma : null, double.PositiveInfinity);
                if (list.Count < minI || list.Count > maxI) return false;
                var items = s.TryGetValue("items", out var iv) ? iv as Dictionary<string, object> : null;
                return list.All(x => items == null || MatchesSchema(x, items));
            }
            if (type == "number" || type == "integer")
            {
                if (!Fin(v)) return false;
                double n = (double)v;
                if (type == "integer" && n != Math.Floor(n)) return false;
                double min = D(s.TryGetValue("minimum", out var mn) ? mn : null, double.NegativeInfinity);
                double max = D(s.TryGetValue("maximum", out var mx) ? mx : null, double.PositiveInfinity);
                return n >= min && n <= max;
            }
            if (type == "null") return v == null;
            if (type == "string")
            {
                if (!(v is string str)) return false;
                double minL = D(s.TryGetValue("minLength", out var ml) ? ml : null, 0);
                double maxL = D(s.TryGetValue("maxLength", out var mlx) ? mlx : null, double.PositiveInfinity);
                if (str.Length < minL || str.Length > maxL) return false;
                if (s.TryGetValue("pattern", out var pat) && pat is string p)
                    return System.Text.RegularExpressions.Regex.IsMatch(str, JsPattern(p));
                return true;
            }
            if (type == null) return true;
            if (type == "boolean") return v is bool;
            return false;
        }

        /// <summary>JSON Schema 的 pattern 是未锚定的 JS 正则：把末尾的 `$` 换成 `\z`（JS 的 `$` 只匹配输入末尾）。</summary>
        static string JsPattern(string p)
            => p.EndsWith("$", System.StringComparison.Ordinal) && !p.EndsWith("\\$", System.StringComparison.Ordinal)
                ? p.Substring(0, p.Length - 1) + "\\z" : p;

        public static List<PluginProblem> ValidateSkillSpec(object spec, string path = "skillSpec")
        {
            var problems = PluginData.JsonProblems(spec, path);
            if (!MatchesSchema(spec, SKILL_SPEC_SCHEMA))
                problems.Add(PluginData.Problem("PLUGIN_SKILL_SPEC", path, "unknown, missing or ill-typed JSON SkillSpec field (SIM §7.3)"));
            return problems;
        }

        static double? NumOrNull(object v) => v is double d ? d : (double?)null;

        /// <summary>JSON SkillSpec → 引擎的 SkillSpec（JSON 里的 attack 保持字典，由 Ai 解析）。</summary>
        public static SkillSpec ToSkillSpec(Dictionary<string, object> json)
        {
            var s = new SkillSpec();
            if (json == null) return s;
            s.kind = json.TryGetValue("kind", out var k) ? k as string : null;
            s.activateOnDeploy = Json.Truthy(json.TryGetValue("activateOnDeploy", out var aod) ? aod : null);
            s.duration = json.TryGetValue("duration", out var du) ? du : null;
            s.ammo = json.TryGetValue("ammo", out var am) ? am : null;
            s.spCost = json.TryGetValue("spCost", out var sc) ? sc : null;
            s.initSp = json.TryGetValue("initSp", out var isp) ? isp : null;
            s.charges = json.TryGetValue("charges", out var ch) ? ch : null;
            s.spType = json.TryGetValue("spType", out var spt) ? spt as string : null;
            s.heal = json.TryGetValue("heal", out var he) ? Json.Truthy(he) : (bool?)null;
            s.mods = json.TryGetValue("mods", out var mo) ? mo as Dictionary<string, object> : null;
            s.flags = json.TryGetValue("flags", out var fl) ? fl as Dictionary<string, object> : null;
            if (json.TryGetValue("trigger", out var tr))
            {
                if (tr is string rule) s.trigger = rule;
                else if (tr is Dictionary<string, object> td)
                    s.trigger = new TriggerSpec
                    {
                        rule = td.TryGetValue("rule", out var r) ? r as string : null,
                        grid = td.TryGetValue("grid", out var g) ? g : null,
                        allies = Json.Truthy(td.TryGetValue("allies", out var al) ? al : null),
                        enemies = Json.Truthy(td.TryGetValue("enemies", out var en) ? en : null),
                        hpAtMost = td.TryGetValue("hpAtMost", out var hp) ? hp : null,
                    };
            }
            if (json.TryGetValue("targeting", out var tg) && tg is Dictionary<string, object> tgd)
            {
                s.targeting = new TargetingSpec
                {
                    maxTargets = tgd.TryGetValue("maxTargets", out var mt) ? mt : null,
                    rangeGrid = tgd.TryGetValue("rangeGrid", out var rg) ? rg : null,
                    rangeExtend = tgd.TryGetValue("rangeExtend", out var re) ? re : null,
                    priority = tgd.TryGetValue("priority", out var pr) ? pr : null,
                    allInRange = tgd.TryGetValue("allInRange", out var air) ? air : null,
                    canHitFly = tgd.TryGetValue("canHitFly", out var chf) ? chf : null,
                    noRangeExtend = Json.Truthy(tgd.TryGetValue("noRangeExtend", out var nre) ? nre : null),
                    showOwnRange = Json.Truthy(tgd.TryGetValue("showOwnRange", out var sor) ? sor : null),
                };
            }
            if (json.TryGetValue("attack", out var at) && at is Dictionary<string, object> atd)
            {
                var attack = new Dictionary<string, object>(atd, StringComparer.Ordinal);
                if (atd.TryGetValue("onHitStatus", out var ohs) && ohs is Dictionary<string, object> ohd)
                {
                    attack["onHitStatus"] = new HitStatusSpec
                    {
                        key = ohd.TryGetValue("key", out var hk) ? hk as string : null,
                        duration = NumOrNull(ohd.TryGetValue("duration", out var hd) ? hd : null) ?? 0,
                        value = NumOrNull(ohd.TryGetValue("value", out var hv) ? hv : null),
                    };
                }
                s.attack = attack;
            }
            return s;
        }
    }
}
