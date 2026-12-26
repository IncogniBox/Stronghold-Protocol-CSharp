// Stronghold.Sim / Content/StardustBonds/BlacksteelBond.cs
//
// 黑钢国际（blacksteelShip，联合盟约）
//   2 人：【黑钢国际】干员防御力 +(12+0.3×层数)%，法术抗性 +(5+层数/30)。
//   3 人：在场 3 名不同【黑钢国际】干员时，成员开启技能使攻击范围内的敌人
//         受到 (20+0.15×层数)% 的脆弱与虚弱（持续时间：持续型技能取其剩余持续时间，
//         瞬发技能取 bb.skill_debuff_dur，默认 5 秒）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class BlacksteelBond
    {
        const string STAT_KEY = "bond:blacksteel:stat";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.BLACKSTEEL);

            // ---- 2 人：防御力% 与 法术抗性（固定值） ----
            void ApplyStats()
            {
                double layers = L();
                double defPct = Num(G(bb, "def_base"), 0.12) + Num(G(bb, "def_per_stack"), 0.003) * layers;
                double res = Num(G(bb, "res_base"), 5) + Num(G(bb, "res_per_stack"), 1.0 / 30.0) * layers;
                if (double.IsNaN(defPct) || double.IsInfinity(defPct)) defPct = 0;
                if (double.IsNaN(res) || double.IsInfinity(res)) res = 0;
                var mods = ContentSupport.DirectMods(Math.Max(0, defPct), extra: M("resFlat", Math.Max(0, res)));
                foreach (var u in set) ContentSupport.PassiveBuff(b, u, STAT_KEY, mods);
            }
            ApplyStats();
            BondsCore.OnLayers(b, pid, StardustBonds.BLACKSTEEL, ApplyStats);

            // ---- 3 人：开启技能 → 攻击范围内敌人脆弱 + 虚弱 ----
            int rangeMin = Math.Max(1, (int)Math.Floor(Num(G(bb, "range_min_cnt"), 3)));
            double defaultDur = Num(G(bb, "skill_debuff_dur"), 5);

            bool ThreeOnField()
            {
                if (!ContentSupport.BondActive(b, pid, StardustBonds.BLACKSTEEL)) return false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.BLACKSTEEL, true))
                {
                    if (m == null || m.kind != "op" || !ContentSupport.OnField(m)) continue;
                    seen.Add(Str(G(m.def, "charId") ?? m.defId ?? m.id.ToString()) ?? "");
                }
                return seen.Count >= rangeMin;
            }

            b.On("skillStart", (ctx, _) =>
            {
                if (!(G(ctx, "unit") is Unit u) || !set.Contains(u) || !ContentSupport.OnField(u)) return;
                if (!ThreeOnField()) return;
                double pct = Num(G(bb, "skill_vuln_base"), 0.2)
                    + Num(G(bb, "skill_vuln_per_stack"), 0.0015) * L();
                if (!(pct > 0) || double.IsNaN(pct) || double.IsInfinity(pct)) return;

                double dur = defaultDur;
                var skill = G(ctx, "skill") as SkillRuntime;
                if (skill != null && skill.isTimed && skill.timeLeft > 0
                    && !double.IsNaN(skill.timeLeft) && !double.IsInfinity(skill.timeLeft))
                    dur = skill.timeLeft;
                if (!(dur > 0) || double.IsNaN(dur) || double.IsInfinity(dur)) dur = 5;

                foreach (var e in b.enemies)
                {
                    if (e == null || !e.alive || !e.deployed || e.hidden) continue;
                    if (!ContentSupport.InRange(u, e)) continue;
                    b.ApplyStatus(e, "fragile", new StatusOpts { duration = dur, value = pct, source = u });
                    b.ApplyStatus(e, "weaken", new StatusOpts { duration = dur, value = pct, source = u });
                }
            }, 0);
        }
    }
}
