// Stronghold.Sim / Kits/KitShared6.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/tier6.js 的公共 helper（num / bv / tbb / tdesc / moduleBb / parseN /
// live / isElite / hasBond / keyOf / opsOf / ANY / enemiesIn / isTok / onDefaultSkill / selectedSkill / batOf /
// instantKind / skillGridOf / ABNORMAL / hasAbnormal / cleanseAbnormal / AROUND8 / N4 / WHOLE_FIELD / bstate / freeTiles /
// bestTile / onElementHit / elementDmg / pullToward / aura）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static class KitShared6
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        public static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        public static double Num(object v, double d = 0) => KitShared4.Num(v, d);

        /// <summary>精确键，否则第一个以 `.key` / `]key` 结尾的键（官方前缀键）。</summary>
        public static double Bv(Dictionary<string, object> bb, string key, double d = 0)
        {
            if (bb == null) return d;
            if (bb.TryGetValue(key, out var v) && v is double x && !double.IsNaN(x) && !double.IsInfinity(x)) return x;
            foreach (var kv in bb)
            {
                if (!(kv.Key.EndsWith("." + key, StringComparison.Ordinal) || kv.Key.EndsWith("]" + key, StringComparison.Ordinal)))
                    continue;
                if (kv.Value is double y && !double.IsNaN(y) && !double.IsInfinity(y)) return y;
            }
            return d;
        }

        /// <summary>def.talents[i].bb（归一化 def 的数组下标）。</summary>
        public static Dictionary<string, object> Tbb(Dictionary<string, object> def, int i)
        {
            var list = LA(def, "talents");
            if (list == null || i < 0 || i >= list.Count) return new Dictionary<string, object>(StringComparer.Ordinal);
            return O(list[i], "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        public static string Tdesc(Dictionary<string, object> def, int i)
        {
            var list = LA(def, "talents");
            if (list == null || i < 0 || i >= list.Count) return "";
            var d = G(list[i], "description");
            return d == null ? "" : Convert.ToString(d, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>棋子记录里 index −1 的模组天赋（合并，先出现者优先）。</summary>
        public static Dictionary<string, object> ModuleBb(Dictionary<string, object> chess)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = LA(chess, "talents");
            if (list == null) return outp;
            foreach (var t in list)
            {
                if (!(t is Dictionary<string, object> td)) continue;
                if (Num(G(td, "index"), 0) != -1) continue;
                var bb = O(td, "bb");
                if (bb == null) continue;
                foreach (var kv in bb) if (!outp.ContainsKey(kv.Key)) outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        public static bool Live(Unit u) => u != null && u.alive && u.deployed && !u.removed && !u.hidden;

        public static bool IsElite(Unit e)
        {
            if (e == null) return false;
            if (e.isBoss) return true;
            string rank = e.def != null ? G(e.def, "rank") as string : null;
            return rank == "ELITE" || rank == "BOSS";
        }

        public static bool HasBond(Unit u, string id)
        {
            if (u == null || u.def == null) return false;
            var bonds = LA(u.def, "bonds");
            return bonds != null && bonds.Contains(id);
        }

        public static int KeyOf(Unit u)
            => (int)Math.Floor(u.y + 0.5) * Constants.COLS + (int)Math.Floor(u.x + 0.5);

        public static List<Unit> OpsOf(Battle battle, object ownerId)
            => battle.Allies(ownerId).Where(a => a.kind == "op").ToList();

        public static UnitProfile Any() => new UnitProfile { canHitFly = true };

        public static List<Unit> EnemiesIn(Battle battle, Unit unit, IEnumerable<int> keys)
            => battle.EnemiesInKeys(keys ?? unit.rangeKeys ?? new List<int>(), unit, Any());

        public static bool IsTok(Unit t, string id, Unit owner)
            => t != null && t.kind == "token" && t.defId == id && ReferenceEquals(t.ownerUnit, owner);

        /// <summary>loadout 记录里选中的是不是默认技能（没有技能可选的记录算默认）。</summary>
        public static bool OnDefaultSkill(Dictionary<string, object> chess)
        {
            Dictionary<string, object> defSkill = null;
            var skills = LA(chess, "skills");
            if (skills != null)
                foreach (var s in skills)
                    if (s is Dictionary<string, object> sd && Json.Truthy(G(sd, "isDefault"))) defSkill = sd;
            var cur = O(chess, "skill");
            if (defSkill == null || cur == null) return true;
            return Equals(G(defSkill, "skillId"), G(cur, "skillId"));
        }

        public static string SelectedSkill(Dictionary<string, object> chess, Dictionary<string, object> def)
            => (G(G(chess, "skill"), "skillId") as string) ?? (G(G(def, "skill"), "id") as string);

        /// <summary>
        /// base_attack_time → batPct：缩短（v &lt; 0）按秒平直；加长（v &gt; 0）乘算。mul = 官方按「乘算负数」处理的技能。
        /// </summary>
        public static double BatOf(object v, Dictionary<string, object> def, bool mul = false)
        {
            double x = Num(v);
            if (x == 0) return 0;
            if (x > 0 || mul) return Math.Max(-0.9, x);
            double bat = Num(G(G(def, "stats"), "bat"), 1);
            if (bat == 0) bat = 1;
            return Math.Max(-0.9, x / bat);
        }

        public static string InstantKind(Dictionary<string, object> def)
            => Num(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant";

        public static object SkillGridOf(Dictionary<string, object> def)
        {
            var g = G(G(def, "skill"), "rangeGrid") as List<object>;
            return g != null && g.Count > 0 ? g : null;
        }

        static readonly HashSet<string> ABNORMAL = new HashSet<string>(StringComparer.Ordinal)
        {
            "stun", "freeze", "cold", "sleep", "silence", "fear", "attract", "tremble", "bind", "levitate",
            "disarm", "palsy", "sluggish", "slow",
        };

        public static bool HasAbnormal(Unit u)
            => u != null && u.buffs.Any(b => b.status != null && ABNORMAL.Contains(b.status));

        /// <summary>某个状态名是不是「异常状态」。</summary>
        public static bool IsAbnormal(string key) => key != null && ABNORMAL.Contains(key);

        public static int CleanseAbnormal(Battle battle, Unit u)
        {
            int n = 0;
            foreach (var b in u.buffs.ToList())
                if (b.status != null && ABNORMAL.Contains(b.status)) { battle.RemoveStatus(u, b.status); n++; }
            if (n > 0) KitShared3.FxAt(battle, "cleanse", u);
            return n;
        }

        public static readonly List<object> AROUND8 = new List<object>
        {
            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
            KitShared.L(0.0, -1.0), KitShared.L(0.0, 1.0),
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
        };

        public static readonly List<object> N4 = new List<object>
        {
            KitShared.L(0.0, 0.0), KitShared.L(1.0, 0.0), KitShared.L(-1.0, 0.0),
            KitShared.L(0.0, 1.0), KitShared.L(0.0, -1.0),
        };

        static List<object> _wholeField;

        /// <summary>官方 19×21 战场的全部偏移（「攻击范围扩大至整个战场」）。</summary>
        public static List<object> WholeField()
        {
            if (_wholeField != null) return _wholeField;
            var g = new List<object>();
            for (int dr = -(Constants.ROWS - 1); dr <= Constants.ROWS - 1; dr++)
                for (int dc = -(Constants.COLS - 1); dc <= Constants.COLS - 1; dc++)
                    g.Add(KitShared.L((double)dr, (double)dc));
            _wholeField = g;
            return g;
        }

        static readonly ConditionalWeakTable<Battle, Dictionary<string, object>> STATE
            = new ConditionalWeakTable<Battle, Dictionary<string, object>>();

        /// <summary>按 ownerId 建表时的空键替身（JS 的 Map 允许 undefined / null 键，C# 字典不允许）。</summary>
        public static readonly object NULL_KEY = new object();

        /// <summary>每个战斗一份的 kit 共享状态（跟踪器每场只装一次）。</summary>
        public static Dictionary<string, object> Bstate(Battle battle)
            => STATE.GetValue(battle, _ => new Dictionary<string, object>(StringComparer.Ordinal));

        /// <summary>grid 内可自由部署的格（默认近战地面；跳过已预留的格）。</summary>
        public static List<int[]> FreeTiles(Battle battle, Unit unit, object grid, bool ranged = false, bool ground = true)
        {
            var outp = new List<int[]>();
            int own = unit.tileR * Constants.COLS + unit.tileC;
            foreach (var k in Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0))
            {
                if (k == own) continue;
                int r = k / Constants.COLS, c = k % Constants.COLS;
                if (!battle.grid.InRect(r, c) || battle.IsReservedTile(r, c)) continue;
                if (!battle.grid.CanStand(r, c, ranged)) continue;
                if (ground && !battle.grid.GroundPassable(r, c, true)) continue;
                outp.Add(new[] { r, c });
            }
            return outp;
        }

        /// <summary>离任意活着的敌人最近的格（没有敌人时取第一个）。</summary>
        public static int[] BestTile(Battle battle, List<int[]> tiles)
        {
            if (tiles == null || tiles.Count == 0) return null;
            var en = battle.enemies.Where(e => e.alive && !e.hidden).ToList();
            if (en.Count == 0) return tiles[0];
            var best = tiles[0];
            double bd = double.PositiveInfinity;
            foreach (var t in tiles)
            {
                double d = double.PositiveInfinity;
                foreach (var e in en) d = Math.Min(d, DetMath.Hypot(e.x - t[1], e.y - t[0]));
                if (d < bd - 1e-9) { bd = d; best = t; }
            }
            return best;
        }

        // ---- content/tokens.js 的召唤格（findSummonTile / summonToken） ---------------------------------------------

        static readonly List<object> GRID_3X3 = new List<object>
        {
            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
            KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
        };

        static readonly List<object> GRID_PLUS = new List<object>
        {
            KitShared.L(1.0, 0.0), KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0),
            KitShared.L(0.0, 1.0), KitShared.L(-1.0, 0.0),
        };

        static int CountNear(List<Unit> list, int r, int c, int rad = 1)
        {
            int n = 0;
            foreach (var u in list)
                if (Math.Abs((int)Math.Floor(u.y + 0.5) - r) <= rad
                    && Math.Abs((int)Math.Floor(u.x + 0.5) - c) <= rad) n++;
            return n;
        }

        static Unit MostAdvancedEnemy(Battle battle)
        {
            Unit best = null;
            double bd = double.PositiveInfinity;
            foreach (var e in battle.enemies)
            {
                if (!e.alive || e.hidden) continue;
                double d = Ai.RemainingDistance(battle, e);
                if (d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && best != null && e.spawnSeq < best.spawnSeq))
                {
                    bd = d;
                    best = e;
                }
            }
            return best;
        }

        /// <summary>
        /// content/tokens.js findSummonTile 的逐行移植（tokens.js 尚未整体移植，先放在这里）。placement：
        /// ally（覆盖最多受伤友军）/ enemy（覆盖最多敌人）/ melee（范围内近战可部署格，沿敌人路径且靠近敌人优先）/
        /// adjacent（周围 8 格）/ plus（四邻）/ path（可走地面格，离最前进的敌人最近）/ near（离 opts.at 最近）。
        /// 说明：引擎的 profile 没有 `noHeal` 字段，受伤友军只看 `s.flags.noHeal`。
        /// </summary>
        public static int[] FindSummonTile(Battle battle, Unit owner, string placement = "melee",
            Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (owner == null) return null;
            List<int> keys;
            if (placement == "adjacent") keys = Targeting.AbsoluteRangeKeys(GRID_3X3, owner.tileR, owner.tileC, owner.dir, 0);
            else if (placement == "plus") keys = Targeting.AbsoluteRangeKeys(GRID_PLUS, owner.tileR, owner.tileC, owner.dir, 0);
            else if (KitShared.Get(opts, "grid") is object og && og != null)
                keys = Targeting.AbsoluteRangeKeys(og, owner.tileR, owner.tileC, owner.dir, 0);
            else keys = owner.rangeKeys ?? new List<int>();
            bool melee = KitShared.Get(opts, "melee") is bool mb
                ? mb : (placement == "melee" || placement == "adjacent" || placement == "plus");
            var enemies = battle.enemies.Where(e => e.alive && !e.hidden).ToList();
            double fx, fy;
            if (KitShared.Get(opts, "at") is Dictionary<string, object> at)
            {
                fx = Num(KitShared.Get(at, "x"));
                fy = Num(KitShared.Get(at, "y"));
            }
            else
            {
                var focus = MostAdvancedEnemy(battle) ?? owner;
                fx = focus.x;
                fy = focus.y;
            }
            List<Unit> injured = null;
            if (placement == "ally")
                injured = battle.AlliesFor(owner, owner.ownerId)
                    .Where(a => a.hp < a.s.maxHp - 1e-6
                        && !(a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                        && !(a.profile != null && a.profile.noHeal))
                    .ToList();
            int[] best = null;
            double[] bs = null;
            foreach (var k in keys)
            {
                int r = k / Constants.COLS, c = k % Constants.COLS;
                if (!KitShared.SummonTileFree(battle, r, c)) continue;
                if (!battle.grid.CanStand(r, c, !melee)) continue;
                int gp = battle.grid.GroundPassable(r, c, true) ? 1 : 0;
                if (placement == "path" && gp == 0) continue;
                int cover = 0;
                if (placement == "enemy" || placement == "melee") cover = CountNear(enemies, r, c);
                else if (placement == "ally") cover = CountNear(injured, r, c);
                double d = placement == "ally"
                    ? DetMath.Hypot(c - owner.x, r - owner.y)
                    : DetMath.Hypot(c - fx, r - fy);
                var lo = Dir.LocalOrder(r - owner.tileR, c - owner.tileC, owner.dir);
                var s = new double[]
                {
                    -cover,
                    placement == "ally" || placement == "enemy" || placement == "near" ? 0 : -gp,
                    d, lo.r, lo.c,
                };
                bool less = bs == null;
                if (!less)
                    for (int i = 0; i < s.Length; i++)
                    {
                        if (s[i] < bs[i] - 1e-9) { less = true; break; }
                        if (s[i] > bs[i] + 1e-9) break;
                    }
                if (less) { best = new[] { r, c }; bs = s; }
            }
            return best;
        }

        /// <summary>content/tokens.js summonToken：按 placement 选格并生成召唤物（失败 null）。</summary>
        public static Unit SummonToken(Battle battle, Unit owner, string tokenId, string placement = "melee",
            Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int[] tile = null;
            if (KitShared.Get(opts, "tile") is List<object> tl && tl.Count >= 2)
                tile = new[] { (int)Num(tl[0]), (int)Num(tl[1]) };
            tile = tile ?? FindSummonTile(battle, owner, placement, opts);
            if (tile == null) return null;
            return battle.SpawnToken(owner, tokenId, tile[0], tile[1],
                KitShared.Get(opts, "spawn") as Dictionary<string, object>);
        }

        /// <summary>元素损伤增幅：elementHit 里乘 dmg.mul（损伤填充跳过 hit 钩子）。</summary>
        public static void OnElementHit(Battle battle, Unit unit, Func<ElementHitCtx, double> fn)
        {
            battle.On("elementHit", (ctx, _) =>
            {
                var c = (ElementHitCtx)ctx;
                if (c.dmg == null || c.dmg.type != "element" || c.target == null) return;
                double f = fn(c);
                if (!double.IsNaN(f) && !double.IsInfinity(f) && f > 0 && f != 1) c.dmg.mul *= f;
            }, 0, unit);
        }

        /// <summary>造成 `amount` 点 `el` 元素损伤（0 HP 的目标不触发）。</summary>
        public static double ElementDmg(Battle battle, Unit src, Unit tgt, string el, double amount,
            params string[] tags)
            => amount > 0 && Damage.HasHp(tgt)
                ? battle.DealDamage(src, tgt, battle.MakeDamage(M(
                    "type", "element", "element", el, "amount", amount,
                    "tags", KitShared.Tags(tags.Length > 0 ? tags : new[] { "skill" }))))
                : 0;

        /// <summary>把 `e` 以力度 `force` 拉向 `unit`（默认停在急停半径）。</summary>
        public static double PullToward(Battle battle, Unit unit, Unit e, object force, double stop = Constants.PULL_STOP_RADIUS)
        {
            if (e == null || !e.alive || unit == null) return 0;
            return battle.Pull(e, Num(force), M(
                "to", M("x", unit.x, "y", unit.y),
                "center", unit.side == "ally" ? unit : null,
                "stop", stop));
        }

        /// <summary>属性光环脉冲：每 period 秒刷新 `fn()` 里的短 buff。</summary>
        public static void Aura(Battle battle, Unit unit, double period, Action fn)
            => battle.Every(period, (b, __) => { if (Live(unit)) fn(); }, unit);

        // ---- tokens.js 的倒计时召唤物（startCountdown） ------------------------------------------------------------

        public const string COUNTDOWN_KEY = "token:countdown";

        static readonly HashSet<string> COUNTDOWN_SUMMONS = new HashSet<string>(StringComparer.Ordinal)
        {
            "token_10000_silent_healrb", "token_10006_vodfox_doll", "token_10017_skadi2_dedant",
            "token_10009_weedy_cannon", "token_10034_ray_sndbst", "token_10026_bgsnow_subbow", "token_10054_phatm2_encdool",
        };

        /// <summary>倒计时召唤物的存活条开始（无敌 + 禁疗，persist）。</summary>
        public static bool StartCountdown(Battle battle, Unit unit, double seconds)
        {
            double s = Num(seconds, 0);
            if (unit == null || !COUNTDOWN_SUMMONS.Contains(unit.defId) || !(s > 0)) return false;
            unit.countdown = M("from", battle.time, "until", battle.time + s);
            if (unit.FindBuff(COUNTDOWN_KEY) == null)
                battle.AddBuff(unit, M("key", COUNTDOWN_KEY,
                    "flags", M("invulnerable", true, "noHeal", true, "healFree", true),
                    "persist", true, "allowDead", true));
            return true;
        }

        /// <summary>吟游者的生命回复速度光环（含 bardRegen 钩子）。</summary>
        public static void BardRegen(Battle battle, Unit bard, Unit ally, double value, double duration = 1)
        {
            if (bard == null || ally == null || !ally.alive || !(value > 0)) return;
            double v = value;
            if (battle.HasHook("bardRegen"))
            {
                var r = battle.Emit("bardRegen", M("unit", bard, "target", ally, "value", v)) as Dictionary<string, object>;
                v = Num(G(r, "value"), 0);
            }
            if (v > 0)
                battle.AddBuff(ally, M("key", "trait:bard:" + bard.id, "duration", duration,
                    "source", bard, "mods", M("hpRegen", v)));
        }

        /// <summary>鼓舞：目标自身乘区之后追加 flat（同类取最高）；`noInspire` 的单位不吃。</summary>
        public static void Inspire(Battle battle, Unit target, double val, Unit src, string stat = "atk")
        {
            if (!(val > 0) || !Live(target)) return;
            if (target.mem.TryGetValue("noInspire", out var ni) && Json.Truthy(ni)) return;
            string key = stat == "def" ? "inspire:def" : "inspire";
            var cur = target.FindBuff(key);
            if (cur != null && cur.data != null
                && KitShared5.Num(G(cur.data, "src"), -1) != src.id
                && KitShared5.Num(G(cur.data, "val")) > val && cur.timeLeft > 0.1) return;
            var others = target.buffs.Where(b => b.key != key).ToList();
            var agg = Buffs.AggregateMods(others);
            double Pct(string k) => agg.add.TryGetValue(k, out var v) ? v : 0;
            double Mul(string k) => agg.mul.TryGetValue(k, out var v) ? v : 1;
            double f = stat == "def"
                ? Math.Max(0, 1 + Pct("defPct")) * Mul("defMul")
                : Math.Max(0, 1 + Pct("atkPct")) * Mul("atkMul");
            double flat = f > 1e-6 ? val / f : val;
            battle.AddBuff(target, M("key", key,
                "mods", stat == "def" ? M("defFlat", flat) : M("atkFlat", flat),
                "duration", 0.75, "refresh", "replace", "source", src, "visible", true,
                "data", M("src", (double)src.id, "val", val)));
        }
    }
}
