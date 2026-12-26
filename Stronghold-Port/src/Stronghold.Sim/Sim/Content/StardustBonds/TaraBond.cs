// Stronghold.Sim / Content/StardustBonds/TaraBond.cs
//
// 塔拉（taraShip，联合盟约）
//   2 人：塔拉干员的攻击力 +（10 + 0.5×层数）%。
//   3 人：塔拉干员及周围 4 格干员的技力自然回复速度 +（0.1 + 0.02×层数）/秒。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    static class TaraBond
    {
        public const string ATK_KEY = "bond:tara";
        public const string SP_KEY = "bond:tara:sp";

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.TARA);

            void ApplyAtk()
            {
                double pct = StardustBonds.Num(StardustBonds.G(bb, "atk_base"), 0.1)
                           + StardustBonds.Num(StardustBonds.G(bb, "atk_per_stack"), 0.005) * L();
                if (!(pct > 0) || double.IsNaN(pct) || double.IsInfinity(pct)) return;
                var mods = ContentSupport.DirectMods(pct);
                foreach (var u in members) ContentSupport.PassiveBuff(b, u, ATK_KEY, mods);
            }
            ApplyAtk();
            BondsCore.OnLayers(b, pid, StardustBonds.TARA, ApplyAtk);

            if (!BondsCore.Reached(b, pid, StardustBonds.TARA, 3)) return;

            // 周围 4 格：上下左右相邻格（ContentSupport.N4），只算我方干员。
            void ApplySp()
            {
                double sp = StardustBonds.Num(StardustBonds.G(bb, "sp_base"), 0.1)
                          + StardustBonds.Num(StardustBonds.G(bb, "sp_per_stack"), 0.02) * L();
                if (!(sp > 0) || double.IsNaN(sp) || double.IsInfinity(sp)) return;
                var targets = new HashSet<Unit>();
                foreach (var m in members)
                {
                    if (!ContentSupport.OnField(m)) continue;
                    targets.Add(m);
                    foreach (var a in ContentSupport.AlliesAround(b, m))
                        if (ContentSupport.IsOp(a)) targets.Add(a);
                }
                var mods = KitShared.M("spRecoveryFlat", sp);
                foreach (var u in targets) ContentSupport.PassiveBuff(b, u, SP_KEY, mods);
            }
            ApplySp();
            BondsCore.OnLayers(b, pid, StardustBonds.TARA, ApplySp);
        }
    }
}
