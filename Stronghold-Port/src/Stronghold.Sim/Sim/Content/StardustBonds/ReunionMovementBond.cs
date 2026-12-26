// Stronghold.Sim / Content/StardustBonds/ReunionMovementBond.cs
//
// 整合运动（reunionShip，联合盟约）
//   2 人：在场干员每累计造成 10 次伤害，使自身已激活盟约的临时层数 +2。
//   3 人：在场干员击倒敌人时，使自身已激活盟约的临时层数转化 1 层为固定层数。
//   临时层数走 PlayerBattleStats.tempLayerGains（回合结算后进入下一休整期的 ps.tempLayers）；
//   固定层数走 Battle.AddLayers（写 pp.layerGains 并即时加到战斗内的盟约层数）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class ReunionMovementBond
    {
        const string TAG = "bond:reunion";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;

            int need = Math.Max(1, (int)Math.Floor(Num(G(bb, "dmg_hit_cnt"), 10)));
            double addTemp = Math.Floor(Num(G(bb, "temp_stack_add"), 2));
            double convertCnt = Math.Floor(Num(G(bb, "convert_stack_cnt"), 1));
            int rangeMin = Math.Max(1, (int)Math.Floor(Num(G(bb, "range_min_cnt"), 3)));
            var hitCounts = new Dictionary<Unit, int>();

            // ---- 2 人：累计造成 10 次伤害 → 自身已激活盟约临时层数 +2 ----
            b.On("damaged", (ctx, _) =>
            {
                var c = ctx as DamagedCtx;
                if (c == null || c.source == null || c.target == null || c.dmg == null) return;
                var u = c.source;
                if (u.kind != "op" || !Equals(u.ownerId, pid) || !ContentSupport.OnField(u)) return;
                if (c.target.side != "enemy" || !Damage.HasHp(c.target)) return;
                if (c.type == "element" || Damage.IsHpLoss(c.dmg) || !(c.amount > 0)) return;
                if (!ContentSupport.BondActive(b, pid, StardustBonds.REUNION)) return;

                int n = (hitCounts.TryGetValue(u, out var cur) ? cur : 0) + 1;
                if (n >= need)
                {
                    n = 0;
                    if (addTemp > 0)
                        foreach (var id in ContentSupport.UnitBonds(b, u))
                            if (ContentSupport.BondActive(b, pid, id)) AddTemp(b, pid, id, addTemp);
                }
                hitCounts[u] = n;
            });

            // ---- 3 人：在场 3 名不同【整合运动】干员时，击倒敌人 → 临时层数转化 1 层为固定层数 ----
            bool ThreeOnField()
            {
                if (!ContentSupport.BondActive(b, pid, StardustBonds.REUNION)) return false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.REUNION, true))
                {
                    if (m == null || m.kind != "op" || !ContentSupport.OnField(m)) continue;
                    string key = Convert.ToString(G(m.def, "charId") ?? m.defId ?? m.id.ToString(), System.Globalization.CultureInfo.InvariantCulture);
                    seen.Add(key ?? "");
                }
                return seen.Count >= rangeMin;
            }

            b.On("death", (ctx, _) =>
            {
                if (!Equals(G(ctx, "reason"), "killed")) return;
                if (!(G(ctx, "unit") is Unit dead) || dead.side != "enemy") return;
                var killer = G(ctx, "killer") as Unit;
                var who = killer != null && killer.kind == "token" ? killer.ownerUnit : killer;
                if (who == null || who.kind != "op" || !Equals(who.ownerId, pid) || !ContentSupport.OnField(who)) return;
                if (!ThreeOnField() || !(convertCnt > 0)) return;
                foreach (var id in ContentSupport.UnitBonds(b, who))
                {
                    if (!ContentSupport.BondActive(b, pid, id)) continue;
                    ConvertTempToFixed(b, pid, id, convertCnt);
                }
            });
        }

        static bool LayersEnabled(Battle b) => Json.Truthy(G(b?.flags, "layerGainsEnabled"));

        static void AddTemp(Battle b, object pid, string bondId, double n)
        {
            if (!(n > 0) || string.IsNullOrEmpty(bondId) || !LayersEnabled(b)) return;
            BondsRegulation.AddTempLayers(b, pid, bondId, n);
        }

        static void ConvertTempToFixed(Battle b, object pid, string bondId, double n)
        {
            if (!(n > 0) || string.IsNullOrEmpty(bondId) || !LayersEnabled(b)) return;
            var pp = b.PP(pid);
            if (pp?.tempLayerGains == null) return;
            if (!pp.tempLayerGains.TryGetValue(bondId, out var raw)) return;
            double have = Math.Floor(Num(raw));
            if (!(have >= 1)) return;
            double take = Math.Min(have, Math.Floor(n));
            double added = b.AddLayers(pid, bondId, take, "reunion");
            if (!(added > 0)) return;
            double left = Num(raw) - added;
            if (left > 0) pp.tempLayerGains[bondId] = left;
            else pp.tempLayerGains.Remove(bondId);
        }
    }
}
