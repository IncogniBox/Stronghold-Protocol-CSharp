// Stronghold.Sim / Content/StardustBonds/DreamCastleBond.cs
//
// 梦城堡（dreamCastleShip，联合盟约）
//   2 人：成员可以主动攻击处于沉睡状态的目标（profile.hitSleep）；
//        成员攻击命中时（3 + 0.1×层数）% 概率使目标沉睡 3 秒。
//   3 人：在场 3 名不同【梦城堡】干员时，攻击命中触发上述概率的同时
//        额外造成目标生命上限 3% 的真实伤害（最多 100000）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    static class DreamCastleBond
    {
        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;

            // 1) 可以主动攻击沉睡目标
            foreach (var u in members)
                if (u.profile != null) u.profile.hitSleep = true;

            // 2) 攻击命中概率：沉睡（3 人时额外真实伤害）
            var set = new HashSet<Unit>(members);
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null) return;
                if (hc.dmg == null || !hc.dmg.isAttack) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains("dreamCastleShip")) return;
                if (!set.Contains(hc.source) || hc.target.side != "enemy" || !hc.target.alive) return;

                double L = ContentSupport.BondLayers(b, pid, StardustBonds.DREAM_CASTLE);
                double p = StardustBonds.Num(StardustBonds.G(bb, "sleep_prob_base"), 0.03)
                         + StardustBonds.Num(StardustBonds.G(bb, "sleep_prob_per_stack"), 0.001) * L;
                if (!(p > 0) || double.IsNaN(p) || double.IsInfinity(p)) return;
                if (p < 1 && !b.rng.Chance(Math.Min(1, p))) return;

                // 3 人：同一次概率触发额外造成真实伤害
                if (ThreeOnField(b, pid, bb))
                {
                    double ratio = StardustBonds.Num(StardustBonds.G(bb, "true_dmg_ratio"), 0.03);
                    double cap = StardustBonds.Num(StardustBonds.G(bb, "true_dmg_cap"), 100000);
                    double amount = Math.Min(cap, hc.target.s.maxHp * ratio);
                    if (amount > 0)
                        b.DealDamage(hc.source, hc.target, b.MakeDamage(KitShared.M(
                            "amount", amount, "type", "true", "isAttack", false, "isSkill", false, "canDodge", false,
                            "tags", KitShared.Tags("bond", "dreamCastleShip"))));
                }

                if (!hc.target.alive) return;
                double dur = StardustBonds.Num(StardustBonds.G(bb, "sleep_duration"), 3);
                if (dur > 0)
                    b.ApplyStatus(hc.target, "sleep", new StatusOpts { duration = dur, source = hc.source });
            });
        }

        /// <summary>在场是否达到「N 名不同【梦城堡】干员」。</summary>
        static bool ThreeOnField(Battle b, object pid, Dictionary<string, object> bb)
        {
            int min = Math.Max(1, (int)Math.Floor(StardustBonds.Num(StardustBonds.G(bb, "range_min_cnt"), 3)));
            if (!ContentSupport.BondActive(b, pid, StardustBonds.DREAM_CASTLE)) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.DREAM_CASTLE, true))
            {
                if (m == null || m.kind != "op" || !ContentSupport.OnField(m)) continue;
                string cid = Convert.ToString(StardustBonds.G(m.def, "charId") ?? m.defId ?? m.id.ToString(),
                    System.Globalization.CultureInfo.InvariantCulture);
                seen.Add(cid ?? "");
            }
            return seen.Count >= min;
        }
    }
}
