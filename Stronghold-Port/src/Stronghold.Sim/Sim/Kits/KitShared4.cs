// Stronghold.Sim / Kits/KitShared4.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/tier4.js 的公共 helper（AURA / tbb / moduleBb / batFlat /
// enemiesOnRange / targetsInRange / targetsInGrid / whileDeployed / pulse / toggleBuff / spAura / resCut / reveal /
// alt / instantKind / lonely / applyModuleRange / pullToFront / installLowHpHealBonus），外加 items/battle.js 的
// holdsUndying 与 tokens.js 的 CAT_SHIELD_KEY。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class KitShared4
    {
        public const double AURA = 0.2;
        public const double AURA_DUR = 0.25;
        public const string CAT_SHIELD_KEY = "cathy:shield";

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> Mods(params object[] kv) => KitShared.M(kv);

        /// <summary>tier4 的 num：有限数字，或非空数字字符串。</summary>
        public static double Num(object v, double d = 0)
        {
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? d : x;
            if (v is int i) return i;
            if (v is string s && s != "")
            {
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)
                    && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
            }
            return d;
        }

        public static Dictionary<string, object> Tbb(Dictionary<string, object> def, int i)
        {
            var list = LA(def, "talents");
            if (list == null || i < 0 || i >= list.Count) return new Dictionary<string, object>(StringComparer.Ordinal);
            return O(list[i], "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>隐藏模组天赋（name 为 null / 空、bb 非空）的合并黑板。</summary>
        public static Dictionary<string, object> ModuleBb4(Dictionary<string, object> def)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = LA(def, "talents");
            if (list == null) return outp;
            foreach (var t in list)
            {
                if (!(t is Dictionary<string, object> td)) continue;
                var name = G(td, "name");
                var bb = O(td, "bb");
                // JS `!t.name`：null / undefined / "" / 0 / false 都算「没有名字」
                bool noName = name == null
                    || (name is string ns && ns.Length == 0)
                    || (name is double nd && nd == 0)
                    || (name is bool nb && !nb);
                if (!noName || bb == null || bb.Count == 0) continue;
                foreach (var kv in bb) outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        public static List<object> Grid4(object g) => KitShared3.CopyGrid(g);

        /// <summary>技能黑板 base_attack_time 的平直秒数变化 → batPct。</summary>
        public static double BatFlat(Dictionary<string, object> def, object v)
        {
            double b = Num(G(G(def, "stats"), "bat"), 1);
            if (b == 0) b = 1;
            return Math.Max(-0.9, Num(v, 0) / b);
        }

        public static string NationOf(Unit u) => G(G(u != null ? u.def : null, "raw"), "nationId") as string;

        public static bool EnemyHasTag(Unit e, string tag)
            => e != null && e.side == "enemy" && (LA(e.def, "tags")?.Contains(tag) ?? false);

        public static HashSet<int> KeySet(Unit unit)
            => unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());

        /// <summary>范围内所有存活、可见的敌人（无视隐匿 / 不可选中：光环、破隐）。</summary>
        public static List<Unit> EnemiesOnRange(Battle battle, Unit unit, IEnumerable<int> keys = null)
        {
            var set = keys as HashSet<int> ?? new HashSet<int>(keys ?? KeySet(unit));
            var outp = new List<Unit>();
            foreach (var e in battle.enemies)
                if (e.alive && !e.hidden && Body.BodyInRange((IBodyUnit)e, set)) outp.Add(e);
            return outp;
        }

        /// <summary>当前范围内可选中中的敌人（含飞行），优先目标在前。</summary>
        public static List<Unit> TargetsInRange(Battle battle, Unit unit, int n = 0, IEnumerable<int> keys = null)
        {
            var list = battle.EnemiesInKeys(keys ?? unit.rangeKeys, unit, new UnitProfile { canHitFly = true });
            Targeting.SortEnemyTargets(battle, unit, list, unit.profile != null ? unit.profile.priority : null);
            return n > 0 && list.Count > n ? list.GetRange(0, n) : list;
        }

        /// <summary>单位周围 g 格内的可选中敌人。</summary>
        public static List<Unit> TargetsInGrid(Battle battle, Unit unit, object g)
            => battle.UnitsInGrid(unit, g, "enemy")
                .Where(e => Targeting.CanTargetEnemy(unit, e, new UnitProfile { canHitFly = true })).ToList();

        /// <summary>每 iv s 跑一次（存活且已部署）。</summary>
        public static Sched WhileDeployed(Battle battle, Unit unit, double iv, Action fn)
            => battle.Every(iv, (b, __) => { if (unit.alive && unit.deployed) fn(); }, unit);

        /// <summary>短时光环 buff。</summary>
        public static Buff Pulse(Battle battle, Unit target, string key, Dictionary<string, object> mods,
            Dictionary<string, object> extra = null)
        {
            var d = M("key", key, "mods", mods, "duration", AURA_DUR);
            if (extra != null) foreach (var kv in extra) d[kv.Key] = kv.Value;
            return battle.AddBuff(target, d);
        }

        static bool SameMods(Dictionary<string, double> a, Dictionary<string, object> b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            foreach (var kv in b)
            {
                if (!(kv.Value is double d)) return false;
                if (!a.TryGetValue(kv.Key, out var cur) || cur != d) return false;
            }
            return true;
        }

        /// <summary>保持（或移除）一个永久自身 buff。</summary>
        public static void ToggleBuff(Battle battle, Unit unit, string key, bool on, Dictionary<string, object> mods)
        {
            var cur = unit.FindBuff(key);
            if (on)
            {
                if (cur == null || !SameMods(cur.mods, mods)) battle.AddBuff(unit, M("key", key, "mods", mods));
            }
            else if (cur != null) battle.RemoveBuff(unit, key);
        }

        /// <summary>「技力光环（同类效果取最高）」：共享键，最高值胜出。</summary>
        public static void SpAura(Battle battle, Unit source, double value, Func<Unit, bool> filter)
        {
            WhileDeployed(battle, source, AURA, () =>
            {
                foreach (var a in battle.AlliesFor(source, source.ownerId))
                {
                    if (!filter(a)) continue;
                    var cur = a.FindBuff("aura:spRecovery");
                    if (cur != null && !ReferenceEquals(cur.source, source)
                        && cur.source is Unit cs && cs.alive
                        && Num(cur.data.TryGetValue("v", out var cv) ? cv : null) > value) continue;
                    battle.AddBuff(a, M("key", "aura:spRecovery", "mods", Mods("spRecoveryFlat", value),
                        "duration", AURA_DUR, "source", source, "data", M("v", value)));
                }
            });
        }

        /// <summary>RES 削减的 mods：|v| &lt; 1 是 ×(1 + v)，否则平直 v。</summary>
        public static Dictionary<string, object> ResCut(double v)
            => Math.Abs(v) < 1 ? Mods("resMul", Math.Max(0, 1 + v)) : Mods("resFlat", v);

        public static void Reveal(Battle battle, List<Unit> enemies)
        {
            foreach (var e in enemies)
                if (e.s.flags.TryGetValue("stealth", out var st) && st)
                    Pulse(battle, e, "aura:reveal", null, M("flags", M("reveal", true)));
        }

        public static bool SkillActive(Unit u) => u != null && u.skill != null && u.skill.active && u.skill.kind != "passive";

        public static string SelId(Dictionary<string, object> def)
            => (G(G(def, "skill"), "id") as string) ?? (G(G(G(def, "raw"), "skill"), "skillId") as string);

        public static bool IsSel(Dictionary<string, object> def, string id) => SelId(def) == id;

        /// <summary>`skills` 映射：只为选中的技能建 spec。</summary>
        public static Dictionary<string, object> Alt(Dictionary<string, object> def,
            params (string id, Func<SkillSpec> build)[] builders)
        {
            string id = SelId(def);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (id == null) return outp;
            foreach (var (bid, build) in builders)
                if (bid == id) { outp[id] = build(); break; }
            return outp;
        }

        public static string InstantKind(Dictionary<string, object> def)
            => Num(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant";

        /// <summary>周围 4（或 8）格没有别的己方干员 / 召唤物。</summary>
        public static bool Lonely(Battle battle, Unit unit, bool diag = false)
        {
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    if (!diag && dr != 0 && dc != 0) continue;
                    int r = unit.tileR + dr, c = unit.tileC + dc;
                    if (!battle.grid.InBounds(r, c)) continue;
                    var o = battle.UnitAt(r, c);
                    if (o != null && !ReferenceEquals(o, unit) && o.side == "ally" && o.kind != "device") return false;
                }
            return true;
        }

        /// <summary>模组「攻击范围扩大」给出的新范围（选中模块的 rangeGrid-only 天赋）。</summary>
        public static List<object> ModuleRangeGrid(Dictionary<string, object> def)
        {
            var m = O(G(def, "raw"), "module");
            if (m == null || !Json.Truthy(G(m, "active")) || G(m, "id") == null) return null;
            var modules = LA(G(def, "raw"), "modules");
            if (modules == null) return null;
            foreach (var x in modules)
            {
                if (!(x is Dictionary<string, object> rec) || !Equals(G(rec, "uniEquipId"), G(m, "id"))) continue;
                var changes = LA(rec, "talentChanges");
                if (changes == null) continue;
                foreach (var t in changes)
                {
                    var g = Grid4(G(t, "rangeGrid"));
                    if (g != null) return g;
                }
            }
            return null;
        }

        public static void ApplyModuleRange(Battle battle, Unit unit, Dictionary<string, object> def)
        {
            var g = ModuleRangeGrid(def);
            if (g == null) return;
            unit.rangeGrid = g;
            battle.RefreshRange(unit);
        }

        /// <summary>「至面前」的拖拽。</summary>
        public static double PullToFront4(Battle battle, Unit unit, Unit e, object force)
            => e != null && e.alive ? battle.PullToFront(e, unit, Num(force, 0)) : 0;

        /// <summary>模组「治疗生命值低于 X% 的友方单位时治疗量提升」。</summary>
        public static void InstallLowHpHealBonus(Battle battle, Unit unit, Dictionary<string, object> tb, bool atOrBelow = false)
        {
            double s = Num(G(tb, "heal_scale"), 0), r = Num(G(tb, "hp_ratio"), 0);
            if (!(s > 0) || !(r > 0)) return;
            battle.On("heal", (ctx, _) =>
            {
                var c = (HealCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || ReferenceEquals(c.target, unit) || c.target == null) return;
                bool low = atOrBelow ? c.target.hpRatio <= r + 1e-9 : c.target.hpRatio < r;
                if (low) c.amount *= s;
            }, 0, unit);
        }

        /// <summary>items/battle.js holdsUndying（坚固维式重锤的不死窗口 + 引擎的 undying 标记）。</summary>
        public static bool HoldsUndying(Battle battle, Unit u)
        {
            if (u == null) return false;
            if (u.mem.TryGetValue("undyingAt", out var at) && at != null
                && battle.time < KitShared.Num(u.mem.TryGetValue("undyingUntil", out var until) ? until : null)
                && Equals(at, u.deploySeq.ToString(CultureInfo.InvariantCulture))) return true;
            return u.s.flags.TryGetValue("undying", out var v) && v;
        }
    }
}
