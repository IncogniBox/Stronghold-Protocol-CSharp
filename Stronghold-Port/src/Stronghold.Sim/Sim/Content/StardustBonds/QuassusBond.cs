// Stronghold.Sim / Content/StardustBonds/QuassusBond.cs
//
// 崩解（quassusShip）
//   2 人：攻击力 < 目标防御力时，物理伤害不低于正常伤害的 (5+0.5×L)%；
//         攻击力 >= 目标防御力时，使目标受到的物理伤害提升 (10+0.5×L)%，持续 3 秒。
//   3 人：对防御力 > 自身攻击力的目标造成伤害时，使其防御力 -5（至多 -0.05×L）；
//         对防御力 < 自身攻击力的目标造成伤害时，额外造成一次 (25 + 攻击力×0.01×L)% 的物理伤害。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class QuassusBond
    {
        const string FLOOR_TAG = "bond:quassus:floor";
        const string EXTRA_TAG = "bond:quassus:extra";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            double L = ContentSupport.BondLayers(b, pid, StardustBonds.QUASSUS);
            double value = Num(G(bb, "vuln_base")) + Num(G(bb, "vuln_per_stack")) * L;
            double duration = Num(G(bb, "vuln_duration"), 3);
            double floorPct = (Num(G(bb, "floor_base")) + Num(G(bb, "floor_per_stack")) * L);
            double shred = Num(G(bb, "def_shred"), 5);
            double shredCap = Num(G(bb, "def_shred_per_stack")) * L;
            double extraBase = Num(G(bb, "extra_base"));
            double extraPerAtk = Num(G(bb, "extra_atk_scale"));
            bool tier3 = ContentSupport.BondTier(b, pid, StardustBonds.QUASSUS) >= 2;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;

            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.dmg.cancel || hc.dmg.type != "phys" || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && (hc.dmg.tags.Contains(FLOOR_TAG) || hc.dmg.tags.Contains(EXTRA_TAG))) return;
                var u = hc.source;
                if (!set.Contains(u)) return;

                bool atkHigh = u.s.atk >= hc.target.s.def;
                if (!atkHigh)
                {
                    // 物理伤害下限：实际伤害在 damaged 里结算后再补差额（这里记下本次的“正常伤害”）。
                    hc.target.mem["quassus:normal:" + u.id] = hc.dmg.amount;
                    return;
                }

                if (value > 0)
                {
                    b.ApplyStatus(hc.target, "physFragile", new StatusOpts
                    {
                        duration = duration,
                        value = value,
                        source = u,
                    });
                }
                if (!tier3) return;
                if (shred > 0 && hc.target.s.def > 0)
                {
                    double cur = 0;
                    var bf = hc.target.FindBuff("defDown");
                    if (bf?.data != null && bf.data.TryGetValue("value", out var cv) && cv is double cd) cur = cd;
                    double add = Math.Min(shred / Math.Max(1, hc.target.s.def), Math.Max(0, shredCap - cur));
                    if (add > 0)
                        b.ApplyStatus(hc.target, "defDown", new StatusOpts
                        {
                            duration = 5,
                            value = cur + add,
                            source = u,
                        });
                }
                double scale = (extraBase + u.s.atk * extraPerAtk * L) / 100.0;
                if (scale > 0)
                    b.DealDamage(u, hc.target, b.MakeDamage(M(
                        "amount", u.s.atk * scale,
                        "type", "phys",
                        "canDodge", false,
                        "tags", KitShared.Tags(EXTRA_TAG))));
            });

            if (!(floorPct > 0)) return;
            // 伤害落地后若低于下限，补一段真实伤害（不改引擎的伤害公式）。
            b.On("damaged", (ctx, _) =>
            {
                var c = ctx as DamagedCtx;
                if (c?.source == null || c.target == null || c.dmg == null) return;
                if (c.type != "phys" || c.amount <= 0) return;
                if (c.dmg.tags != null && (c.dmg.tags.Contains(FLOOR_TAG) || c.dmg.tags.Contains(EXTRA_TAG))) return;
                var u = c.source;
                if (!set.Contains(u)) return;
                string mk = "quassus:normal:" + u.id;
                if (!c.target.mem.TryGetValue(mk, out var nv) || !(nv is double normal)) return;
                c.target.mem.Remove(mk);
                if (!(normal > 0)) return;
                double floor = normal * floorPct;
                if (c.amount >= floor - 1e-6) return;
                b.DealDamage(u, c.target, b.MakeDamage(M(
                    "amount", floor - c.amount,
                    "type", "true",
                    "canDodge", false,
                    "tags", KitShared.Tags(FLOOR_TAG))));
            });
        }
    }
}
