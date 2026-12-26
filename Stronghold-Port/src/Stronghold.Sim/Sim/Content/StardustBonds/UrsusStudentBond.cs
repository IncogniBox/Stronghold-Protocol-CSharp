// Stronghold.Sim / Content/StardustBonds/UrsusStudentBond.cs
//
// 乌萨斯学生自治团（ursusStudentShip，联合盟约）
//   2 人：【乌萨斯学生自治团】干员开启技能时，其余成员回复 (10 + 0.05×层数)% 的技力；
//        场上攻击力最高的成员技能开启期间攻击时额外造成一次 (15 + 0.2×层数)% 的物理伤害。
//   6 人：在场 6 名不同【乌萨斯学生自治团】干员时，每有一名成员在场使该额外伤害的次数 +1。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class UrsusStudentBond
    {
        const string TAG = "bond:ursusStudent";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        static string CharIdOf(Unit u)
            => Str(G(u?.def, "charId") ?? u?.defId ?? u?.id.ToString()) ?? "";

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;

            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.URSUS_STUDENT);

            // 1) 开启技能：为【乌萨斯学生自治团】叠加 4 层临时层数，其余成员回复 (10 + 0.05×层数)% 技力
            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit caster) || !set.Contains(caster)) return;
                double tempLayers = Num(G(bb, "temp_layers"), 4);
                if (tempLayers > 0 && caster.ownerId != null)
                    BondsRegulation.AddTempLayers(b, caster.ownerId, StardustBonds.URSUS_STUDENT, tempLayers);
                double pct = Num(G(bb, "sp_restore_base"), 0.1) + Num(G(bb, "sp_restore_per_stack"), 0.0005) * L();
                if (!(pct > 0) || double.IsNaN(pct) || double.IsInfinity(pct)) return;
                foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.URSUS_STUDENT, true))
                {
                    if (m == null || ReferenceEquals(m, caster)) continue;
                    var sk = m.skill;
                    if (sk == null || sk.noSkill || sk.kind == "passive") continue;
                    double cost = sk.spCost;
                    if (!(cost > 0) || double.IsNaN(cost) || double.IsInfinity(cost)) continue;
                    sk.GainSp(cost * pct, "bond:ursusStudent");
                }
            }, 0);

            // 1b) 6 名不同成员在场时：成员技能开启期间击倒敌人，额外叠加 2 层临时层数
            b.On("kill", (ctx, _) =>
            {
                if (!(G(ctx, "killer") is Unit killer) || !set.Contains(killer)) return;
                if (!(G(ctx, "victim") is Unit victim) || victim.side != "enemy") return;
                if (killer.kind != "op" || !ContentSupport.OnField(killer)) return;
                if (killer.skill == null || !killer.skill.active) return;
                var field = ContentSupport.BondMembers(b, pid, StardustBonds.URSUS_STUDENT, true);
                int distinct = field.Where(m => m != null && m.kind == "op")
                    .Select(CharIdOf).Where(x => x.Length > 0).Distinct(StringComparer.Ordinal).Count();
                int minDistinct = Math.Max(1, (int)Math.Floor(Num(G(bb, "min_distinct_cnt"), 6)));
                if (distinct < minDistinct) return;
                double n = Num(G(bb, "temp_layers_on_kill"), 2);
                if (!(n > 0) || double.IsNaN(n) || double.IsInfinity(n) || killer.ownerId == null) return;
                BondsRegulation.AddTempLayers(b, killer.ownerId, StardustBonds.URSUS_STUDENT, n);
            }, 0);

            // 2) 攻击力最高的成员技能开启期间攻击时，额外造成一次物理伤害（6 人时次数随在场人数增加）
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                if (!hc.dmg.isAttack) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG)) return;
                var src = hc.source;
                if (!set.Contains(src) || src.kind != "op" || !ContentSupport.OnField(src)) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (src.skill == null || !src.skill.active) return;

                var field = ContentSupport.BondMembers(b, pid, StardustBonds.URSUS_STUDENT, true)
                    .Where(m => m != null && m.kind == "op").ToList();
                Unit top = null;
                foreach (var m in field)
                    if (top == null || m.s.atk > top.s.atk) top = m;
                if (top == null || !ReferenceEquals(top, src)) return;

                double pct = Num(G(bb, "extra_phys_base"), 0.15) + Num(G(bb, "extra_phys_per_stack"), 0.002) * L();
                if (!(pct > 0) || double.IsNaN(pct) || double.IsInfinity(pct)) return;
                double amount = src.s.atk * pct;
                if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;

                int times = 1;
                int minDistinct = Math.Max(1, (int)Math.Floor(Num(G(bb, "min_distinct_cnt"), 6)));
                int distinct = field.Select(CharIdOf).Where(x => x.Length > 0).Distinct(StringComparer.Ordinal).Count();
                if (distinct >= minDistinct) times += field.Count;

                for (int i = 0; i < times && hc.target.alive; i++)
                    b.DealDamage(src, hc.target, b.MakeDamage(KitShared.M(
                        "amount", amount, "type", "phys", "isAttack", false, "isSkill", false, "canDodge", false,
                        "tags", KitShared.Tags("bond", "ursusStudent"))));
            }, 0);
        }
    }
}
