// Stronghold.Sim / Match/MatchResults.cs
//
// 逐行移植自原工程 server/match/results.js：结算（评语 / 奖杯 / 奖励 / MVP / m.result 行）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchResults
    {
        /// <summary>评语的统计口径（config.titles[].stat）。</summary>
        static double StatOf(string stat, MatchPlayerState ps)
        {
            var stats = ps.stats ?? new Dictionary<string, object>(StringComparer.Ordinal);
            switch (stat)
            {
                case "bossDamage": return KitShared.Num(KitShared.Get(stats, "bossDamage"));
                case "activatedLayers": return ps.ActivatedLayersNow();
                case "lpRemaining":
                    return ps.alive
                        ? Math.Max(0, ps.lpAtFinal ?? ps.lp)
                        : 0;
                case "lpLost": return Math.Max(0, MatchWaves.NumOrZero(KitShared.Get(stats, "lpLost")));
                case "merges": return KitShared.Num(KitShared.Get(stats, "merges"));
                case "itemsEquipped": return KitShared.Num(KitShared.Get(stats, "itemsEquipped"));
                case "fundsSpent": return KitShared.Num(KitShared.Get(stats, "gold"));
                default: return 0;
            }
        }

        static readonly HashSet<string> STAT_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "bossDamage", "activatedLayers", "lpRemaining", "lpLost", "merges", "itemsEquipped", "fundsSpent",
        };

        sealed class TitleCand
        {
            public MatchPlayerState ps;
            public Dictionary<string, object> t;
            public int ti;
            public double rank;
            public double rel;
        }

        /// <summary>
        /// 评语分配：每个 config.titles 条目一条（`max` / `min` 两种规则），按
        /// 该统计的名次 → 与最佳值的接近程度 → 条目顺序 → 座位 贪心分配（每人最多一条、每条最多用一次）。
        /// </summary>
        public static List<KeyValuePair<string, Dictionary<string, object>>> AssignTitles(
            IMatchGameData gd, List<MatchPlayerState> players, bool victory)
        {
            var titles = gd?.Titles
                ?? (KitShared.Get(gd?.Config, "titles") as List<object>);
            var cands = new List<TitleCand>();
            if (titles != null)
            {
                for (int ti = 0; ti < titles.Count; ti++)
                {
                    var t = titles[ti] as Dictionary<string, object>;
                    if (t == null || !(KitShared.Get(t, "stat") is string stat) || !STAT_KEYS.Contains(stat)) continue;
                    if (Json.Truthy(KitShared.Get(t, "onlyOnWin")) && !victory) continue;
                    if ((KitShared.Get(t, "rule") as string) == "min")
                    {
                        var vals = players.Where(ps => ps.alive)
                            .Select(ps => new { ps, v = Math.Max(0, MatchWaves.NumOrZero(StatOf(stat, ps))) })
                            .ToList();
                        if (vals.Count == 0) continue;
                        double best = vals.Min(x => x.v);
                        var sorted = vals.Select(x => x.v).OrderBy(v => v).ToList();
                        foreach (var it in vals)
                            cands.Add(new TitleCand
                            {
                                ps = it.ps, t = t, ti = ti,
                                rank = sorted.FindIndex(v => v == it.v), rel = (best + 1) / (it.v + 1),
                            });
                        continue;
                    }
                    var all = players.Select(ps => new { ps, v = MatchWaves.NumOrZero(StatOf(stat, ps)) }).ToList();
                    double bestMax = Math.Max(0, all.Count > 0 ? all.Max(x => x.v) : 0);
                    if (bestMax <= 0) continue;
                    var sortedDesc = all.Select(x => x.v).OrderByDescending(v => v).ToList();
                    foreach (var it in all)
                    {
                        if (it.v <= 0) continue;
                        cands.Add(new TitleCand
                        {
                            ps = it.ps, t = t, ti = ti,
                            rank = sortedDesc.FindIndex(v => v == it.v), rel = it.v / bestMax,
                        });
                    }
                }
            }
            cands = cands
                .OrderBy(c => c.rank)
                .ThenByDescending(c => c.rel)
                .ThenBy(c => c.ti)
                .ThenBy(c => c.ps.seat)
                .ToList();
            var outp = new List<KeyValuePair<string, Dictionary<string, object>>>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            var seenPlayers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in cands)
            {
                if (seenPlayers.Contains(c.ps.playerId)) continue;
                var id = KitShared.Get(c.t, "id") as string;
                if (id != null && used.Contains(id)) continue;
                seenPlayers.Add(c.ps.playerId);
                if (id != null) used.Add(id);
                outp.Add(new KeyValuePair<string, Dictionary<string, object>>(c.ps.playerId,
                    KitShared.M("id", KitShared.Get(c.t, "id"), "name", KitShared.Get(c.t, "name"),
                        "picId", KitShared.Get(c.t, "picId"), "text", KitShared.Get(c.t, "text"))));
            }
            return outp;
        }

        static double TrophiesFor(IMatchGameData gd, string difficulty, double roundsPassed, bool hiddenCleared)
        {
            var tr = KitShared.Get(gd?.Config, "trophies") as Dictionary<string, object>;
            if (tr == null || gd.IsSolo) return 0;
            double n = 0;
            if (KitShared.Get(tr, "byRoundsPassed") is List<object> rows)
            {
                foreach (var ro in rows)
                {
                    var row = ro as Dictionary<string, object>;
                    if (roundsPassed <= KitShared.Num(KitShared.Get(row, "maxRound")))
                    {
                        n = MatchWaves.NumOrZero(KitShared.Get(row, difficulty));
                        break;
                    }
                }
            }
            if (hiddenCleared)
            {
                var hc = KitShared.Get(tr, "hiddenCore") as Dictionary<string, object>;
                double v = KitShared.Num(KitShared.Get(hc, difficulty));
                if (!double.IsNaN(v) && !double.IsInfinity(v)) n = v;
            }
            return n;
        }

        static double RewardFor(IMatchGameData gd, string difficulty, double roundsPassed)
        {
            var rw = KitShared.Get(gd?.Config, "rewards") as Dictionary<string, object>;
            if (rw == null || !(KitShared.Get(rw, "baseByRoundsPassed") is List<object> rows)) return 0;
            var row = rows.OfType<Dictionary<string, object>>()
                .Where(r => KitShared.Num(KitShared.Get(r, "round")) <= roundsPassed)
                .LastOrDefault();
            if (row == null) return 0;
            double Factor(string table, string key)
            {
                var t = KitShared.Get(rw, table) as Dictionary<string, object>;
                double v = KitShared.Num(KitShared.Get(t, key));
                return v == 0 || double.IsNaN(v) ? 1 : v;
            }
            double df = Factor("difficultyFactor", difficulty);
            double mf = Factor("modeFactor", gd.IsSolo ? "SINGLE" : "MULTI");
            return Math.Floor(KitShared.Num(KitShared.Get(row, "count")) * df * mf + 0.5);
        }

        public sealed class MatchOutcome
        {
            public bool victory;
            public bool hiddenReached;
            public bool hiddenCleared;
            public string reason;
        }

        /// <summary>结算帧里由对局层提供的读数（`m.*`）。</summary>
        public sealed class MatchResultMeta
        {
            public int round;
            public int bossRound;
            public bool isSolo;
            public string modeId;
            public string difficulty;
            public string stageId;
            public string bossId;
            public string hiddenBossId;
            public double seed;
            public bool variant;
            public bool test;
            public double testActions;
            public bool testReplayable = true;
            public double? teamLp;
            public double durationMs;
        }

        /// <summary>`m.result` 结算帧。</summary>
        public static Dictionary<string, object> BuildResult(IMatchGameData gd, List<MatchPlayerState> players,
            MatchOutcome outcome, MatchResultMeta meta)
        {
            var sorted = (players ?? new List<MatchPlayerState>()).OrderBy(p => p.seat).ToList();
            // 0.4：接管 AI 座位的玩家不参与称号分配（含此前席位数据，不计个人统计）。
            var titles = AssignTitles(gd, sorted.Where(p => p.AiTakeoverRound == null).ToList(), outcome.victory)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            double teamRounds = outcome.victory
                ? meta.bossRound + (outcome.hiddenCleared ? 1 : 0)
                : Math.Max(0, Math.Min(meta.round, meta.bossRound) - 1);
            var rows = new List<object>();
            foreach (var ps in sorted)
            {
                double roundsPassed = !ps.alive && ps.eliminatedRound != null
                    ? Math.Max(0, ps.eliminatedRound.Value - 1)
                    : teamRounds;
                var lineup = new List<object>();
                foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                {
                    var piece = e.piece;
                    if (KitShared.Get(piece, "kind") as string != "chess") continue;
                    var row = KitShared.M(
                        "id", KitShared.Get(piece, "id"),
                        "golden", gd.IsGolden(KitShared.Get(piece, "id") as string),
                        "tier", (double)gd.TierOf(KitShared.Get(piece, "id") as string),
                        "row", (double)e.r, "col", (double)e.c,
                        "items", (KitShared.Get(piece, "items") as List<object> ?? new List<object>())
                            .Select(i => (object)KitShared.Get(i as Dictionary<string, object>, "id")).ToList());
                    var pick = ps.DiyPickOf(KitShared.Get(piece, "id") as string);
                    if (pick != null)
                        row["diy"] = KitShared.M("charId", KitShared.Get(pick, "charId"),
                            "skillIndex", KitShared.Get(pick, "skillIndex"),
                            "uniEquipId", KitShared.Get(pick, "uniEquipId"));
                    var si = ps.FieldsStandIn(gd.Chess(KitShared.Get(piece, "id") as string))
                        ? gd.StandIn(KitShared.Get(piece, "id") as string) : null;
                    if (si != null && Json.Truthy(KitShared.Get(si, "standInFor")))
                        row["standInFor"] = KitShared.Get(si, "standInFor");
                    lineup.Add(row);
                }
                bool cleared = outcome.victory && ps.alive;
                var stats = ps.stats ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var bonds = MatchBondsMeta.BondList(gd, ps.bonds)
                    .OfType<Dictionary<string, object>>()
                    .Where(b => Json.Truthy(KitShared.Get(b, "active")) || KitShared.Num(KitShared.Get(b, "layers")) > 0)
                    .Select(b => (object)b).ToList();
                var resultRow = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = ps.playerId,
                    ["seat"] = (double)ps.seat,
                    ["name"] = ps.name,
                    ["isBot"] = ps.isBot,
                    ["left"] = ps.left,
                    ["alive"] = ps.alive,
                    ["victory"] = cleared,
                    ["roundsPassed"] = roundsPassed,
                    ["creditedKills"] = ps.creditedKills,
                    ["eliminatedRound"] = ps.eliminatedRound != null ? (object)(double)ps.eliminatedRound.Value : null,
                    ["lp"] = Math.Max(0, ps.lp),
                    ["bandId"] = ps.bandId,
                    ["lineup"] = lineup,
                    ["bonds"] = bonds,
                    ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["dmgDealt"] = Math.Floor(KitShared.Num(KitShared.Get(stats, "dmgDealt")) + 0.5),
                        ["kills"] = KitShared.Num(KitShared.Get(stats, "kills")),
                        ["leaks"] = KitShared.Num(KitShared.Get(stats, "leaks")),
                        ["gold"] = KitShared.Num(KitShared.Get(stats, "gold")),
                        ["refreshes"] = KitShared.Num(KitShared.Get(stats, "refreshes")),
                        ["merges"] = KitShared.Num(KitShared.Get(stats, "merges")),
                        ["itemsEquipped"] = KitShared.Num(KitShared.Get(stats, "itemsEquipped")),
                        ["bossDamage"] = Math.Floor(KitShared.Num(KitShared.Get(stats, "bossDamage")) + 0.5),
                        ["activatedLayers"] = ps.ActivatedLayersNow(),
                        ["lpLost"] = KitShared.Num(KitShared.Get(stats, "lpLost")),
                        ["perfectRounds"] = KitShared.Num(KitShared.Get(stats, "perfectRounds")),
                    },
                    ["title"] = meta.test || ps.AiTakeoverRound is int ? null
                        : (titles.TryGetValue(ps.playerId, out var ti) ? ti : null),
                    ["trophies"] = meta.test || ps.AiTakeoverRound is int ? 0.0
                        : TrophiesFor(gd, meta.difficulty, roundsPassed, cleared && outcome.hiddenCleared),
                    ["reward"] = meta.test || ps.AiTakeoverRound is int ? 0.0
                        : RewardFor(gd, meta.difficulty, roundsPassed),
                };
                // 0.4：接管回合只在该玩家身上出现（其余玩家逐字节不变）。
                if (ps.AiTakeoverRound is int takeoverRound) resultRow["aiTakeoverRound"] = (double)takeoverRound;
                rows.Add(resultRow);
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "m.result",
                ["victory"] = outcome.victory,
                ["roundsPassed"] = teamRounds,
                ["hiddenReached"] = outcome.hiddenReached,
                ["hiddenCleared"] = outcome.hiddenCleared,
                ["reason"] = outcome.reason,
                ["teamLp"] = meta.teamLp != null ? Math.Max(0, Math.Floor(meta.teamLp.Value + 0.5)) : null,
                ["modeId"] = meta.modeId,
                ["difficulty"] = meta.difficulty,
                ["stageId"] = meta.stageId,
                ["bossId"] = meta.bossId,
                ["hiddenBossId"] = meta.hiddenBossId,
                ["seed"] = meta.seed,
                ["durationMs"] = Math.Max(0, meta.durationMs),
                ["players"] = rows,
            };
            if (meta.test)
            {
                outp["test"] = true;
                outp["testActions"] = (double)(long)meta.testActions;
                if (!meta.testReplayable) outp["testReplayable"] = false;
            }
            return outp;
        }
    }
}
