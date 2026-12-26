// Stronghold.Sim / Sim/Render/VfxTalents.cs
//
// public/js/render/vfx/talents.js：单位的天赋/能力作为 binding（talentBindings），以及 nodeUses / activeTalentKeys /
// triggerKinds / formModes / toggleOn / bindingKeys / bindable。计划本身走 VfxSkillPlan.PlanUses。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    public static class VfxTalents
    {
        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static string JsStr(object v) => StrKey(v);

        static string JsStrOr(object v, string dflt) => Truthy(v) ? JsStr(v) : dflt;

        /// <summary>JS 的 Number(v)；键缺失时是 NaN（null 是 0）。</summary>
        static double RawNum(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? JsNum(v) : double.NaN;

        static double JsNum(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>JS 的 `(v | 0)`（ToInt32）。</summary>
        static int ToInt32(object v)
        {
            var d = JsNum(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d) % 4294967296.0;
            if (d < 0) d += 4294967296.0;
            return (int)(d >= 2147483648.0 ? d - 4294967296.0 : d);
        }

        /// <summary>JS 的严格字符串比较（undefined/null 都不等于任何字符串）。</summary>
        static bool StrEq(object a, object b) => a is string sa && b is string sb && sa == sb;

        /// <summary>use 的字段属于哪个类（'RebornTalent._buffs' → RebornTalent）。</summary>
        static string FromClass(Dictionary<string, object> u)
        {
            var from = Get(u, "from") as string;
            if (from == null) return null;
            var part = Regex.Split(from, "[.\\s]")[0];
            return part.Length == 0 ? null : part;
        }

        /// <summary>天赋节点 i 的 uses（nodeUses）。</summary>
        public static List<object> NodeUses(Dictionary<string, object> t, int i)
        {
            var nodes = Arr(Get(t, "nodes"));
            if (i < 0 || i >= nodes.Count) return new List<object>();
            var n = Obj(nodes[i]);
            if (n == null) return new List<object>();
            var same = IntOf(Get(n, "same"));
            Dictionary<string, object> src = same.HasValue && same.Value >= 0 && same.Value < nodes.Count && Obj(nodes[same.Value]) != null
                ? Obj(nodes[same.Value]) : n;
            var srcNode = Get(src, "node");
            var sib = nodes.Select(Obj).Where(x => x != null && Equals(Get(x, "node"), srcNode)).ToList();
            Dictionary<string, object> Owner(Dictionary<string, object> u)
            {
                if (sib.Count <= 1) return sib.Count > 0 ? sib[0] : null;
                var c = FromClass(u);
                var ability = Get(u, "ability");
                if (Truthy(ability))
                {
                    var hit = sib.FirstOrDefault(x => Equals(Get(x, "ability"), ability));
                    if (hit != null) return hit;
                }
                var hit2 = sib.FirstOrDefault(x => StrEq(Get(x, "class"), c) || StrEq(Get(x, "ability"), c));
                return hit2 ?? sib[0];
            }
            var outp = new List<object>();
            foreach (var uRaw in Arr(Get(t, "uses")))
            {
                var u = Obj(uRaw);
                if (u == null) continue;
                if (!Equals(Get(u, "node"), srcNode)) continue;
                if (!ReferenceEquals(Owner(u), src)) continue;
                if (!ReferenceEquals(src, n) || !Truthy(Get(u, "mode")) || !Truthy(Get(n, "mode"))
                    || Equals(Get(u, "mode"), Get(n, "mode")))
                    outp.Add(uRaw);
            }
            return outp;
        }

        /// <summary>单位生效的天赋 prefab 键（activeTalentKeys）；敌人/无 talentKeys/无记录 → null（全部）。</summary>
        public static HashSet<string> ActiveTalentKeys(Dictionary<string, object> idx, object unitKey,
            Dictionary<string, object> rec)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            var unit = Truthy(unitKey) && units != null && units.TryGetValue(StrKey(unitKey), out var uv) ? Obj(uv) : null;
            var tk = Get(unit, "talentKeys");
            if (!IsObj(tk) || Equals(Get(unit, "kind"), "enemy") || rec == null) return null;
            var tko = Obj(tk);
            var outp = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in Arr(Get(tko, "trait"))) if (k is string s) outp.Add(s);
            var module = Obj(Get(rec, "module"));
            bool moduleOn = module != null && !(Get(module, "active") is bool ab && !ab);
            var modId = moduleOn ? Get(module, "id") : null;
            foreach (var tRaw in Arr(Get(rec, "talents")))
            {
                var t = Obj(tRaw);
                if (t == null) continue;
                var index = IntOf(Get(t, "index"));
                if (!index.HasValue) continue;
                object table = null;
                if (Truthy(Get(t, "fromModule")))
                {
                    if (Truthy(modId) && IsObj(Get(tko, "modules")))
                        table = Get(Obj(Get(tko, "modules")), StrKey(modId));
                }
                else table = Get(tko, "base");
                var tbl = Obj(table);
                if (tbl != null && tbl.TryGetValue(StrKey((double)index.Value), out var list))
                    foreach (var k in Arr(list)) if (k is string s) outp.Add(s);
            }
            return outp;
        }

        /// <summary>单位视图的已装备技能槽位。</summary>
        static double? SkillIndexOf(Dictionary<string, object> info)
        {
            var diy = Get(info, "diy") as Dictionary<string, object>;
            var a = IntOf(Get(diy, "skillIndex"));
            if (a.HasValue) return a.Value;
            return IntOf(Get(info, "skillIndex"));
        }

        static readonly Regex SKCHR_SLOT = new Regex("^skchr_.+_([1-9])$", RegexOptions.CultureInvariant);

        /// <summary>单位的天赋节点与能力 → binding 列表（talentBindings）。</summary>
        public static List<object> TalentBindings(Dictionary<string, object> idx, object unitKey,
            Dictionary<string, object> info = null, Dictionary<string, object> rec = null)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            var unit = Truthy(unitKey) && units != null && units.TryGetValue(StrKey(unitKey), out var uv) ? Obj(uv) : null;
            var outp = new List<object>();
            if (unit == null) return outp;
            var active = ActiveTalentKeys(idx, unitKey, rec);
            var sk = SkillIndexOf(info);
            var fx = Get(rec, "fx") as Dictionary<string, object>;
            if (fx != null && Equals(Get(fx, "unit"), unitKey))
            {
                var mapped = Get(VfxSkills.ResolveSkill(idx, new VfxSkills.ResolveOpts { info = info, rec = rec }), "skillId") as string;
                var slot = SKCHR_SLOT.Match(mapped ?? "");
                if (slot.Success) sk = double.Parse(slot.Groups[1].Value, CultureInfo.InvariantCulture) - 1;
            }
            var talents = Get(unit, "talents") as Dictionary<string, object>;
            if (talents != null)
                foreach (var kv in talents)
                {
                    var key = kv.Key;
                    if (active != null && !active.Contains(key)) continue;
                    var t = Obj(kv.Value);
                    var nodes = Arr(Get(t, "nodes"));
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var n = Obj(nodes[i]);
                        if (n == null) continue;
                        if (Get(n, "skills") is List<object> skills && skills.Count > 0
                            && !(sk.HasValue && skills.Any(x => x is double d && d == sk.Value))) continue;
                        var uses = NodeUses(t, i);
                        var plan = VfxSkillPlan.PlanUses(idx, VfxSkills.EmptyPlan(unitKey, key), uses,
                            new VfxSkillPlan.PlanUsesOpts { modeAll = true, abilities = Get(t, "abilities") as List<object> });
                        outp.Add(D(
                            "id", "t:" + key + "#" + i, "source", "talent", "key", key, "kind", null,
                            "node", Get(n, "node") ?? null, "class", Get(n, "class") ?? null,
                            "ability", Get(n, "ability") ?? null, "when", Get(n, "when") ?? null,
                            "mode", Get(n, "mode") is string m ? m : null, "modes", null,
                            "skills", Get(n, "skills") ?? null, "toggle", Get(n, "toggle") ?? null,
                            "reborn", Get(n, "reborn") ?? null, "triggers", Get(n, "triggers") ?? null,
                            "stops", Get(n, "stops") ?? null, "switchMode", Get(n, "switchMode") ?? null,
                            "bb", Get(t, "bb") is string bb ? bb : null, "plan", plan, "uses", (double)uses.Count));
                    }
                }
            var abilities = Arr(Get(unit, "abilities"));
            for (int i = 0; i < abilities.Count; i++)
            {
                var a = Obj(abilities[i]);
                if (a == null) continue;
                var uses = Arr(Get(a, "uses"));
                var name = Get(a, "name");
                var plan = VfxSkillPlan.PlanUses(idx, VfxSkills.EmptyPlan(unitKey, name ?? "ability" + i), uses,
                    new VfxSkillPlan.PlanUsesOpts { modeAll = true, abilities = Get(a, "abilities") as List<object> });
                var modes = Get(a, "modes") is List<object> ml && ml.Count > 0 ? ml : null;
                outp.Add(D(
                    "id", "a:" + (name ?? (object)StrKey((double)i)) + "#" + i, "source", "ability", "key", name ?? null,
                    "kind", Get(a, "kind") ?? null, "node", Get(a, "node") ?? null, "class", Get(a, "class") ?? null,
                    "ability", Get(a, "class") ?? null, "when", Get(a, "when") ?? null,
                    "mode", Get(a, "mode") is string m ? m : null, "modes", modes, "skills", null,
                    "toggle", Get(a, "toggle") ?? null, "reborn", null, "triggers", Get(a, "triggers") ?? null,
                    "stops", Get(a, "stops") ?? null, "switchMode", Get(a, "switchMode") ?? null, "bb", null,
                    "plan", plan, "uses", (double)uses.Count));
            }
            return outp;
        }

        static readonly string[] FATAL = { "substitute", "undying" };
        static readonly string[] STAND_IN_END = { "swap", "dollEnd" };

        /// <summary>模板动作触发的节点所对应的 sim 'fx' 种类（triggerKinds）。</summary>
        public static List<object> TriggerKinds(Dictionary<string, object> b)
        {
            var outp = new List<object>();
            void Add(string k) { if (!outp.Contains(k)) outp.Add(k); }
            foreach (var tRaw in Arr(Get(b, "triggers")))
            {
                var t = Obj(tRaw);
                if (t == null) continue;
                var ev = Get(t, "event");
                if (Equals(ev, "ON_BEFORE_TRY_SET_HP_ZERO")) foreach (var k in FATAL) Add(k);
                else if (Equals(ev, "ON_BUFF_FINISH")
                         && Regex.IsMatch(JsStrOr(Get(t, "template"), "") + " " + JsStrOr(Get(t, "buff"), ""),
                             "standin", RegexOptions.IgnoreCase))
                    foreach (var k in STAND_IN_END) Add(k);
                else if (Equals(ev, "ON_SKILL_START")) Add("skill");
                else if (Equals(ev, "ON_OWNER_BORN")) Add("born");
            }
            return outp;
        }

        /// <summary>sim 形态 → 模式名（formModes）。</summary>
        public static Dictionary<string, object> FormModes(Dictionary<string, object> idx, object unitKey)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            var unit = Truthy(unitKey) && units != null && units.TryGetValue(StrKey(unitKey), out var uv) ? Obj(uv) : null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (unit == null) return outp;
            bool HasMode(object m) => m is string ms && Arr(Get(unit, "modes")).Any(x => Equals(Get(Obj(x), "name"), ms));
            var nodes = new List<Dictionary<string, object>>();
            var talents = Get(unit, "talents") as Dictionary<string, object>;
            if (talents != null)
                foreach (var tRaw in talents.Values)
                    foreach (var nRaw in Arr(Get(Obj(tRaw), "nodes")))
                    {
                        var n = Obj(nRaw);
                        if (n != null) nodes.Add(n);
                    }
            foreach (var aRaw in Arr(Get(unit, "abilities")))
            {
                var a = Obj(aRaw);
                if (a != null) nodes.Add(a);
            }
            void SetIf(string k, object v)
            {
                if (!outp.TryGetValue(k, out var cur) || cur == null) outp[k] = v;
            }
            foreach (var n in nodes)
            {
                var r = Obj(Get(n, "reborn"));
                var rMode = Get(r, "mode");
                if (r != null && HasMode(rMode))
                {
                    if (Equals(Get(n, "class"), "ManualTriggerRebornTalent"))
                    {
                        if (HasMode(Get(n, "mode"))) SetIf("husk", Get(n, "mode"));
                        SetIf("revived", rMode);
                    }
                    else if (Equals(Get(n, "class"), "RebornTalent")) SetIf("form2", rMode);
                }
                bool fatal = Arr(Get(n, "triggers")).Any(t => Equals(Get(Obj(t), "event"), "ON_BEFORE_TRY_SET_HP_ZERO"));
                var sw = Arr(Get(n, "switchMode")).Select(Obj).FirstOrDefault(x => x != null && HasMode(Get(x, "mode")));
                if (fatal && sw != null) SetIf("doll", Get(sw, "mode"));
            }
            return outp;
        }

        /// <summary>敌方天赋前缀下黑板的值（bbValue）；缺/非数字 → null（JS undefined）。</summary>
        static double? BbValue(Dictionary<string, object> bb, string prefix, object key)
        {
            if (bb == null || !(key is string ks)) return null;
            var want = new List<string>();
            if (Truthy(prefix)) want.Add(prefix + "." + ks);
            want.Add(ks);
            want = want.Where(w => w.Length > 0).Select(w => w.ToLowerInvariant()).ToList();
            foreach (var w in want)
                foreach (var kv in bb)
                    if (kv.Key.ToLowerInvariant() == w && kv.Value is double d) return d;
            return null;
        }

        /// <summary>开关检查器此刻是否成立（toggleOn）：true / false，或 null（无客户端信号）。</summary>
        public static bool? ToggleOn(Dictionary<string, object> b, Dictionary<string, object> v,
            Dictionary<string, object> mem, object now, Dictionary<string, object> bbs = null,
            double ufBlocked = 1, double ufStealth = 8)
        {
            var list = Arr(Get(b, "toggle"));
            if (list.Count == 0) return null;
            int flags = ToInt32(Get(v, "flags"));
            bool blocked = (flags & (int)ufBlocked) != 0;
            bool on = true;
            foreach (var cRaw in list)
            {
                var c = Obj(cRaw);
                if (c == null) return null;
                var cls = Get(c, "class");
                if (Equals(cls, "HpRatioToggleChecker"))
                {
                    var hp = RawNum(v, "hp");
                    var max = RawNum(v, "maxHp");
                    if (!(max > 0) || double.IsNaN(hp) || double.IsInfinity(hp)) return null;
                    var r = hp / max;
                    var lo = JsNum(Get(c, "minHpRatio"));
                    if (double.IsNaN(lo)) lo = 0;
                    var maxRaw = RawNum(c, "maxHpRatio");
                    var hi = !double.IsNaN(maxRaw) && !double.IsInfinity(maxRaw) ? maxRaw : 1;
                    var fromBb = BbValue(Obj(Get(bbs, "bb")), Get(bbs, "prefix") as string, "hp_ratio");
                    if (Truthy(Get(c, "loadMinHpRatioFromBlackboard")) && fromBb.HasValue) lo = fromBb.Value;
                    else if ((Truthy(Get(c, "loadMaxHpRatioFromBlackboard")) || (lo == 0 && hi == 1)) && fromBb.HasValue)
                        hi = fromBb.Value;
                    on = on && r >= lo - 1e-9
                        && (Truthy(Get(c, "useLTForMax")) ? r < hi : r <= hi + 1e-9);
                }
                else if (Equals(cls, "BlockedToggleChecker"))
                {
                    var minRaw = RawNum(c, "blockMinCnt");
                    var min = double.IsNaN(minRaw) ? 0 : minRaw;
                    var max = RawNum(c, "blockMaxCnt");
                    on = on && (min >= 1 ? blocked : max == 0 ? !blocked : true);
                }
                else if (Equals(cls, "AdvancedCompoundToggleChecker"))
                {
                    bool invis = Regex.IsMatch(JsStr(Get(b, "key")), "invis", RegexOptions.IgnoreCase)
                        || Arr(Get(Get(b, "plan") as Dictionary<string, object>, "loop"))
                            .Any(e => Equals(Get(Obj(e), "key"), "common_invisible"));
                    if (invis)
                    {
                        on = on && (flags & (int)ufStealth) != 0;
                        continue;
                    }
                    var others = new[]
                    {
                        "disableWhenAttack", "disableWhenInAttackState", "disableWhenInCombatState",
                        "disableWhenOutputHeal", "disableWhenTakeDamage", "disableWhenAppliedModifier",
                        "disableWhenAppliedDamageModifier", "disableWhenMoving",
                    };
                    if (others.Any(k => Truthy(Get(c, k))) || !Truthy(Get(c, "disableWhenBlocked"))) return null;
                    if (blocked && mem != null) mem["blockedAt"] = now;
                    var blockedAt = mem != null ? RawNum(mem, "blockedAt") : double.NaN;
                    double since = !double.IsNaN(blockedAt) && !double.IsInfinity(blockedAt) ? JsNum(now) - blockedAt : double.PositiveInfinity;
                    var delay = JsNum(Get(c, "restoreDelay"));
                    if (double.IsNaN(delay)) delay = 0;
                    on = on && !blocked && since >= delay;
                }
                else return null;
            }
            return on;
        }

        /// <summary>binding 能播的每个键（bindingKeys）。</summary>
        public static List<object> BindingKeys(Dictionary<string, object> b)
            => Get(b, "plan") is Dictionary<string, object> plan ? VfxSkills.PlanKeys(plan) : new List<object>();

        /// <summary>binding 在这个客户端上是否可能播放（bindable）。</summary>
        public static Dictionary<string, object> Bindable(Dictionary<string, object> b)
        {
            if (b == null || !(Get(b, "plan") is Dictionary<string, object> p))
                return D("ok", false, "reason", "no-plan");
            bool draws = Arr(Get(p, "start")).Count > 0 || Arr(Get(p, "loop")).Count > 0
                || Arr(Get(p, "end")).Count > 0 || Arr(Get(p, "range")).Count > 0
                || Arr(Get(p, "attacks")).Any(a =>
                {
                    var ao = Obj(a);
                    return Arr(Get(ao, "cast")).Count > 0 || Arr(Get(ao, "range")).Count > 0
                        || Arr(Get(ao, "hit")).Any(g => Arr(g).Count > 0);
                });
            if (!draws)
                return D("ok", false, "reason", Arr(Get(p, "targets")).Count > 0 ? "targets-only"
                    : Arr(Get(p, "unmapped")).Count > 0 ? "unmapped" : "no-effects");
            var when = Get(b, "when");
            if (Equals(when, "toggle"))
            {
                var probe = ToggleOn(b, D("flags", 0.0, "hp", 1.0, "maxHp", 1.0),
                    new Dictionary<string, object>(StringComparer.Ordinal), 0.0);
                return probe == null ? D("ok", false, "reason", "toggle-no-signal") : D("ok", true, "reason", null);
            }
            if (Equals(when, "attack")) return D("ok", false, "reason", "attack");
            if (when == null)
                return TriggerKinds(b).Count > 0 ? D("ok", true, "reason", null) : D("ok", false, "reason", "no-trigger-signal");
            if (Equals(when, "reborn")) return D("ok", true, "reason", null);
            return D("ok", true, "reason", null);
        }
    }
}
