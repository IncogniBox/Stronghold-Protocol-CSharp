// Stronghold.Sim / Content/EnemyAbilities.cs
//
// 逐行移植自原工程 server/sim/content/enemies/helpers.js + content/enemies.js 的**运行时**：
//   每场状态 / abOf / attach / dispatch / T / canCast、选择与伤害助手（elem / hurt / alliesInTiles / targetsNear /
//   areaAllies / fieldAllies / auraAllies / targetAndArea / byPriority / zone / spawnChildren / setForm / lpLoss …），
//   以及 content/enemies.js 的全局分发 hook（ensureInstalled / install）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    /// <summary>一条敌人能力（enemies/*.js 里普通对象的 C# 形状）。</summary>
    public sealed class EnemyAbility
    {
        public double? cd, icd, left, iv, share, r;
        public bool sil;
        public EnemySkillSlot sk;
        public Dictionary<string, object> meta;
        public double _acc;
        public double casts;
        // ---- 攻击类技能（enemies.js attackTurnSkill）：占用普通攻击回合 ----
        public bool atk, own;
        public double clip;
        public double? pr;

        // ---- archetypes.js 里挂在能力对象上的运行期字段 ----
        public string state;
        public bool on, power, free, done, hpLost, breaking, splash, hid, noAtk, clearCd, crawl, wet, first, skill;
        public bool ran, down, chill, cast, camel, raged;
        public double n, t0, px, py, lx, ly, rebornUntil, max, facing, sp, acc, tries, until, seats, held, bleed;
        public double? last;
        public Unit host;
        public Projectile shot;
        public List<Unit> passengers = new List<Unit>();

        public EnemyTick tick;
        public EnemyHook spawn, dealt, taken, hitIn, hitOut, before, attack, blocked, killed, death, status, burst, otherDeath;
        public EnemyCond cond;
        public EnemyFire fire;
    }

    public delegate object EnemyTick(Battle battle, Unit e, EnemyAbility a, double dt);
    public delegate object EnemyHook(object ctx, Battle battle, Unit e, EnemyAbility a, EnemyAbilities ab);
    public delegate bool EnemyCond(Battle battle, Unit e, EnemyAbility a);
    public delegate void EnemyFire(Battle battle, Unit e, EnemyAbility a);

    /// <summary>ab.sk 的一项（技能槽）。</summary>
    public sealed class EnemySkillSlot
    {
        public double cd, icd, sp;
        public double? pr;
        public Dictionary<string, object> bb = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> bs = new Dictionary<string, object>(StringComparer.Ordinal);
        public int slot;
    }

    /// <summary>`e.mem.ab`（helpers.js abOf 的记录）。</summary>
    public sealed class EnemyAbilities
    {
        public string key;
        public Dictionary<string, object> t = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> tS = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, EnemySkillSlot> sk = new Dictionary<string, EnemySkillSlot>(StringComparer.Ordinal);
        public List<EnemyAbility> list = new List<EnemyAbility>();
        public object times;
        public string atkType;
        public HashSet<string> immune;
        public double origMaxHp;
        public bool ignited;
        public double? ammo;
        public double? multi;
        // ---- bosses.js ----
        public string form;
        public bool ownTurn;
        public double strikes;
        public List<double> pulses;
        public bool pulsing;
        public object dash;
        public object shell;
    }

    public static class EnemyContent
    {
        // ---- 常量（数据里没有的数）----

        public const string EROSION = "erosion";
        public static readonly (double defDown, double physDamage) EROSION_BURST =
            (Constants.ELEMENT.erosion.ally.defDown, Constants.ELEMENT.erosion.ally.damage);
        public const double HUSK_REBIRTH = 1;
        internal const double BOOM_RADIUS = 1.25;
        internal const double POLLUTION_INTERVAL = 1;
        internal const double TEA_SPLASH_RADIUS = 1, SHELL_SPLASH_RADIUS = 1;
        internal const int NTH_ATTACK = 3;

        internal static readonly Dictionary<string, double> STEALTH_RESTORE_BY_KEY = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["enemy_10031_cnvsld"] = 0, ["enemy_10034_cnvsax"] = 0, ["enemy_9008_acbunn"] = 0,
            ["enemy_2034_sythef"] = 0, ["enemy_2034_sythef_2"] = 0, ["enemy_1389_winbab_2"] = 0,
            ["enemy_1283_sgkill"] = 1, ["enemy_1283_sgkill_2"] = 1,
        };
        internal const double DUCK_STEALTH_RESTORE = 1;

        public static double NthOf(EnemySkillSlot s) => s != null && s.sp > 0 ? s.sp + 1 : NTH_ATTACK;

        // ---- 每场状态 ----

        internal sealed class EnemyState
        {
            public double lpLoss;
            public bool freedAll;
            public HashSet<Unit> deathWatch = new HashSet<Unit>();
            public bool installed;
            public bool parasiteHook;
            public double chalices;
        }

        static readonly ConditionalWeakTable<Battle, EnemyState> STATE = new ConditionalWeakTable<Battle, EnemyState>();

        internal static EnemyState StOf(Battle b) => STATE.GetValue(b, _ => new EnemyState());

        // ---- 能力簿记 ----

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double N(object v, double d = 0) => KitShared.Num(v, d);

        static Dictionary<string, object> Merge(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (a != null) foreach (var kv in a) outp[kv.Key] = kv.Value;
            if (b != null) foreach (var kv in b) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>敌人的能力记录（按需创建）。</summary>
        public static EnemyAbilities AbOf(Battle b, Unit e)
        {
            if (e.mem.TryGetValue("ab", out var have) && have is EnemyAbilities hab) return hab;
            string key = e.defId;
            Dictionary<string, object> ov = null;
            if (b.enemyOverrides != null)
            {
                if (key != null) b.enemyOverrides.TryGetValue(key, out ov);
                if (ov == null && e.def != null && G(e.def, "key") is string dk) b.enemyOverrides.TryGetValue(dk, out ov);
            }
            var raw = O(e.def, "raw") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var t = Merge(O(e.def, "talent"), O(O(ov, "talents"), "bb"));
            var tS = Merge(O(O(raw, "talents"), "bbStr"), O(O(ov, "talents"), "bbStr"));
            var sk = new Dictionary<string, EnemySkillSlot>(StringComparer.Ordinal);
            var baseSkills = LA(e.def, "skills") ?? new List<object>();
            var list = LA(ov, "skills") ?? baseSkills;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is Dictionary<string, object> s) || G(s, "prefabKey") == null) continue;
                string pk = Convert.ToString(G(s, "prefabKey"), System.Globalization.CultureInfo.InvariantCulture);
                int at = baseSkills.FindIndex(x => x is Dictionary<string, object> xd && Equals(G(xd, "prefabKey"), G(s, "prefabKey")));
                sk[pk] = new EnemySkillSlot
                {
                    cd = N(G(s, "cooldown")), icd = N(G(s, "initCooldown")), sp = N(G(s, "spCost")),
                    bb = O(s, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    bs = O(s, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    slot = at >= 0 ? at : i,
                };
            }
            var ab = new EnemyAbilities
            {
                key = key, t = t, tS = tS, sk = sk,
                origMaxHp = e.@base.TryGetValue("maxHp", out var mh) ? mh : 0,
            };
            e.mem["ab"] = ab;
            return ab;
        }

        /// <summary>展示用事件：敌人 e 使用技能槽 s（无玩法效果）。turnClip：攻击回合技能的官方片段长度。</summary>
        public static void CastSlot(Battle b, Unit e, EnemySkillSlot s, double? turnClip = null)
        {
            if (b == null || e == null || s == null) return;
            double d = G(s.bb, "duration") is double dv && dv > 0 ? Math.Round(dv * 100) / 100 : 0;
            if (turnClip != null)
                b.Ev(KitShared.L("cast", (double)e.id, (double)s.slot, d, Math.Round(Math.Max(0, turnClip.Value) * 1000) / 1000));
            else
                b.Ev(d > 0
                    ? KitShared.L("cast", (double)e.id, (double)s.slot, d)
                    : KitShared.L("cast", (double)e.id, (double)s.slot));
        }

        /// <summary>给敌人挂上能力（并调用它们的 spawn()）。</summary>
        public static EnemyAbilities Attach(Battle b, Unit e, List<EnemyAbility> list)
        {
            var ab = AbOf(b, e);
            foreach (var a in list ?? new List<EnemyAbility>())
            {
                if (a == null) continue;
                if (a.cd != null) a.left = a.left ?? a.icd ?? 0;
                if (a.atk && a.own) ab.ownTurn = true;   // enemies.js onTick：无挥击的攻击就绪回合
                ab.list.Add(a);
                if (a.spawn != null) Safe(b, e, () => a.spawn(null, b, e, a, ab));
            }
            return ab;
        }

        internal static object Safe(Battle b, Unit e, Func<object> fn)
        {
            try { return fn(); }
            catch (Exception err) { b.HandlerError("content:enemies", e, err); return null; }
        }

        /// <summary>把 ctx 分发给敌人的能力；返回是否有能力返回了真值。</summary>
        public static bool Dispatch(Battle b, Unit e, string name, object ctx)
        {
            var ab = e != null && e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
            if (ab == null) return false;
            bool any = false;
            foreach (var a in ab.list)
            {
                EnemyHook f;
                switch (name)
                {
                    case "spawn": f = a.spawn; break;
                    case "dealt": f = a.dealt; break;
                    case "taken": f = a.taken; break;
                    case "hitIn": f = a.hitIn; break;
                    case "hitOut": f = a.hitOut; break;
                    case "before": f = a.before; break;
                    case "attack": f = a.attack; break;
                    case "blocked": f = a.blocked; break;
                    case "killed": f = a.killed; break;
                    case "death": f = a.death; break;
                    case "status": f = a.status; break;
                    case "burst": f = a.burst; break;
                    case "otherDeath": f = a.otherDeath; break;
                    default: f = null; break;
                }
                if (f == null) continue;
                if (a.sil && e.s.flags.TryGetValue("silence", out var sil) && sil) continue;
                try { if (Json.Truthy(f(ctx, b, e, a, ab))) any = true; }
                catch (Exception err) { b.HandlerError("enemies:" + name, e, err); }
            }
            return any;
        }

        /// <summary>天赋黑板里第一个有限数值。</summary>
        public static double? T(EnemyAbilities ab, params string[] keys)
        {
            if (ab == null) return null;
            foreach (var k in keys)
                if (ab.t != null && ab.t.TryGetValue(k, out var v) && v is double d && !double.IsNaN(d) && !double.IsInfinity(d))
                    return d;
            return null;
        }

        public static bool Silenced(Unit e) => e != null && e.s.flags.TryGetValue("silence", out var v) && v;

        public static bool UnbalancedNow(Battle b, Unit e) => b != null && e != null && b.time < e.unbalanceUntil - 1e-9;

        /// <summary>敌人现在能不能放技能：活着、在场、未眩晕、未被沉默（sil）、不处于失衡。</summary>
        public static bool CanCast(Unit e, bool sil, Battle b = null)
            => e.alive && !e.hidden && !(e.s.flags.TryGetValue("stun", out var st) && st)
               && !(sil && (e.s.flags.TryGetValue("silence", out var sl) && sl)) && !UnbalancedNow(b, e);

        // ---- 攻击类技能：占用普通攻击回合（enemies.js attackTurnSkill / attackSlotSkill） ----

        /// <summary>立刻释放内容技能：冷却从技能片段结束起算，再触发 fire。</summary>
        public static void CastNow(Battle b, Unit e, EnemyAbility a)
        {
            a.left = Math.Max(Constants.TICK, (a.cd ?? 0) + (a.clip > 0 ? a.clip : 0));
            a.casts++;
            e.skillAnimUntil = b.time + 0.5;
            if (a.sk != null) CastSlot(b, e, a.sk, a.atk ? a.clip : (double?)null);
            Safe(b, e, () => { a.fire(b, e, a); return null; });
        }

        /// <summary>攻击回合释放技能后的攻击冷却：攻击间隔，或更长的技能片段。</summary>
        public static double AttackCdAfter(Unit e, EnemyAbility a)
            => Math.Max(e.s.interval, a.clip > 0 ? a.clip : 0);

        /// <summary>
        /// 敌人的攻击回合到了：释放就绪的攻击类技能（优先级最高，相同则随机），返回该能力；没有则 null。
        /// ownOnly：只考虑带自身触发选择器（own）的技能（无挥击的已就绪攻击回合）。
        /// </summary>
        public static EnemyAbility AttackTurnSkill(Battle b, Unit e, bool ownOnly = false)
        {
            var ab = e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
            if (ab == null) return null;
            EnemyAbility picked = null;
            double top = double.NegativeInfinity;
            var ready = new List<EnemyAbility>();
            foreach (var a in ab.list)
            {
                if (a == null || !a.atk || a.fire == null || a.cd == null || (a.left ?? 0) > 1e-9 || (ownOnly && !a.own)) continue;
                if (!CanCast(e, a.sil, b) || (a.cond != null && Safe(b, e, () => a.cond(b, e, a) ? (object)true : null) == null)) continue;
                double pr = a.pr ?? a.sk?.pr ?? 0;
                if (pr > top) { top = pr; ready.Clear(); ready.Add(a); }
                else if (pr == top) ready.Add(a);
            }
            if (ready.Count == 0) return null;
            picked = ready.Count > 1 ? b.rng.Pick(ready) : ready[0];
            CastNow(b, e, picked);
            return picked;
        }

        /// <summary>普通攻击的伤害帧：就绪的攻击类技能顶替这次攻击（清空目标并重设攻击冷却）。</summary>
        public static bool AttackSlotSkill(Battle b, Unit e, BeforeAttackCtx c)
        {
            var a = AttackTurnSkill(b, e);
            if (a == null) return false;
            c.targets = new List<Unit>();
            e.atkCd = AttackCdAfter(e, a);
            return true;
        }

        // ---- 选择 / 伤害助手 ----

        /// <summary>元素伤害（侵蚀映射到引擎量槽）；ignoreSelect / tags 同 hurt。</summary>
        public static double Elem(Battle b, Unit src, Unit tgt, string el, double amount, bool ignoreSelect = false,
            IEnumerable<string> tags = null)
        {
            if (tgt == null || !tgt.alive || !(amount > 0)) return 0;
            string element = el == "erosion" ? EROSION : el;
            var tagList = KitShared.Tags("enemyAbility");
            if (tags != null) tagList.AddRange(tags.Cast<object>());
            return b.DealDamage(src, tgt, b.MakeDamage(KitShared.M("type", "element", "element", element,
                "amount", amount, "ignoreSelect", ignoreSelect, "tags", tagList)));
        }

        /// <summary>技能 / 能力伤害（默认不可闪避）。</summary>
        public static double Hurt(Battle b, Unit src, Unit tgt, double amount, string type = "phys",
            bool canDodge = false, IEnumerable<string> tags = null, bool isSkill = true, bool ignoreSelect = false)
        {
            if (tgt == null || !tgt.alive || !(amount > 0)) return 0;
            var tagList = KitShared.Tags("enemyAbility");
            if (tags != null) tagList.AddRange(tags.Cast<object>());
            return b.DealDamage(src, tgt, b.MakeDamage(KitShared.M("amount", amount, "type", type,
                "canDodge", canDodge, "isSkill", isSkill, "ignoreSelect", ignoreSelect, "tags", tagList)));
        }

        /// <summary>格子范围内的己方（plus = 曼哈顿，box = 切比雪夫）。</summary>
        public static List<Unit> AlliesInTiles(Battle b, int r, int c, string shape = "plus", int n = 1)
        {
            var outp = new List<Unit>();
            foreach (var a in b.Allies())
            {
                if (a.hidden) continue;
                int dr = Math.Abs(a.tileR - r), dc = Math.Abs(a.tileC - c);
                bool inside = shape == "plus" ? dr + dc <= n : Math.Max(dr, dc) <= n;
                if (inside) outp.Add(a);
            }
            return outp;
        }

        /// <summary>半径内敌人 e 能选中的己方（远程规则：隐匿 / 无法选中都跳过）。</summary>
        public static List<Unit> TargetsNear(Battle b, Unit e, double r, bool ranged = true, double? x = null, double? y = null)
            => b.AlliesInRadius(x ?? e.x, y ?? e.y, r).Where(a => Targeting.CanTargetAlly(e, a, ranged)).ToList();

        public static List<Unit> AllTargets(Battle b, Unit e)
            => b.Allies().Where(a => Targeting.CanTargetAlly(e, a, true)).ToList();

        /// <summary>e 的区域效果选中的己方（areaSelectable）。</summary>
        public static List<Unit> AreaAllies(Battle b, Unit src, double x, double y, double r)
            => b.AlliesInRadius(x, y, r).Where(a => Targeting.AreaSelectable(src, a)).ToList();

        public static List<Unit> AreaAlliesInTiles(Battle b, Unit src, int r, int c, string shape = "plus", int n = 1)
            => AlliesInTiles(b, r, c, shape, n).Where(a => Targeting.AreaSelectable(src, a)).ToList();

        public static List<Unit> FieldAllies(Battle b, Unit src)
            => b.Allies().Where(a => Targeting.AreaSelectable(src, a)).ToList();

        /// <summary>e 的 Buff 光环选中的己方（auraSelectable）。</summary>
        public static List<Unit> AuraAllies(Battle b, Unit src, double x, double y, double r)
            => b.AlliesInRadius(x, y, r).Where(a => Targeting.AuraSelectable(src, a)).ToList();

        /// <summary>锁定目标 t + 其周围区域（t 是直接选中，隐匿也救不了它）。</summary>
        public static List<Unit> TargetAndArea(Unit t, List<Unit> area)
        {
            if (t != null && t.alive && t.deployed)
            {
                var outp = new List<Unit> { t };
                outp.AddRange(area.Where(u => !ReferenceEquals(u, t)));
                return outp;
            }
            return area;
        }

        /// <summary>引擎优先级（阻挡者 → 嘲讽 → 最后部署）的副本。</summary>
        public static List<Unit> ByPriority(Unit e, List<Unit> list)
        {
            var copy = new List<Unit>(list);
            Targeting.SortAllyTargets(e, copy);
            return copy;
        }

        /// <summary>一块伤害 / 掉血区域：每 iv 秒对圈内 tick 一次，共 life 秒。</summary>
        public static Sched Zone(Battle b, double x, double y, double r, double life,
            Func<double, double, double, List<Unit>> pick, Action<List<Unit>> tick, double iv = 1,
            string kind = "zone", double? id = null)
        {
            var p = KitShared.M("x", x, "y", y, "r", r, "dur", life, "kind", kind);
            if (id != null) p["id"] = id.Value;
            b.Fx("zone", p);
            double left = life;
            Sched h = null;
            h = b.Every(iv, (bb, s) =>
            {
                tick(pick != null ? pick(x, y, r) : b.AlliesInRadius(x, y, r));
                left -= iv;
                if (left <= 1e-6) h.Cancel();
            });
            return h;
        }

        /// <summary>敌人剩余路线（给召唤物 / 幻影接着走）。</summary>
        public static Dictionary<string, object> RemainingRoute(Unit e)
        {
            var R = e.route;
            var here = KitShared.L(e.y, e.x);
            string motion = e.motion == "FLY" ? "FLY" : "WALK";
            if (R == null || R.legs == null || R.legs.Count == 0)
                return KitShared.M("motion", motion, "start", here, "end", here, "checkpoints", new List<object>());
            var steps = new List<object>();
            List<object> end = null;
            for (int i = Math.Max(0, R.legIdx); i < R.legs.Count; i++)
            {
                var L = R.legs[i];
                if (L.final) { end = KitShared.L((double)L.r, (double)L.c); break; }
                if (L.t == "move") steps.Add(KitShared.M("t", "move", "p", KitShared.L((double)L.r, (double)L.c)));
                else if (L.t == "wait") steps.Add(KitShared.M("t", "wait",
                    "s", i == R.legIdx && R.waitLeft != null ? R.waitLeft.Value : L.time));
                else if (L.t == "disappear") steps.Add(KitShared.M("t", "disappear"));
                else if (L.t == "appear") steps.Add(KitShared.M("t", "appear", "p", KitShared.L((double)L.r, (double)L.c)));
            }
            if (end == null)
            {
                var last = R.legs[R.legs.Count - 1];
                end = KitShared.L(last != null ? last.r : Math.Floor(e.y + 0.5), last != null ? last.c : Math.Floor(e.x + 0.5));
            }
            var route = KitShared.M("motion", motion, "start", here, "end", end, "checkpoints", new List<object>());
            if (steps.Count > 0) route["steps"] = steps;
            return route;
        }

        /// <summary>把敌人留在原地的路线。</summary>
        public static Dictionary<string, object> StayRoute(Unit e, double secs = 99999)
        {
            var p = KitShared.L(Math.Floor(e.y + 0.5), Math.Floor(e.x + 0.5));
            return KitShared.M("motion", e.motion == "FLY" ? "FLY" : "WALK", "start", p, "end", p,
                "steps", KitShared.L(KitShared.M("t", "wait", "s", secs)));
        }

        static Dictionary<string, object> ModsWithoutBounty(Dictionary<string, object> mods)
        {
            if (mods == null) return null;
            if (!mods.ContainsKey("bountyId") && !mods.ContainsKey("bountyCoins")) return mods;
            var copy = new Dictionary<string, object>(mods, StringComparer.Ordinal);
            copy.Remove("bountyId");
            copy.Remove("bountyCoins");
            return copy;
        }

        /// <summary>在母体位置生成 n 个继续它路线的敌人。</summary>
        public static List<Unit> SpawnChildren(Battle b, Unit parent, string key, double n,
            Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = new List<Unit>();
            var route = G(opts, "route") as Dictionary<string, object> ?? RemainingRoute(parent);
            int cnt = (int)Math.Max(0, Math.Min(20, Math.Floor(n)));
            var mods = ModsWithoutBounty(G(opts, "mods") as Dictionary<string, object>
                                         ?? parent.mods);
            for (int i = 0; i < cnt; i++)
            {
                double off = cnt > 1 ? (i - (cnt - 1) / 2.0) * 0.2 : 0;
                var pos = G(opts, "pos") as List<object> ?? KitShared.L(parent.y, parent.x + off);
                var c = b.SpawnEnemy(key, KitShared.M("pos", pos, "route", route, "mods", mods,
                    "tag", G(opts, "tag"), "countInTotal", G(opts, "countInTotal"),
                    "ownerPlayerId", parent.ownerId ?? null, "sourcePlayerId", parent.sourcePlayerId ?? null));
                if (c != null) outp.Add(c);
            }
            if (outp.Count > 0)
                b.Fx("summon", KitShared.M("x", parent.x, "y", parent.y, "id", (double)parent.id, "key", key,
                    "n", (double)outp.Count));
            return outp;
        }

        /// <summary>朝 (tx, ty) 直线移动 dist 格；到达返回 true。</summary>
        public static bool StepToward(Unit u, double tx, double ty, double dist)
        {
            double dx = tx - u.x, dy = ty - u.y;
            double d = DetMath.Hypot(dx, dy);
            if (d <= dist + 1e-9) { u.x = tx; u.y = ty; return true; }
            u.x += (dx / d) * dist;
            u.y += (dy / d) * dist;
            return false;
        }

        /// <summary>频次单位的命中数（maxHp := hits，满血）。</summary>
        public static void SetHits(Unit e, double n)
        {
            double h = Math.Max(1, Math.Round(n));
            e.@base["maxHp"] = h;
            e.MarkDirty();
            _ = e.s;
            e.hp = h;
        }

        const string HIT_COUNT_KEY = "ab:hitCount";

        /// <summary>频次开 / 关：每个伤害实例只扣 1 点（引擎 flag；artsOnly = 茶器，物理实例不扣）。</summary>
        public static void HitCount(Battle b, Unit e, bool on, bool artsOnly = false)
        {
            if (!on) { b.RemoveBuff(e, HIT_COUNT_KEY); return; }
            b.AddBuff(e, KitShared.M("key", HIT_COUNT_KEY, "persist", true,
                "flags", artsOnly ? KitShared.M("hitCountArts", true) : KitShared.M("hitCount", true)));
        }

        public static bool IsHitCount(Unit e) => e.FindBuff(HIT_COUNT_KEY) != null;

        /// <summary>模型换形态（客户端剪辑组）；同时发 fx。</summary>
        public static void SetForm(Battle b, Unit e, string form, string fxKind = "phase",
            Dictionary<string, object> parms = null)
        {
            e.form = form;
            var p = parms != null ? new Dictionary<string, object>(parms, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            p["x"] = e.x;
            p["y"] = e.y;
            p["id"] = (double)e.id;
            if (fxKind == "phase") p["kind"] = form;
            p["form"] = form;
            b.Fx(fxKind, p);
        }

        /// <summary>领袖「扣除目标生命」效果。</summary>
        public static void LpLoss(Battle b, double amount, string reason, Unit source = null)
        {
            if (!(amount > 0)) return;
            var st = StOf(b);
            st.lpLoss += amount;
            b.Fx("lpLoss", KitShared.M("x", source != null ? source.x : 0, "y", source != null ? source.y : 0,
                "value", amount, "reason", reason));
            b.Emit("lpLoss", KitShared.M("amount", amount, "reason", reason, "source", source));
        }

        /// <summary>暴露：受到的伤害 ×scale，持续 dur 秒。</summary>
        public static void Expose(Battle b, Unit u, double dur, double scale)
        {
            if (u == null || !u.alive || !(dur > 0)) return;
            b.AddBuff(u, KitShared.M("key", "ab:exposed", "duration", dur, "refresh", "extend",
                "mods", KitShared.M("dmgTakenMul", scale), "visible", true));
            b.Fx("expose", KitShared.M("x", u.x, "y", u.y, "id", (double)u.id));
        }

        internal static void AuraBuff(Battle b, Unit u, string key, double iv, Dictionary<string, double> mods,
            Dictionary<string, object> flags = null, bool visible = false)
        {
            b.AddBuff(u, KitShared.M("key", key, "duration", iv + 0.1, "refresh", "replace",
                "mods", mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                "flags", flags, "visible", visible));
        }

        internal static void WatchDeaths(Battle b, Unit e) => StOf(b).deathWatch.Add(e);

        public static bool OnTerrain(Battle b, Unit u, string terrain)
        {
            int r = (int)Math.Floor(u.y + 0.5), c = (int)Math.Floor(u.x + 0.5);
            return b.grid.Tile(r, c).terrain == terrain;
        }

        // ---- 全局分发（content/enemies.js ensureInstalled）----

        public static void EnsureInstalled(Battle b)
        {
            var st = StOf(b);
            if (st.installed) return;
            st.installed = true;
            b.On("enemySpawn", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                OnSpawn(b, G(c, "enemy") as Unit);
            }, 100);
            b.On("hit", (ctx, _) => OnHitOut(b, (HitCtx)ctx), 200);
            b.On("hit", (ctx, _) => ChaliceShare(b, (HitCtx)ctx), -400);
            b.On("hit", (ctx, _) => OnHitIn(b, (HitCtx)ctx), -500);
            b.On("damaged", (ctx, _) => OnDamaged(b, (DamagedCtx)ctx), 50);
            b.On("beforeAttack", (ctx, _) => OnBeforeAttack(b, (BeforeAttackCtx)ctx), 50);
            b.On("attack", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var a = G(c, "attacker") as Unit;
                if (a != null && a.side == "enemy") Dispatch(b, a, "attack", c);
            }, 50);
            b.On("blocked", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                Dispatch(b, G(c, "enemy") as Unit, "blocked", c);
            }, 50);
            b.On("kill", (ctx, _) => OnKill(b, (Dictionary<string, object>)ctx), 1000);
            b.On("death", (ctx, _) => OnDeath(b, (Dictionary<string, object>)ctx), 50);
            b.On("beforeStatus", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var e = G(c, "target") as Unit;
                var ab = e != null && e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
                if (ab == null) return;
                string status = G(c, "status") as string;
                if (ab.immune != null && status != null && ab.immune.Contains(status)) c["cancel"] = true;
            }, 50);
            b.On("statusApplied", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var e = G(c, "target") as Unit;
                if (e != null && e.side == "enemy") Dispatch(b, e, "status", c);
            }, 50);
            b.On("heal", (ctx, _) =>
            {
                // 逐腐兽的出血在目标受到治疗时结束（自然回血不算）
                var c = (HealCtx)ctx;
                if (c.amount > 0 && c.target != null && c.target.side == "ally"
                    && !(c.opts != null && c.opts.regen) && c.target.FindBuff("ab:bleed") != null)
                    b.RemoveBuff(c.target, "ab:bleed");
            }, -50);
            b.On("elementBurst", (ctx, _) => OnBurst(b, (ElementBurstCtx)ctx), 50);
            b.On("tick", (ctx, _) =>
            {
                double dt = ctx is Dictionary<string, object> cd && cd.TryGetValue("dt", out var dv) ? N(dv) : b.dt;
                OnTick(b, dt);
            }, 50);
            b.On("battleEnd", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!(st.lpLoss > 0)) return;
                if (G(c, "result") is Dictionary<string, object> result)
                    result["lpLoss"] = N(G(result, "lpLoss"), 0) + st.lpLoss;
            });
        }

        public static void Install(Battle battle) => EnsureInstalled(battle);

        /// <summary>enemies.js 的 KITS 注册表（enemyKey → 构建器），由各家族文件填充。</summary>
        public static readonly Dictionary<string, EnemyKitBuilder> KITS = new Dictionary<string, EnemyKitBuilder>(StringComparer.Ordinal);

        static EnemyContent()
        {
            EnemyFamilyInvisible.Register(KITS);
            EnemyFamilyTimes.Register(KITS);
            EnemyFamilyElement.Register(KITS);
            EnemyFamilyDot.Register(KITS);
            EnemyFamilyReflection.Register(KITS);
            EnemyFamilyFly.Register(KITS);
            EnemyFamilySpecial.Register(KITS);
            EnemyFamilyLeaders.Register(KITS);
        }

        public delegate List<EnemyAbility> EnemyKitBuilder(EnemyAbilities ab, Unit e, Battle battle);

        /// <summary>enemies.js 里刻意留给数据面板的键（测试用的清单，本移植只保留清单本身）。</summary>
        public static readonly List<string> STATS_ONLY = new List<string>
        {
            "enemy_1000_gopro_2", "enemy_1001_bigbo", "enemy_1005_yokai", "enemy_1005_yokai_2", "enemy_1005_yokai_3",
            "enemy_1006_shield", "enemy_1006_shield_2", "enemy_1006_shield_3", "enemy_1007_slime",
            "enemy_1010_demon", "enemy_1010_demon_2", "enemy_1041_lazerd", "enemy_1041_lazerd_2", "enemy_1043_zomsbr",
            "enemy_1061_zomshd", "enemy_1046_agent", "enemy_1071_dftman", "enemy_1092_mdgint", "enemy_1251_lysyta",
            "enemy_1251_lysyta_2", "enemy_1252_lysytb_2", "enemy_1254_lypa_2", "enemy_1325_cbgpro", "enemy_1325_cbgpro_2",
            "enemy_1381_winman", "enemy_1381_winman_2", "enemy_1387_winshd", "enemy_1415_mmkabi_2",
            "enemy_1433_dsbasi", "enemy_1433_dsbasi_2", "enemy_1438_dspred", "enemy_2002_bearmi", "enemy_2002_bearmi_2",
            "enemy_9012_acloon", "enemy_10040_cnvbln", "enemy_10043_sailor", "enemy_10073_mpcar", "enemy_10124_uashld_2",
        };

        static void OnSpawn(Battle b, Unit e)
        {
            if (e == null || e.def == null) return;
            object keyObj = G(O(e.def, "raw"), "effectRef") ?? e.defId;
            string key = Convert.ToString(keyObj, System.Globalization.CultureInfo.InvariantCulture);
            var ab = AbOf(b, e);
            if (!KITS.TryGetValue(key, out var kit) && !RegulationEnemies.KITS.TryGetValue(key, out kit)) return;
            var list = Safe(b, e, () => kit(ab, e, b)) as List<EnemyAbility> ?? new List<EnemyAbility>();
            Attach(b, e, list);
        }

        static void OnHitOut(Battle b, HitCtx c)
        {
            var s = c.source;
            if (s == null || s.side != "enemy" || !s.mem.TryGetValue("ab", out var av) || c.dmg == null || c.dmg.cancel) return;
            var ab = (EnemyAbilities)av;
            if (ab.atkType != null && c.dmg.isAttack && c.dmg.type != "element") c.dmg.type = ab.atkType;
            Dispatch(b, s, "hitOut", c);
        }

        static void OnHitIn(Battle b, HitCtx c)
        {
            var t = c.target;
            if (t == null || t.side != "enemy" || !t.mem.TryGetValue("ab", out var av) || c.dmg == null || c.dmg.cancel) return;
            Dispatch(b, t, "hitIn", c);
        }

        /// <summary>
        /// `grantHitShield`：原生普通优先级物理/法术计数护盾；重复授予保留原实例并取更强的层数。
        /// 0.4 把它做成 buff（shieldHits），吸收后仍会走 `damaged`（零伤害实例），与旧的 hit 取消不同。
        /// </summary>
        public static Buff GrantHitShield(Battle battle, Unit enemy, double count)
        {
            if (double.IsNaN(count) || double.IsInfinity(count) || !(count > 0)) return null;
            const string key = "ab:hitShield";
            var held = enemy.FindBuff(key);
            if (held != null)
            {
                held.shieldHits = Math.Max(held.shieldHits, count);
                enemy.MarkDirty();
                return held;
            }
            var buff = Buffs.MakeBuff(KitShared.M("key", key, "shieldHits", count,
                "shieldType", new List<object> { "phys", "arts" }));
            buff.onRemove = (bf, bo, u) =>
            {
                if (!(bf.shieldHits > 0))
                    ((Battle)bo).Fx("shieldBreak", KitShared.M("x", enemy.x, "y", enemy.y, "id", (double)enemy.id));
            };
            return battle.AddBuff(enemy, buff);
        }

        static void OnDamaged(Battle b, DamagedCtx c)
        {
            var s = c.source;
            var t = c.target;
            if (c.dmg == null || c.dmg.type == "element") return;
            if (t != null && t.side == "enemy" && t.mem.ContainsKey("ab")) Dispatch(b, t, "taken", c);
            if (s != null && s.side == "enemy" && s.mem.ContainsKey("ab") && c.dmg.isAttack
                && t != null && t.side == "ally") Dispatch(b, s, "dealt", c);
        }

        static void OnBeforeAttack(Battle b, BeforeAttackCtx c)
        {
            var a = c.attacker;
            if (a == null || a.side != "enemy" || !a.mem.ContainsKey("ab")) return;
            if (!c.isSkill && AttackSlotSkill(b, a, c)) return;
            Dispatch(b, a, "before", c);
        }

        static void OnKill(Battle b, Dictionary<string, object> c)
        {
            var v = G(c, "victim") as Unit;
            if (v == null || v.side != "enemy" || !v.mem.ContainsKey("ab")) return;
            if (Dispatch(b, v, "killed", c) && v.hp > 0) c["stopPropagation"] = true; // 复活了：不再是别人的击杀
        }

        static void OnDeath(Battle b, Dictionary<string, object> c)
        {
            var u = G(c, "unit") as Unit;
            var st = StOf(b);
            if (u != null && u.side == "enemy" && u.mem.ContainsKey("ab")) Dispatch(b, u, "death", c);
            if (st.deathWatch.Count > 0)
                foreach (var w in st.deathWatch.ToList())
                {
                    if (!w.alive) { st.deathWatch.Remove(w); continue; }
                    Dispatch(b, w, "otherDeath", c);
                }
        }

        static void OnBurst(Battle b, ElementBurstCtx c)
        {
            var t = c.target;
            if (t == null) return;
            if (t.side == "enemy")
            {
                if (t.mem.ContainsKey("ab")) Dispatch(b, t, "burst", c);
                return;
            }
            // 假想敌：淤困 — 寄主的爆发把同一元素传给周围四格（中点判定，无视目标可选性）
            var par = t.FindBuff("ab:parasite");
            var data = par?.data;
            if (data != null && data.TryGetValue("src", out var sv) && sv is Unit src)
            {
                double spread = data.TryGetValue("spread", out var spv) ? N(spv) : 0;
                foreach (var o in AlliesInTiles(b, t.tileR, t.tileC, "plus", 1))
                    if (!ReferenceEquals(o, t)) Elem(b, src, o, c.element, spread, true);
            }
        }

        static void OnTick(Battle b, double dt)
        {
            var list = b.enemies;
            int n = list.Count;
            for (int i = 0; i < n; i++)
            {
                var e = list[i];
                if (e == null || !e.alive || e.mem.ContainsKey("carrier") || !e.mem.TryGetValue("ab", out var av)) continue;
                var ab = (EnemyAbilities)av;
                for (int j = 0; j < ab.list.Count; j++)
                {
                    var a = ab.list[j];
                    if (!e.alive) break;
                    if (a.tick != null && !(a.sil && e.s.flags.TryGetValue("silence", out var sil) && sil))
                    {
                        if (!(a.iv > 0)) Safe(b, e, () => a.tick(b, e, a, dt));
                        else
                        {
                            a._acc += dt;
                            int k = 0;
                            while (a._acc >= a.iv.Value - 1e-9 && k++ < 4 && e.alive)
                            {
                                a._acc -= a.iv.Value;
                                Safe(b, e, () => a.tick(b, e, a, a.iv.Value));
                            }
                        }
                    }
                    if (a.fire != null && a.cd != null)
                    {
                        a.left = (a.left ?? 0) - dt;
                        // 攻击类技能（atk）等普通攻击的回合再释放（AttackSlotSkill），冷却照常走。
                        if (!a.atk && a.left <= 1e-9 && CanCast(e, a.sil, b) && (a.cond == null || Safe(b, e, () => a.cond(b, e, a) ? (object)true : null) != null))
                            CastNow(b, e, a);
                    }
                }
                // 带自身触发选择器的攻击类技能（own）也可以占用“攻击已就绪但没有挥击”的回合（enemies.js onTick）。
                if (ab.ownTurn && e.alive && !e.swing && !(e.atkCd > 0)
                    && !(e.s.flags.TryGetValue("fear", out var fear) && fear)
                    && !(e.s.flags.TryGetValue("disarm", out var disarm) && disarm)
                    && !((e.s.flags.TryGetValue("tremble", out var tremble) && tremble) && e.blockedBy != null))
                {
                    var own = AttackTurnSkill(b, e, true);
                    if (own != null) e.atkCd = AttackCdAfter(e, own);
                }
            }
        }

        /// <summary>圣杯伤害分摊：活着的圣杯附近的地面敌人把它受到的 share 传给圣杯。</summary>
        static void ChaliceShare(Battle b, HitCtx c)
        {
            var st = StOf(b);
            if (!(st.lpLoss >= 0)) return;
            var t = c.target;
            if (t == null || t.side != "enemy" || t.isFlying || c.dmg == null || c.dmg.cancel
                || c.dmg.type == "element" || (c.dmg.tags != null && c.dmg.tags.Contains("chalice"))) return;
            foreach (var o in b.enemies)
            {
                if (!o.alive || ReferenceEquals(o, t) || o.defId != "enemy_1430_lrrook" || !o.mem.ContainsKey("ab")) continue;
                var ab = (EnemyAbilities)o.mem["ab"];
                var a = ab.list.Count > 0 ? ab.list[0] : null;
                if (a == null || !(a.share > 0) || DetMath.Hypot(o.x - t.x, o.y - t.y) > (a.r ?? 0)) continue;
                double part = c.dmg.amount * a.share.Value;
                c.dmg.amount -= part;
                var tags = new List<string>();
                if (c.dmg.tags != null) tags.AddRange(c.dmg.tags);
                tags.Add("chalice");
                b.DealDamage(c.dmg.sourceless ? c.credit : c.source, o, b.MakeDamage(KitShared.M(
                    "amount", part, "type", c.dmg.type, "canDodge", false, "sourceless", c.dmg.sourceless,
                    "tags", tags.Cast<object>().ToList())));
                break;
            }
        }
    }
}
