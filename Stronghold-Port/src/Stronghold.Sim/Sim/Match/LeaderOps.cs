// Stronghold.Sim / Match/LeaderOps.cs
//
// 逐行移植自上游 0.4 `shared/leaderOps.js`：首领血池的逐干员行（b.progress `ops`）。
// 协议安全：丢掉坏 id，按伤害再 uid 排序，最多 48 行；调用方自己保留更大的重复项。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class LeaderOpRow
    {
        public string pid, chess;
        public double uid, tier, dmg;
    }

    public static class LeaderOps
    {
        public const int MAX = 48;
        const double BIG = 1e13;

        static readonly Regex IdRe = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.Compiled);

        static bool OkId(object v) => v is string s && s.Length >= 1 && s.Length <= 64 && IdRe.IsMatch(s);

        static double Num(object v)
        {
            if (v is double d) return d;
            if (v is string s && double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var p)) return p;
            return double.NaN;
        }

        /// <summary>`leaderOpsRows(ops)`：清洗后的行；没有可留的行 ⇒ null。</summary>
        public static List<LeaderOpRow> Rows(object ops)
        {
            if (!(ops is List<object> list) || list.Count == 0) return null;
            var rows = new List<LeaderOpRow>();
            foreach (var raw in list)
            {
                if (!(raw is Dictionary<string, object> row)) continue;
                object uidRaw = KitShared.Get(row, "uid");
                double uid = uidRaw is double ud ? ud : double.NaN;
                if (double.IsNaN(uid) || double.IsInfinity(uid) || uid != Math.Floor(uid) || uid < 1 || uid > 2147483648.0) continue;
                double dmg = Num(KitShared.Get(row, "dmg"));
                if (double.IsNaN(dmg) || double.IsInfinity(dmg) || dmg < 0 || dmg > BIG) continue;
                if (!OkId(KitShared.Get(row, "pid")) || !OkId(KitShared.Get(row, "chess"))) continue;
                object tierRaw = KitShared.Get(row, "tier");
                double tier = tierRaw is double td && !double.IsNaN(td) && !double.IsInfinity(td) && td == Math.Floor(td)
                    ? Math.Max(0, Math.Min(10, td)) : 0;
                rows.Add(new LeaderOpRow
                {
                    uid = uid, pid = (string)KitShared.Get(row, "pid"), chess = (string)KitShared.Get(row, "chess"),
                    tier = tier, dmg = dmg,
                });
            }
            if (rows.Count == 0) return null;
            rows.Sort((a, b) => a.dmg != b.dmg ? b.dmg.CompareTo(a.dmg) : a.uid.CompareTo(b.uid));
            return rows.Count > MAX ? rows.Take(MAX).ToList() : rows;
        }

        /// <summary>`leaderOpsFromBattle(battle)`：把战斗里的逐干员首领伤害变成协议行。</summary>
        public static List<LeaderOpRow> FromBattle(Battle battle)
        {
            if (battle == null) return null;
            var hits = battle.LeaderHits();
            if (hits.Count == 0) return null;
            var rows = new List<LeaderOpRow>();
            foreach (var hit in hits)
                rows.Add(new LeaderOpRow { pid = hit.pid, uid = hit.uid, chess = hit.chess, tier = hit.tier, dmg = hit.dmg });
            // 与 leaderOpsRows 同一条清洗（战斗里的行本来合法，保持一个入口）
            var boxed = rows.Select(r => (object)KitShared.M(
                "uid", r.uid, "pid", r.pid, "chess", r.chess, "tier", r.tier, "dmg", r.dmg)).ToList();
            return Rows(boxed);
        }
    }
}
