// Stronghold.Sim / Kits/KitShared5.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/tier5.js 的公共 helper（HALF_HP / NEVER / AURA_IV / AURA_DUR / RING1 /
// num / on / inRange / talent / talentRec / traitBb / skillGrid / maxCharges / batPct / mods / dist / inFaction / isAbyssal /
// isOp / selectedId / lazySkills / instantKind / skillRange / burstSpUp / leaderOf / elementHit / whileOn / spAura /
// burstDamageUp / lowHpHealUp / moduleRangeUp / permBuff / enemiesInGrid）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class KitShared5
    {
        /// <summary>华法琳 S1 / 塞雷娅 S1 / 山 module 的 50 % 阈值。</summary>
        public const double HALF_HP = 0.5;
        public const double AURA_IV = 0.25;
        public const double AURA_DUR = 0.5;
        public const double RING1 = KitShared.RING1;

        /// <summary>从不自动触发（CUSTOM_RANGE + 空触发格）：kit 自己激活技能。</summary>
        public static Dictionary<string, object> Never()
            => M("rule", "CUSTOM_RANGE", "grid", new List<object>());

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        public static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>tier5 的 num：有限数字，或非空数字字符串。</summary>
        public static double Num(object v, double d = 0) => KitShared4.Num(v, d);

        // ---- 单位谓词 ----------------------------------------------------------------------------------------------

        public static bool On(Unit u) => u != null && u.alive && u.deployed && !u.removed;

        /// <summary>在单位的当前范围里：友方按格子，敌人按碰撞体（巨型敌人每一格）。</summary>
        public static bool InRange(Unit unit, Unit x)
            => unit != null && unit.rangeKeySet != null && x != null && Body.BodyInRange((IBodyUnit)x, unit.rangeKeySet);

        public static bool IsOp(Unit u) => u != null && u.kind == "op";

        public static double Dist(Unit a, Unit b) => DetMath.Hypot(a.x - b.x, a.y - b.y);

        static readonly HashSet<string> ABYSSAL = new HashSet<string>(StringComparer.Ordinal)
        {
            "char_143_ghost", "char_263_skadi", "char_474_glady", "char_4145_ulpia", "char_1023_ghost2",
        };

        public static bool IsAbyssal(Unit u)
        {
            if (u == null || u.def == null) return false;
            if ((G(G(u.def, "raw"), "groupId") as string) == "abyssal") return true;
            return G(u.def, "charId") is string cid && ABYSSAL.Contains(cid);
        }

        public static bool InFaction(Unit u, string bond, params string[] nations)
        {
            if (u == null || u.def == null) return false;
            if (KitShared.Bonds(u.def).Contains(bond)) return true;
            string nat = NationOf(u);
            return nat != null && nations.Contains(nat);
        }

        public static string NationOf(Unit u) => G(G(u != null ? u.def : null, "raw"), "nationId") as string;

        // ---- 黑板读取 ----------------------------------------------------------------------------------------------

        /// <summary>data 里 `talents` 按 index 精确匹配（-1 = 精锐模组天赋）。</summary>
        public static Dictionary<string, object> TalentRec(Dictionary<string, object> chess, int i)
        {
            var list = LA(chess, "talents");
            if (list == null) return null;
            foreach (var t in list)
                if (t is Dictionary<string, object> td && Num(G(td, "index"), double.NaN) == i) return td;
            return null;
        }

        public static Dictionary<string, object> Talent(Dictionary<string, object> chess, int i)
            => O(TalentRec(chess, i), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>chess.trait.bb（精锐记录含模组的特性升级）。</summary>
        public static Dictionary<string, object> TraitBb(Dictionary<string, object> chess)
            => O(G(chess, "trait"), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        public static object SkillGrid(Dictionary<string, object> chess, Dictionary<string, object> def)
            => G(G(def, "skill"), "rangeGrid") ?? G(G(chess, "skill"), "rangeGrid");

        public static double MaxCharges(Dictionary<string, object> chess, Dictionary<string, object> def)
            => Num(G(G(def, "skill"), "maxCharges"), Num(G(G(chess, "skill"), "maxChargeTime"), 1));

        /// <summary>技能黑板 base_attack_time（秒）→ 该棋子基础攻击间隔的 batPct。</summary>
        public static double BatPct(object sec, Dictionary<string, object> chess)
        {
            double b = Num(G(G(chess, "stats"), "bat"), 1);
            if (b == 0) b = 1;
            double v = Num(sec, 0) / b;
            return v != 0 ? Math.Max(-0.9, v) : 0;
        }

        /// <summary>丢掉 0 / 非有限项（buff 列表里的 0 是噪音）。</summary>
        public static Dictionary<string, object> Mods(params object[] kv)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2)
            {
                string k = (string)kv[i];
                object v = kv[i + 1];
                if (v is double x && !double.IsNaN(x) && !double.IsInfinity(x) && x != 0) o[k] = x;
                else if (v is int n && n != 0) o[k] = (double)n;
            }
            return o;
        }

        // ---- 技能装载 ----------------------------------------------------------------------------------------------

        public static string SelectedId(Dictionary<string, object> chess, Dictionary<string, object> def)
            => (G(G(chess, "skill"), "skillId") as string) ?? (G(G(def, "skill"), "id") as string);

        /// <summary>即时技能；可充能 ⇒ 'charges'。</summary>
        public static string InstantKind(Dictionary<string, object> chess, Dictionary<string, object> def)
            => MaxCharges(chess, def) > 1 ? "charges" : "instant";

        /// <summary>`skills` 映射：每个 id 一个构建器（读时构建 ⇒ 这里全部立即构建）。</summary>
        public static Dictionary<string, object> Skills(params (string id, Func<SkillSpec> build)[] builders)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (id, build) in builders) o[id] = build();
            return o;
        }

        /// <summary>选中技能的技能范围覆盖（没有技能范围 ⇒ null）。</summary>
        public static TargetingSpec SkillRange(Dictionary<string, object> chess, Dictionary<string, object> def,
            Action<TargetingSpec> extra = null)
        {
            object g = SkillGrid(chess, def);
            if (g == null && extra == null) return null;
            var t = new TargetingSpec();
            if (g != null) t.rangeGrid = g;
            extra?.Invoke(t);
            return t;
        }

        // ---- 光环 / 周期 --------------------------------------------------------------------------------------------

        /// <summary>模组 PRI-Y：「攻击范围内存在元素爆发中的敌人时，技力自然恢复速度+X/秒」。</summary>
        public static void BurstSpUp(Battle battle, Unit unit, string key, double sp)
        {
            if (!(sp > 0)) return;
            WhileOn(battle, unit, AURA_IV, () =>
            {
                bool any = battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true })
                    .Any(e => e.s.flags.TryGetValue("burstLock", out var b) && b);
                if (any) battle.AddBuff(unit, M("key", key, "duration", AURA_DUR, "mods", M("spRecoveryFlat", sp)));
            });
        }

        /// <summary>模组 PRI-X：对元素爆发中的敌人伤害 ×damage_scale。</summary>
        public static void BurstDamageUp(Battle battle, Unit unit, double mul)
        {
            if (!(mul > 1)) return;
            battle.On("hit", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy" || c.dmg == null) return;
                if (c.dmg.type == "element") return;
                if (c.target.s.flags.TryGetValue("burstLock", out var b) && b) c.dmg.mul *= mul;
            }, 0, unit);
        }

        /// <summary>
        /// 模组 PHY-X / GUA-X「治疗生命值低于 50 % 的友方单位时治疗量提升」：atOrBelow 是 ≤（LE），否则严格小于（LT）。
        /// </summary>
        public static void LowHpHealUp(Battle battle, Unit unit, Dictionary<string, object> tb, bool atOrBelow = false)
        {
            double mul = Num(G(tb, "heal_scale")), thr = Num(G(tb, "hp_ratio"));
            if (!(mul > 1) || !(thr > 0)) return;
            battle.On("heal", (ctx, _) =>
            {
                var c = (HealCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen) || c.target == null) return;
                if (c.target.side != "ally") return;
                bool low = atOrBelow ? c.target.hpRatio <= thr + 1e-9 : c.target.hpRatio < thr;
                if (low) c.amount *= mul;
            }, 0, unit);
        }

        /// <summary>模组「攻击范围扩大」：选中模块的 range-only 天赋（talentIndex −1）给出的新范围。</summary>
        public static void ModuleRangeUp(Battle battle, Unit unit, Dictionary<string, object> chess)
        {
            if (chess == null || !Json.Truthy(G(chess, "isGolden"))) return;
            var trait = O(chess, "trait");
            string desc = trait != null ? Convert.ToString(G(trait, "moduleDesc") ?? "", System.Globalization.CultureInfo.InvariantCulture) : "";
            if (desc == null || !desc.Contains("攻击范围扩大")) return;
            var m = O(chess, "module");
            List<object> g = null;
            if (m != null && Json.Truthy(G(m, "active")) && G(m, "id") != null)
            {
                var mods = LA(chess, "modules");
                if (mods != null)
                    foreach (var x in mods)
                    {
                        if (!(x is Dictionary<string, object> rec) || !Equals(G(rec, "uniEquipId"), G(m, "id"))) continue;
                        var changes = LA(rec, "talentChanges");
                        if (changes != null)
                            foreach (var t in changes)
                            {
                                if (!(t is Dictionary<string, object> td)) continue;
                                if (Num(G(td, "talentIndex"), double.NaN) != -1) continue;
                                g = KitShared3.CopyGrid(G(td, "rangeGrid"));
                                if (g != null) break;
                            }
                        break;
                    }
            }
            if (g != null)
            {
                unit.rangeGrid = g;
                battle.RefreshRange(unit);
                return;
            }
            battle.AddBuff(unit, M("key", "t5:moduleRange", "mods", M("rangeExtend", 1.0), "persist", true, "allowDead", true));
        }

        /// <summary>永久（天赋）属性 buff：死亡 / 再部署后仍保留。</summary>
        public static void PermBuff(Battle battle, Unit unit, string key, Dictionary<string, object> m)
        {
            var mm = new Dictionary<string, object>(StringComparer.Ordinal);
            if (m != null)
                foreach (var kv in m)
                {
                    if (kv.Value is double x && !double.IsNaN(x) && !double.IsInfinity(x) && x != 0) mm[kv.Key] = x;
                    else if (kv.Value is int n && n != 0) mm[kv.Key] = (double)n;
                }
            if (mm.Count == 0) return;
            battle.AddBuff(unit, M("key", key, "mods", mm, "persist", true, "allowDead", true));
        }

        /// <summary>单位在场上时每 sec 秒跑一次。</summary>
        public static void WhileOn(Battle battle, Unit unit, double sec, Action fn)
            => battle.Every(sec, (b, __) => { if (On(unit)) fn(); }, unit);

        /// <summary>同 charId 的第一个活着且已部署的友方。</summary>
        public static Unit LeaderOf(Battle battle, Unit unit)
        {
            string cid = G(unit != null ? unit.def : null, "charId") as string;
            foreach (var a in battle.allyUnits)
                if (On(a) && Equals(G(a.def, "charId"), cid)) return a;
            return null;
        }

        /// <summary>元素伤害（引擎类型 elemental；走 elementalTakenMul，不走 trueTakenMul）。</summary>
        public static double ElementHit(Battle battle, Unit src, Unit tgt, double amount, string tag, string element = null)
        {
            if (tgt == null || !tgt.alive || !(amount > 0)) return 0;
            return battle.DealDamage(src, tgt, Damage.MakeDamageInfo(M(
                "amount", amount, "type", "elemental", "element", element, "canDodge", false,
                "tags", KitShared.Tags("element", tag))));
        }

        /// <summary>「同类效果取最高」的技力光环。</summary>
        public static void SpAura(Battle battle, Unit unit, double value, Func<Unit, bool> filter)
        {
            if (!(value > 0)) return;
            WhileOn(battle, unit, AURA_IV, () =>
            {
                foreach (var a in battle.AlliesFor(unit))
                {
                    if (!filter(a)) continue;
                    var cur = a.FindBuff("aura:spRecovery");
                    if (cur != null && cur.mods != null && cur.mods.TryGetValue("spRecoveryFlat", out var cv)
                        && cv > value + 1e-9) continue;
                    battle.AddBuff(a, M("key", "aura:spRecovery", "duration", AURA_DUR, "mods", M("spRecoveryFlat", value)));
                }
            });
        }

        /// <summary>单位周围 grid 内的敌人（ignoreStealth：无视隐匿 / 不可选中，破隐用）。</summary>
        public static List<Unit> EnemiesInGrid(Battle battle, Unit unit, object grid, int n = 0, bool ignoreStealth = false)
        {
            var keys = Targeting.AbsoluteRangeKeys(grid ?? unit.rangeGrid ?? KitShared.L(KitShared.L(0.0, 0.0)),
                unit.tileR, unit.tileC, unit.dir, 0);
            List<Unit> list;
            if (ignoreStealth)
            {
                var set = new HashSet<int>(keys);
                list = battle.enemies.Where(e => e.alive && !e.hidden && e.deployed
                    && !(e.s.flags.TryGetValue("untargetable", out var ut) && ut)
                    && Body.BodyInRange((IBodyUnit)e, set)).ToList();
            }
            else list = battle.EnemiesInKeys(keys, unit, new UnitProfile { canHitFly = true });
            Targeting.SortEnemyTargets(battle, unit, list, null);
            return n > 0 && list.Count > n ? list.GetRange(0, n) : list;
        }
    }
}
