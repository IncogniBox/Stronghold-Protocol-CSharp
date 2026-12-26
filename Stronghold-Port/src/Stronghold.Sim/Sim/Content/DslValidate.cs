// Stronghold.Sim / Content/DslValidate.cs
//
// 逐行移植自原工程 server/sim/content/dsl/validate.js（P2 DSL 规格的结构检查）。
// 返回问题列表，不抛异常；compileDsl 才把首个 PLUGIN_DSL_* 代码包进异常。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class DslProblem
    {
        public string code;
        public string path;
        public string zh;
    }

    public static class DslValidate
    {
        public static readonly string[] DSL_CODES =
        {
            "PLUGIN_DSL_SHAPE", "PLUGIN_DSL_VERSION", "PLUGIN_DSL_PLUGIN_ID", "PLUGIN_DSL_BUDGET",
            "PLUGIN_DSL_LOOP", "PLUGIN_DSL_TRIGGER", "PLUGIN_DSL_CONDITION", "PLUGIN_DSL_ACTION",
            "PLUGIN_DSL_TARGET", "PLUGIN_DSL_EVERY", "PLUGIN_DSL_NUMBER", "PLUGIN_DSL_DIV0",
            "PLUGIN_DSL_VALUE", "PLUGIN_DSL_SKILL", "PLUGIN_DSL_META", "PLUGIN_DSL_TALENT",
        };

        static readonly HashSet<string> FORBIDDEN = new HashSet<string>(StringComparer.Ordinal)
        { "loop", "while", "for", "code", "js", "eval", "external", "script", "import" };

        static readonly HashSet<string> VALUE_EXTRA = new HashSet<string>(StringComparer.Ordinal) { "default", "of" };
        const double BUDGET_MAX = 1e7;
        const int TIMES_MAX = 8;
        const int VALUE_CAP = 64;

        static readonly HashSet<string> PREP_CONDITIONS = new HashSet<string>(StringComparer.Ordinal) { "round", "chance", "bondActive" };
        static readonly HashSet<string> RADIUS_AT = new HashSet<string>(StringComparer.Ordinal) { "self", "target", "source", "lastSpawn" };

        static readonly Regex META_KEY_RE = new Regex(@"^effect:[A-Za-z0-9_-]{1,64}:[A-Za-z0-9_\-.:#]+$", RegexOptions.Compiled);
        static readonly Regex LOCAL_KEY_RE = new Regex(@"^[A-Za-z0-9_\-.:#]+$", RegexOptions.Compiled);

        static readonly HashSet<string> TOP_KEYS = new HashSet<string>(StringComparer.Ordinal)
        { "dsl", "pluginId", "budget", "skill", "skills", "talents", "trait", "meta" };

        static readonly HashSet<string> SKILL_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "kind", "id", "duration", "ammo", "spCost", "initSp", "charges", "maxCharges", "spType", "trigger",
            "heal", "activateOnDeploy", "mods", "flags", "targeting", "attack", "on",
        };

        static readonly HashSet<string> TARGET_KEYS = new HashSet<string>(StringComparer.Ordinal)
        { "rangeGrid", "priority", "maxTargets", "rangeExtend", "noRangeExtend", "showOwnRange", "allInRange" };

        static readonly HashSet<string> ATTACK_KEYS = new HashSet<string>(StringComparer.Ordinal)
        { "atkScale", "splashRadius", "maxTargets", "dmgType", "onHitStatus" };

        static readonly HashSet<string> TRAIT_KEYS = new HashSet<string>(StringComparer.Ordinal) { "onHitStatus", "mods" };
        static readonly HashSet<string> TALENT_KEYS = new HashSet<string>(StringComparer.Ordinal) { "when", "seconds", "below", "cooldown", "if", "do" };
        static readonly HashSet<string> ON_KEYS = new HashSet<string>(StringComparer.Ordinal) { "start", "end", "hit", "attack", "tick" };
        static readonly HashSet<string> META_KEYS = new HashSet<string>(StringComparer.Ordinal) { "key", "on" };
        static readonly HashSet<string> PREP_ENTRY_KEYS = new HashSet<string>(StringComparer.Ordinal) { "when", "if", "do" };

        static readonly Dictionary<string, HashSet<string>> PREP_BODY_KEYS = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["funds"] = new HashSet<string>(StringComparer.Ordinal) { "amount", "setIncome" },
            ["layers"] = new HashSet<string>(StringComparer.Ordinal) { "amount", "bond" },
            ["gainItem"] = new HashSet<string>(StringComparer.Ordinal) { "item" },
        };

        static readonly Dictionary<string, HashSet<string>> ACTION_BODY_KEYS = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["damage"] = new HashSet<string>(StringComparer.Ordinal) { "target", "amount", "times", "type", "isSkill", "isAttack", "canDodge", "tags", "lose", "minRemain", "from", "then" },
            ["heal"] = new HashSet<string>(StringComparer.Ordinal) { "target", "amount", "then" },
            ["sp"] = new HashSet<string>(StringComparer.Ordinal) { "target", "amount", "then" },
            ["dp"] = new HashSet<string>(StringComparer.Ordinal) { "target", "amount", "fx", "then" },
            ["push"] = new HashSet<string>(StringComparer.Ordinal) { "target", "force", "effect", "then" },
            ["pull"] = new HashSet<string>(StringComparer.Ordinal) { "target", "force", "then" },
            ["status"] = new HashSet<string>(StringComparer.Ordinal) { "target", "key", "duration", "value", "then" },
            ["buff"] = new HashSet<string>(StringComparer.Ordinal) { "target", "key", "mods", "duration", "persist", "tags", "then" },
            ["fx"] = new HashSet<string>(StringComparer.Ordinal) { "target", "kind", "at", "radius", "skill", "token", "n", "dur", "id", "then" },
            ["spawnToken"] = new HashSet<string>(StringComparer.Ordinal) { "target", "token", "tile", "mem", "fx", "stop", "duration", "then" },
            ["layers"] = new HashSet<string>(StringComparer.Ordinal) { "target", "amount", "bond", "then" },
            ["shield"] = new HashSet<string>(StringComparer.Ordinal) { "target", "key", "amount", "hits", "duration", "visible", "then" },
        };

        static bool admitBounds;

        static bool IsObj(object v) => v is Dictionary<string, object>;
        static object G(object o, string k) => KitShared.Get(o, k);

        static void RejectUnknown(Dictionary<string, object> obj, HashSet<string> allowed, string path,
            string code, Action<string, string, string> fail, string label)
        {
            var extra = obj.Keys.Where(k => !allowed.Contains(k) && !FORBIDDEN.Contains(k)).ToList();
            if (extra.Count == 0) return;
            string at = string.IsNullOrEmpty(path) ? extra[0] : path + "." + extra[0];
            fail(code, at, label + " " + string.Join(", ", extra));
        }

        static void RejectForbidden(Dictionary<string, object> obj, string path, Action<string, string, string> fail)
        {
            foreach (var k in obj.Keys)
                if (FORBIDDEN.Contains(k)) fail("PLUGIN_DSL_LOOP", path + "." + k, "DSL 不接受循环或外部代码");
        }

        /// <summary>结构检查。`bounds` = true 时对直接字面量做官方上限准入。</summary>
        public static (bool ok, List<DslProblem> problems) Validate(Dictionary<string, object> spec, bool bounds = false)
        {
            var problems = new List<DslProblem>();
            void Fail(string code, string path, string zh)
            {
                if (problems.Count < 40) problems.Add(new DslProblem { code = code, path = path, zh = zh });
            }
            bool prev = admitBounds;
            admitBounds = bounds;
            try
            {
                if (spec == null)
                {
                    Fail("PLUGIN_DSL_SHAPE", "", "DSL 规格必须是对象");
                    return (false, problems);
                }
                if (!(G(spec, "dsl") is double dslV) || dslV != 1) Fail("PLUGIN_DSL_VERSION", "dsl", "只接受 dsl 版本 1");
                var pid = G(spec, "pluginId");
                if (pid != null && (!(pid is string ps) || !DslVocab.PLUGIN_ID_RE.IsMatch(ps)))
                    Fail("PLUGIN_DSL_PLUGIN_ID", "pluginId", "插件 id 只能是 1–64 位字母、数字、下划线或连字符");
                var budget = G(spec, "budget");
                if (budget != null && !(budget is double bd && bd == Math.Floor(bd) && bd > 0 && bd <= BUDGET_MAX))
                    Fail("PLUGIN_DSL_BUDGET", "budget", "动作预算必须是 1 到 10000000 的整数");
                foreach (var k in spec.Keys)
                    if (FORBIDDEN.Contains(k)) Fail("PLUGIN_DSL_LOOP", k, "DSL 不接受循环或外部代码");
                RejectUnknown(spec, TOP_KEYS, "", "PLUGIN_DSL_SHAPE", Fail, "未知字段");
                if (G(spec, "skill") != null) WalkSkill(G(spec, "skill"), "skill", Fail);
                if (G(spec, "skills") != null)
                {
                    if (!(G(spec, "skills") is Dictionary<string, object> skills))
                        Fail("PLUGIN_DSL_SKILL", "skills", "skills 必须是技能 id 到规格的对象");
                    else foreach (var kv in skills) WalkSkill(kv.Value, "skills." + kv.Key, Fail);
                }
                if (G(spec, "talents") != null)
                {
                    if (!(G(spec, "talents") is List<object> talents))
                        Fail("PLUGIN_DSL_TALENT", "talents", "talents 必须是数组");
                    else for (int i = 0; i < talents.Count; i++) WalkTalent(talents[i], "talents[" + i + "]", Fail);
                }
                if (G(spec, "trait") != null) WalkTrait(G(spec, "trait"), "trait", Fail);
                if (G(spec, "meta") != null) WalkMeta(G(spec, "meta"), "meta", Fail);
                return (problems.Count == 0, problems);
            }
            finally { admitBounds = prev; }
        }

        /// <summary>一个宿主插件的备战规格：形状 + key 必须是 effect:&lt;pluginId&gt;:&lt;local&gt; + meta.on 非空。</summary>
        public static (bool ok, List<DslProblem> problems) ValidatePrepSpec(Dictionary<string, object> spec, string pluginId)
        {
            var (ok, problems) = Validate(spec, true);
            if (!ok) return (false, problems);
            var outp = new List<DslProblem>();
            void Fail(string code, string path, string zh) => outp.Add(new DslProblem { code = code, path = path, zh = zh });
            var pid = G(spec, "pluginId");
            if (pid != null && !Equals(pid, pluginId)) Fail("PLUGIN_DSL_PLUGIN_ID", "pluginId", "规格里的 pluginId 与宿主不一致");
            var meta = G(spec, "meta") as Dictionary<string, object>;
            string key = G(meta, "key") as string;
            string prefix = "effect:" + pluginId + ":";
            string local = key != null && key.StartsWith(prefix, StringComparison.Ordinal) ? key.Substring(prefix.Length) : "";
            if (key == null || local.Length == 0 || !LOCAL_KEY_RE.IsMatch(local) || !META_KEY_RE.IsMatch(key))
                Fail("PLUGIN_DSL_META", "meta.key", "插件键必须是 effect:" + pluginId + ":<本地名>");
            if (!(G(meta, "on") is List<object> on) || on.Count < 1)
                Fail("PLUGIN_DSL_META", "meta.on", "备战 DSL 需要至少一条 meta.on");
            return (outp.Count == 0, outp);
        }

        static void WalkSkill(object skObj, string path, Action<string, string, string> fail)
        {
            if (!(skObj is Dictionary<string, object> sk))
            {
                fail("PLUGIN_DSL_SKILL", path, "技能规格必须是对象");
                return;
            }
            RejectForbidden(sk, path, fail);
            RejectUnknown(sk, SKILL_KEYS, path, "PLUGIN_DSL_SKILL", fail, "未知技能字段");
            var kind = G(sk, "kind");
            if (kind != null && !DslVocab.SKILL_KINDS.Contains(Convert.ToString(kind)))
                fail("PLUGIN_DSL_SKILL", path + ".kind", "未知技能类型 " + kind);
            foreach (var k in new[] { "duration", "ammo", "spCost", "initSp", "charges", "maxCharges" })
                if (G(sk, k) != null) WalkValue(G(sk, k), path + "." + k, fail);
            if (G(sk, "mods") != null) WalkMods(G(sk, "mods"), path + ".mods", fail);
            if (G(sk, "flags") != null) WalkMods(G(sk, "flags"), path + ".flags", fail);
            if (G(sk, "targeting") != null) WalkTargeting(G(sk, "targeting"), path + ".targeting", fail);
            if (G(sk, "attack") != null) WalkAttack(G(sk, "attack"), path + ".attack", fail);
            if (G(sk, "on") != null)
            {
                if (!(G(sk, "on") is Dictionary<string, object> on)) fail("PLUGIN_DSL_SKILL", path + ".on", "on 必须是对象");
                else
                {
                    RejectUnknown(on, ON_KEYS, path + ".on", "PLUGIN_DSL_SKILL", fail, "未知 on 槽");
                    foreach (var slot in new[] { "start", "end", "hit", "attack", "tick" })
                        if (G(on, slot) != null) WalkActions(G(on, slot), path + ".on." + slot, fail, 0);
                }
            }
        }

        static void WalkTargeting(object tgObj, string path, Action<string, string, string> fail)
        {
            if (!(tgObj is Dictionary<string, object> tg))
            {
                fail("PLUGIN_DSL_SKILL", path, "targeting 必须是对象");
                return;
            }
            RejectUnknown(tg, TARGET_KEYS, path, "PLUGIN_DSL_SKILL", fail, "未知 targeting 字段");
            var rg = G(tg, "rangeGrid");
            if (rg != null && !Equals(rg, "skill") && !Equals(rg, "own") && !(rg is List<object>))
                fail("PLUGIN_DSL_SKILL", path + ".rangeGrid", "rangeGrid 只能是 \"skill\"、\"own\" 或偏移数组");
            if (G(tg, "maxTargets") != null) WalkValue(G(tg, "maxTargets"), path + ".maxTargets", fail);
            if (G(tg, "rangeExtend") != null) WalkValue(G(tg, "rangeExtend"), path + ".rangeExtend", fail);
        }

        static void WalkAttack(object atkObj, string path, Action<string, string, string> fail)
        {
            if (!(atkObj is Dictionary<string, object> atk))
            {
                fail("PLUGIN_DSL_SKILL", path, "attack 必须是对象");
                return;
            }
            RejectUnknown(atk, ATTACK_KEYS, path, "PLUGIN_DSL_SKILL", fail, "未知 attack 字段");
            foreach (var k in new[] { "atkScale", "splashRadius", "maxTargets" })
                if (G(atk, k) != null) WalkValue(G(atk, k), path + "." + k, fail);
            if (G(atk, "onHitStatus") != null)
            {
                if (!(G(atk, "onHitStatus") is Dictionary<string, object> ohs) || !(G(ohs, "key") is string))
                    fail("PLUGIN_DSL_SKILL", path + ".onHitStatus", "onHitStatus 需要 key");
                else if (G(ohs, "duration") != null) WalkValue(G(ohs, "duration"), path + ".onHitStatus.duration", fail);
            }
        }

        static void WalkTrait(object trObj, string path, Action<string, string, string> fail)
        {
            if (!(trObj is Dictionary<string, object> tr))
            {
                fail("PLUGIN_DSL_SKILL", path, "trait 必须是对象");
                return;
            }
            RejectUnknown(tr, TRAIT_KEYS, path, "PLUGIN_DSL_SKILL", fail, "未知 trait 字段");
            if (G(tr, "onHitStatus") != null)
            {
                if (!(G(tr, "onHitStatus") is Dictionary<string, object> ohs) || !(G(ohs, "key") is string))
                    fail("PLUGIN_DSL_SKILL", path + ".onHitStatus", "特性 onHitStatus 需要 key");
                else if (G(ohs, "duration") != null) WalkValue(G(ohs, "duration"), path + ".onHitStatus.duration", fail);
            }
            if (G(tr, "mods") != null) WalkMods(G(tr, "mods"), path + ".mods", fail);
        }

        static void WalkTalent(object tObj, string path, Action<string, string, string> fail)
        {
            if (!(tObj is Dictionary<string, object> t))
            {
                fail("PLUGIN_DSL_TALENT", path, "天赋必须是对象");
                return;
            }
            RejectForbidden(t, path, fail);
            RejectUnknown(t, TALENT_KEYS, path, "PLUGIN_DSL_TALENT", fail, "未知天赋字段");
            string when = Convert.ToString(G(t, "when"));
            if (!DslVocab.TRIGGERS.Contains(when)) fail("PLUGIN_DSL_TRIGGER", path + ".when", "未知触发器 " + (when ?? "null"));
            if (when == "every")
            {
                if (!(G(t, "seconds") is double sec) || !Fin(sec) || sec < Constants.TICK - 1e-12)
                    fail("PLUGIN_DSL_EVERY", path + ".seconds", "every 的秒数必须 ≥ " + Constants.TICK + "（1/30）");
            }
            if (when == "hpBelow")
            {
                if (!(G(t, "below") is double below) || !Fin(below) || below <= 0 || below > 1)
                    fail("PLUGIN_DSL_NUMBER", path + ".below", "hpBelow 的阈值必须是 (0, 1] 里的数");
            }
            if (G(t, "cooldown") != null) WalkValue(G(t, "cooldown"), path + ".cooldown", fail);
            if (G(t, "if") != null) WalkCond(G(t, "if"), path + ".if", fail);
            if (G(t, "do") != null) WalkActions(G(t, "do"), path + ".do", fail, 0);
        }

        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        static void WalkCond(object condObj, string path, Action<string, string, string> fail)
        {
            if (!(condObj is Dictionary<string, object> cond))
            {
                fail("PLUGIN_DSL_CONDITION", path, "条件必须是对象");
                return;
            }
            foreach (var kv in cond)
            {
                string k = kv.Key;
                var v = kv.Value;
                if (!DslVocab.CONDITIONS.Contains(k))
                {
                    fail("PLUGIN_DSL_CONDITION", path + "." + k, "未知条件 " + k);
                    continue;
                }
                if (k == "chance" || k == "selfHpBelow" || k == "enemiesInRange")
                    WalkValue(v, path + "." + k, fail);
                if (k == "bondActive" && IsObj(v))
                {
                    var vd = (Dictionary<string, object>)v;
                    var extra = vd.Keys.Where(x => x != "id" && x != "tier").ToList();
                    if (extra.Count > 0) fail("PLUGIN_DSL_CONDITION", path + ".bondActive." + extra[0], "未知条件字段 " + string.Join(", ", extra));
                    if (G(vd, "tier") != null) WalkValue(G(vd, "tier"), path + ".bondActive.tier", fail);
                    if (!(G(vd, "id") is string id) || id.Length == 0)
                        fail("PLUGIN_DSL_CONDITION", path + ".bondActive.id", "bondActive 需要盟约 id");
                }
                if (k == "targetHas")
                {
                    if (v is string sv)
                    {
                        if (sv.Length == 0) fail("PLUGIN_DSL_CONDITION", path + ".targetHas", "targetHas 需要状态名");
                    }
                    else if (IsObj(v))
                    {
                        var vd = (Dictionary<string, object>)v;
                        var extra = vd.Keys.Where(x => x != "key").ToList();
                        if (extra.Count > 0 || !(G(vd, "key") is string key) || key.Length == 0)
                            fail("PLUGIN_DSL_CONDITION", path + ".targetHas", "targetHas 只能是状态名或 {key}");
                    }
                    else fail("PLUGIN_DSL_CONDITION", path + ".targetHas", "targetHas 只能是状态名或 {key}");
                }
                if (k == "skillActive" && v != null && !(v is bool) && !(v is string))
                    fail("PLUGIN_DSL_CONDITION", path + ".skillActive", "skillActive 必须是布尔值或技能 id");
            }
        }

        static void WalkActions(object listObj, string path, Action<string, string, string> fail, int depth)
        {
            if (!(listObj is List<object> list))
            {
                fail("PLUGIN_DSL_ACTION", path, "动作必须是数组");
                return;
            }
            if (depth > 4)
            {
                fail("PLUGIN_DSL_LOOP", path, "then 嵌套超过 4 层");
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                string at = path + "[" + i + "]";
                if (!(list[i] is Dictionary<string, object> node))
                {
                    fail("PLUGIN_DSL_ACTION", at, "动作必须是对象");
                    continue;
                }
                RejectForbidden(node, at, fail);
                var verbs = DslVocab.ACTIONS.Where(k => node.ContainsKey(k)).ToList();
                var extra = node.Keys.Where(k => k != "then" && !DslVocab.ACTIONS.Contains(k)).ToList();
                if (extra.Count > 0) fail("PLUGIN_DSL_ACTION", at, "未知动作字段 " + string.Join(", ", extra));
                if (verbs.Count != 1) fail("PLUGIN_DSL_ACTION", at, "每个动作恰好有一个动作名");
                string verb = verbs.Count > 0 ? verbs[0] : null;
                var body = verb != null ? G(node, verb) : null;
                if (verb != null) WalkActionBody(verb, body, at + "." + verb, fail);
                // `then` 可以写在动作旁边或参数里，两处同时写是歧义
                if (G(node, "then") != null && body is Dictionary<string, object> bd && G(bd, "then") != null)
                    fail("PLUGIN_DSL_ACTION", at, "then 只能写在动作旁边或动作参数里的一处");
                else if (G(node, "then") != null) WalkActions(G(node, "then"), at + ".then", fail, depth + 1);
                else if (body is Dictionary<string, object> bd2 && G(bd2, "then") != null)
                    WalkActions(G(bd2, "then"), at + "." + verb + ".then", fail, depth + 1);
            }
        }

        static void WalkActionBody(string verb, object bodyObj, string path, Action<string, string, string> fail)
        {
            if (!(bodyObj is Dictionary<string, object> body))
            {
                fail("PLUGIN_DSL_ACTION", path, "动作参数必须是对象");
                return;
            }
            if (ACTION_BODY_KEYS.TryGetValue(verb, out var allowed))
                RejectUnknown(body, allowed, path, "PLUGIN_DSL_ACTION", fail, "未知动作参数");
            if (G(body, "target") != null) WalkTarget(G(body, "target"), path + ".target", fail);
            if (verb == "damage")
            {
                if (G(body, "amount") != null) WalkValue(G(body, "amount"), path + ".amount", fail);
                if (G(body, "times") != null && !(G(body, "times") is double tv && tv == Math.Floor(tv) && tv >= 1 && tv <= TIMES_MAX))
                    fail("PLUGIN_DSL_NUMBER", path + ".times", "times 必须是 1 到 " + TIMES_MAX + " 的整数");
                if (G(body, "minRemain") != null) WalkValue(G(body, "minRemain"), path + ".minRemain", fail);
            }
            if (verb == "heal" || verb == "sp" || verb == "dp" || verb == "shield" || verb == "layers")
                if (G(body, "amount") != null) WalkValue(G(body, "amount"), path + ".amount", fail);
            if (verb == "push" || verb == "pull")
                if (G(body, "force") != null) WalkValue(G(body, "force"), path + ".force", fail);
            if (verb == "status")
            {
                if (!(G(body, "key") is string sk) || sk.Length == 0) fail("PLUGIN_DSL_ACTION", path + ".key", "status 需要状态名");
                if (G(body, "duration") != null) WalkValue(G(body, "duration"), path + ".duration", fail);
                if (G(body, "value") != null) WalkValue(G(body, "value"), path + ".value", fail);
            }
            if (verb == "buff")
            {
                if (G(body, "mods") != null) WalkMods(G(body, "mods"), path + ".mods", fail);
                if (G(body, "duration") != null) WalkValue(G(body, "duration"), path + ".duration", fail);
            }
            if (verb == "fx")
            {
                if (!(G(body, "kind") is string fk) || fk.Length == 0) fail("PLUGIN_DSL_ACTION", path + ".kind", "fx 需要 kind");
                foreach (var k in new[] { "radius", "n", "dur" })
                    if (G(body, k) is Dictionary<string, object>) WalkValue(G(body, k), path + "." + k, fail);
            }
            if (verb == "spawnToken")
            {
                if (G(body, "duration") != null) WalkValue(G(body, "duration"), path + ".duration", fail);
                var tile = G(body, "tile");
                bool tileOk = tile == null || Equals(tile, "around")
                              || (tile is Dictionary<string, object> td && G(td, "r") is double r && r == Math.Floor(r)
                                  && G(td, "c") is double c && c == Math.Floor(c));
                if (!tileOk) fail("PLUGIN_DSL_TARGET", path + ".tile", "spawnToken 的 tile 只能是 \"around\" 或 {r, c}");
            }
            if (verb == "layers" && G(body, "bond") != null && !(G(body, "bond") is string))
                fail("PLUGIN_DSL_ACTION", path + ".bond", "layers 的 bond 必须是盟约 id");
        }

        static void WalkTarget(object spec, string path, Action<string, string, string> fail)
        {
            if (spec is string s)
            {
                if (!DslVocab.TARGETS.Contains(s)) fail("PLUGIN_DSL_TARGET", path, "未知目标 " + s);
                return;
            }
            if (IsObj(spec) && ((Dictionary<string, object>)spec).ContainsKey("enemiesInRadius"))
            {
                var sd = (Dictionary<string, object>)spec;
                var allowed = new HashSet<string>(StringComparer.Ordinal) { "enemiesInRadius", "at", "shape", "includeStealth" };
                var extra = sd.Keys.Where(k => !allowed.Contains(k)).ToList();
                if (extra.Count > 0) fail("PLUGIN_DSL_TARGET", path, "未知目标字段 " + string.Join(", ", extra));
                WalkValue(G(sd, "enemiesInRadius"), path, fail);
                var at = G(sd, "at");
                if (at != null && !RADIUS_AT.Contains(Convert.ToString(at)))
                    fail("PLUGIN_DSL_TARGET", path + ".at", "enemiesInRadius.at 只能是 self / target / source / lastSpawn");
                var shape = G(sd, "shape");
                if (shape != null && !Equals(shape, "radius") && !Equals(shape, "chebyshev"))
                    fail("PLUGIN_DSL_TARGET", path + ".shape", "enemiesInRadius.shape 只能是 radius 或 chebyshev");
                if (G(sd, "includeStealth") != null && !(G(sd, "includeStealth") is bool))
                    fail("PLUGIN_DSL_TARGET", path + ".includeStealth", "includeStealth 必须是布尔值");
                return;
            }
            fail("PLUGIN_DSL_TARGET", path, "目标必须是目标名或 {enemiesInRadius}");
        }

        static void WalkMods(object modsObj, string path, Action<string, string, string> fail)
        {
            if (!(modsObj is Dictionary<string, object> mods))
            {
                fail("PLUGIN_DSL_VALUE", path, "数值表必须是对象");
                return;
            }
            foreach (var kv in mods) WalkValue(kv.Value, path + "." + kv.Key, fail);
        }

        sealed class ValueBudget { public int n; }

        static void WalkValue(object expr, string path, Action<string, string, string> fail, int depth = 1, ValueBudget budget = null)
        {
            var b = budget ?? new ValueBudget();
            b.n += 1;
            if (depth > VALUE_CAP) { fail("PLUGIN_DSL_LOOP", path, "取值嵌套超过 64 层"); return; }
            if (b.n > VALUE_CAP) { fail("PLUGIN_DSL_VALUE", path, "取值节点超过 64 个"); return; }
            if (expr is double d)
            {
                if (!Fin(d)) fail("PLUGIN_DSL_NUMBER", path, "数值必须是有限数");
                else if (admitBounds)
                {
                    string zh = DslBounds.LiteralProblem(path, d);
                    if (zh != null) fail("PLUGIN_DATA_BOUND", path, zh);
                }
                return;
            }
            if (expr is string || expr is bool || expr == null) return;
            if (expr is List<object>)
            {
                fail("PLUGIN_DSL_VALUE", path, "数值不能是数组（除非写在 mul/add/min/max/sub/div 里）");
                return;
            }
            if (!(expr is Dictionary<string, object> ed))
            {
                fail("PLUGIN_DSL_VALUE", path, "无法识别的数值");
                return;
            }
            var keys = ed.Keys.Where(k => !VALUE_EXTRA.Contains(k)).ToList();
            if (keys.Count == 0) { fail("PLUGIN_DSL_VALUE", path, "数值表达式是空的"); return; }
            foreach (var k in keys)
                if (FORBIDDEN.Contains(k)) fail("PLUGIN_DSL_LOOP", path + "." + k, "DSL 不接受循环或外部代码");
            var ops = keys.Where(k => DslVocab.VALUE_OPS.Contains(k)).ToList();
            var unknown = keys.Where(k => !DslVocab.VALUE_OPS.Contains(k) && !FORBIDDEN.Contains(k)).ToList();
            foreach (var k in unknown) fail("PLUGIN_DSL_VALUE", path + "." + k, "未知取值运算 " + k);
            // 一个取值对象恰好一个运算
            if (ops.Count != 1 || unknown.Count > 0 || keys.Count != 1)
            {
                if (ops.Count != 1) fail("PLUGIN_DSL_VALUE", path, "取值对象恰好一个运算");
                return;
            }
            string op = ops[0];
            if (op == "bb" && !(G(ed, "bb") is string)) fail("PLUGIN_DSL_VALUE", path + ".bb", "bb 必须是黑板键名");
            if (op == "talent")
            {
                var p = G(ed, "talent") as List<object>;
                if (p == null || p.Count < 2 || !(p[0] is double idx) || idx != Math.Floor(idx) || idx < 0 || !(p[1] is string))
                    fail("PLUGIN_DSL_VALUE", path + ".talent", "talent 必须是 [序号, 键名]");
            }
            if (op == "trait" && !(G(ed, "trait") is string)) fail("PLUGIN_DSL_VALUE", path + ".trait", "trait 必须是键名");
            if (op == "stat")
            {
                if (!DslVocab.STAT_NAMES.Contains(Convert.ToString(G(ed, "stat"))))
                    fail("PLUGIN_DSL_VALUE", path + ".stat", "未知属性 " + G(ed, "stat"));
                var of = G(ed, "of");
                if (of != null && !RADIUS_AT.Contains(Convert.ToString(of)))
                    fail("PLUGIN_DSL_VALUE", path + ".of", "stat.of 只能是 self / target / source / lastSpawn");
            }
            if (op == "batMod")
            {
                WalkValue(G(ed, "batMod"), path + ".batMod", fail, depth + 1, b);
                return;
            }
            if (op == "mul" || op == "add" || op == "sub" || op == "div" || op == "min" || op == "max")
            {
                if (!(G(ed, op) is List<object> xs) || xs.Count == 0)
                    fail("PLUGIN_DSL_VALUE", path + "." + op, op + " 必须是非空数组");
                else
                {
                    for (int i = 0; i < xs.Count; i++)
                    {
                        WalkValue(xs[i], path + "." + op + "[" + i + "]", fail, depth + 1, b);
                        if (b.n > VALUE_CAP || depth + 1 > VALUE_CAP) return;
                    }
                    if (op == "div") LiteralDiv0(xs, path + ".div", fail);
                }
            }
        }

        static void LiteralDiv0(List<object> xs, string path, Action<string, string, string> fail)
        {
            for (int i = 1; i < xs.Count; i++)
                if (xs[i] is double d && d == 0) fail("PLUGIN_DSL_DIV0", path, "除数不能是 0");
        }

        static void WalkMeta(object metaObj, string path, Action<string, string, string> fail)
        {
            if (!(metaObj is Dictionary<string, object> meta))
            {
                fail("PLUGIN_DSL_META", path, "meta 必须是对象");
                return;
            }
            RejectUnknown(meta, META_KEYS, path, "PLUGIN_DSL_META", fail, "未知 meta 字段");
            var key = G(meta, "key");
            if (key != null && (!(key is string ks) || !META_KEY_RE.IsMatch(ks)))
                fail("PLUGIN_DSL_META", path + ".key", "插件键只接受 effect:<插件 id>:<本地名>");
            var on = G(meta, "on");
            if (on != null && !(on is List<object>))
            {
                fail("PLUGIN_DSL_META", path + ".on", "meta.on 必须是数组");
                return;
            }
            var list = on as List<object> ?? new List<object>();
            for (int i = 0; i < list.Count; i++)
            {
                string at = path + ".on[" + i + "]";
                if (!(list[i] is Dictionary<string, object> e))
                {
                    fail("PLUGIN_DSL_META", at, "备战条目必须是对象");
                    continue;
                }
                RejectUnknown(e, PREP_ENTRY_KEYS, at, "PLUGIN_DSL_META", fail, "未知备战字段");
                string when = Convert.ToString(G(e, "when"));
                if (!DslVocab.META_TRIGGERS.Contains(when)) fail("PLUGIN_DSL_TRIGGER", at + ".when", "未知备战触发器 " + (when ?? "null"));
                if (G(e, "if") != null) WalkPrepCond(G(e, "if"), at + ".if", fail);
                if (G(e, "do") != null)
                {
                    if (!(G(e, "do") is List<object> acts)) fail("PLUGIN_DSL_ACTION", at + ".do", "备战动作必须是数组");
                    else for (int j = 0; j < acts.Count; j++) WalkPrepAction(acts[j], at + ".do[" + j + "]", fail);
                }
            }
        }

        static void WalkPrepCond(object condObj, string path, Action<string, string, string> fail)
        {
            if (!(condObj is Dictionary<string, object> cond))
            {
                fail("PLUGIN_DSL_CONDITION", path, "备战条件必须是对象");
                return;
            }
            foreach (var k in cond.Keys)
            {
                if (!PREP_CONDITIONS.Contains(k))
                {
                    string zh = DslVocab.CONDITIONS.Contains(k) ? "备战条件不能用这一条（" + k + "）" : "未知备战条件 " + k;
                    fail("PLUGIN_DSL_CONDITION", path + "." + k, zh);
                }
            }
            if (G(cond, "round") != null && !(G(cond, "round") is double rd && rd == Math.Floor(rd)))
                fail("PLUGIN_DSL_NUMBER", path + ".round", "round 必须是整数");
            if (G(cond, "chance") != null) WalkValue(G(cond, "chance"), path + ".chance", fail);
            if (G(cond, "bondActive") != null)
            {
                var v = G(cond, "bondActive");
                if (v is string s)
                {
                    if (s.Length == 0) fail("PLUGIN_DSL_CONDITION", path + ".bondActive", "bondActive 需要盟约 id");
                }
                else if (IsObj(v))
                {
                    var vd = (Dictionary<string, object>)v;
                    if (G(vd, "tier") != null) WalkValue(G(vd, "tier"), path + ".bondActive.tier", fail);
                    if (!(G(vd, "id") is string id) || id.Length == 0)
                        fail("PLUGIN_DSL_CONDITION", path + ".bondActive.id", "bondActive 需要盟约 id");
                }
                else fail("PLUGIN_DSL_CONDITION", path + ".bondActive", "bondActive 需要盟约 id");
            }
        }

        static void WalkPrepAction(object nodeObj, string path, Action<string, string, string> fail)
        {
            if (!(nodeObj is Dictionary<string, object> node))
            {
                fail("PLUGIN_DSL_ACTION", path, "备战动作必须是对象");
                return;
            }
            var extra = node.Keys.Where(k => !DslVocab.META_ACTIONS.Contains(k)).ToList();
            if (extra.Count > 0) fail("PLUGIN_DSL_ACTION", path, "未知备战字段 " + string.Join(", ", extra));
            var verbs = DslVocab.META_ACTIONS.Where(k => node.ContainsKey(k)).ToList();
            if (verbs.Count != 1) fail("PLUGIN_DSL_ACTION", path, "备战动作只能是 funds、layers 或 gainItem");
            if (verbs.Count == 0) return;
            string verb = verbs[0];
            if (!(G(node, verb) is Dictionary<string, object> body))
            {
                fail("PLUGIN_DSL_ACTION", path + "." + verb, "备战动作的参数必须是对象");
                return;
            }
            RejectUnknown(body, PREP_BODY_KEYS[verb], path + "." + verb, "PLUGIN_DSL_ACTION", fail, "未知备战参数");
            if (verb == "funds" || verb == "layers")
                if (G(body, "amount") != null) WalkValue(G(body, "amount"), path + ".amount", fail);
            if (verb == "layers" && !(G(body, "bond") is string))
                fail("PLUGIN_DSL_ACTION", path + ".bond", "layers 需要盟约 id");
            if (verb == "gainItem" && !(G(body, "item") is string))
                fail("PLUGIN_DSL_ACTION", path + ".item", "gainItem 需要物品 id");
            if (verb == "funds" && G(body, "setIncome") != null && !(G(body, "setIncome") is bool))
                fail("PLUGIN_DSL_ACTION", path + ".setIncome", "setIncome 必须是布尔值");
        }

        public static string FormatProblems(List<DslProblem> problems)
            => string.Join("; ", (problems ?? new List<DslProblem>()).Select(p => p.code + " " + p.path + ": " + p.zh));
    }
}
