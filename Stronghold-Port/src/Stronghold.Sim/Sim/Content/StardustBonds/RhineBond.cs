// Stronghold.Sim / Content/StardustBonds/RhineBond.cs
//
// 莱茵生命（rhineShip，联合盟约）
//   2 人：【莱茵生命】干员及周围四格干员受到的伤害 -(10+0.1×层数)%（dmgTakenMul）。
//   3 人：在场 3 名不同【莱茵生命】干员时，成员造成伤害与治疗时记录该数值的 (5+0.1×层数)%，
//         每 25 秒对全场敌人造成一次等同于记录数值的真实伤害并重置记录数值。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class RhineBond
    {
        const string DR_KEY = "bond:rhine:dr";
        const string TAG = "bond:rhine";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.RHINE);

            // ---- 2 人：成员及周围四格干员减伤 ----
            void ApplyDr()
            {
                double dr = Num(G(bb, "dr_base"), 0.10) + Num(G(bb, "dr_per_stack"), 0.001) * L();
                if (double.IsNaN(dr) || double.IsInfinity(dr)) dr = 0;
                dr = Math.Max(0, Math.Min(1, dr));
                var covered = new HashSet<Unit>();
                foreach (var m in set)
                {
                    if (m == null || !ContentSupport.OnField(m)) continue;
                    covered.Add(m);
                    foreach (var a in ContentSupport.AlliesAround(b, m))
                        if (a != null && ContentSupport.IsOp(a)) covered.Add(a);
                }
                Dictionary<string, object> mods = dr > 0
                    ? ContentSupport.DirectMods(extra: M("dmgTakenMul", 1 - dr)) : null;
                foreach (var u in ContentSupport.PlayerOps(b, pid))
                {
                    if (mods != null && covered.Contains(u)) ContentSupport.PassiveBuff(b, u, DR_KEY, mods);
                    else b.RemoveBuff(u, DR_KEY);
                }
            }
            ApplyDr();
            BondsCore.OnLayers(b, pid, StardustBonds.RHINE, ApplyDr);
            b.On("battleStart", (_, __) => ApplyDr());
            b.Every(0.5, (_, __) => ApplyDr());

            // ---- 3 人：记录伤害/治疗的一部分，每 25 秒真实伤害爆发并清空 ----
            int rangeMin = Math.Max(1, (int)Math.Floor(Num(G(bb, "range_min_cnt"), 3)));
            double burstEvery = Num(G(bb, "burst_every"), 25);
            double recorded = 0;
            double Ratio() => Math.Max(0, Num(G(bb, "record_base"), 0.05) + Num(G(bb, "record_per_stack"), 0.001) * L());

            bool ThreeOnField()
            {
                if (!ContentSupport.BondActive(b, pid, StardustBonds.RHINE)) return false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.RHINE, true))
                {
                    if (m == null || m.kind != "op" || !ContentSupport.OnField(m)) continue;
                    seen.Add(Str(G(m.def, "charId") ?? m.defId ?? m.id.ToString()) ?? "");
                }
                return seen.Count >= rangeMin;
            }

            b.On("damaged", (ctx, _) =>
            {
                var d = ctx as DamagedCtx;
                if (d == null || d.source == null || d.target == null || d.dmg == null) return;
                var u = d.source;
                if (!set.Contains(u) || !ContentSupport.OnField(u)) return;
                if (d.target.side != "enemy" || !Damage.HasHp(d.target)) return;
                if (d.type == "element" || Damage.IsHpLoss(d.dmg) || !(d.amount > 0)) return;
                if (d.dmg.tags != null && d.dmg.tags.Contains(TAG)) return;
                if (!ThreeOnField()) return;
                recorded += d.amount * Ratio();
            });

            b.On("heal", (ctx, _) =>
            {
                var h = ctx as HealCtx;
                if (h == null || h.source == null || h.target == null) return;
                if (!set.Contains(h.source) || !ContentSupport.OnField(h.source)) return;
                if (!(h.amount > 0) || double.IsNaN(h.amount) || double.IsInfinity(h.amount)) return;
                if (!ThreeOnField()) return;
                recorded += h.amount * Ratio();
            });

            if (burstEvery > 0)
                b.Every(burstEvery, (_, __) =>
                {
                    if (!ThreeOnField()) return;
                    double amount = recorded;
                    recorded = 0;
                    if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
                    var src = set.FirstOrDefault(m => m != null && ContentSupport.OnField(m));
                    foreach (var e in b.enemies.ToList())
                    {
                        if (e == null || !e.alive || !e.deployed || e.hidden) continue;
                        b.DealDamage(src, e, b.MakeDamage(M(
                            "amount", amount, "type", "true", "canDodge", false,
                            "tags", KitShared.Tags(TAG))));
                    }
                });
        }
    }
}
