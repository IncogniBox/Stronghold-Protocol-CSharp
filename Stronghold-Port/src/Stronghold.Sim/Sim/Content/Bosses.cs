// Stronghold.Sim / Content/Bosses.cs
//
// 逐行移植自原工程 server/sim/content/bosses.js：脚本化领袖（boss_1…boss_10）与它们的部件。
//   install / 模板解析 / 分支生成 / 双人镜像 / 自缚领袖 / fairOrder / 15 个 boss kit。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static class Bosses
    {
        public const double PART_TRANSFER = 1;
        public const double BLADE_TRANSFER = PART_TRANSFER;
        static readonly Dictionary<string, double> BLADE_ATK_SCALE = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["enemy_9015_acstmb"] = 1.5,
        };
        static readonly Dictionary<string, string> BLADE_HAND = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["enemy_9014_acstma"] = "left_hand", ["enemy_9015_acstmb"] = "right_hand",
        };
        public const string DRONE_LINK_BASE = "pool";
        const double LUCIEN_AOE_RADIUS = 2;
        const double ECHO_PULSE_RADIUS = 1.6;
        static readonly Dictionary<string, double> ECHO_ENSEMBLE_RADIUS = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["gold"] = 0.8, ["dark"] = 1.6,
        };
        const double ECHO_BLOCK_WEIGHT = 2;
        const double PIPE_STRIKE_GAP = 0.4;
        const double TENTACLE_STUN = 5, TENTACLE_RADIUS = 1;
        const double ROCKFALL_DELAY = 1, DOOM_DELAY = 4;
        static readonly double[] ROCKFALL_TARGETS = { 2, 4, 8 };
        /// <summary>昆图斯各技能的官方片段长度（s）；冷却从片段结束起算（bosses.js QUINTUS_CLIP）。</summary>
        static readonly Dictionary<string, double> QUINTUS_CLIP = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["Tidewater"] = 1.667, ["Rockfall"] = 3, ["SummonTentac"] = 2, ["Doom"] = 4.467,
        };
        static readonly HashSet<string> QUINTUS_ATTACK_SKILLS = new HashSet<string>(StringComparer.Ordinal) { "Tidewater", "Rockfall" };
        const double ASPD_FLOOR = 20, CHARGE_RADIUS = 0.35;
        const double LINK_WIDTH = 0.5;
        const double SPRING_BOUNCE_FALLOFF = 0.85, SPRING_BOUNCE_RANGE = 2;
        const int SPRING_COMBO_HITS = 10;
        const string SPRING_SHARE_TAG = "springShare";
        public static readonly string[] SELF_BOUND =
        {
            "enemy_9013_acstmk", "enemy_9013_acstmk_2", "enemy_9021_acduml", "enemy_9021_acduml_2",
            "enemy_1521_dslily", "enemy_9032_aclionk", "enemy_9033_acdeer",
        };
        const double ENEMY_SP_PER_SEC = 1, ANIMATE_DELAY = 2;
        static readonly string[] EQUIP_KEYS = { "enemy_10028_vtswd", "enemy_10029_vtshld", "enemy_10030_vtwand" };
        const string SHELL_KEY = "enemy_9016_acstmr", ECHO_KEY = "enemy_9023_acdums", PHANTOM_KEY = "enemy_2017_csphts";

        // ---- 状态 ----

        sealed class BossState
        {
            public bool tplSet;
            public Dictionary<string, object> tpl;
            public HashSet<string> mirrored = new HashSet<string>(StringComparer.Ordinal);
        }

        static readonly ConditionalWeakTable<Battle, BossState> STATE = new ConditionalWeakTable<Battle, BossState>();
        static BossState StOf(Battle b) => STATE.GetValue(b, _ => new BossState());

        sealed class BossDash
        {
            public double until, mul;
            public Unit gun;
            public HashSet<Unit> hit = new HashSet<Unit>();
        }

        sealed class BossShell
        {
            public int tr, tc;
            public Unit boss;
        }

        sealed class BossCharge
        {
            public double x, y, until;
            public HashSet<Unit> hit = new HashSet<Unit>();
        }

        /// <summary>fairOrder 的轮换计数。</summary>
        public sealed class TurnP
        {
            public int turn = -1;
        }

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static double Tv(EnemyAbilities ab, string k, double d = 0) => EnemyContent.T(ab, k) ?? d;

        static Dictionary<string, object> SkillBb(EnemySkillSlot s) => s?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
        static Dictionary<string, object> SkillBs(EnemySkillSlot s) => s?.bs ?? new Dictionary<string, object>(StringComparer.Ordinal);

        static List<Unit> OpsOnly(List<Unit> list) => list.Where(u => u.kind == "op").ToList();

        static Unit NearestOf(Battle b, Unit e, Func<Unit, bool> pred)
        {
            Unit best = null;
            double bd = double.PositiveInfinity;
            foreach (var o in b.enemies)
            {
                if (!o.alive || ReferenceEquals(o, e) || !pred(o)) continue;
                double d = DetMath.Hypot(o.x - e.x, o.y - e.y);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        // ---- 模板解析 ----

        static bool PairEq(object a, object b)
        {
            if (!(a is List<object> la) || !(b is List<object> lb) || la.Count < 2 || lb.Count < 2) return false;
            return Math.Abs(Num(la[0]) - Num(lb[0])) < 1e-6 && Math.Abs(Num(la[1]) - Num(lb[1])) < 1e-6;
        }

        public static Dictionary<string, object> TemplateOf(Battle b)
        {
            var st = StOf(b);
            if (st.tplSet) return st.tpl;
            st.tplSet = true;
            var o = b.opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in new[] { "waveTemplate", "template", "templateId", "waveId" })
            {
                object cand = KitShared.Get(o, k);
                if (cand == null) continue;
                object t = cand is string s ? b.data?.GetWave(s) : cand;
                if (t is Dictionary<string, object> td) { st.tpl = td; return td; }
            }
            Dictionary<string, object> best = null;
            int bestScore = 0;
            var ids = b.data != null ? b.data.WaveIds() : new List<string>();
            foreach (var id in ids)
            {
                var w = b.data.GetWave(id);
                if (w == null || !(LA(w, "spawns") is List<object> spawns) || !(LA(w, "routes") is List<object> wroutes)) continue;
                bool bossSpawn = spawns.OfType<Dictionary<string, object>>().Any(s =>
                {
                    if ((KitShared.Get(s, "tag") as string) != "boss") return false;
                    string key = (KitShared.Get(s, "key") ?? KitShared.Get(s, "enemyKey")) as string;
                    return key != null && BOSS_KITS.ContainsKey(key);
                });
                if (!bossSpawn) continue;
                if (wroutes.Count != b.routes.Count) continue;
                int score = 1;
                bool allEq = true;
                for (int i = 0; i < wroutes.Count; i++)
                {
                    var n = SimData.NormalizeRoute(wroutes[i] as Dictionary<string, object>);
                    var m = b.routes[i];
                    if (!(PairEq(KitShared.Get(n, "start"), KitShared.Get(m, "start"))
                          && PairEq(KitShared.Get(n, "end"), KitShared.Get(m, "end")))) { allEq = false; break; }
                }
                if (allEq) score += 8;
                if (System.Text.RegularExpressions.Regex.IsMatch(id, "_s$") == (b.players.Count <= 1)) score += 1;
                if (score > bestScore) { best = w; bestScore = score; }
            }
            st.tpl = bestScore >= 9 ? best : null;
            return st.tpl;
        }

        static string LegSig(List<Leg> legs)
            => string.Join("|", legs.Select(l => l.t + ":" + (l.t == "move" || l.t == "appear" ? l.r + "," + l.c : "")
                + "," + (l.t == "wait" ? l.time.ToString(System.Globalization.CultureInfo.InvariantCulture) : "")));

        static Dictionary<string, object> RawRouteOf(Battle b, Unit e, Dictionary<string, object> tpl)
        {
            if (tpl == null || e.route == null || e.route.legs == null) return null;
            string sig = LegSig(e.route.legs);
            var list = new List<object>();
            if (LA(tpl, "routes") is List<object> rr) list.AddRange(rr);
            if (LA(tpl, "extraRoutes") is List<object> er) list.AddRange(er);
            foreach (var r in list)
            {
                if (!(r is Dictionary<string, object> rd)) continue;
                try
                {
                    if (LegSig(Ai.CompileRoute(SimData.NormalizeRoute(rd), (b.rect.r0, b.rect.r1, b.rect.c0, b.rect.c1))) == sig) return rd;
                }
                catch { }
            }
            return null;
        }

        static Dictionary<string, object> ToGoal(Battle b, double x, double y, string motion = "WALK")
        {
            var ends = b.grid.SpecialTiles("end");
            var best = ends.Count > 0 ? KitShared.L((double)ends[0].r, (double)ends[0].c) : KitShared.L(Math.Floor(y + 0.5), Math.Floor(x + 0.5));
            double bd = double.PositiveInfinity;
            foreach (var p in ends)
            {
                double d = DetMath.Hypot(p.r - y, p.c - x);
                if (d < bd) { bd = d; best = KitShared.L((double)p.r, (double)p.c); }
            }
            return KitShared.M("motion", motion, "start", KitShared.L(y, x), "end", best, "checkpoints", new List<object>());
        }

        static Dictionary<string, object> BranchRoute(Dictionary<string, object> tpl, string name)
        {
            var br = tpl != null ? KitShared.Get(KitShared.Get(tpl, "branches"), name) as Dictionary<string, object> : null;
            var brl = KitShared.Get(tpl, "branches") is Dictionary<string, object> bd ? KitShared.Get(bd, name) as List<object> : null;
            _ = br;
            Dictionary<string, object> s = null;
            if (brl != null && brl.Count > 0 && brl[0] is List<object> ph && ph.Count > 0)
                s = ph[0] as Dictionary<string, object>;
            if (s == null || !(KitShared.Get(s, "routeIndex") is double ri)) return null;
            var extra = LA(tpl, "extraRoutes");
            int idx = (int)ri;
            return extra != null && idx >= 0 && idx < extra.Count ? extra[idx] as Dictionary<string, object> : null;
        }

        /// <summary>生成模板分支的一个阶段；返回生成的敌人。</summary>
        public static List<Unit> BranchSpawn(Battle b, Dictionary<string, object> tpl, string name, int phaseIdx,
            Func<List<Unit>> fallback = null, Dictionary<string, object> mods = null, Dictionary<string, object> at = null)
        {
            var brl = KitShared.Get(tpl, "branches") is Dictionary<string, object> bd
                ? KitShared.Get(bd, name) as List<object> : null;
            if (brl == null || brl.Count == 0) return fallback != null ? fallback() : new List<Unit>();
            int idx = Math.Max(0, Math.Min(phaseIdx, brl.Count - 1));
            var phase = brl[idx] as List<object> ?? new List<object>();
            var outp = new List<Unit>();
            foreach (var sv in phase)
            {
                if (!(sv is Dictionary<string, object> s)) continue;
                string action = KitShared.Get(s, "action") as string;
                if (action != null && action.ToUpperInvariant() != "SPAWN") continue;
                string key = (s.TryGetValue("slot", out var slot) && b.opts != null
                              && KitShared.Get(b.opts, "slotKeys") is Dictionary<string, object> sk
                              && sk.TryGetValue(Convert.ToString(slot, System.Globalization.CultureInfo.InvariantCulture), out var repl)
                                  ? repl as string : null)
                             ?? KitShared.Get(s, "key") as string ?? KitShared.Get(s, "enemyKey") as string;
                if (key == null || !key.StartsWith("enemy_", StringComparison.Ordinal)) continue;
                var extra = LA(tpl, "extraRoutes");
                Dictionary<string, object> route = null;
                object ri = KitShared.Get(s, "routeIndex");
                if (extra != null && ri is double rid && rid >= 0 && rid < extra.Count) route = extra[(int)rid] as Dictionary<string, object>;
                double rawCount = Num(KitShared.Get(s, "count"), 1);
                if (KitShared.Get(s, "count") == null) rawCount = 1;
                double want = double.IsNaN(rawCount) || double.IsInfinity(rawCount) ? 1 : Math.Max(1, rawCount);
                int cap = (int)Math.Min(Constants.MAX_ALIVE_ENEMIES, want);
                for (int i = 0; i < cap; i++)
                {
                    if (b.enemies.Count >= Constants.MAX_ALIVE_ENEMIES
                        && b.AliveEnemies().Count >= Constants.MAX_ALIVE_ENEMIES) break;
                    var opts = M("tag", KitShared.Get(s, "tag"),
                        "countInTotal", Json.Truthy(KitShared.Get(s, "unharmful")) ? (object)false : null, "mods", mods);
                    if (route != null) opts["route"] = route;
                    else if (at != null) { opts["pos"] = KitShared.L(Num(KitShared.Get(at, "y")), Num(KitShared.Get(at, "x"))); opts["route"] = ToGoal(b, Num(KitShared.Get(at, "x")), Num(KitShared.Get(at, "y"))); }
                    var u = b.SpawnEnemy(key, opts);
                    if (u == null) break;
                    outp.Add(u);
                }
            }
            return outp;
        }

        static Dictionary<string, object> SummonMods(Battle b, double? hpRatio = null)
        {
            var s = KitShared.Get(b.flags, "enemyScale") as Dictionary<string, object>;
            if (s == null) return hpRatio != null ? M("hpMul", hpRatio.Value) : null;
            double hpMul = (Num(KitShared.Get(s, "hpMul"), 1) is double hm && hm > 0 ? hm : 1) * (hpRatio ?? 1);
            var m = M("hpMul", hpMul, "atkMul", KitShared.Get(s, "atkMul"), "speedMul", KitShared.Get(s, "speedMul"));
            if (KitShared.Get(s, "supplyHpMul") != null) m["supplyHpMul"] = KitShared.Get(s, "supplyHpMul");
            return m;
        }

        // ---- install ----

        public static void Install(Battle battle)
        {
            EnemyContent.EnsureInstalled(battle);
            battle.On("enemySpawn", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                OnSpawn(battle, KitShared.Get(c, "enemy") as Unit);
            }, 90);
            // 最终攻势中领袖不受侵蚀损伤
            battle.On("elementHit", (ctx, _) =>
            {
                var c = (ElementHitCtx)ctx;
                if (c.target != null && c.target.isBoss && c.dmg != null && c.dmg.element == "erosion") c.dmg.cancel = true;
            }, 100);
        }

        static void OnSpawn(Battle b, Unit e)
        {
            if (e == null) return;
            if (!BOSS_KITS.TryGetValue(e.defId ?? "", out var kit)
                && !RegulationBosses.BOSS_KITS.TryGetValue(e.defId ?? "", out kit)) return;
            if (SELF_BOUND.Contains(e.defId))
                b.AddBuff(e, M("key", "boss:selfBound", "persist", true,
                    "flags", M("noMove", true, "selfBound", true, "unblockable", true)));
            var tpl = TemplateOf(b);
            var ab = EnemyContent.AbOf(b, e);
            List<EnemyAbility> list;
            try { list = kit(ab, e, b, tpl) ?? new List<EnemyAbility>(); }
            catch (Exception err) { b.HandlerError("content:bosses", e, err); list = new List<EnemyAbility>(); }
            EnemyContent.Attach(b, e, list);
            var raw = RawRouteOf(b, e, tpl);
            if (raw != null && LA(raw, "steps") is List<object> steps
                && steps.OfType<Dictionary<string, object>>().Any(s => (KitShared.Get(s, "t") as string) == "patrol"))
                EnemyContent.Attach(b, e, new List<EnemyAbility> { PatrolLoop() });
            if (e.isBoss || Equals(e.tag, "boss")) Mirror(b, e, tpl);
        }

        static EnemyAbility PatrolLoop()
        {
            return new EnemyAbility
            {
                tick = (b, e, a, dt) =>
                {
                    var R = e.route;
                    if (R == null || R.legs == null || R.legs.Count < 2) return null;
                    if (R.legIdx >= R.legs.Count - 1)
                    {
                        R.legIdx = 0;
                        R.pts = null;
                        R.waitLeft = null;
                    }
                    return null;
                },
            };
        }

        static void Mirror(Battle b, Unit e, Dictionary<string, object> tpl)
        {
            var st = StOf(b);
            if (KitShared.Get(b.opts, "bossMirror") is bool bm0 && !bm0) return;
            if (tpl == null || st.mirrored.Contains(e.defId ?? "")) return;
            var brl = KitShared.Get(tpl, "branches") is Dictionary<string, object> bd
                ? KitShared.Get(bd, "boss_battle_multi_player") as List<object> : null;
            if (brl == null || brl.Count == 0 || st.mirrored.Contains(e.defId ?? "")) return;
            if (b.players.Count < 2 || Json.Truthy(e.mem.TryGetValue("mirror", out var mv) ? mv : null)) return;
            st.mirrored.Add(e.defId ?? "");
            foreach (var sv in brl[0] as List<object> ?? new List<object>())
            {
                if (!(sv is Dictionary<string, object> s)) continue;
                string key = (KitShared.Get(s, "key") ?? KitShared.Get(s, "enemyKey")) as string;
                if (key != e.defId) continue;
                double delay = Math.Max(0, Num(KitShared.Get(s, "time")) - b.time);
                b.After(delay, (bb, __) =>
                {
                    if (bb.AliveEnemies().Count(o => o.defId == key && o.isBoss) >= 2) return;
                    object ri = KitShared.Get(s, "routeIndex");
                    var extra = LA(tpl, "extraRoutes");
                    Dictionary<string, object> route = null;
                    if (extra != null && ri is double rid && rid >= 0 && rid < extra.Count) route = extra[(int)rid] as Dictionary<string, object>;
                    var u = bb.SpawnEnemy(key, M("route", route, "tag", "boss", "mods", e.mods));
                    if (u != null) u.mem["mirror"] = true;
                });
            }
        }

        // ---- 共用 ----

        static void AspdFloor(Battle b, Unit e, double extra = 0)
        {
            double rawAspd = Num(KitShared.Get(KitShared.Get(O(e.def, "raw"), "stats"), "aspd"), double.NaN);
            if (!(rawAspd == 0)) return;
            b.AddBuff(e, M("key", "boss:aspd", "persist", true,
                "mods", M("aspd", Math.Max(ASPD_FLOOR, rawAspd + extra) - e.@base["aspd"])));
        }

        /// <summary>引擎索敌 + 双人公平轮换。</summary>
        public static List<Unit> FairOrder(Battle b, Unit e, List<Unit> list, TurnP P)
        {
            var l = EnemyContent.ByPriority(e, list);
            if (b.players.Count < 2 || l.Count < 2) return l;
            string Key(Unit u) => (ReferenceEquals(e.blockedBy, u) ? "0" : "1") + "|" + (u.s.taunt != 0 ? u.s.taunt : 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string top = Key(l[0]);
            var tier = l.Where(u => Key(u) == top).ToList();
            var rest = l.Where(u => Key(u) != top).ToList();
            var ids = b.players.Select(p => p.playerId).ToList();
            P.turn = ((P.turn < 0 ? -1 : P.turn) + 1) % ids.Count;
            var queues = ids.Select(pid => tier.Where(u => Equals(u.ownerId, pid)).ToList()).ToList();
            var outp = new List<Unit>();
            for (int k = 0; outp.Count < tier.Count && k < tier.Count * ids.Count + ids.Count; k++)
            {
                var q = queues[(P.turn + k) % ids.Count];
                if (q.Count > 0) { outp.Add(q[0]); q.RemoveAt(0); }
            }
            foreach (var u in tier) if (!outp.Contains(u)) outp.Add(u);
            outp.AddRange(rest);
            return outp;
        }

        static void StunBlast(Battle b, Unit src, Unit by, int r, int c, double stun, double dot, double dur, string kind)
        {
            b.Fx("explode", M("x", (double)c, "y", (double)r, "r", 1.5, "kind", kind, "tiles", "box"));
            foreach (var u in EnemyContent.AreaAlliesInTiles(b, by, r, c, "box", 1))
            {
                if (stun > 0)
                    b.ApplyStatus(u, "stun", new StatusOpts { duration = stun, source = src, ignoreSelect = true });
                if (dot > 0 && dur > 0)
                    b.AddBuff(u, M("key", "boss:" + kind + "Dot", "duration", dur, "refresh", "replace",
                        "interval", 1.0, "visible", true,
                        "onTick", (BuffHook)((buff, bobj, unit) =>
                            b.DealDamage(src, unit, b.MakeDamage(M("amount", dot, "type", "phys",
                                "canDodge", false, "ignoreSelect", true,
                                "tags", KitShared.Tags("enemyAbility", kind)))))));
            }
        }

        static double SegDist(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy;
            double t = L > 0 ? Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / L)) : 0;
            return DetMath.Hypot(px - (ax + t * dx), py - (ay + t * dy));
        }

        // ---- 假想敌：胄 + 刺胄之弹 + 斩胄之剑 / 破胄之锤 ----

        static List<EnemyAbility> KitHelm(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("1", out var s1);
            ab.sk.TryGetValue("2", out var s2);
            double lowRatio = Tv(ab, "1.hp_ratio"), lowScale = Tv(ab, "1.damage_scale", 1);
            bool low = false;
            double Range() => e.@base["rangeRadius"] is double r && r != 0 ? r : 8;
            List<Unit> ShellTargets(Battle b2) => OpsOnly(EnemyContent.TargetsNear(b2, e, Range()));
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) => { ab2.atkType = "arts"; return null; },
                    before = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        var l = EnemyContent.TargetsNear(b2, e2, Range());
                        if (l.Count > 0) c.targets = new List<Unit> { b2.rng.Pick(l) };
                        return null;
                    },
                    attack = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var ts = KitShared.Get(c, "targets") as List<Unit>;
                        var t = ts != null && ts.Count > 0 ? ts[0] : null;
                        if (t != null) b2.Fx("beam", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)t.id, "kind", "helmRay"));
                        return null;
                    },
                    iv = 0.25,
                    tick = (b2, e2, a, dt) =>
                    {
                        if (low || !(e2.hpRatio < lowRatio)) return null;
                        low = true;
                        b2.AddBuff(e2, M("key", "boss:helmGuard", "persist", true, "visible", true,
                            "mods", M("physTakenMul", lowScale, "artsTakenMul", lowScale)));
                        b2.Fx("phase", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "kind", "helmLow"));
                        return null;
                    },
                },
            };
            if (s1 != null)
                list.Add(new EnemyAbility
                {
                    cd = s1.cd, icd = s1.icd, sk = s1, atk = true, clip = 2.333,
                    cond = (b2, e2, a) => ShellTargets(b2).Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        var t = ShellTargets(b2)
                            .OrderByDescending(p => p.s.atk)
                            .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .FirstOrDefault();
                        if (t != null) FireShell(b2, e2, t);
                    },
                });
            if (s2 != null)
                list.Add(new EnemyAbility
                {
                    cd = s2.cd, icd = s2.icd, sk = s2,
                    fire = (b2, e2, a) =>
                    {
                        double hpMul = Num(KitShared.Get(SkillBb(s2), "summon.hp_ratio")) > 0
                            ? Num(KitShared.Get(SkillBb(s2), "summon.hp_ratio")) : 0;
                        double? hpRatioOpt = hpMul > 0 ? hpMul : (double?)null;
                        string key = KitShared.Get(SkillBs(s2), "enemy_key") as string ?? "enemy_1005_yokai";
                        var drones = BranchSpawn(b2, tpl,
                            KitShared.Get(SkillBs(s2), "branch_id") as string ?? "boss_summon_enemy", 0,
                            () => new List<Unit>
                            {
                                b2.SpawnEnemy(key, M("pos", KitShared.L(e2.y, e2.x),
                                    "route", ToGoal(b2, e2.x, e2.y, "FLY"), "mods", SummonMods(b2, hpRatioOpt))),
                            }.Where(x => x != null).ToList(),
                            SummonMods(b2, hpRatioOpt), M("x", e2.x, "y", e2.y));
                        b2.Fx("summon", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "key", key, "n", (double)drones.Count));
                        double ratio = Num(KitShared.Get(SkillBb(s2), "hp_ratio"));
                        foreach (var d in drones)
                            EnemyContent.Attach(b2, d, new List<EnemyAbility>
                            {
                                new EnemyAbility
                                {
                                    death = (ctx, b3, de, da, dab) =>
                                    {
                                        var c = (Dictionary<string, object>)ctx;
                                        if ((KitShared.Get(c, "reason") as string) != "killed" || !(ratio > 0)) return null;
                                        var boss = e2.alive ? e2
                                            : b3.AliveEnemies().FirstOrDefault(o => o.isBoss && o.defId == e2.defId);
                                        var killer = KitShared.Get(c, "killer") as Unit;
                                        var by = killer != null && killer.side == "ally" ? killer : null;
                                        if (boss != null)
                                        {
                                            b3.LoseHp(boss, DroneLinkBase(boss) * ratio,
                                                new LoseHpOpts { source = by, noHitLimit = true });
                                            b3.Fx("beam", M("x", de.x, "y", de.y, "from", (double)de.id, "to", (double)boss.id, "kind", "droneLink"));
                                        }
                                        return null;
                                    },
                                },
                            });
                    },
                });
            return list;
        }

        public static double DroneLinkBase(Unit boss, string basis = DRONE_LINK_BASE)
        {
            if (basis != "unit" || boss.def == null || Num(KitShared.Get(boss.def, "maxHp")) <= 0) return boss.s.maxHp;
            double m = Num(KitShared.Get(boss.mods, "hpMul"));
            double defMax = Num(KitShared.Get(boss.def, "maxHp"));
            return defMax * (!double.IsNaN(m) && !double.IsInfinity(m) && m > 0 ? m : 1);
        }

        static Unit FireShell(Battle b, Unit boss, Unit target)
        {
            int tr = target.tileR, tc = target.tileC;
            var sh = b.SpawnEnemy(SHELL_KEY, M("pos", KitShared.L(boss.y, boss.x),
                "route", M("motion", "FLY", "start", KitShared.L(boss.y, boss.x), "end", KitShared.L((double)tr, (double)tc),
                    "steps", KitShared.L(M("t", "wait", "s", 99999.0))),
                "tag", "part", "countInTotal", false, "ownerPlayerId", boss.ownerId, "mods", SummonMods(b)));
            if (sh == null) return null;
            EnemyContent.AbOf(b, sh).shell = new BossShell { tr = tr, tc = tc, boss = boss };
            b.Fx("shell", M("x", boss.x, "y", boss.y, "id", (double)sh.id, "tx", (double)tc, "ty", (double)tr,
                "r", 1.5, "kind", "helmShell"));
            return sh;
        }

        static List<EnemyAbility> KitShell(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            double stun = Tv(ab, "killed.duration"), dot = Tv(ab, "killed.value");
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        EnemyContent.SetHits(e2, e2.@base["maxHp"]);
                        EnemyContent.HitCount(b2, e2, true);
                        b2.AddBuff(e2, M("key", "boss:shellGuard", "persist", true, "flags", M("noDisplace", true)));
                        return null;
                    },
                    tick = (b2, e2, a, dt) =>
                    {
                        var s = EnemyContent.AbOf(b2, e2).shell as BossShell;
                        if (s == null || a.done) return null;
                        if (!EnemyContent.StepToward(e2, s.tc, s.tr, e2.s.moveSpeed * Constants.MOVE_SCALE * dt)) return null;
                        a.done = true;
                        StunBlast(b2, s.boss != null && s.boss.alive ? s.boss : e2, e2, s.tr, s.tc, stun, dot, stun, "helmShell");
                        b2.Kill(e2, null);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitBlade(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("1", out var s);
            var bb = SkillBb(s);
            BLADE_HAND.TryGetValue(e.defId ?? "", out var hand);
            string state = "hover";
            double homeX = e.x, homeY = e.y;
            double hits = 0;
            Unit targetUnit = null;
            int tr = 0, tc = 0;
            Unit Leader(Battle b2) => NearestOf(b2, e, o => o.isBoss
                && o.defId != null && System.Text.RegularExpressions.Regex.IsMatch(o.defId, "enemy_9013_acstmk"));
            void Hover(Battle b2, bool on)
            {
                if (on)
                    b2.AddBuff(e, M("key", "boss:hover", "persist", true, "visible", true,
                        "flags", M("invulnerable", true, "untargetable", true)));
                else b2.RemoveBuff(e, "boss:hover");
            }
            void Replace(Battle b2, Unit e2)
            {
                state = "gone";
                e2.motion = "FLY";
                var origin = hand != null ? BranchRoute(tpl, hand + "_origin") : null;
                var home = KitShared.L(homeY, homeX);
                var n = b2.SpawnEnemy(e2.defId, M(
                    "route", origin ?? M("motion", "FLY", "start", home, "end", home, "steps", KitShared.L(M("t", "wait", "s", 99999.0))),
                    "pos", origin != null ? null : home,
                    "tag", e2.tag, "countInTotal", false, "mods", e2.mods, "ownerPlayerId", e2.ownerId));
                if (n != null)
                {
                    n.hp = Math.Min(n.s.maxHp, e2.hp);
                    b2.Fx("blink", M("x", n.x, "y", n.y, "id", (double)n.id, "fx", e2.x, "fy", e2.y));
                }
                b2.Kill(e2, null);
            }
            void ShotDown(Battle b2, Unit e2)
            {
                state = "down";
                e2.motion = "WALK";
                double stun = Num(KitShared.Get(bb, "stun"));
                b2.ApplyStatus(e2, "stun", new StatusOpts { duration = stun, source = null, force = true });
                double special = KitShared.Get(bb, "special_stun_duration") is double sp ? sp : stun;
                b2.AddBuff(e2, M("key", "boss:downed", "duration", Math.Min(special, stun), "visible", true,
                    "mods", M("dmgTakenMul", KitShared.Get(bb, "damage_scale") is double ds ? ds : 1),
                    "onExpire", (BuffHook)((buff, bobj, unit) =>
                    {
                        if (unit.alive && state == "down") Replace((Battle)bobj, unit);
                    })));
                b2.Fx("phase", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "kind", "shotDown"));
            }
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        Hover(b2, true);
                        b2.AddBuff(e2, M("key", "boss:anchor", "persist", true,
                            "flags", M("noMove", true, "selfBound", true, "unblockable", true, "noDisplace", true)));
                        if (BLADE_ATK_SCALE.TryGetValue(e2.defId ?? "", out var sc) && e2.profile != null) e2.profile.atkScale = sc;
                        if (e2.profile != null) e2.profile.canTarget = u => !u.isFlying;
                        return null;
                    },
                    before = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        double r = e2.@base["rangeRadius"] is double rr && rr != 0 ? rr : 1.6;
                        var l = EnemyContent.TargetsNear(b2, e2, r).Where(u => !u.isFlying).ToList();
                        if (l.Count > 0) c.targets = l;
                        return null;
                    },
                    taken = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (c.amount > 0)
                        {
                            var L = Leader(b2);
                            var src = c.source ?? c.credit;
                            if (L != null)
                                b2.LoseHp(L, c.amount * BLADE_TRANSFER, new LoseHpOpts
                                {
                                    source = src != null && src.side == "ally" ? src : null,
                                    from = c.dmg, sourceless = true,
                                });
                        }
                        double maxHit = KitShared.Get(bb, "max_hit_cnt") is double mh ? mh : double.PositiveInfinity;
                        if (state == "dive" && e2.alive && ++hits >= maxHit) ShotDown(b2, e2);
                        return null;
                    },
                    tick = (b2, e2, a, dt) =>
                    {
                        if (state != "dive" || !EnemyContent.CanCast(e2, false, b2)) return null;
                        if (!EnemyContent.StepToward(e2, tc, tr, e2.s.moveSpeed * Constants.MOVE_SCALE * dt)) return null;
                        StunBlast(b2, Leader(b2) ?? e2, e2, tr, tc, Num(KitShared.Get(bb, "stun")),
                            Num(KitShared.Get(bb, "dot_damage")), Num(KitShared.Get(bb, "dot_duration")), "bladeDive");
                        Replace(b2, e2);
                        return null;
                    },
                },
            };
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s,
                    cond = (b2, e2, a) => state == "hover" && OpsOnly(EnemyContent.AllTargets(b2, e)).Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        var t = OpsOnly(b2.Allies())
                            .OrderBy(p => p.s.atk)
                            .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .FirstOrDefault();
                        if (t == null) return;
                        state = "dive";
                        hits = 0;
                        targetUnit = t;
                        tr = t.tileR;
                        tc = t.tileC;
                        Hover(b2, false);
                        b2.AddBuff(e2, M("key", "boss:sortie", "persist", true, "flags", M("disarm", true)));
                        var blink = hand != null ? BranchRoute(tpl, hand + "_blink") : null;
                        if (blink != null && KitShared.Get(blink, "start") is List<object> st && st.Count >= 2)
                        {
                            double fx = e2.x, fy = e2.y;
                            e2.x = Num(st[1]);
                            e2.y = Num(st[0]);
                            b2.Fx("blink", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "fx", fx, "fy", fy));
                        }
                        b2.Fx("charge", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "tx", (double)t.tileC, "ty", (double)t.tileR,
                            "kind", "bladeDive"));
                    },
                });
            return list;
        }

        // ---- 假想敌：铳 + 碎铳之簧 ----

        static bool IsGun(Unit o) => o.defId != null && System.Text.RegularExpressions.Regex.IsMatch(o.defId, "enemy_9017_achunt");
        static bool IsSpring(Unit o) => o.defId != null && System.Text.RegularExpressions.Regex.IsMatch(o.defId, "enemy_90(18|19|20)_actrp");

        static List<EnemyAbility> KitGun(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            bool hidden = (e.defId ?? "").EndsWith("_2", StringComparison.Ordinal);
            double step = Tv(ab, "2.attack_speed"), maxN = Tv(ab, "2.max_stack_cnt");
            Unit last = null;
            double n = 0;
            BossCharge charge = null;
            double Range() => e.@base["rangeRadius"] is double r && r != 0 ? r : 2;
            void SetAspd(Battle b2) => AspdFloor(b2, e, step * n);
            ab.sk.TryGetValue("1", out var s1);
            ab.sk.TryGetValue("2", out var s2);
            ab.sk.TryGetValue("3", out var s3);
            List<Unit> GroundTargets(Battle b2) => EnemyContent.AllTargets(b2, e).Where(u => u.ground).ToList();
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        b2.AddBuff(e2, M("key", "boss:unblockable", "persist", true, "flags", M("unblockable", true)));
                        SetAspd(b2);
                        return null;
                    },
                    before = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        var l = EnemyContent.TargetsNear(b2, e2, Range());
                        if (l.Count > 0)
                            c.targets = new List<Unit>
                            {
                                l.OrderByDescending(p => p.s.def)
                                    .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                                    .First(),
                            };
                        return null;
                    },
                    attack = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var ts = KitShared.Get(c, "targets") as List<Unit>;
                        var t = ts != null && ts.Count > 0 ? ts[0] : null;
                        if (ReferenceEquals(t, last)) n = Math.Min(maxN, n + 1);
                        else { last = t; n = 0; }
                        SetAspd(b2);
                        return null;
                    },
                    dealt = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        EnemyContent.Elem(b2, e2, c.target, "erosion", e2.s.atk * Tv(ab, "1.ep_damage_ratio"));
                        return null;
                    },
                    tick = (b2, e2, a, dt) =>
                    {
                        var ch = charge;
                        if (ch == null || EnemyContent.UnbalancedNow(b2, e2)) return null;
                        double sp = (e2.s.moveSpeed + Tv(ab, "3.move_speed")) * Constants.MOVE_SCALE * dt;
                        double nx = e2.x, ny = e2.y;
                        bool arrived = EnemyContent.StepToward(e2, ch.x, ch.y, sp);
                        if (!b2.grid.GroundPassable((int)Math.Floor(e2.y + 0.5), (int)Math.Floor(e2.x + 0.5)))
                        {
                            e2.x = nx;
                            e2.y = ny;
                        }
                        foreach (var u in EnemyContent.AreaAllies(b2, e2, e2.x, e2.y, CHARGE_RADIUS))
                            if (!ch.hit.Contains(u))
                            {
                                ch.hit.Add(u);
                                EnemyContent.Hurt(b2, e2, u, e2.s.atk * Tv(ab, "3.atk_scale", 1), "phys");
                            }
                        if (arrived || b2.time >= ch.until || (e2.x == nx && e2.y == ny))
                        {
                            charge = null;
                            b2.RemoveBuff(e2, "boss:charge");
                            if (e2.route != null) e2.route.pts = null;
                        }
                        return null;
                    },
                },
            };
            if (s1 != null)
                list.Add(new EnemyAbility
                {
                    cd = s1.cd, icd = s1.icd, sk = s1,
                    cond = (b2, e2, a) => GroundTargets(b2).Count > 0 && charge == null,
                    fire = (b2, e2, a) =>
                    {
                        var t = GroundTargets(b2)
                            .OrderByDescending(p => p.s.def)
                            .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .FirstOrDefault();
                        if (t == null) return;
                        double dur = Tv(ab, "3.duration");
                        charge = new BossCharge { x = t.x, y = t.y, until = b2.time + dur };
                        b2.AddBuff(e2, M("key", "boss:charge", "duration", dur, "visible", true,
                            "flags", M("noMove", true, "disarm", true)));
                        b2.Fx("charge", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "tx", t.x, "ty", t.y,
                            "kind", "finalPenance"));
                    },
                });
            if (hidden)
            {
                void Confession(Battle b2, Unit e2)
                {
                    bool other = b2.enemies.Any(o => !ReferenceEquals(o, e2) && o.alive && (IsGun(o) || IsSpring(o)));
                    if (other)
                    {
                        double m = Tv(ab, "4.damage_scale", 1);
                        b2.AddBuff(e2, M("key", "boss:confession", "duration", 0.35, "refresh", "replace",
                            "mods", M("physTakenMul", m, "artsTakenMul", m)));
                    }
                    else b2.RemoveBuff(e2, "boss:confession");
                }
                list.Add(new EnemyAbility
                {
                    iv = 0.25,
                    tick = (b2, e2, a, dt) => { Confession(b2, e2); return null; },
                    hitIn = (ctx, b2, e2, a, ab2) => { Confession(b2, e2); return null; },
                });
                if (s3 != null)
                    list.Add(new EnemyAbility
                    {
                        iv = KitShared.Get(SkillBb(s3), "interval") is double iv && iv != 0 ? iv : 1,
                        tick = (b2, e2, a, dt) =>
                        {
                            foreach (var sp in b2.enemies)
                            {
                                if (!sp.alive || !IsSpring(sp)) continue;
                                b2.Fx("link", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)sp.id,
                                    "kind", "faithLink", "dur", KitShared.Get(SkillBb(s3), "interval") is double d0 && d0 != 0 ? d0 : 1));
                                foreach (var u in b2.Allies())
                                    if (SegDist(u.x, u.y, e2.x, e2.y, sp.x, sp.y) <= LINK_WIDTH)
                                        EnemyContent.Hurt(b2, e2, u, Num(KitShared.Get(SkillBb(s3), "value")), "phys",
                                            ignoreSelect: true, tags: new[] { "faithLink" });
                            }
                            return null;
                        },
                    });
                if (s2 != null)
                    list.Add(new EnemyAbility
                    {
                        cd = s2.cd, icd = s2.icd, sk = s2,
                        cond = (b2, e2, a) => b2.enemies.Any(o => o.alive && IsSpring(o)),
                        fire = (b2, e2, a) =>
                        {
                            foreach (var sp in b2.enemies)
                            {
                                if (!sp.alive || !IsSpring(sp) || !sp.mem.ContainsKey("ab")) continue;
                                EnemyContent.AbOf(b2, sp).dash = new BossDash
                                {
                                    until = b2.time + Num(KitShared.Get(SkillBb(s2), "dog_duration")),
                                    mul = 1 + Num(KitShared.Get(SkillBb(s2), "move_speed")),
                                    gun = e2,
                                };
                                b2.AddBuff(sp, M("key", "boss:dash", "duration", Num(KitShared.Get(SkillBb(s2), "dog_duration")),
                                    "visible", true,
                                    "flags", M("invulnerable", true, "noMove", true, "unblockable", true, "disarm", true)));
                                b2.Fx("dash", M("x", sp.x, "y", sp.y, "id", (double)sp.id, "tx", e2.x, "ty", e2.y));
                            }
                        },
                    });
            }
            return list;
        }

        static List<EnemyAbility> KitSpring(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            string kind = System.Text.RegularExpressions.Regex.IsMatch(e.defId ?? "", "9018") ? "arts"
                : System.Text.RegularExpressions.Regex.IsMatch(e.defId ?? "", "9019") ? "element" : "hits";
            double scale = Tv(ab, "1.damage_scale", 1), regen = Tv(ab, "1.regenerate_duration");
            bool up = false;
            double? downAt = null;
            Unit Gun(Battle b2) => NearestOf(b2, e, IsGun);
            void Transfer(Battle b2, double amount, Unit source, Unit credit, DamageInfo dmg)
            {
                if (!(amount > 0) || Damage.IsHpLoss(dmg)
                    || (dmg != null && dmg.tags != null && dmg.tags.Contains(SPRING_SHARE_TAG))) return;
                var credited = source ?? credit;
                var src = credited != null && credited.side == "ally" ? credited : null;
                var g = b2.enemies.Where(o => o.alive && IsGun(o))
                    .OrderBy(o => o, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0))).FirstOrDefault();
                double part = amount * PART_TRANSFER;
                if (g != null) b2.LoseHp(g, part, new LoseHpOpts { source = src, from = dmg, sourceless = true });
                var others = b2.enemies.Where(o => o.alive && !ReferenceEquals(o, e) && IsSpring(o)).ToList();
                foreach (var o in others)
                    b2.LoseHp(o, part / others.Count, new LoseHpOpts
                    {
                        source = src, from = dmg, tags = new List<string> { SPRING_SHARE_TAG }, sourceless = true,
                    });
            }
            void Raise(Battle b2)
            {
                up = true;
                // 0.4：护盾池挂在 buff 上（keepEmptyShield），缩放 / 破盾 / 反击都在 buff 的伤判回调里。
                var bdict = M("key", "boss:springShield", "persist", true, "visible", true, "keepEmptyShield", true);
                if (kind == "arts") { bdict["shield"] = e.s.maxHp * Tv(ab, "1.shield_ratio"); bdict["shieldType"] = "arts"; }
                else if (kind == "hits") bdict["shieldHits"] = Tv(ab, "1.block_damage_max_times");
                var buff = b2.AddBuff(e, bdict);
                if (buff != null)
                {
                    buff.injury = (BuffInjuryHook)((own, battleObj, ev) =>
                    {
                        if (!up) return;
                        bool normal = ev.dmg != null && Damage.DamageAttackType(ev.dmg) == "NORMAL";
                        if ((kind == "arts" && ev.type == "phys" && normal)
                            || (kind == "element" && (ev.type == "phys" || ev.type == "arts")))
                            ev.amount *= scale;
                    });
                    buff.observeInjury = (BuffInjuryHook)((own, battleObj, ev) =>
                    {
                        if (!up) return;
                        if ((kind == "arts" && !(own.shield > 1e-6)) || (kind == "hits" && !(own.shieldHits > 0)))
                        {
                            Drop(b2);
                            return;
                        }
                        var source = ev.source;
                        bool normal = ev.dmg != null && Damage.DamageAttackType(ev.dmg) == "NORMAL";
                        if (kind != "arts" || ev.type != "phys" || !normal || source == null || !source.alive) return;
                        b2.DealDamage(null, source, new DamageInfo
                        {
                            amount = e.s.atk * Tv(ab, "1.atk_scale"), type = "phys", sourceless = true,
                            ignoreSelect = true, tags = new List<string> { "springCounter" },
                        });
                        EnemyContent.Elem(b2, e, source, "erosion", e.s.atk * Tv(ab, "1.ep_damage_ratio"),
                            true, new[] { "springCounter" });
                    });
                }
                b2.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "spring_" + kind));
            }
            void Drop(Battle b2)
            {
                up = false;
                downAt = b2.time;
                b2.RemoveBuff(e, "boss:springShield");
                b2.Fx("shieldBreak", M("x", e.x, "y", e.y, "id", (double)e.id));
            }
            ab.sk.TryGetValue("1", out var sk);
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        // PRTS 勘误：护盾再生期间也保持不可阻挡。
                        b2.AddBuff(e2, M("key", "boss:springUnblockable", "persist", true, "flags", M("unblockable", true)));
                        Raise(b2);
                        if (kind == "arts")
                        {
                            // actrpa_passive: ON_APPLIED_MODIFIER，不是 HP 流失记账
                            b2.On("modifierApplied", (c, _) =>
                            {
                                var mc = (DamageAppliedCtx)c;
                                if (mc.target == e2) Transfer(b2, mc.amount, mc.source, mc.credit, mc.dmg);
                            });
                        }
                        else
                        {
                            var share = b2.AddBuff(e2, M("key", "boss:springShare", "persist", true));
                            if (share != null)
                                share.observeInjury = (BuffInjuryHook)((own, battleObj, ev) =>
                                    Transfer((Battle)battleObj, ev.amount, ev.source, null, ev.dmg));
                        }
                        return null;
                    },
                    burst = (ctx, b2, e2, a, ab2) => { if (kind == "element" && up) Drop(b2); return null; },
                    tick = (b2, e2, a, dt) =>
                    {
                        if (!up && downAt != null && b2.time - downAt.Value >= regen) Raise(b2);
                        var d = EnemyContent.AbOf(b2, e2).dash as BossDash;
                        if (d == null || EnemyContent.UnbalancedNow(b2, e2)) return null;
                        var g = d.gun != null && d.gun.alive ? d.gun : Gun(b2);
                        if (g != null) EnemyContent.StepToward(e2, g.x, g.y, e2.s.moveSpeed * d.mul * Constants.MOVE_SCALE * dt);
                        foreach (var u in EnemyContent.AreaAllies(b2, e2, e2.x, e2.y, CHARGE_RADIUS))
                            if (!d.hit.Contains(u))
                            {
                                d.hit.Add(u);
                                EnemyContent.Hurt(b2, e2, u, e2.s.atk, "phys");
                            }
                        if (b2.time >= d.until)
                        {
                            EnemyContent.AbOf(b2, e2).dash = null;
                            b2.RemoveBuff(e2, "boss:dash");
                            if (e2.route != null) e2.route.pts = null;
                        }
                        return null;
                    },
                },
            };
            if ((kind == "element" || kind == "hits") && sk != null)
                list.Add(new EnemyAbility
                {
                    before = (ctx, b2, e2, a, ab2) =>
                    {
                        if (up && (a.n + 1) % EnemyContent.NthOf(sk) == 0) EnemyContent.CastSlot(b2, e2, sk);
                        return null;
                    },
                    attack = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!up) return null;
                        a.n++;
                        if (a.n % EnemyContent.NthOf(sk) != 0) return null;
                        var ts = KitShared.Get(c, "targets") as List<Unit>;
                        var t0 = ts?.FirstOrDefault(u => u != null && u.alive);
                        if (t0 == null) return null;
                        if (kind == "element")
                        {
                            double times = Num(KitShared.Get(SkillBb(sk), "times"));
                            if (times == 0) times = 1;
                            double ratio = Num(KitShared.Get(SkillBb(sk), "ep_damage_ratio"));
                            var t = t0;
                            var hit = new HashSet<Unit>();
                            for (int k = 0; k < times && t != null; k++)
                            {
                                hit.Add(t);
                                b2.Fx("beam", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)t.id, "kind", "springBullet"));
                                EnemyContent.Elem(b2, e2, t, "erosion", e2.s.atk * ratio * DetMath.Powi(SPRING_BOUNCE_FALLOFF, k));
                                var prev = t;
                                t = EnemyContent.AreaAllies(b2, e2, prev.x, prev.y, SPRING_BOUNCE_RANGE)
                                    .Where(u => !hit.Contains(u))
                                    .OrderBy(p => DetMath.Hypot(p.x - prev.x, p.y - prev.y))
                                    .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                                    .FirstOrDefault();
                            }
                        }
                        else
                        {
                            b2.Fx("beam", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)t0.id, "kind", "springCombo"));
                            for (int i = 0; i < SPRING_COMBO_HITS && t0.alive; i++)
                                EnemyContent.Hurt(b2, e2, t0, e2.s.atk * Num(KitShared.Get(SkillBb(sk), "atk_scale")), "phys");
                        }
                        return null;
                    },
                });
            return list;
        }

        // ---- 假想敌：管 / 弦 / 余音 ----

        static List<Unit> EchoesOf(Battle b, string form)
            => b.enemies.Where(o => o.alive && o.defId == ECHO_KEY
                                   && o.mem.TryGetValue("ab", out var av) && av is EnemyAbilities eab && eab.form == form).ToList();

        public static void SetEchoForm(Battle b, Unit echo, string form)
        {
            var ab = echo.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
            if (ab == null) return;
            ab.form = form;
            ab.strikes = 0;
            var mods = form == "gold"
                ? M("aspd", Tv(ab, "1.attack_speed"))
                : M("atkPct", Tv(ab, "2.atk"), "moveMul", 1 - Tv(ab, "2.move_speed"));
            b.AddBuff(echo, M("key", "boss:echoForm", "persist", true, "visible", true, "mods", mods));
            b.Fx("phase", M("x", echo.x, "y", echo.y, "id", (double)echo.id, "kind", "echo_" + form));
        }

        /// <summary>余音受到一次打击：以自身为中心脉冲，并计入形态切换。</summary>
        public static void EchoHit(Battle b, Unit echo)
        {
            var ab = echo.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
            if (ab == null || !echo.alive) return;
            ab.pulses = ab.pulses ?? new List<double>();
            ab.pulses.Add(echo.s.atk);
            if (ab.pulsing) return;
            ab.pulsing = true;
            try
            {
                for (int i = 0; i < ab.pulses.Count; i++)
                {
                    double atk = ab.pulses[i];
                    b.Fx("explode", M("x", echo.x, "y", echo.y, "r", ECHO_PULSE_RADIUS, "kind", "echoPulse"));
                    foreach (var u in EnemyContent.AreaAllies(b, echo, echo.x, echo.y, ECHO_PULSE_RADIUS))
                    {
                        EnemyContent.Hurt(b, echo, u, atk * Tv(ab, "3.atk_scale"), "arts");
                        EnemyContent.Elem(b, echo, u, "apoptosis", atk * Tv(ab, "3.ep_damage_ratio"));
                    }
                    double need = ab.form == "gold" ? Tv(ab, "1.hit_times_to_switch") : Tv(ab, "2.hit_times_to_switch");
                    ab.strikes++;
                    if (echo.alive && need > 0 && ab.strikes >= need)
                        SetEchoForm(b, echo, ab.form == "gold" ? "dark" : "gold");
                }
            }
            finally
            {
                ab.pulses.Clear();
                ab.pulsing = false;
            }
        }

        static List<EnemyAbility> KitEcho(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("Skill", out var s);
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        EnemyContent.SetHits(e2, e2.@base["maxHp"]);
                        EnemyContent.HitCount(b2, e2, true);
                        e2.blockWeight = ECHO_BLOCK_WEIGHT;
                        SetEchoForm(b2, e2, "dark");
                        return null;
                    },
                    taken = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var s0 = c.source ?? c.credit;
                        if (s0 != null && s0.side == "ally") EchoHit(b2, e2);
                        return null;
                    },
                },
            };
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s,
                    fire = (b2, e2, a) =>
                    {
                        bool gold = EnemyContent.AbOf(b2, e2).form == "gold";
                        double r = ECHO_ENSEMBLE_RADIUS[gold ? "gold" : "dark"];
                        double ratio = gold ? Tv(ab, "4.ep_damage_ratio_passion") : Tv(ab, "4.ep_damage_ratio_depassion");
                        b2.Fx("explode", M("x", e2.x, "y", e2.y, "r", r, "kind", gold ? "ensembleGold" : "ensembleDark"));
                        foreach (var u in EnemyContent.AreaAllies(b2, e2, e2.x, e2.y, r))
                        {
                            EnemyContent.Hurt(b2, e2, u, e2.s.atk, "arts");
                            EnemyContent.Elem(b2, e2, u, "apoptosis", e2.s.atk * ratio);
                        }
                    },
                });
            return list;
        }

        static EnemyAbility PipeCore(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl,
            string form, string prefix)
        {
            double hi = Tv(ab, "1." + prefix + "_t_1[high_hp].interval", 40);
            double lo = Tv(ab, "1." + prefix + "_t_1[low_hp].interval", hi);
            double thr = Tv(ab, "1.hp_ratio");
            string key = KitShared.Get(ab.tS, "1.enemy_key") as string ?? ECHO_KEY;
            double acc = 0, atk = double.PositiveInfinity, heldUntil = 0;
            void Summon(Battle b2, Unit e2)
            {
                var got = BranchSpawn(b2, tpl, "summon_enemy", 0,
                    () => new List<Unit>
                    {
                        b2.SpawnEnemy(key, M("pos", KitShared.L(e2.y, e2.x), "route", ToGoal(b2, e2.x, e2.y),
                            "mods", SummonMods(b2))),
                    }.Where(x => x != null).ToList(),
                    SummonMods(b2), M("x", e2.x, "y", e2.y));
                foreach (var u in got)
                    if (u.defId == ECHO_KEY && form == "gold") SetEchoForm(b2, u, "gold");
                b2.Fx("summon", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "key", key, "n", (double)got.Count));
            }
            return new EnemyAbility
            {
                spawn = (ctx, b2, e2, a, ab2) =>
                {
                    if (e2.profile != null) e2.profile.noAttack = true;
                    AspdFloor(b2, e2);
                    return null;
                },
                tick = (b2, e2, a, dt) =>
                {
                    acc += dt;
                    if (acc >= (e2.hpRatio < thr ? lo : hi)) { acc = 0; Summon(b2, e2); }
                    if (!EnemyContent.CanCast(e2, false, b2)) return null;
                    atk += dt;
                    if (atk < e2.s.interval || b2.time < heldUntil) return null;
                    var t = b2.rng.Pick(EchoesOf(b2, form));
                    if (t == null) return null;
                    atk = 0;
                    var cast = EnemyContent.AttackTurnSkill(b2, e2);   // 裂管之奏 / 断弦之奏占用这次攻击的回合
                    if (cast != null)
                    {
                        heldUntil = b2.time + (cast.clip > 0 ? cast.clip : 0);
                        return null;
                    }
                    e2.lastAttackAt = b2.time;
                    e2.stats.attacks++;
                    b2.Fx("beam", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)t.id, "kind", prefix + "Strike"));
                    EchoHit(b2, t);
                    return null;
                },
            };
        }

        static List<EnemyAbility> KitPipe(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("1", out var s);
            const double EVADE_BELOW = 0.5;
            double evadeProb = Tv(ab, "1.prob");
            var list = new List<EnemyAbility>
            {
                PipeCore(ab, e, b, tpl, "dark", "acduml"),
            };
            if (evadeProb > 0)
                list.Add(new EnemyAbility
                {
                    tick = (b2, e2, a, dt) =>
                    {
                        if (e2.hpRatio < EVADE_BELOW)
                        {
                            if (e2.FindBuff("boss:pipeEvade") == null)
                                b2.AddBuff(e2, M("key", "boss:pipeEvade", "persist", true,
                                    "mods", M("dodgePhys", evadeProb, "dodgeArts", evadeProb)));
                        }
                        else b2.RemoveBuff(e2, "boss:pipeEvade");
                        return null;
                    },
                });
            list.Add(new EnemyAbility
            {
                death = (ctx, b2, e2, a, ab2) =>
                {
                    foreach (var o in b2.AliveEnemies())
                        if (o.defId == "enemy_9022_acdumm") b2.Kill(o, null);
                    return null;
                },
            });
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s, atk = true, clip = 4.167,
                    cond = (b2, e2, a) => EchoesOf(b2, "dark").Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        double r = Num(KitShared.Get(SkillBb(s), "range_radius"));
                        double ep = Num(KitShared.Get(SkillBb(s), "ep_damage_ratio"));
                        foreach (var echo in EchoesOf(b2, "dark"))
                            for (int k = 0; k < 3; k++)
                            {
                                var ec = echo;
                                b2.After(k * PIPE_STRIKE_GAP, (bb2, __) =>
                                {
                                    if (!e2.alive || !ec.alive) return;
                                    bb2.Fx("explode", M("x", ec.x, "y", ec.y, "r", r, "kind", "pipeStrike"));
                                    foreach (var u in EnemyContent.AreaAllies(bb2, e2, ec.x, ec.y, r))
                                    {
                                        EnemyContent.Hurt(bb2, e2, u, e2.s.atk, "arts");
                                        EnemyContent.Elem(bb2, e2, u, "apoptosis", e2.s.atk * ep);
                                    }
                                    EchoHit(bb2, ec);
                                }, e2);
                            }
                    },
                });
            return list;
        }

        static List<EnemyAbility> KitString(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("1", out var s);
            var list = new List<EnemyAbility>
            {
                PipeCore(ab, e, b, tpl, "gold", "acdumm"),
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        b2.AddBuff(e2, M("key", "boss:eternal", "persist", true,
                            "flags", M("invulnerable", true, "untargetable", true)));
                        return null;
                    },
                },
            };
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s, atk = true, clip = 3.333,
                    cond = (b2, e2, a) => EchoesOf(b2, "gold").Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        double r = Num(KitShared.Get(SkillBb(s), "range_radius"));
                        double ep = Num(KitShared.Get(SkillBb(s), "ep_damage_ratio"));
                        foreach (var echo in EchoesOf(b2, "gold"))
                        {
                            b2.Fx("explode", M("x", echo.x, "y", echo.y, "r", r, "kind", "stringStrike"));
                            foreach (var u in EnemyContent.AreaAllies(b2, e2, echo.x, echo.y, r))
                            {
                                EnemyContent.Hurt(b2, e2, u, e2.s.atk, "arts");
                                EnemyContent.Elem(b2, e2, u, "apoptosis", e2.s.atk * ep);
                            }
                            SetEchoForm(b2, echo, "dark");
                        }
                    },
                });
            return list;
        }

        // ---- 盐风主教昆图斯 ----

        sealed class QuintusP
        {
            public int stage;
            public double t0, stageAt;
            public int tent;
        }

        static List<EnemyAbility> KitQuintus(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            var P = new QuintusP();
            var stageSkills = new[]
            {
                new[] { "Tidewater", "Rockfall", "SummonTentac" },
                new[] { "TidewaterG1", "RockfallG1", "SummonTentacG1" },
                new[] { "TidewaterG2", "RockfallG2", "SummonTentacG2", "Doom" },
            };
            var skills = new List<EnemyAbility>();
            double atkRatio = Tv(ab, "epdamage.attack@ep_damage_ratio");
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        P.t0 = b2.time;
                        P.stageAt = b2.time;
                        if (e2.profile != null) e2.profile.maxTargets = 2;
                        return null;
                    },
                    before = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        double r = e2.@base["rangeRadius"] is double rr && rr != 0 ? rr : 99;
                        var l = EnemyContent.TargetsNear(b2, e2, r)
                            .OrderByDescending(p => p.s.def)
                            .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .ToList();
                        if (l.Count > 0) c.targets = l.Take(2).ToList();
                        return null;
                    },
                    dealt = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        EnemyContent.Elem(b2, e2, c.target, "neural", e2.s.atk * atkRatio);
                        return null;
                    },
                    iv = 0.25,
                    tick = (b2, e2, a, dt) =>
                    {
                        double lost = 1 - e2.hpRatio;
                        if (P.stage == 0 && (lost >= Tv(ab, "growup1.hp_ratio", 1)
                                             || b2.time - P.t0 >= Tv(ab, "growup1.interval", double.PositiveInfinity)))
                            Grow(b2, e2, 1, ab, P, skills);
                        else if (P.stage == 1 && (lost >= 2 * Tv(ab, "growup2.hp_ratio", 1)
                                                  || b2.time - P.stageAt >= Tv(ab, "growup2.interval", double.PositiveInfinity)))
                            Grow(b2, e2, 2, ab, P, skills);
                        return null;
                    },
                },
            };
            for (int i = 0; i < stageSkills.Length; i++)
                foreach (var name in stageSkills[i])
                    if (ab.sk.TryGetValue(name, out var s))
                    {
                        int stage = i;
                        string kind = System.Text.RegularExpressions.Regex.Replace(name, "G\\d$", "");
                        var a = new EnemyAbility
                        {
                            cd = s.cd, icd = s.icd, sk = s, atk = true,
                            own = !QUINTUS_ATTACK_SKILLS.Contains(kind),
                            clip = QUINTUS_CLIP.TryGetValue(kind, out var clip) ? clip : 0,
                            meta = M("stage", (double)stage),
                            cond = (b2, e2, aa) => P.stage == stage,
                            fire = (b2, e2, aa) => QuintusFire(kind, b2, e2, s, P, tpl),
                        };
                        skills.Add(a);
                        list.Add(a);
                    }
            return list;
        }

        static void Grow(Battle b, Unit e, int n, EnemyAbilities ab, QuintusP P, List<EnemyAbility> skills)
        {
            P.stage = n;
            P.stageAt = b.time;
            b.AddBuff(e, M("key", "boss:grow", "persist", true, "visible", true,
                "mods", M("atkPct", Tv(ab, "atkup" + n + ".atk"))));
            foreach (var a in skills)
                if (a.meta != null && a.meta.TryGetValue("stage", out var sv) && Num(sv) == n) a.left = a.icd;
            b.Fx("grow", M("x", e.x, "y", e.y, "id", (double)e.id, "stage", (double)n));
        }

        static void QuintusFire(string kind, Battle b, Unit e, EnemySkillSlot s, QuintusP P,
            Dictionary<string, object> tpl)
        {
            var bb = SkillBb(s);
            switch (kind)
            {
                case "Tidewater":
                {
                    b.Fx("tide", M("x", e.x, "y", e.y, "id", (double)e.id));
                    foreach (var u in EnemyContent.FieldAllies(b, e))
                    {
                        EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(bb, "atk_scale")), "arts");
                        EnemyContent.Elem(b, e, u, "neural", e.s.atk * Num(KitShared.Get(bb, "ep_damage_ratio")));
                    }
                    break;
                }
                case "Rockfall":
                {
                    int n = (int)ROCKFALL_TARGETS[Math.Min(P.stage, ROCKFALL_TARGETS.Length - 1)];
                    var ts = EnemyContent.AllTargets(b, e)
                        .OrderByDescending(p => p.s.def)
                        .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                        .Take(n).ToList();
                    foreach (var t in ts)
                    {
                        b.Fx("rockfall", M("x", t.x, "y", t.y, "id", (double)t.id, "dur", ROCKFALL_DELAY));
                        b.After(ROCKFALL_DELAY, (bb2, __) =>
                        {
                            if (e.alive && t.alive)
                                EnemyContent.Hurt(bb2, e, t, e.s.atk * Num(KitShared.Get(bb, "atk_scale")), "phys");
                        }, e);
                    }
                    break;
                }
                case "SummonTentac":
                {
                    var br = KitShared.Get(tpl, "branches") is Dictionary<string, object> bd
                        ? KitShared.Get(bd, KitShared.Get(SkillBs(s), "branch_id") as string ?? "dslily_dstnta") as List<object> : null;
                    var spots = new List<int[]>();
                    if (br != null && br.Count > 0)
                    {
                        var phase = br[Math.Min(P.tent, br.Count - 1)] as List<object> ?? new List<object>();
                        var devs = LA(tpl, "devices") ?? new List<object>();
                        foreach (var av in phase.OfType<Dictionary<string, object>>())
                        {
                            string alias = KitShared.Get(av, "key") as string;
                            var d = devs.OfType<Dictionary<string, object>>()
                                .FirstOrDefault(x => (KitShared.Get(x, "alias") as string) == alias);
                            if (d != null && KitShared.Get(d, "pos") is List<object> pos && pos.Count >= 2)
                                spots.Add(new[] { (int)Num(pos[0]), (int)Num(pos[1]) });
                        }
                    }
                    if (spots.Count == 0)
                    {
                        var t = b.rng.Pick(EnemyContent.AllTargets(b, e));
                        if (t != null) spots.Add(new[] { t.tileR, t.tileC });
                    }
                    P.tent++;
                    foreach (var rc in spots)
                    {
                        b.Fx("tentacle", M("x", (double)rc[1], "y", (double)rc[0], "r", TENTACLE_RADIUS, "dur", TENTACLE_STUN));
                        foreach (var u in EnemyContent.AreaAllies(b, e, rc[1], rc[0], TENTACLE_RADIUS))
                            b.ApplyStatus(u, "stun", new StatusOpts { duration = TENTACLE_STUN, source = e });
                    }
                    break;
                }
                case "Doom":
                {
                    b.Fx("telegraph", M("x", e.x, "y", e.y, "r", 99.0, "dur", DOOM_DELAY, "kind", "speciesBurst", "id", (double)e.id));
                    b.After(DOOM_DELAY, (bb2, __) =>
                    {
                        if (e.alive) EnemyContent.LpLoss(bb2, Math.Abs(Num(KitShared.Get(bb, "value"))), "speciesBurst", e);
                    }, e);
                    break;
                }
            }
        }

        // ---- 卢西恩 ----

        static List<EnemyAbility> LucienCore(EnemyAbilities ab, Unit e)
        {
            double pen = Tv(ab, "penetrate.def_penetrate");
            double prob = Tv(ab, "evade.prob");
            double epr = Tv(ab, "combat.attack@ep_damage_ratio");
            ab.sk.TryGetValue("aoe", out var s);
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e2, a, ab2) =>
                    {
                        if (pen > 0) b.AddBuff(e2, M("key", "boss:pierce", "persist", true, "mods", M("defIgnorePct", pen)));
                        return null;
                    },
                    tick = (b, e2, a, dt) =>
                    {
                        bool on = e2.blockedBy == null && prob > 0;
                        if (on == a.on) return null;
                        a.on = on;
                        if (on)
                            b.AddBuff(e2, M("key", "boss:evade", "persist", true, "mods", M("dodgePhys", prob, "dodgeArts", prob)));
                        else b.RemoveBuff(e2, "boss:evade");
                        return null;
                    },
                    dealt = (ctx, b, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        EnemyContent.Elem(b, e2, c.target, "neural", e2.s.atk * epr);
                        return null;
                    },
                },
            };
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s, atk = true, clip = 1.8, own = true,
                    cond = (b, e2, a) => EnemyContent.TargetsNear(b, e2, LUCIEN_AOE_RADIUS).Count > 0,
                    fire = (b, e2, a) =>
                    {
                        b.Fx("explode", M("x", e2.x, "y", e2.y, "r", LUCIEN_AOE_RADIUS, "kind", "crimsonAoe"));
                        foreach (var u in EnemyContent.AreaAllies(b, e2, e2.x, e2.y, LUCIEN_AOE_RADIUS))
                        {
                            EnemyContent.Hurt(b, e2, u, e2.s.atk * Num(KitShared.Get(SkillBb(s), "atk_scale")), "phys");
                            EnemyContent.Elem(b, e2, u, "neural", e2.s.atk * Num(KitShared.Get(SkillBb(s), "ep_damage_ratio")));
                        }
                    },
                });
            return list;
        }

        static List<EnemyAbility> KitLucien(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("blink", out var s);
            var list = LucienCore(ab, e);
            if (s != null)
                list.Add(new EnemyAbility
                {
                    cd = s.cd, icd = s.icd, sk = s,
                    cond = (b2, e2, a) => e2.blockedBy != null,
                    fire = (b2, e2, a) =>
                    {
                        var route = EnemyContent.RemainingRoute(e2);
                        var from = EnemyArchetypes.BlinkForward(b2, e2, Num(KitShared.Get(SkillBb(s), "dist"), 1.5));
                        if (from == null) return;
                        var ph = b2.SpawnEnemy(PHANTOM_KEY, M("pos", KitShared.L(from.Value.y, from.Value.x), "route", route,
                            "ownerPlayerId", e2.ownerId, "sourcePlayerId", e2.sourcePlayerId, "mods", SummonMods(b2)));
                        if (ph != null)
                            b2.Fx("summon", M("x", from.Value.x, "y", from.Value.y, "id", (double)e2.id, "key", PHANTOM_KEY, "n", 1.0));
                    },
                });
            return list;
        }

        // ---- 阿利斯泰尔 ----

        static List<EnemyAbility> KitLion(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            ab.sk.TryGetValue("equip", out var eq);
            ab.sk.TryGetValue("equipA", out var eqA);
            ab.sk.TryGetValue("store", out var st);
            ab.sk.TryGetValue("storeA", out var stA);
            ab.sk.TryGetValue("Suicide", out var su);
            double sp = 0;
            bool adv = false;
            double? nextAnim = null;
            bool wand = false;
            var wandDef = b.data?.GetEnemy("enemy_10030_vtwand");
            double disarm = Num(KitShared.Get(KitShared.Get(wandDef, "talent"), "1.disarmed_duration"));
            double Range() => e.@base["rangeRadius"] is double r && r != 0 ? r : 3.4;
            double cost = eq != null ? (eq.sp > 0 ? eq.sp : 25) : double.PositiveInfinity;
            List<Unit> Equipment(Battle b2) => b2.enemies
                .Where(q => q.alive && EQUIP_KEYS.Contains(q.defId))
                .OrderBy(q => q.spawnSeq).ToList();
            bool Decree(Battle b2, Unit e2)
            {
                var sk = adv && eqA != null ? eqA : eq;
                var t = b2.rng.Pick(EnemyContent.TargetsNear(b2, e2, Range()));
                if (t == null) return false;
                EnemyContent.CastSlot(b2, e2, sk, 3.667);
                int r0 = t.tileR, c0 = t.tileC;
                var tiles = new List<int[]> { new[] { r0, c0 }, new[] { r0 + 1, c0 }, new[] { r0 - 1, c0 }, new[] { r0, c0 + 1 }, new[] { r0, c0 - 1 } };
                b2.Fx("telegraph", M("x", (double)c0, "y", (double)r0, "r", 1.0, "kind", "royalDecree", "tiles", "plus", "id", (double)e2.id));
                foreach (var u in EnemyContent.AreaAlliesInTiles(b2, e2, r0, c0, "plus", 1))
                    EnemyContent.Hurt(b2, e2, u, e2.s.atk * Num(KitShared.Get(SkillBb(sk), "atk_scale")), "phys");
                var taken = Equipment(b2);
                var free = tiles.Where(rc => b2.grid.InRect(rc[0], rc[1]) && b2.grid.IsLow(rc[0], rc[1])
                                             && b2.grid.GroundPassable(rc[0], rc[1]) && b2.UnitAt(rc[0], rc[1]) == null
                                             && !taken.Any(q => Math.Floor(q.y + 0.5) == rc[0] && Math.Floor(q.x + 0.5) == rc[1])).ToList();
                var spot = b2.rng.Pick(free);
                if (spot != null)
                {
                    var key = b2.rng.Pick(EQUIP_KEYS);
                    var pos = KitShared.L((double)spot[0], (double)spot[1]);
                    var q = b2.SpawnEnemy(key, M("pos", pos,
                        "route", M("motion", "FLY", "start", pos, "end", pos, "steps", KitShared.L(M("t", "wait", "s", 99999.0))),
                        "tag", "part", "countInTotal", false, "ownerPlayerId", e2.ownerId));
                    if (q != null) b2.Fx("equip", M("x", (double)spot[1], "y", (double)spot[0], "id", (double)q.id, "key", key));
                }
                return true;
            }
            void Animate(Battle b2, Unit e2)
            {
                double n = adv && stA != null ? Num(KitShared.Get(SkillBb(stA), "max_target"), 2) : 1;
                var sk = adv && stA != null ? stA : st;
                EnemyContent.CastSlot(b2, e2, sk);
                var eqs = Equipment(b2);
                foreach (var q in eqs.Skip(Math.Max(0, eqs.Count - (int)n)))
                {
                    if (q.defId == "enemy_10028_vtswd")
                    {
                        var t = b2.rng.Pick(EnemyContent.TargetsNear(b2, e2, Range()));
                        if (t != null)
                        {
                            b2.Fx("sword", M("x", q.x, "y", q.y, "from", (double)q.id, "to", (double)t.id));
                            EnemyContent.Hurt(b2, e2, t, e2.s.atk * Num(KitShared.Get(SkillBb(sk), "atk_scale")), "phys");
                        }
                    }
                    else if (q.defId == "enemy_10029_vtshld")
                    {
                        double side = Math.Sign(q.x - e2.x);
                        if (side == 0) side = -1;
                        b2.AddBuff(e2, M("key", "boss:vest", "shield", KitShared.Get(SkillBb(sk), "dynamic") ?? 0.0,
                            "persist", true, "visible", true,
                            "data", M("side", side, "cut", KitShared.Get(SkillBb(sk), "damage_resistance") ?? 0.0)));
                        b2.Fx("vest", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "side", side));
                    }
                    else if (q.defId == "enemy_10030_vtwand")
                    {
                        wand = true;
                        b2.Fx("equip", M("x", q.x, "y", q.y, "id", (double)q.id, "key", q.defId, "kind", "wand"));
                    }
                    b2.Kill(q, null);
                }
            }
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b2, e2, a, dt) =>
                    {
                        if (!adv && e2.hpRatio <= Tv(ab, "advance.hp_ratio"))
                        {
                            adv = true;
                            b2.AddBuff(e2, M("key", "boss:advance", "persist", true, "visible", true,
                                "mods", M("defPct", Tv(ab, "advance.def"), "resFlat", Tv(ab, "advance.magic_resistance"))));
                            b2.Fx("phase", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "kind", "lionAdvance"));
                        }
                        if (!EnemyContent.CanCast(e2, false, b2)) return null;
                        sp += dt * ENEMY_SP_PER_SEC;
                        bool has = Equipment(b2).Count > 0;
                        if (!has) { nextAnim = null; return null; }
                        if (nextAnim == null) nextAnim = b2.time + ANIMATE_DELAY;
                        if (b2.time >= nextAnim)
                        {
                            Animate(b2, e2);
                            nextAnim = b2.time + (!double.IsInfinity(cost) ? cost : ANIMATE_DELAY);
                        }
                        return null;
                    },
                    hitIn = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        var v = e2.FindBuff("boss:vest");
                        if (v != null && v.shield > 0 && c.source != null && v.data != null
                            && Math.Sign(c.source.x - e2.x) == Num(KitShared.Get(v.data, "side")))
                            c.dmg.mul *= 1 - Num(KitShared.Get(v.data, "cut"));
                        return null;
                    },
                    hitOut = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (wand && c.dmg != null && c.dmg.isAttack) c.dmg.type = "arts";
                        return null;
                    },
                    dealt = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!wand) return null;
                        wand = false;
                        if (disarm > 0 && c.target != null)
                            b2.ApplyStatus(c.target, "disarm", new StatusOpts { duration = disarm, source = e2 });
                        return null;
                    },
                },
            };
            if (eq != null)
                list.Add(new EnemyAbility
                {
                    cd = 0, icd = 0, pr = eq.pr, atk = true, clip = 3.667,
                    cond = (b2, e2, a) => sp >= cost && EnemyContent.TargetsNear(b2, e2, Range()).Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        if (!Decree(b2, e2)) return;
                        sp = 0;
                    },
                });
            if (su != null)
                list.Add(new EnemyAbility
                {
                    cd = su.cd, icd = su.icd, sk = su, atk = true, clip = 5.667,
                    fire = (b2, e2, a) =>
                    {
                        b2.Fx("telegraph", M("x", e2.x, "y", e2.y, "r", 99.0, "kind", "repel", "id", (double)e2.id));
                        foreach (var u in EnemyContent.FieldAllies(b2, e2))
                            EnemyContent.Hurt(b2, e2, u, e2.s.atk * Num(KitShared.Get(SkillBb(su), "atk_scale")), "arts");
                        EnemyContent.LpLoss(b2, Math.Abs(Num(KitShared.Get(SkillBb(su), "value"))), "repel", e2);
                    },
                });
            return list;
        }

        static List<EnemyAbility> KitEquip(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        b2.AddBuff(e2, M("key", "boss:equip", "persist", true,
                            "flags", M("invulnerable", true, "untargetable", true, "noMove", true)));
                        return null;
                    },
                },
            };
        }

        // ---- “萨米的意志” ----

        sealed class DeerP
        {
            public bool low;
            public double acc = double.PositiveInfinity;
            public double heldUntil;
            public TurnP turn = new TurnP();
        }

        static List<EnemyAbility> KitDeer(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl)
        {
            double dr = Tv(ab, "Madness.damage_resistance");
            double atkN = Tv(ab, "Madness.enemy_smdeer_mad[attack].max_cnt", 1);
            double skN = Tv(ab, "Madness.enemy_smdeer_mad[skill].max_target", 1);
            ab.sk.TryGetValue("Lasso", out var lasso);
            ab.sk.TryGetValue("Doom", out var doom);
            var P = new DeerP();
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        if (e2.profile != null) e2.profile.noAttack = true;
                        return null;
                    },
                    tick = (b2, e2, a, dt) =>
                    {
                        if (!P.low && e2.hpRatio < 0.5)
                        {
                            P.low = true;
                            b2.AddBuff(e2, M("key", "boss:madness", "persist", true, "visible", true,
                                "mods", M("physTakenMul", 1 - dr, "artsTakenMul", 1 - dr)));
                            b2.Fx("phase", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "kind", "deerMadness"));
                        }
                        if (!EnemyContent.CanCast(e2, false, b2)) return null;
                        P.acc += dt;
                        if (P.acc < e2.s.interval || b2.time < P.heldUntil) return null;
                        var cands = FairOrder(b2, e2, EnemyContent.AllTargets(b2, e2), P.turn);
                        if (cands.Count == 0) return null;
                        P.acc = 0;
                        var cast = EnemyContent.AttackTurnSkill(b2, e2);   // 自然涌动 / 物种爆发占用这次攻击的回合
                        if (cast != null)
                        {
                            P.heldUntil = b2.time + (cast.clip > 0 ? cast.clip : 0);
                            return null;
                        }
                        var cols = new List<int>();
                        foreach (var t in cands)
                        {
                            if (!cols.Contains(t.tileC)) cols.Add(t.tileC);
                            if (cols.Count >= (P.low ? atkN : 1)) break;
                        }
                        foreach (var col in cols)
                        {
                            var hit = b2.Allies().Where(u => u.tileC == col && Targeting.AreaSelectable(e2, u)).ToList();
                            b2.Fx("column", M("x", (double)col, "y", e2.y, "c", (double)col, "id", (double)e2.id));
                            foreach (var u in hit)
                                b2.DealDamage(e2, u, b2.MakeDamage(M("amount", e2.s.atk, "type", "phys", "isAttack", true)));
                        }
                        e2.lastAttackAt = b2.time;
                        e2.stats.attacks++;
                        return null;
                    },
                },
            };
            if (lasso != null)
                list.Add(new EnemyAbility
                {
                    cd = lasso.cd, icd = lasso.icd, sk = lasso, atk = true, clip = 0,
                    cond = (b2, e2, a) => EnemyContent.AllTargets(b2, e2).Count > 0,
                    fire = (b2, e2, a) =>
                    {
                        double n = P.low ? skN : Num(KitShared.Get(SkillBb(lasso), "max_target"), 1);
                        double dur = Num(KitShared.Get(SkillBb(lasso), "projectile_life_time"));
                        foreach (var t in FairOrder(b2, e2, EnemyContent.AllTargets(b2, e2), P.turn).Take((int)n))
                        {
                            b2.Fx("beam", M("x", e2.x, "y", e2.y, "from", (double)e2.id, "to", (double)t.id,
                                "kind", "naturalSurge", "dur", dur));
                            b2.ApplyStatus(t, "stun", new StatusOpts { duration = dur, source = e2 });
                            b2.AddBuff(t, M("key", "boss:surge", "duration", dur, "interval", 1.0, "visible", true,
                                "onTick", (BuffHook)((buff, bobj, unit) =>
                                    b.DealDamage(e2, unit, b.MakeDamage(M("amount", e2.s.atk * Num(KitShared.Get(SkillBb(lasso), "atk_scale")),
                                        "type", "arts", "canDodge", false, "ignoreSelect", true,
                                        "tags", KitShared.Tags("enemyAbility")))))));
                        }
                    },
                });
            if (doom != null)
                list.Add(new EnemyAbility
                {
                    cd = doom.cd, icd = doom.icd, sk = doom, atk = true, clip = 2.667,
                    fire = (b2, e2, a) =>
                    {
                        b2.Fx("telegraph", M("x", e2.x, "y", e2.y, "r", 99.0, "kind", "samiDoom", "id", (double)e2.id));
                        foreach (var u in EnemyContent.FieldAllies(b2, e2))
                            EnemyContent.Hurt(b2, e2, u, e2.s.atk * Num(KitShared.Get(SkillBb(doom), "atk_scale")), "arts");
                        EnemyContent.LpLoss(b2, Math.Abs(Num(KitShared.Get(SkillBb(doom), "value"))), "samiDoom", e2);
                    },
                });
            return list;
        }

        // ---- 注册表 ----

        public delegate List<EnemyAbility> BossKitBuilder(EnemyAbilities ab, Unit e, Battle b, Dictionary<string, object> tpl);

        public static readonly Dictionary<string, BossKitBuilder> BOSS_KITS = new Dictionary<string, BossKitBuilder>(StringComparer.Ordinal)
        {
            ["enemy_9013_acstmk"] = KitHelm,
            ["enemy_9013_acstmk_2"] = KitHelm,
            ["enemy_9014_acstma"] = KitBlade,
            ["enemy_9015_acstmb"] = KitBlade,
            ["enemy_9016_acstmr"] = KitShell,
            ["enemy_9017_achunt"] = KitGun,
            ["enemy_9017_achunt_2"] = KitGun,
            ["enemy_9018_actrpa"] = KitSpring,
            ["enemy_9019_actrpb"] = KitSpring,
            ["enemy_9020_actrpc"] = KitSpring,
            ["enemy_9021_acduml"] = KitPipe,
            ["enemy_9021_acduml_2"] = KitPipe,
            ["enemy_9022_acdumm"] = KitString,
            ["enemy_9023_acdums"] = KitEcho,
            ["enemy_1521_dslily"] = KitQuintus,
            ["enemy_2016_csphtm"] = KitLucien,
            ["enemy_2017_csphts"] = (ab, e, b, tpl) => LucienCore(ab, e),
            ["enemy_9032_aclionk"] = KitLion,
            ["enemy_10028_vtswd"] = KitEquip,
            ["enemy_10029_vtshld"] = KitEquip,
            ["enemy_10030_vtwand"] = KitEquip,
            ["enemy_9033_acdeer"] = KitDeer,
        };

        public static readonly List<string> BOSS_KEYS = BOSS_KITS.Keys.ToList();
    }
}
