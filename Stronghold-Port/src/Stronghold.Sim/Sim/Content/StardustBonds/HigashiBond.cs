// Stronghold.Sim / Content/StardustBonds/HigashiBond.cs
//
// 东（higashiShip，核心盟约）
//   3 人：【东】干员在场时生命值 -1%/秒（当前生命值 ≤ 生命上限 50% 时停止）；
//          【东】干员每损失 25% 生命值使攻击速度 +(6+0.2×层数)、受到的伤害 -(6+0.06×层数)%。
//   6 人：【东】干员造成伤害时额外对目标造成一次自身已损失生命值 (25+0.1×层数)% 的真实伤害，
//          并对目标造成 25% 虚弱，持续 6 秒。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class HigashiBond
    {
        const string LOST_KEY = "bond:higashi:lost";
        const string TAG = "bond:higashi";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.HIGASHI);

            // ---- 3 人：每秒流失 1% 最大生命（到 50% 停止） ----
            double drainPct = Num(G(bb, "drain_pct"), 0.01);
            double drainFloor = Num(G(bb, "drain_floor"), 0.5);
            if (drainPct > 0)
                b.Every(1, (_, __) =>
                {
                    foreach (var u in set)
                    {
                        if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u)) continue;
                        double max = u.s.maxHp;
                        double floor = max * Math.Max(0, Math.Min(1, drainFloor));
                        if (u.hp <= floor + 1e-6) continue;
                        double loss = Math.Min(max * drainPct, u.hp - floor);
                        if (loss > 0)
                            b.LoseHp(u, loss, new LoseHpOpts
                            {
                                sourceless = true,
                                tags = new List<string> { TAG },
                            });
                    }
                });

            // ---- 3 人：每损失 25% 生命值 → 攻速 / 减伤 ----
            void RefreshStacks()
            {
                double layers = L();
                double step = Num(G(bb, "hp_step"), 0.25);
                if (!(step > 0)) step = 0.25;
                double aspdPer = Num(G(bb, "aspd_base"), 6) + Num(G(bb, "aspd_per_stack"), 0.2) * layers;
                double drPer = Num(G(bb, "dr_base"), 0.06) + Num(G(bb, "dr_per_stack"), 0.0006) * layers;
                foreach (var u in set)
                {
                    if (u == null || !u.alive || !u.deployed || !ContentSupport.OnField(u))
                    {
                        if (u != null) b.RemoveBuff(u, LOST_KEY);
                        continue;
                    }
                    double max = u.s.maxHp;
                    if (!(max > 0)) continue;
                    int stacks = (int)Math.Floor(((max - u.hp) / max) / step + 1e-9);
                    if (stacks <= 0)
                    {
                        b.RemoveBuff(u, LOST_KEY);
                        continue;
                    }
                    double dr = Math.Max(0, Math.Min(0.95, drPer * stacks));
                    var mods = M("aspd", Math.Max(0, aspdPer * stacks), "dmgTakenMul", 1 - dr);
                    ContentSupport.PassiveBuff(b, u, LOST_KEY, mods);
                }
            }
            RefreshStacks();
            b.Every(0.25, (_, __) => RefreshStacks());

            // ---- 6 人：造成伤害时追加已损失生命值比例的真实伤害 + 25% 虚弱 6 秒 ----
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                var u = hc.source;
                if (!set.Contains(u) || !ContentSupport.OnField(u)) return;
                var t = hc.target;
                if (t.side != "enemy" || !t.alive) return;
                if (hc.dmg.cancel || hc.dmg.missed || hc.dmg.sourceless) return;
                if (hc.dmg.type == "element") return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG)) return;
                if (!KitShared.IsMainHit(hc.dmg)) return;
                if (!BondsCore.Reached(b, pid, StardustBonds.HIGASHI, Num(G(bb, "power_bond_char_cnt"), 6))) return;

                double lost = Math.Max(0, u.s.maxHp - u.hp);
                double L2 = L();
                double pct = Num(G(bb, "extra_lost_hp_base"), 0.25) + Num(G(bb, "extra_lost_hp_per_stack"), 0.001) * L2;
                double amount = lost * Math.Max(0, pct);
                if (amount > 0)
                    b.DealDamage(u, t, b.MakeDamage(M(
                        "amount", amount, "type", "true", "canDodge", false,
                        "tags", KitShared.Tags(TAG))));
                if (!t.alive) return;
                double weak = Num(G(bb, "weaken"), 0.25);
                double dur = Num(G(bb, "weaken_dur"), 6);
                if (weak > 0 && dur > 0)
                    b.ApplyStatus(t, "weaken", new StatusOpts { duration = dur, value = weak, source = u });
            });
        }
    }
}
