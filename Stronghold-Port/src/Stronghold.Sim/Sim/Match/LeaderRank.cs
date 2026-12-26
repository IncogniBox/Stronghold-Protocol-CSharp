// Stronghold.Sim / Match/LeaderRank.cs
//
// 逐行移植自上游 0.4 `server/match/leaderRank.js`：首领血池的逐干员份额（客户端上报 + 服务端重算的增量）。
// 展示用；不改血池、不改 bossBy。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class LeaderPoolRow
    {
        public string pid, chess;
        public double uid, tier, dmg, server;
        /// <summary>每个场地已计入的客户端份额（换报告时先减掉）。</summary>
        public Dictionary<string, double> client = new Dictionary<string, double>(StringComparer.Ordinal);
    }

    public static class LeaderRank
    {
        public const double DUST = 1e-6;

        public static string RowKey(string pid, double uid)
            => pid + "\0" + uid.ToString(System.Globalization.CultureInfo.InvariantCulture);

        static double NumOr0(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        /// <summary>`cleanLeaderOps(ops)`：协议行或空表。</summary>
        public static List<LeaderOpRow> CleanLeaderOps(object ops)
            => LeaderOps.Rows(ops) ?? new List<LeaderOpRow>();

        /// <summary>把协议行转成 `List<object>`（存到 field 上时保持与原版同形的 JSON）。</summary>
        public static List<object> ToObjects(IEnumerable<LeaderOpRow> rows)
            => rows == null ? null : rows.Select(r => (object)KitShared.M(
                "uid", r.uid, "pid", r.pid, "chess", r.chess, "tier", r.tier, "dmg", r.dmg)).ToList();

        public static List<LeaderOpRow> FromObjects(object list)
        {
            var outp = new List<LeaderOpRow>();
            if (list is List<object> arr)
                foreach (var raw in arr)
                    if (raw is Dictionary<string, object> d)
                        outp.Add(new LeaderOpRow
                        {
                            pid = KitShared.Get(d, "pid") as string,
                            uid = NumOr0(KitShared.Get(d, "uid")),
                            chess = KitShared.Get(d, "chess") as string,
                            tier = NumOr0(KitShared.Get(d, "tier")),
                            dmg = NumOr0(KitShared.Get(d, "dmg")),
                        });
            return outp;
        }

        /// <summary>
        /// `clientPartsForField(ops, players, capOf)`：一名玩家上报的逐干员行按该玩家的 bossBy 上限缩放；
        /// 总和超过上限时按比例分（最后一行吃掉舍入差）。
        /// </summary>
        public static List<LeaderPoolRow> ClientPartsForField(List<LeaderOpRow> ops, IEnumerable<string> players,
            Func<string, double> capOf)
        {
            var allowed = new HashSet<string>((players ?? Enumerable.Empty<string>()).Where(x => x != null), StringComparer.Ordinal);
            var best = new Dictionary<string, LeaderPoolRow>(StringComparer.Ordinal);
            foreach (var row in ops ?? new List<LeaderOpRow>())
            {
                if (row == null || !allowed.Contains(row.pid)) continue;
                string key = RowKey(row.pid, row.uid);
                if (!best.TryGetValue(key, out var prev) || row.dmg > prev.dmg)
                    best[key] = new LeaderPoolRow { pid = row.pid, uid = row.uid, chess = row.chess, tier = row.tier, dmg = row.dmg };
            }
            var byPid = new Dictionary<string, List<LeaderPoolRow>>(StringComparer.Ordinal);
            foreach (var row in best.Values)
            {
                if (!byPid.TryGetValue(row.pid, out var list)) { list = new List<LeaderPoolRow>(); byPid[row.pid] = list; }
                list.Add(row);
            }
            var outp = new List<LeaderPoolRow>();
            foreach (var kv in byPid)
            {
                var list = kv.Value;
                list.Sort((a, b) => a.uid.CompareTo(b.uid));
                double cap = Math.Max(0, capOf != null ? capOf(kv.Key) : 0);
                double sum = list.Sum(r => r.dmg);
                if (!(sum > DUST) || !(cap > DUST)) continue;
                if (sum <= cap)
                {
                    foreach (var r in list) if (r.dmg > DUST) outp.Add(r);
                    continue;
                }
                double used = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var r = list[i];
                    double d = i == list.Count - 1 ? Math.Max(0, cap - used) : (r.dmg / sum) * cap;
                    used += d;
                    if (d > DUST) outp.Add(new LeaderPoolRow { pid = r.pid, uid = r.uid, chess = r.chess, tier = r.tier, dmg = d });
                }
            }
            return outp;
        }

        /// <summary>`syncFieldLeaderOps(pool, f)`：替换这个场地的客户端份额，再叠服务端重算的增量。</summary>
        public static void SyncFieldLeaderOps(Dictionary<string, LeaderPoolRow> pool, Dictionary<string, object> f)
        {
            if (pool == null || f == null) return;
            string fieldId = KitShared.Get(f, "fieldId") as string;
            foreach (var row in pool.Values)
            {
                if (row.client.TryGetValue(fieldId ?? "", out var prev) && prev != 0)
                {
                    row.dmg -= prev;
                    row.client.Remove(fieldId ?? "");
                }
            }
            var report = FromObjects(KitShared.Get(f, "opsReport"));
            var players = (KitShared.Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
            var bossBy = KitShared.Get(f, "bossBy") as Dictionary<string, object>;
            var parts = ClientPartsForField(report, players, pid =>
                bossBy != null ? NumOr0(KitShared.Get(bossBy, pid)) : 0);
            foreach (var part in parts)
            {
                string key = RowKey(part.pid, part.uid);
                if (!pool.TryGetValue(key, out var row))
                {
                    row = new LeaderPoolRow { pid = part.pid, uid = part.uid, chess = part.chess, tier = part.tier };
                    pool[key] = row;
                }
                row.chess = part.chess;
                row.tier = part.tier;
                row.client[fieldId ?? ""] = part.dmg;
                row.dmg += part.dmg;
            }
            FoldServerLeaderHits(pool, f);
            foreach (var key in pool.Keys.ToList())
            {
                var row = pool[key];
                if (!(row.dmg > DUST) && !(row.server > DUST)) pool.Remove(key);
            }
        }

        /// <summary>`foldServerLeaderHits(pool, f)`：把服务端战斗记下的、超出游标的首领伤害并进来。</summary>
        public static void FoldServerLeaderHits(Dictionary<string, LeaderPoolRow> pool, Dictionary<string, object> f)
        {
            if (pool == null || f == null) return;
            if (Equals(KitShared.Get(f, "mode"), "client")) return;
            if (!(KitShared.Get(f, "battle") is Battle battle)) return;
            var hits = battle.LeaderHits();
            if (hits == null || hits.Count == 0) return;
            if (!ReferenceEquals(KitShared.Get(f, "_opsBattleRef"), battle))
            {
                f["_opsBattleRef"] = battle;
                f["_opsBattleSeen"] = new Dictionary<string, double>(StringComparer.Ordinal);
            }
            var seen = KitShared.Get(f, "_opsBattleSeen") as Dictionary<string, double>
                ?? new Dictionary<string, double>(StringComparer.Ordinal);
            f["_opsBattleSeen"] = seen;
            var allowed = new HashSet<string>(
                (KitShared.Get(f, "players") as List<object> ?? new List<object>()).OfType<string>(), StringComparer.Ordinal);
            foreach (var hit in hits)
            {
                if (hit == null || !allowed.Contains(hit.pid) || string.IsNullOrEmpty(hit.chess)) continue;
                double uid = hit.uid, dmg = hit.dmg;
                if (double.IsNaN(uid) || double.IsInfinity(uid) || uid != Math.Floor(uid)) continue;
                if (double.IsNaN(dmg) || double.IsInfinity(dmg) || !(dmg > 0)) continue;
                string key = RowKey(hit.pid, uid);
                double prev = seen.TryGetValue(key, out var pv) ? pv : 0;
                if (!(dmg > prev + DUST)) continue;
                double add = dmg - prev;
                seen[key] = dmg;
                if (!pool.TryGetValue(key, out var row))
                {
                    row = new LeaderPoolRow { pid = hit.pid, uid = uid, chess = hit.chess, tier = hit.tier };
                    pool[key] = row;
                }
                else
                {
                    row.chess = hit.chess;
                    if (hit.tier == Math.Floor(hit.tier)) row.tier = Math.Max(0, Math.Min(10, hit.tier));
                }
                row.server += add;
                row.dmg += add;
            }
        }

        /// <summary>`leaderTopRows(pool, seatOf)`：当前前 3（伤害降序、座位、uid；发布值四舍五入且至少 1）。</summary>
        public static List<Dictionary<string, object>> LeaderTopRows(Dictionary<string, LeaderPoolRow> pool,
            Func<string, double> seatOf)
        {
            var rows = new List<LeaderPoolRow>();
            if (pool != null) foreach (var row in pool.Values) if (row.dmg > DUST) rows.Add(row);
            rows.Sort((a, b) =>
            {
                if (a.dmg != b.dmg) return b.dmg.CompareTo(a.dmg);
                double sa = seatOf != null ? seatOf(a.pid) : 1e9, sb = seatOf != null ? seatOf(b.pid) : 1e9;
                if (sa != sb) return sa.CompareTo(sb);
                return a.uid.CompareTo(b.uid);
            });
            var top = rows.Count > 3 ? rows.Take(3) : rows;
            return top.Select(r => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pid"] = r.pid,
                ["uid"] = r.uid,
                ["chess"] = r.chess,
                ["tier"] = r.tier,
                ["dmg"] = Math.Max(1, Math.Floor(r.dmg + 0.5)),
            }).ToList();
        }
    }
}
