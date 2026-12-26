// Stronghold.Sim / Content/DslCompile.cs
//
// 逐行移植自原工程 server/sim/content/dsl/compile.js（把 P2 DSL 规格编译成 Kit）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class DslOpts
    {
        public Dictionary<string, object> bb;
        public Dictionary<string, object> chess;
        public Dictionary<string, object> def;
        public string pluginId;
    }

    public sealed class DslException : Exception
    {
        public string code;
        public DslException(string message, string code = null) : base(message) { this.code = code; }
    }

    public static class DslCompile
    {
        public const double DEFAULT_BUDGET = DslBudget.DEFAULT_BUDGET;

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>宿主给的插件 id 优先；规格自己不能覆盖。</summary>
        public static (bool ok, string pluginId, string zh) HostPluginId(Dictionary<string, object> spec, DslOpts opts)
        {
            string optId = opts?.pluginId ?? "";
            var raw = O(opts?.def, "raw");
            string defId = raw != null && G(raw, "pluginId") is string dp ? dp : "";
            if (optId.Length > 0 && defId.Length > 0 && optId != defId)
                return (false, null, "宿主 pluginId 与内容组合写入的 pluginId 不一致");
            string host = optId.Length > 0 ? optId : defId;
            if (host.Length == 0 || !DslVocab.PLUGIN_ID_RE.IsMatch(host))
                return (false, null, "编译需要宿主给出的插件 id，不能省略，也不能默认合成共用的 dsl");
            var sp = G(spec, "pluginId");
            if (sp != null && !Equals(sp, host))
                return (false, null, "规格里的 pluginId 与宿主不一致，不能用来占用别的插件的预算");
            return (true, host, null);
        }

        static object RangeGridOf(object v, DslEnv env)
        {
            if (Equals(v, "skill")) return O(env.def, "skill") != null ? G(O(env.def, "skill"), "rangeGrid") : null;
            if (Equals(v, "own")) return G(env.def, "rangeGrid");
            if (v is List<object>) return v;
            return null;
        }

        static double Baked(string path, object value, DslEnv env)
        {
            double n = value is double dv ? dv : DslVocab.ResolveValue(value, env, null);
            return DslBounds.Clamp(path, n);
        }

        static TargetingSpec CompileTargeting(object tgObj, DslEnv env)
        {
            if (!(tgObj is Dictionary<string, object> tg)) return null;
            var outp = new TargetingSpec();
            if (G(tg, "rangeGrid") != null)
            {
                var g = RangeGridOf(G(tg, "rangeGrid"), env);
                if (g != null) outp.rangeGrid = g;
            }
            if (G(tg, "priority") is string pr) outp.priority = pr;
            if (G(tg, "maxTargets") != null) outp.maxTargets = Baked("skill.targeting.maxTargets", G(tg, "maxTargets"), env);
            if (G(tg, "rangeExtend") != null) outp.rangeExtend = DslVocab.ResolveValue(G(tg, "rangeExtend"), env, null);
            if (Json.Truthy(G(tg, "noRangeExtend"))) outp.noRangeExtend = true;
            if (Json.Truthy(G(tg, "showOwnRange"))) outp.showOwnRange = true;
            if (Json.Truthy(G(tg, "allInRange"))) outp.allInRange = true;
            return outp.rangeGrid != null || outp.priority != null || outp.maxTargets != null || outp.rangeExtend != null
                   || outp.noRangeExtend || outp.showOwnRange || outp.allInRange != null ? outp : null;
        }

        static Dictionary<string, object> CompileAttack(object atkObj, DslEnv env)
        {
            if (!(atkObj is Dictionary<string, object> atk)) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in new[] { "atkScale", "splashRadius", "maxTargets" })
                if (G(atk, k) != null) outp[k] = Baked("skill.attack." + k, G(atk, k), env);
            if (G(atk, "dmgType") is string dt) outp["dmgType"] = dt;
            if (G(atk, "onHitStatus") is Dictionary<string, object> ohs)
            {
                var hs = new HitStatusSpec { key = Convert.ToString(G(ohs, "key")) };
                if (G(ohs, "duration") != null) hs.duration = DslVocab.ResolveValue(G(ohs, "duration"), env, null);
                outp["onHitStatus"] = hs;
            }
            return outp.Count > 0 ? outp : null;
        }

        static SkillSpec CompileSkill(object skObj, DslEnv env)
        {
            if (!(skObj is Dictionary<string, object> sk)) return null;
            var spec = new SkillSpec();
            if (G(sk, "kind") is string kind) spec.kind = kind;
            if (G(sk, "id") is string id) spec.id = id;
            foreach (var k in new[] { "duration", "ammo", "spCost", "initSp" })
                if (G(sk, k) != null)
                {
                    var v = (object)Baked("skill." + k, G(sk, k), env);
                    if (k == "duration") spec.duration = v;
                    else if (k == "ammo") spec.ammo = v;
                    else if (k == "spCost") spec.spCost = v;
                    else spec.initSp = v;
                }
            if (G(sk, "charges") != null) spec.charges = Baked("skill.charges", G(sk, "charges"), env);
            if (G(sk, "maxCharges") != null) spec.maxCharges = Baked("skill.maxCharges", G(sk, "maxCharges"), env);
            if (G(sk, "spType") is string spt) spec.spType = spt;
            if (G(sk, "trigger") != null) spec.trigger = G(sk, "trigger");
            if (G(sk, "heal") != null) spec.heal = Json.Truthy(G(sk, "heal"));
            if (Json.Truthy(G(sk, "activateOnDeploy"))) spec.activateOnDeploy = true;
            if (G(sk, "mods") != null) spec.mods = DslVocab.ResolveMods(O(sk, "mods"), env, null);
            if (G(sk, "flags") is Dictionary<string, object> flags)
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in flags)
                    outp[kv.Key] = kv.Value is bool b ? b : DslVocab.ResolveValue(kv.Value, env, null) != 0;
                spec.flags = outp;
            }
            spec.targeting = CompileTargeting(G(sk, "targeting"), env);
            spec.attack = CompileAttack(G(sk, "attack"), env);
            var on = O(sk, "on");
            if (on != null)
            {
                if (G(on, "start") is List<object> st) spec.onStart = DslVocab.SkillCallback(st, env);
                if (G(on, "end") is List<object> en) spec.onEnd = DslVocab.SkillCallback(en, env);
                if (G(on, "hit") is List<object> hi) spec.onHit = DslVocab.SkillCallback(hi, env);
                if (G(on, "attack") is List<object> at) spec.onAttack = DslVocab.SkillCallback(at, env);
                if (G(on, "tick") is List<object> ti) spec.onTick = DslVocab.SkillCallback(ti, env);
            }
            return spec;
        }

        static Dictionary<string, object> CompileTrait(object trObj, DslEnv env)
        {
            if (!(trObj is Dictionary<string, object> tr)) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (G(tr, "onHitStatus") is Dictionary<string, object> ohs)
            {
                var hs = new HitStatusSpec { key = Convert.ToString(G(ohs, "key")) };
                if (G(ohs, "duration") != null) hs.duration = DslVocab.ResolveValue(G(ohs, "duration"), env, null);
                outp["onHitStatus"] = hs;
            }
            if (G(tr, "mods") != null) outp["mods"] = DslVocab.ResolveMods(O(tr, "mods"), env, null);
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>把 `spec` 编译成 Kit；校验失败时抛出带 PLUGIN_DSL_* 代码的异常。</summary>
        public static Dictionary<string, object> CompileDsl(Dictionary<string, object> spec, DslOpts opts = null)
        {
            var (ok, problems) = DslValidate.Validate(spec, true);
            if (!ok)
            {
                string msg = DslValidate.FormatProblems(problems);
                throw new DslException(msg, problems.Count > 0 ? problems[0].code : null);
            }
            // 结构错误优先于缺失的宿主 id
            var host = HostPluginId(spec, opts);
            if (!host.ok) throw new DslException("PLUGIN_DSL_PLUGIN_ID pluginId: " + host.zh, "PLUGIN_DSL_PLUGIN_ID");
            var env = new DslEnv
            {
                bb = opts?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal),
                chess = opts?.chess,
                def = opts?.def,
                pluginId = host.pluginId,
                budget = spec.ContainsKey("budget") && spec["budget"] != null ? Num(spec["budget"], DslBudget.DEFAULT_BUDGET) : DslBudget.DEFAULT_BUDGET,
                spec = spec,
            };
            var kit = new Dictionary<string, object>(StringComparer.Ordinal);
            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (G(spec, "skills") is Dictionary<string, object> rawSkills)
                foreach (var kv in rawSkills) skills[kv.Key] = CompileSkill(kv.Value, env);
            if (skills.Count > 0) kit["skills"] = skills;
            if (G(spec, "skill") != null) kit["skill"] = CompileSkill(G(spec, "skill"), env);
            else if (skills.TryGetValue("default", out var defSkill))
            {
                kit["skill"] = defSkill;
                skills.Remove("default");
                if (skills.Count == 0) kit.Remove("skills");
            }
            if (G(spec, "talents") is List<object> talents && talents.Count > 0)
            {
                var list = new List<object>();
                foreach (var t in talents)
                {
                    var talent = t as Dictionary<string, object>;
                    if (talent == null) continue;
                    list.Add(KitShared.M("install", (Action<Battle, Unit>)((battle, unit) =>
                        DslVocab.InstallTrigger(talent, battle, unit, env))));
                }
                kit["talents"] = list;
            }
            if (G(spec, "trait") != null)
            {
                var trait = CompileTrait(G(spec, "trait"), env);
                if (trait != null) kit["trait"] = trait;
            }
            return kit;
        }
    }
}
