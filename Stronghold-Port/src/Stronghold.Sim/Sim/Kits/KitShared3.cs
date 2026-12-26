// Stronghold.Sim / Kits/KitShared3.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/tier3.js（helper 只保留被 tier-3+ 的 kit 用到的那一份），
// 外加 shared/plugins/textNumber.js 的 textFinite / textCount。
//
// 结构差异：
//   · JS 的 `unit.mem.xxx?.()` 是「光环更新函数」；这里用 AuraState（Update() / Clear()）。
//   · JS 的 Map（funnelMap）在 C# 用 Dictionary<int, FunnelRamp>。
//   · textCount 走 TextNumber.TextCount，官方上限表即 OfficialBounds（shared/plugins/officialBounds.js 的移植）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>tier-3 的格子光环（tier3.js aura 的返回值）。</summary>
    public sealed class AuraState
    {
        public Action Update;
        public Action Clear;
    }

    /// <summary>逐目标的驭械爬升（tier3.js funnelMap）。</summary>
    public sealed class FunnelRamp
    {
        public double s;
        public double t;
    }

    public static class KitShared3
    {
        /// <summary>3×3 与中心（tier3.js NINE），扁平 [dr, dc] 对。</summary>
        public static readonly List<object> NINE = new List<object>
        {
            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
            KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
        };

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static double N(object v, double d = 0) => KitShared.Num(v, d);

        static readonly Dictionary<string, object> EMPTY = new Dictionary<string, object>(StringComparer.Ordinal);

        public static Dictionary<string, object> DefOf(Dictionary<string, object> chess, Dictionary<string, object> def)
            => def ?? SimData.NormalizeChess(chess);

        /// <summary>def.talents[i].bb（注意与 tier1 的「按 index 过滤」不同：这里直接按数组下标）。</summary>
        public static Dictionary<string, object> TalentBb3(Dictionary<string, object> d, int i)
        {
            var list = LA(d, "talents");
            if (list == null || i < 0 || i >= list.Count) return new Dictionary<string, object>(StringComparer.Ordinal);
            return O(list[i], "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>def.traitBb（归一化后的特性黑板）。</summary>
        public static Dictionary<string, object> TraitBb3(Dictionary<string, object> d)
            => O(d, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>模组专用天赋（data: hidden && fromModule）。</summary>
        public static Dictionary<string, object> ModuleTalentBb(Dictionary<string, object> chess)
        {
            var list = LA(chess, "talents");
            if (list == null) return null;
            foreach (var t in list)
                if (t is Dictionary<string, object> td && Json.Truthy(G(td, "hidden")) && Json.Truthy(G(td, "fromModule")))
                    return O(td, "bb");
            return null;
        }

        public static string SelectedId(Dictionary<string, object> chess, Dictionary<string, object> d)
            => (G(G(d, "skill"), "id") as string) ?? (G(G(chess, "skill"), "skillId") as string);

        /// <summary>可选技能 id 在棋子当前练度下的归一化记录（选中技能用 def.skill + kit 的 bb）。</summary>
        public static Dictionary<string, object> SkillData(Dictionary<string, object> chess, Dictionary<string, object> d,
            Dictionary<string, object> bb, string id)
        {
            if (id != null && SelectedId(chess, d) == id && G(d, "skill") is Dictionary<string, object> sel)
            {
                var copy = new Dictionary<string, object>(sel, StringComparer.Ordinal)
                {
                    ["bb"] = bb ?? O(sel, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                };
                return copy;
            }
            var list = LA(chess, "skills");
            if (list != null)
                foreach (var s in list)
                    if (s is Dictionary<string, object> rec && (G(rec, "skillId") as string) == id)
                        return SimData.NormalizeSkill(M("skill", rec));
            return M("id", id, "bb", new Dictionary<string, object>(StringComparer.Ordinal), "rangeGrid", null,
                "maxCharges", 1.0, "duration", 0.0, "description", "");
        }

        /// <summary>非默认可选技能的 `{ [skillId]: SkillSpec }`。</summary>
        public static Dictionary<string, object> AltSkills(Dictionary<string, object> chess, Dictionary<string, object> d,
            Dictionary<string, object> bb, params (string id, Func<Dictionary<string, object>, SkillSpec> build)[] builders)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (id, build) in builders)
                outp[id] = build(SkillData(chess, d, bb, id));
            return outp;
        }

        /// <summary>即时技能；可充能 N 次 ⇒ 'charges'。</summary>
        public static string InstantKindOf(Dictionary<string, object> s)
            => N(G(s, "maxCharges"), 1) > 1 ? "charges" : "instant";

        /// <summary>限时属性技能（迅捷打击 / 攻击力强化 / 防御力强化 …）。</summary>
        public static SkillSpec StatSkill(Dictionary<string, object> s)
        {
            var b = O(s, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
            if (N(G(b, "atk")) != 0) mods["atkPct"] = N(G(b, "atk"));
            if (N(G(b, "def")) != 0) mods["defPct"] = N(G(b, "def"));
            if (N(G(b, "max_hp")) != 0) mods["hpPct"] = N(G(b, "max_hp"));
            if (N(G(b, "attack_speed")) != 0) mods["aspd"] = N(G(b, "attack_speed"));
            return new SkillSpec { kind = "duration", mods = mods };
        }

        /// <summary>「范围内存在地面敌人时攻击速度+N」。</summary>
        public static Action<Battle, Unit> GroundAspd(string key, double aspd, double cnt = 1)
            => (battle, unit) =>
            {
                bool on = false;
                battle.Every(0.1, (b, __) =>
                {
                    int n = Alive(unit)
                        ? battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Count(e => !e.isFlying)
                        : 0;
                    bool want = n >= Math.Max(1, cnt);
                    if (want == on && (!want || unit.FindBuff(key) != null)) return;
                    on = want;
                    if (want) b.AddBuff(unit, M("key", key, "mods", M("aspd", aspd)));
                    else b.RemoveBuff(unit, key);
                }, unit);
            };

        public static bool Alive(Unit u) => u != null && u.alive && u.deployed;

        public static int TileKeyOf(Unit u)
            => u.side == "ally" ? u.tileR * Constants.COLS + u.tileC
                : (int)(Math.Floor(u.y + 0.5) * Constants.COLS + Math.Floor(u.x + 0.5));

        /// <summary>格集里的单位：己方按所在格，敌人按碰撞体（巨型敌人每一格）。</summary>
        public static bool OnTiles(Unit x, HashSet<int> set)
            => x.side == "ally" ? set.Contains(TileKeyOf(x)) : Body.BodyInRange((IBodyUnit)x, set);

        public static List<int> GridKeys(object grid, Unit u, double ext = 0)
            => Targeting.AbsoluteRangeKeys(grid ?? M(), u.tileR, u.tileC, u.dir, ext);

        public static void FxAt(Battle battle, string kind, Unit u, Dictionary<string, object> extra = null)
        {
            var p = M("x", u.x, "y", u.y, "id", (double)u.id);
            if (extra != null) foreach (var kv in extra) p[kv.Key] = kv.Value;
            battle.Fx(kind, p);
        }

        /// <summary>扁平 [dr, dc] 对的深拷贝（空 / 非数组 ⇒ null）。</summary>
        public static List<object> CopyGrid(object g)
        {
            if (!(g is List<object> list) || list.Count == 0) return null;
            var outp = new List<object>();
            foreach (var p in list)
                if (p is List<object> pair && pair.Count >= 2) outp.Add(KitShared.L(pair[0], pair[1]));
            return outp.Count > 0 ? outp : null;
        }

        static readonly Dictionary<string, double> CN_DIGIT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["一"] = 1, ["二"] = 2, ["两"] = 2, ["三"] = 3, ["四"] = 4, ["五"] = 5,
            ["六"] = 6, ["七"] = 7, ["八"] = 8, ["九"] = 9, ["十"] = 10,
        };

        static string Captured(object text, Regex re)
        {
            if (re == null) return null;
            var m = re.Match(text == null ? "" : Convert.ToString(text, CultureInfo.InvariantCulture) ?? "");
            return m.Success && m.Groups.Count > 1 && m.Groups[1].Value != "" ? m.Groups[1].Value : null;
        }

        /// <summary>文本里捕获的有限数（中文数字也认）；没有捕获 ⇒ fallback。</summary>
        public static double TextNum(object text, Regex re, double fallback)
        {
            var raw = Captured(text, re);
            if (raw == null) return fallback;
            if (CN_DIGIT.TryGetValue(raw, out var cn)) return cn;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                && !double.IsNaN(n) && !double.IsInfinity(n)) return n;
            return double.IsNaN(fallback) || double.IsInfinity(fallback) ? 0 : fallback;
        }

        /// <summary>文本里的「数量」：cap = max(10 × 官方上限, 64)；patternId 决定用哪一项官方上限。</summary>
        public static double TextCount(object text, Regex re, double fallback, string patternId)
            => TextNumber.TextCount(text, re, fallback, patternId);

        /// <summary>召唤物可落的格：场地内且未被预留。</summary>
        public static bool FreeTile(Battle battle, int r, int c)
            => battle.grid.InRect(r, c) && !battle.IsReservedTile(r, c);

        /// <summary>近战可站的地面格。</summary>
        public static bool GroundTile(Battle battle, int r, int c)
            => battle.grid.GroundPassable(r, c) && battle.grid.CanStand(r, c);

        /// <summary>战术点：优先玩家选的那格（可用时），否则共享实现（Battle.findTacticalPoint）。</summary>
        public static int[] TacticalPoint(Battle battle, Unit unit, int[] prefer = null)
        {
            bool InRange(int r, int c)
            {
                var keys = unit.baseRangeKeys ?? unit.rangeKeys;
                if (keys == null) return false;
                int k = r * Constants.COLS + c;
                return keys.Contains(k);
            }
            if (prefer != null && FreeTile(battle, prefer[0], prefer[1]) && GroundTile(battle, prefer[0], prefer[1])
                && InRange(prefer[0], prefer[1]))
                return prefer;
            return battle.FindTacticalPoint(unit);
        }

        /// <summary>keys 上可选中的敌人，按该单位的优先级排序（n &gt; 0 时截断）。</summary>
        public static List<Unit> EnemiesOn(Battle battle, Unit unit, IEnumerable<int> keys, int n = 0, UnitProfile profile = null)
        {
            var list = battle.EnemiesInKeys(keys, unit, profile ?? new UnitProfile { canHitFly = true });
            Targeting.SortEnemyTargets(battle, unit, list, (profile ?? unit.profile) != null ? (profile ?? unit.profile).priority : null);
            return n > 0 && list.Count > n ? list.GetRange(0, n) : list;
        }

        /// <summary>格子光环（tier3.js aura）。返回的对象存进 unit.mem，技能 onTick 自己调用 Update()。</summary>
        public sealed class AuraOpts
        {
            public string key;
            public string side = "ally";
            public Func<IEnumerable<int>> tiles;
            public Func<Unit, bool> filter;
            public object mods;                    // Dictionary<string,object> 或 Func<Unit, Dictionary<string,object>>
            public double interval = 0.2;
            public Func<bool> active;
        }

        public static AuraState Aura(Battle battle, Unit unit, AuraOpts o)
        {
            HashSet<Unit> cur = new HashSet<Unit>();
            double iv = o.interval;
            double dur = Math.Max(iv * 2, 0.1) + 0.05;

            void Drop(Unit x)
            {
                var b = x.FindBuff(o.key);
                if (b != null && ReferenceEquals(b.source, unit)) battle.RemoveBuff(x, b);
            }

            var state = new AuraState();
            state.Update = () =>
            {
                var next = new HashSet<Unit>();
                if (Alive(unit) && (o.active == null || o.active()))
                {
                    var keys = o.tiles != null ? o.tiles() : null;
                    var set = keys as HashSet<int> ?? new HashSet<int>(keys ?? Enumerable.Empty<int>());
                    var list = o.side == "ally" ? battle.allyUnits : battle.enemies;
                    foreach (var x in list)
                    {
                        if (!x.alive || !x.deployed || x.hidden || x.kind == "device") continue;
                        if (o.side == "ally" && !battle.AllySelectable(x, unit)) continue;
                        if (!OnTiles(x, set) || (o.filter != null && !o.filter(x))) continue;
                        var mods = o.mods is Func<Unit, Dictionary<string, object>> fn ? fn(x) : o.mods as Dictionary<string, object>;
                        if (mods == null) continue;
                        battle.AddBuff(x, M("key", o.key, "duration", dur, "refresh", "extend", "mods", mods,
                            "source", unit, "tags", KitShared.Tags("aura")));
                        next.Add(x);
                    }
                }
                foreach (var x in cur) if (!next.Contains(x)) Drop(x);
                cur = next;
            };
            state.Clear = () =>
            {
                foreach (var x in cur) Drop(x);
                cur = new HashSet<Unit>();
            };
            if (iv > 0) battle.Every(iv, (b, __) => state.Update(), unit, null, true);
            return state;
        }

        static AuraState MemAura(Unit u, string key)
            => u.mem.TryGetValue(key, out var v) ? v as AuraState : null;

        public static AuraState GetAura(Unit u, string key) => MemAura(u, key);

        /// <summary>只要 cond() 成立就保持 buff（每 tick 检查）。</summary>
        public static void WhileTrue(Battle battle, Unit unit, string key, Func<bool> cond, Dictionary<string, object> mods)
        {
            battle.On("tick", (_, __) =>
            {
                bool on = Alive(unit) && cond();
                bool has = unit.FindBuff(key) != null;
                if (on && !has) battle.AddBuff(unit, M("key", key, "mods", mods));
                else if (!on && has) battle.RemoveBuff(unit, key);
            }, 0, unit);
        }

        /// <summary>团队天赋不叠加：同一玩家的同 tag 只由 id 最小的存活携带者生效。</summary>
        public static bool IsLeader(Battle battle, Unit unit, string tag)
        {
            Unit best = null;
            foreach (var a in battle.allyUnits)
                if (Alive(a) && Equals(a.ownerId, unit.ownerId)
                    && a.mem.TryGetValue(tag, out var v) && Json.Truthy(v)
                    && (best == null || a.id < best.id))
                    best = a;
            return ReferenceEquals(best, unit);
        }

        /// <summary>逐目标的驭械爬升。</summary>
        public static double FunnelMap(Battle battle, Unit unit, Unit target)
        {
            var f = unit.profile.funnel ?? new FunnelSpec();
            if (!(unit.trait.TryGetValue("funnelMap", out var mv) && mv is Dictionary<int, FunnelRamp> m))
            {
                m = new Dictionary<int, FunnelRamp>();
                unit.trait["funnelMap"] = m;
            }
            m.TryGetValue(target.id, out var prev);
            if (prev != null && prev.t == battle.time) return prev.s;
            double s = prev == null ? f.init : Math.Min(f.max, prev.s + f.delta);
            m[target.id] = new FunnelRamp { s = s, t = battle.time };
            return s;
        }

        /// <summary>锁丢了的敌人不再保留爬升。</summary>
        public static void InstallFunnelPrune(Battle battle, Unit unit)
        {
            battle.On("beforeAttack", (ctx, _) =>
            {
                var c = (BeforeAttackCtx)ctx;
                if (!ReferenceEquals(c.attacker, unit)) return;
                if (!(unit.trait.TryGetValue("funnelMap", out var mv) && mv is Dictionary<int, FunnelRamp> m)) return;
                var ids = new HashSet<int>(c.targets.Select(t => t.id));
                foreach (var k in new List<int>(m.Keys)) if (!ids.Contains(k)) m.Remove(k);
            }, -100, unit);
        }
    }
}
