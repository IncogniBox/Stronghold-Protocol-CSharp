// Stronghold.Sim / Content/StardustBonds/DeepSeaHunterBond.cs
//
// 深海猎人（deepseaShip，联合盟约）
//   2 人：【深海猎人】干员对敌人首次造成的伤害时使其成为“猎物”：
//        受到的伤害 +(10 + 0.1×层数)%，持续 (10 + 0.2×层数) 秒。
//   3 人：【深海猎人】干员的攻击范围若与其它【深海猎人】干员原本攻击范围重合，则将其视作自身攻击范围的延伸
//        （按原本攻击范围的重合关系取连通分量，分量内的范围并集即每名成员的延伸范围）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class DeepSeaHunterBond
    {
        public const string KEY_HUNT = "bond:deepsea:hunt";
        const string TAG = "bond:deepseaShip";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members);

            // ---- 2 人：首次伤害 → 猎物（受伤加深 + 持续） ----
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                if (!set.Contains(hc.source)) return;
                var t = hc.target;
                if (t.side != "enemy" || !t.alive) return;
                if (hc.dmg.cancel || hc.dmg.missed) return;
                if (hc.dmg.sourceless || hc.dmg.type == "element") return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG)) return;
                if (t.FindBuff(KEY_HUNT) != null) return;

                double L = ContentSupport.BondLayers(b, pid, StardustBonds.DEEP_SEA);
                double pct = Num(G(bb, "hunt_dmg_base"), 0.1) + Num(G(bb, "hunt_dmg_per_stack"), 0.001) * L;
                double dur = Num(G(bb, "hunt_dur_base"), 10) + Num(G(bb, "hunt_dur_per_stack"), 0.2) * L;
                if (!(dur > 0) || double.IsNaN(dur) || double.IsInfinity(dur)) return;
                if (double.IsNaN(pct) || double.IsInfinity(pct)) pct = 0;
                b.AddBuff(t, M(
                    "key", KEY_HUNT,
                    "duration", dur,
                    "refresh", "replace",
                    "mods", ContentSupport.DirectMods(extra: M("dmgTakenMul", Math.Max(0.0, 1 + pct))),
                    "tags", KitShared.Tags("bond", "deepseaShip"),
                    "visible", true,
                    "source", hc.source));
            });

            // ---- 3 人：原本攻击范围重合 → 视作自身攻击范围的延伸 ----
            b.On("battleStart", (_, __) => ApplyRanges(b, pid, bb, members), 0);
            b.On("deploy", (c, _) => { if (G(c, "unit") is Unit x && Equals(x.ownerId, pid)) ApplyRanges(b, pid, bb, members); });
            b.On("death", (c, _) => { if (G(c, "unit") is Unit x && Equals(x.ownerId, pid)) ApplyRanges(b, pid, bb, members); });
            b.On("retreat", (c, _) => { if (c is Unit x && Equals(x.ownerId, pid)) ApplyRanges(b, pid, bb, members); });
            b.Every(0.5, (_, __) => ApplyRanges(b, pid, bb, members));
            ApplyRanges(b, pid, bb, members);
        }

        static void ApplyRanges(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            bool on = BondsCore.Reached(b, pid, StardustBonds.DEEP_SEA, Num(G(bb, "range_min_cnt"), 3));
            var hunters = members
                .Where(m => m != null && m.kind == "op" && ContentSupport.OnField(m)
                    && m.baseRangeKeys != null && m.baseRangeKeys.Count > 0)
                .ToList();
            if (!on || hunters.Count < 2)
            {
                foreach (var m in members)
                    if (m != null && m.extraRangeKeys != null) b.SetExtraRange(m, null);
                return;
            }

            // 原本范围两两有交集就连边（并查集），取每个连通分量的并集
            int n = hunters.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int x, int y)
            {
                int rx = Find(x), ry = Find(y);
                if (rx != ry) parent[rx] = ry;
            }
            var baseSets = hunters.Select(h => new HashSet<int>(h.baseRangeKeys)).ToList();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    if (baseSets[i].Overlaps(baseSets[j])) Union(i, j);

            var groups = new Dictionary<int, HashSet<int>>();
            for (int i = 0; i < n; i++)
            {
                int root = Find(i);
                if (!groups.TryGetValue(root, out var g)) groups[root] = g = new HashSet<int>();
                foreach (var k in baseSets[i]) g.Add(k);
            }

            for (int i = 0; i < n; i++)
            {
                var h = hunters[i];
                var union = groups[Find(i)];
                var extra = new HashSet<int>();
                foreach (var k in union) if (!baseSets[i].Contains(k)) extra.Add(k);
                var current = h.extraRangeKeys != null ? new HashSet<int>(h.extraRangeKeys) : new HashSet<int>();
                bool same = extra.Count == current.Count && extra.SetEquals(current);
                if (same) continue;
                b.SetExtraRange(h, extra.Count > 0 ? extra : null);
                // 详情卡显示范围取自 liveRangeGrid：按当前朝向把延伸后的实际范围反算回相对网格。
                if (h.rangeKeys != null && h.rangeKeys.Count > 0)
                {
                    var seenGrid = new HashSet<string>();
                    var grid = new List<object>();
                    foreach (var k in h.rangeKeys)
                    {
                        int r = k / Constants.COLS, c = k % Constants.COLS;
                        var loc = Dir.ToLocal(r - h.tileR, c - h.tileC, h.dir);
                        if (!seenGrid.Add(loc.r + "," + loc.c)) continue;
                        grid.Add(new List<object> { (double)loc.r, (double)loc.c });
                    }
                    if (grid.Count > 0) h.liveRangeGrid = grid;
                }
            }
            // 不在场的成员清掉残留延伸
            foreach (var m in members)
                if (m != null && !hunters.Contains(m) && m.extraRangeKeys != null) b.SetExtraRange(m, null);
        }
    }
}
