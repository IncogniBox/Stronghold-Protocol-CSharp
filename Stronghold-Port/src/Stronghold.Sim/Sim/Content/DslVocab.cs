// Stronghold.Sim / Content/DslVocab.cs
//
// 逐行移植自原工程 server/sim/content/dsl/vocab.js（P2 DSL 的封闭词表：值表达式 / 条件 / 目标 / 动作 / 触发器）。
// 动作全部走引擎助手；DSL 造成的伤害带 `dsl` 标记，hitDealt 看到它就不再进入自己。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class DslEnv
    {
        public Dictionary<string, object> bb;
        public Dictionary<string, object> chess;
        public Dictionary<string, object> def;
        public string pluginId;
        public double budget = DslBudget.DEFAULT_BUDGET;
        public Dictionary<string, object> spec;
    }

    public sealed class DslRuntime
    {
        public Battle battle;
        public Unit unit;
        public Unit target;
        public Unit source;
        public DamageInfo dmg;
        public List<Unit> targets;
        public string hook;
        public object skill;
        public DslEnv env;
        public string pluginId;
        public Unit lastSpawn;
        public bool halt;
        public int depth;
    }

    public static class DslVocab
    {
        public const double TICK = Constants.TICK;

        public static readonly string[] TRIGGERS =
        {
            "always", "deploy", "battleStart", "attack", "hitDealt", "hitTaken", "kill", "allyDeath",
            "skillStart", "skillEnd", "every", "hpBelow",
        };

        public static readonly string[] CONDITIONS =
        {
            "chance", "targetHas", "selfHpBelow", "enemiesInRange", "bondActive", "skillActive",
        };

        public static readonly string[] ACTIONS =
        {
            "buff", "status", "damage", "heal", "sp", "dp", "push", "pull", "spawnToken", "layers", "shield", "fx",
        };

        public static readonly string[] TARGETS =
        {
            "self", "target", "source", "alliesInRange", "enemiesInRange", "enemiesInRadius", "lowestHpAlly", "allAllies",
        };

        public static readonly string[] VALUE_OPS =
        {
            "bb", "talent", "trait", "stat", "batMod", "mul", "add", "sub", "div", "min", "max",
        };

        public static readonly string[] META_TRIGGERS =
        {
            "roundStart", "income", "buy", "sell", "refresh", "merge", "levelUp", "battleResult",
        };

        public static readonly string[] META_ACTIONS = { "funds", "layers", "gainItem" };

        public static readonly string[] SKILL_KINDS = { "instant", "duration", "ammo", "charges", "toggle", "passive" };
        public static readonly string[] STAT_NAMES = { "atk", "maxHp", "hp", "def", "res" };

        public const int THEN_MAX_DEPTH = 4;
        public const int TIMES_MAX = 8;

        public static readonly System.Text.RegularExpressions.Regex PLUGIN_ID_RE =
            new System.Text.RegularExpressions.Regex(@"^[A-Za-z0-9_-]{1,64}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        static bool Has(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);

        static List<object> List(object v)
            => v is List<object> l ? l : (v == null ? new List<object>() : new List<object> { v });

        // -------------------------------------------------------------------------------------------------------------
        // 值表达式

        /// <summary>解析一个值表达式（数字直通；bb/talent/trait 在建 kit 时读；stat 读活单位；四则 / min / max 可嵌套）。</summary>
        public static double ResolveValue(object expr, DslEnv env, DslRuntime rt = null)
        {
            if (expr is double d) return Fin(d) ? d : 0;
            if (expr is int i) return i;
            if (expr is bool b) return b ? 1 : 0;
            if (expr == null) return 0;
            if (expr is string s) return Num(s, 0);
            if (!(expr is Dictionary<string, object> dict)) return 0;
            var bb = env?.bb;
            var chess = env?.chess;
            if (Has(dict, "bb")) return Num(bb != null && bb.TryGetValue(Convert.ToString(G(dict, "bb")) ?? "", out var bv) ? bv : null,
                Num(G(dict, "default"), 0));
            if (Has(dict, "talent"))
            {
                var pair = G(dict, "talent");
                double iVal = pair is List<object> pl && pl.Count > 0 ? Num(pl[0]) : 0;
                object key = pair is List<object> pl2 && pl2.Count > 1 ? pl2[1] : null;
                var tb = KitShared.TalentBb(chess, (int)iVal);
                return Num(key != null && tb != null && tb.TryGetValue(Convert.ToString(key) ?? "", out var tv) ? tv : null,
                    Num(G(dict, "default"), 0));
            }
            if (Has(dict, "trait"))
            {
                var tb = KitShared.TraitBb(chess);
                string key = Convert.ToString(G(dict, "trait")) ?? "";
                return Num(tb != null && tb.TryGetValue(key, out var tv) ? tv : null, Num(G(dict, "default"), 0));
            }
            if (Has(dict, "stat")) return ReadStat(dict, rt);
            if (Has(dict, "batMod"))
            {
                var defSkill = O(env?.def, "skill");
                var chessSkill = O(chess, "skill");
                string desc = Convert.ToString(G(defSkill, "description"))
                              ?? Convert.ToString(G(chessSkill, "desc")) ?? "";
                return KitShared.BatMod(ResolveValue(G(dict, "batMod"), env, rt), chess, desc);
            }
            if (Has(dict, "mul"))
            {
                double a = 1;
                foreach (var x in List(G(dict, "mul"))) a *= ResolveValue(x, env, rt);
                return Fin(a) ? a : 0;
            }
            if (Has(dict, "add"))
            {
                double a = 0;
                foreach (var x in List(G(dict, "add"))) a += ResolveValue(x, env, rt);
                return Fin(a) ? a : 0;
            }
            if (Has(dict, "sub"))
            {
                var xs = List(G(dict, "sub")).Select(x => ResolveValue(x, env, rt)).ToList();
                double a = xs.Count > 0 ? xs[0] : 0;
                for (int j = 1; j < xs.Count; j++) a -= xs[j];
                return Fin(a) ? a : 0;
            }
            if (Has(dict, "div"))
            {
                var xs = List(G(dict, "div")).Select(x => ResolveValue(x, env, rt)).ToList();
                double a = xs.Count > 0 ? xs[0] : 0;
                for (int j = 1; j < xs.Count; j++)
                {
                    double dv = xs[j];
                    if (!Fin(dv) || dv == 0) return 0;
                    a /= dv;
                }
                return Fin(a) ? a : 0;
            }
            if (Has(dict, "min"))
            {
                var xs = List(G(dict, "min")).Select(x => ResolveValue(x, env, rt)).Where(Fin).ToList();
                return xs.Count > 0 ? xs.Min() : 0;
            }
            if (Has(dict, "max"))
            {
                var xs = List(G(dict, "max")).Select(x => ResolveValue(x, env, rt)).Where(Fin).ToList();
                return xs.Count > 0 ? xs.Max() : 0;
            }
            return 0;
        }

        static Unit UnitOf(string of, DslRuntime rt)
        {
            if (rt == null) return null;
            if (of == "lastSpawn") return rt.lastSpawn;
            if (of == "target") return rt.target;
            if (of == "source") return rt.source;
            return rt.unit;
        }

        static double ReadStat(Dictionary<string, object> expr, DslRuntime rt)
        {
            var u = UnitOf(Convert.ToString(G(expr, "of")) ?? "self", rt);
            if (u == null) return 0;
            var st = u.s;
            switch (Convert.ToString(G(expr, "stat")))
            {
                case "atk": return Num(st?.atk);
                case "maxHp": return Num(st?.maxHp);
                case "hp": return Num(u.hp);
                case "def": return Num(st?.def);
                case "res": return Num(st?.res);
                default: return 0;
            }
        }

        /// <summary>解析一层 mod / flag 表：对象是值表达式；数字直通后走 DSL 上限。</summary>
        public static Dictionary<string, object> ResolveMods(Dictionary<string, object> mods, DslEnv env, DslRuntime rt = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (mods == null) return outp;
            foreach (var kv in mods)
            {
                double n = kv.Value is double dv ? dv : ResolveValue(kv.Value, env, rt);
                if (Fin(n)) outp[kv.Key] = DslBounds.Clamp("mods." + kv.Key, n);
            }
            return outp;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 条件

        /// <summary>条件之间是 AND；结构检查先跑，失败不掷随机数。</summary>
        public static bool EvalCond(Dictionary<string, object> cond, DslRuntime rt)
        {
            if (cond == null) return true;
            foreach (var kv in cond)
            {
                if (kv.Key == "chance") continue;
                if (!EvalOne(kv.Key, kv.Value, rt)) return false;
            }
            if (cond.TryGetValue("chance", out var ch))
            {
                double p = ResolveValue(ch, rt.env, rt);
                var rng = rt.battle?.rng;
                if (rng == null) return false;
                return rng.Chance(p);
            }
            return true;
        }

        static bool EvalOne(string key, object value, DslRuntime rt)
        {
            var unit = rt.unit;
            switch (key)
            {
                case "targetHas":
                {
                    string name = value is string s ? s : Convert.ToString(G(value, "key"));
                    return HasMark(rt.target, name);
                }
                case "selfHpBelow":
                {
                    double n = ResolveValue(value, rt.env, rt);
                    return unit != null && unit.hpRatio < n;
                }
                case "enemiesInRange":
                {
                    double n = ResolveValue(value, rt.env, rt);
                    return KitShared.EnemiesInGrid(rt.battle, unit, null).Count >= n;
                }
                case "bondActive":
                {
                    string id = value is string s ? s : Convert.ToString(G(value, "id"));
                    object tierObj = value is Dictionary<string, object> vd && vd.ContainsKey("tier") ? vd["tier"] : null;
                    double? tier = tierObj != null ? ResolveValue(tierObj, rt.env, rt) : (double?)null;
                    var b = BondOf(rt, id);
                    if (b == null || !Json.Truthy(G(b, "active"))) return false;
                    return tier == null || Num(G(b, "tier"), 0) >= tier.Value;
                }
                case "skillActive":
                {
                    var sk = unit?.skill;
                    if (sk == null || !sk.active) return false;
                    if (value is bool bv) return bv;
                    if (value is string sv) return sk.id == sv;
                    return false;
                }
                default: return false;
            }
        }

        static bool HasMark(Unit u, string key)
        {
            if (u == null || string.IsNullOrEmpty(key)) return false;
            if (u.s?.flags != null && u.s.flags.TryGetValue(key, out var f) && f) return true;
            return u.FindBuff(key) != null;
        }

        static Dictionary<string, object> BondOf(DslRuntime rt, string id)
        {
            if (string.IsNullOrEmpty(id) || rt.battle == null || rt.unit == null) return null;
            var ps = rt.battle.GetPlayer(rt.unit.ownerId);
            if (ps?.bonds == null) return null;
            return ps.bonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 目标

        public static List<Unit> ResolveTargets(object spec, DslRuntime rt)
        {
            var unit = rt.unit;
            var battle = rt.battle;
            if (spec == null || Equals(spec, "self")) return unit != null ? new List<Unit> { unit } : new List<Unit>();
            if (Equals(spec, "target")) return rt.target != null ? new List<Unit> { rt.target } : new List<Unit>();
            if (Equals(spec, "source")) return rt.source != null ? new List<Unit> { rt.source } : new List<Unit>();
            if (Equals(spec, "alliesInRange")) return battle.AlliesInGrid(unit);
            if (Equals(spec, "enemiesInRange")) return KitShared.EnemiesInGrid(battle, unit, null);
            if (Equals(spec, "lowestHpAlly"))
            {
                var a = battle.LowestHpAllyInRange(unit);
                return a != null ? new List<Unit> { a } : new List<Unit>();
            }
            if (Equals(spec, "allAllies")) return battle.AlliesFor(unit, unit?.ownerId);
            if (spec is Dictionary<string, object> sd && sd.ContainsKey("enemiesInRadius"))
            {
                double r = ResolveValue(sd["enemiesInRadius"], rt.env, rt);
                string at = Convert.ToString(G(sd, "at")) ?? "self";
                var anchor = at == "self" ? unit : AnchorOf(at, rt);
                if (anchor == null || !Fin(anchor.x) || !Fin(anchor.y)) return new List<Unit>();
                bool chebyshev = Convert.ToString(G(sd, "shape")) == "chebyshev";
                bool stealth = G(sd, "includeStealth") is bool st && st;
                if (!chebyshev && !stealth) return battle.FoesInRadius(anchor.x, anchor.y, r);
                var outp = new List<Unit>();
                double r2 = r * r + 1e-9;
                foreach (var e in battle.Enemies)
                {
                    if (!e.alive || e.hidden) continue;
                    var f = e.s?.flags;
                    if (f != null && f.TryGetValue("untargetable", out var ut) && ut) continue;
                    if (!stealth && f != null && f.TryGetValue("stealth", out var stf) && stf && Targeting.EnemyStealthed(e)) continue;
                    if (chebyshev)
                    {
                        if (KitShared.Cheb(anchor, e) > r) continue;
                    }
                    else
                    {
                        double dx = e.x - anchor.x, dy = e.y - anchor.y;
                        if (dx * dx + dy * dy > r2) continue;
                    }
                    outp.Add(e);
                }
                return outp;
            }
            return new List<Unit>();
        }

        static Unit AnchorOf(string at, DslRuntime rt)
        {
            if (at == "lastSpawn") return rt.lastSpawn;
            if (at == "target") return rt.target;
            if (at == "source") return rt.source;
            return rt.unit;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 动作

        static void DoFx(Dictionary<string, object> body, DslRuntime rt)
        {
            var anchor = AnchorOf(Convert.ToString(G(body, "at")) ?? "self", rt);
            if (anchor == null || !Fin(anchor.x) || !Fin(anchor.y)) return;
            var extra = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(G(body, "id") is bool bid && !bid)) extra["id"] = (double)anchor.id;
            foreach (var k in new[] { "radius", "skill", "token", "n", "dur" })
            {
                var v = G(body, k);
                if (v == null) continue;
                extra[k] = v is Dictionary<string, object> ? (object)ResolveValue(v, rt.env, rt) : v;
            }
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = anchor.x, ["y"] = anchor.y };
            foreach (var kv in extra) d[kv.Key] = kv.Value;
            rt.battle.Fx(Convert.ToString(G(body, "kind")), d);
        }

        static string TokenIdOf(Dictionary<string, object> body, DslEnv env)
        {
            var t = G(body, "token");
            if (t is string ts) return ts;
            if (!(t is Dictionary<string, object> td)) return null;
            if (G(td, "id") is string id) return id;
            if (Json.Truthy(G(td, "override")))
            {
                string ov = Convert.ToString(G(O(env?.chess, "skill"), "overrideTokenKey"));
                if (!string.IsNullOrEmpty(ov)) return ov;
                var tokens = G(env?.chess, "tokens") as List<object> ?? new List<object>();
                var needles = G(td, "match") as List<object> ?? new List<object>();
                foreach (var tok in tokens)
                {
                    string s = Convert.ToString(tok);
                    if (s != null && needles.Any(n => s.Contains(Convert.ToString(n) ?? ""))) return s;
                }
                return G(td, "fallback") as string;
            }
            return G(td, "fallback") as string;
        }

        /// <summary>[r, c] 或 null。</summary>
        static int[] TileOf(Dictionary<string, object> body, DslRuntime rt)
        {
            var battle = rt.battle;
            var unit = rt.unit;
            var tile = G(body, "tile");
            if (Equals(tile, "around")) return KitShared.FreeTileAround(battle, unit, (r, c) => battle.grid.CanStand(r, c));
            if (tile is Dictionary<string, object> td
                && G(td, "r") is double rd && G(td, "c") is double cd
                && rd == Math.Floor(rd) && cd == Math.Floor(cd))
            {
                int r = (int)rd, c = (int)cd;
                if (!KitShared.SummonTileFree(battle, r, c) || !battle.grid.CanStand(r, c)) return null;
                return new[] { r, c };
            }
            return null;
        }

        static Unit DamageSource(Dictionary<string, object> body, DslRuntime rt)
        {
            if (Convert.ToString(G(body, "from")) == "lastSpawn") return rt.lastSpawn;
            if (Convert.ToString(G(body, "from")) == "source") return rt.source ?? rt.unit;
            return rt.unit;
        }

        static void DoDamage(Dictionary<string, object> body, Unit target, DslRuntime rt)
        {
            var src = DamageSource(body, rt);
            if (src == null || target == null) return;
            var env = rt.env;
            double amount = ResolveValue(G(body, "amount"), env, rt);
            if (!(amount > 0) || !Fin(amount)) return;
            var tags = (G(body, "tags") as List<object>)?.Select(x => Convert.ToString(x)).Where(x => x != null).ToList()
                       ?? new List<string>();
            if (!tags.Contains("dsl")) tags.Add("dsl");
            if (Json.Truthy(G(body, "lose")))
            {
                // lose: true → loseHp（流失）；minRemain 会让 HP 低于该余量时跳过
                double? remain = G(body, "minRemain") != null ? ResolveValue(G(body, "minRemain"), env, rt) : (double?)null;
                if (remain != null && target.hp - amount < remain.Value) return;
                rt.battle.LoseHp(target, amount, new LoseHpOpts { source = src, tags = tags.ToList() });
                return;
            }
            object timesObj = G(body, "times") ?? 1.0;
            double times = Math.Max(1, Math.Min(TIMES_MAX, Math.Floor(Num(timesObj, 1))));
            for (int i = 0; i < times && target.alive; i++)
            {
                var d = rt.battle.MakeDamage(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["amount"] = ResolveValue(G(body, "amount"), env, rt),
                    ["type"] = Convert.ToString(G(body, "type")) ?? "phys",
                    ["isSkill"] = Json.Truthy(G(body, "isSkill")),
                    ["tags"] = tags.Select(x => (object)x).ToList(),
                });
                if (G(body, "canDodge") != null) d.canDodge = Json.Truthy(G(body, "canDodge"));
                if (G(body, "isAttack") != null) d.isAttack = Json.Truthy(G(body, "isAttack"));
                rt.battle.DealDamage(src, target, d);
            }
        }

        static void ApplyBody(string verb, Dictionary<string, object> body, DslRuntime rt, List<object> thenList)
        {
            var battle = rt.battle;
            var unit = rt.unit;
            var env = rt.env;
            string pluginId = rt.pluginId;
            if (verb == "fx") { DoFx(body, rt); return; }
            if (verb == "dp")
            {
                double n = ResolveValue(G(body, "amount"), env, rt);
                if (!Fin(n)) return;
                bool fx = Json.Truthy(G(body, "fx"));
                // 有 fx 时 n 为 0 也发事件；无 fx 时 n ≤ 0 不做事
                if (n != 0 || fx) battle.AddDp(unit.ownerId, n);
                if (fx) battle.Fx("dp", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = unit.x, ["y"] = unit.y, ["n"] = n, ["id"] = (double)unit.id,
                });
                return;
            }
            if (verb == "layers")
            {
                double n = ResolveValue(G(body, "amount"), env, rt);
                if (!(n > 0) || !(G(body, "bond") is string bond)) return;
                battle.AddLayers(unit.ownerId, bond, n, "plugin:" + pluginId,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["source"] = unit });
                return;
            }
            if (verb == "spawnToken")
            {
                string tokenId = TokenIdOf(body, env);
                var tile = TileOf(body, rt);
                if (tokenId == null || tile == null) { if (Json.Truthy(G(body, "stop"))) rt.halt = true; return; }
                var opts = new Dictionary<string, object>(StringComparer.Ordinal);
                if (G(body, "duration") != null) opts["duration"] = ResolveValue(G(body, "duration"), env, rt);
                var tok = battle.SpawnToken(unit, tokenId, tile[0], tile[1], opts);
                if (tok == null) { if (Json.Truthy(G(body, "stop"))) rt.halt = true; return; }
                rt.lastSpawn = tok;
                string memKey = G(body, "mem") as string;
                if (!string.IsNullOrEmpty(memKey)) unit.mem[memKey] = tok;
                if (Json.Truthy(G(body, "fx")))
                    battle.Fx("summon", new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = tok.x, ["y"] = tok.y, ["id"] = (double)tok.id, ["token"] = tokenId,
                    });
                return;
            }

            var targets = ResolveTargets(G(body, "target"), rt);
            var saved = rt.target;
            foreach (var t in targets)
            {
                if (rt.halt) break;
                rt.target = t;
                if (verb == "buff")
                {
                    var mods = G(body, "mods") != null ? ResolveMods(O(body, "mods"), env, rt) : null;
                    var buff = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = G(body, "key") is string bk && bk.Length > 0 ? bk : "dsl:" + pluginId + ":buff",
                        ["mods"] = mods,
                        ["source"] = unit,
                        ["tags"] = KitShared.L("plugin:" + pluginId)
                            .Concat(G(body, "tags") as List<object> ?? new List<object>()).ToList(),
                    };
                    if (G(body, "duration") != null) buff["duration"] = ResolveValue(G(body, "duration"), env, rt);
                    if (Json.Truthy(G(body, "persist"))) buff["persist"] = true;
                    battle.AddBuff(t, buff);
                }
                else if (verb == "status")
                {
                    double dur = ResolveValue(G(body, "duration"), env, rt);
                    var opts = new StatusOpts { duration = dur, source = unit };
                    if (G(body, "value") != null) opts.value = ResolveValue(G(body, "value"), env, rt);
                    battle.ApplyStatus(t, Convert.ToString(G(body, "key")), opts);
                }
                else if (verb == "damage") DoDamage(body, t, rt);
                else if (verb == "heal") battle.Heal(unit, t, ResolveValue(G(body, "amount"), env, rt));
                else if (verb == "sp") KitShared.GiveSp(t, ResolveValue(G(body, "amount"), env, rt), "talent");
                else if (verb == "push")
                    battle.Push(t, ResolveValue(G(body, "force"), env, rt),
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["from"] = unit, ["effect"] = Json.Truthy(G(body, "effect")),
                        });
                else if (verb == "pull")
                    battle.Pull(t, ResolveValue(G(body, "force"), env, rt),
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["to"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = unit.x, ["y"] = unit.y },
                            ["center"] = unit,
                        });
                else if (verb == "shield")
                {
                    var buff = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = G(body, "key") is string sk && sk.Length > 0 ? sk : "dsl:" + pluginId + ":shield",
                        ["shield"] = ResolveValue(G(body, "amount"), env, rt),
                        ["shieldHits"] = G(body, "hits") != null ? ResolveValue(G(body, "hits"), env, rt) : 0.0,
                        ["source"] = unit,
                        ["tags"] = KitShared.L("plugin:" + pluginId),
                        ["visible"] = !(G(body, "visible") is bool vb && !vb),
                    };
                    if (G(body, "duration") != null) buff["duration"] = ResolveValue(G(body, "duration"), env, rt);
                    battle.AddBuff(t, buff);
                }
                if (thenList != null && thenList.Count > 0) RunActions(thenList, rt, rt.depth + 1);
            }
            rt.target = saved;
        }

        static string ActionVerb(Dictionary<string, object> node)
        {
            if (node == null) return null;
            foreach (var k in ACTIONS) if (node.ContainsKey(k)) return k;
            return null;
        }

        /// <summary>跑一组动作；每个节点消耗一次预算。返回 false 表示该插件已被停用。</summary>
        public static bool RunActions(List<object> list, DslRuntime rt, int depth = 0)
        {
            if (list == null || depth > THEN_MAX_DEPTH) return !rt.halt;
            rt.depth = depth;
            double limit = rt.env != null && rt.env.budget > 0 ? rt.env.budget : DslBudget.DEFAULT_BUDGET;
            foreach (var item in list)
            {
                if (rt.halt) return false;
                var node = item as Dictionary<string, object>;
                string verb = ActionVerb(node);
                if (verb == null) continue;
                if (!DslBudget.Charge(rt.battle, rt.unit, rt.pluginId, limit)) return false;
                // operatorTrait 的 lower 会把带 maxPerBattle / activeOnly 的 layers 换成预算体（JS 里是带 getter 的对象）
                if (verb == "layers" && node.TryGetValue("layers", out var layersRaw0)
                    && layersRaw0 is OperatorTraits.TraitLayers traitLayers)
                {
                    double tn = traitLayers.Next(v => ResolveValue(v, rt.env, rt));
                    if (tn > 0 && traitLayers.rest.TryGetValue("bond", out var traitBond) && traitBond is string traitBondId)
                        rt.battle.AddLayers(rt.unit.ownerId, traitBondId, tn, "plugin:" + rt.pluginId,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["source"] = rt.unit });
                    var traitThen = node.TryGetValue("then", out var ttn) && ttn is List<object> ttnl ? ttnl
                        : traitLayers.rest.TryGetValue("then", out var bt2) && bt2 is List<object> btl2 ? btl2 : null;
                    if (traitThen != null) RunActions(traitThen, rt, depth + 1);
                    continue;
                }
                var body = O(node, verb);
                if (body == null) continue;
                List<object> thenList = node.TryGetValue("then", out var nt) && nt is List<object> ntl ? ntl
                    : body.TryGetValue("then", out var bt) && bt is List<object> btl ? btl : null;
                bool perTarget = verb == "damage" || verb == "status" || verb == "buff" || verb == "heal"
                                 || verb == "sp" || verb == "push" || verb == "pull" || verb == "shield";
                ApplyBody(verb, body, rt, perTarget ? thenList : null);
                if (!perTarget && thenList != null) RunActions(thenList, rt, depth + 1);
            }
            return !rt.halt;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 触发器

        public static DslRuntime MakeRuntime(Battle battle, Unit unit, DslEnv env)
            => new DslRuntime { battle = battle, unit = unit, env = env, pluginId = env.pluginId, skill = unit?.skill };

        sealed class TriggerState
        {
            public int seq;
            public double last = double.NegativeInfinity;
            public bool latched;
            public double cd;
        }

        static bool AllowDown(string when)
            => when == "battleStart" || when == "always" || when == "allyDeath" || when == "deploy";

        static void Fire(Dictionary<string, object> talent, Battle battle, Unit unit, DslEnv env,
            TriggerState state, DslRuntime rt)
        {
            string when = Convert.ToString(G(talent, "when"));
            if (!AllowDown(when) && !unit.alive) return;
            if (unit.deploySeq != state.seq)
            {
                state.seq = unit.deploySeq;
                state.last = double.NegativeInfinity;
                state.latched = false;
            }
            double cd = state.cd;
            if (cd > 0 && battle.time - state.last < cd - 1e-9) return;
            rt.pluginId = env.pluginId;
            rt.battle = battle;
            rt.unit = unit;
            rt.env = env;
            var cond = O(talent, "if");
            if (!EvalCond(cond, rt)) return;
            bool ran = RunActions(G(talent, "do") as List<object>, rt);
            if (ran && cd > 0) state.last = battle.time;
        }

        /// <summary>安装一个天赋触发器。cooldown / hpBelow 锁存在闭包里，按「每单位每场」计。</summary>
        public static void InstallTrigger(Dictionary<string, object> talent, Battle battle, Unit unit, DslEnv env)
        {
            string when = Convert.ToString(G(talent, "when"));
            var state = new TriggerState
            {
                seq = unit.deploySeq,
                cd = G(talent, "cooldown") != null ? ResolveValue(G(talent, "cooldown"), env, null) : 0,
            };
            void FireNew(Unit target = null, Unit source = null, DamageInfo dmg = null, List<Unit> targets = null,
                string hook = null, object skill = null)
            {
                var rt = MakeRuntime(battle, unit, env);
                rt.target = target;
                rt.source = source;
                rt.dmg = dmg;
                rt.targets = targets;
                rt.hook = hook;
                rt.skill = skill ?? unit.skill;
                Fire(talent, battle, unit, env, state, rt);
            }

            switch (when)
            {
                case "always":
                    if (unit.alive) { FireNew(hook: "always"); return; }
                    {
                        bool done = false;
                        battle.On("deploy", (c, _) =>
                        {
                            if (done || !(G(c, "unit") is Unit cu) || cu != unit || !unit.alive) return;
                            done = true;
                            FireNew(hook: "always");
                        }, 0, unit);
                    }
                    return;
                case "every":
                {
                    double sec = ResolveValue(G(talent, "seconds"), env, null);
                    var sched = battle.Every(sec, (_, __) => FireNew(hook: "every"), unit);
                    DslBudget.TrackTimer(battle, env.pluginId, sched, env.budget);
                    return;
                }
                case "hpBelow":
                {
                    double below = ResolveValue(G(talent, "below"), env, null);
                    void Check()
                    {
                        if (!unit.alive) return;
                        bool under = unit.hpRatio < below;
                        if (under && !state.latched) { state.latched = true; FireNew(hook: "hpBelow"); }
                        else if (!under) state.latched = false;
                    }
                    battle.On("tick", (_, __) => Check(), 0, unit);
                    battle.On("damaged", (c, _) => { if (((DamagedCtx)c).target == unit) Check(); }, 0, unit);
                    return;
                }
                case "deploy":
                    battle.On("deploy", (c, _) => { if (G(c, "unit") == unit) FireNew(hook: "deploy"); }, 0, unit);
                    return;
                case "battleStart":
                    battle.On("battleStart", (_, __) => FireNew(hook: "battleStart"), 0, unit);
                    return;
                case "attack":
                    battle.On("attack", (c, _) =>
                    {
                        if (G(c, "attacker") != unit) return;
                        var ts = G(c, "targets") as List<Unit>;
                        FireNew(target: ts != null && ts.Count > 0 ? ts[0] : null, source: unit, hook: "attack",
                            targets: ts);
                    }, 0, unit);
                    return;
                case "hitDealt":
                    battle.On("hit", (c, _) =>
                    {
                        var hc = (HitCtx)c;
                        if (hc.source != unit) return;
                        if (hc.dmg?.tags != null && hc.dmg.tags.Contains("dsl")) return;
                        FireNew(target: hc.target, source: unit, dmg: hc.dmg, hook: "hitDealt");
                    }, 0, unit);
                    return;
                case "hitTaken":
                    battle.On("damaged", (c, _) =>
                    {
                        var dc = (DamagedCtx)c;
                        if (dc.target != unit) return;
                        if (dc.dmg?.tags != null && dc.dmg.tags.Contains("dsl")) return;
                        if (!KitShared.ByEnemyAttack(dc)) return;
                        FireNew(target: unit, source: dc.source, dmg: dc.dmg, hook: "hitTaken");
                    }, 0, unit);
                    return;
                case "kill":
                    battle.On("kill", (c, _) =>
                    {
                        if (G(c, "killer") != unit) return;
                        FireNew(target: G(c, "victim") as Unit, source: unit, hook: "kill");
                    }, 0, unit);
                    return;
                case "allyDeath":
                    battle.On("death", (c, _) =>
                    {
                        var u = G(c, "unit") as Unit;
                        if (u == null || u == unit || u.side != "ally") return;
                        if (u.ownerId != null && unit.ownerId != null && !Equals(u.ownerId, unit.ownerId)) return;
                        FireNew(target: u, source: (G(c, "killer") ?? G(c, "source")) as Unit, hook: "allyDeath");
                    }, 0, unit);
                    return;
                case "skillStart":
                case "skillEnd":
                    battle.On(when, (c, _) =>
                    {
                        if (G(c, "unit") != unit) return;
                        FireNew(hook: when, skill: G(c, "skill"));
                    }, 0, unit);
                    return;
            }
        }

        /// <summary>把技能的 on.* 动作表绑成 SkillSpec 回调。</summary>
        public static Func<SkillCtx, object> SkillCallback(List<object> actions, DslEnv env)
        {
            return ctx =>
            {
                var rt = MakeRuntime(ctx.battle as Battle, ctx.unit, env);
                rt.target = ctx.target;
                rt.source = ctx.unit;
                rt.dmg = null;
                rt.targets = ctx.targets;
                rt.skill = ctx.skill;
                RunActions(actions, rt);
                return null;
            };
        }
    }
}
