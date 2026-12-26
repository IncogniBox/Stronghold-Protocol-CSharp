// Stronghold.Sim / Content/StardustBonds/ColumbiaBond.cs
//
// 哥伦比亚（columbiaShip）
//   3 人：至少携带 1 件装备的成员伤害提升至 (125 + 0.8×层数)%。
//   6 人：额外获得源石辅助仪、其效果范围扩大——属于备战侧，留待下一批。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    static class ColumbiaBond
    {
        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            double L = ContentSupport.BondLayers(b, pid, StardustBonds.COLUMBIA);
            double mul = StardustBonds.Num(StardustBonds.G(bb, "dmg_base"), 1.25)
                       + StardustBonds.Num(StardustBonds.G(bb, "dmg_per_stack")) * L;
            if (!(mul > 0) || double.IsNaN(mul) || double.IsInfinity(mul)) return;
            var mods = StardustBonds.Mods("dmgDealtMul", mul);
            foreach (var u in members)
            {
                if (u == null || u.kind != "op") continue;
                if (u.items == null || u.items.Count == 0) continue; // 至少携带 1 件装备
                ContentSupport.PassiveBuff(b, u, StardustBonds.KEY_COLUMBIA, mods);
            }
        }
    }
}
