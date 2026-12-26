// Stronghold.Sim / Match/MatchViewEnemies.cs
//
// 逐行移植自原工程的：
//   * server/match/match/infra.js 的**分场助手**：`bossGroupOf` / `bossAreaOf` / `bossAreaRectOf` /
//     `bossAreaMidOf` / `normalSideOf`（`dualNormal` 就是 `Layouts.IsDualLayout`）；
//   * server/match/match/views.js 的 `nextEnemiesFor(ps)` —— m.private 的「下一波」预览
//     （普通回合按这一半场的路线 / 悬赏 / 开发者追加 / 重构试炼首领；首领回合按这块 boss 场地的路线）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`nextEnemiesFor` 要读的一位棋手（`ps`）。</summary>
    public interface IMatchViewSeatPlayer
    {
        string PlayerId { get; }
        int Seat { get; }
        bool Alive { get; }
        List<Dictionary<string, object>> Bounties { get; }
    }

    /// <summary>`bossWaves` 里的一组分场（`{ wave, players }`）。</summary>
    public sealed class MatchBossWaveGroup
    {
        public MatchWaves.WaveBuild Wave;
        public List<string> Players;
    }

    /// <summary>`bossGroupOf(ps)` 的返回：这一组的分场、成员与半场。</summary>
    public sealed class MatchBossGroupRef
    {
        public MatchWaves.WaveBuild Wave;
        public List<string> Players;
        public string Side;
    }

    /// <summary>`nextEnemiesFor` 要读的一局（JS 的 `m`）。</summary>
    public interface IMatchViewStageHost
    {
        IMatchGameData Gd { get; }
        string StageId { get; }
        bool IsSolo { get; }
        int Round { get; }
        /// <summary>首领回合的分场；不是首领回合时 null（JS 里 `this.bossWaves` 缺省）。</summary>
        List<MatchBossWaveGroup> BossWaves { get; }
        /// <summary>本回合的普通波次（`this.wave`）；没有时 null。</summary>
        MatchWaves.WaveBuild Wave { get; }
        /// <summary>开发者面板追加到预览的敌人（`this.devExtraEnemies`）。</summary>
        List<object> DevExtraEnemies { get; }
        /// <summary>存活棋手（`alivePlayers()`）：普通带的半场按座位两两分组。</summary>
        List<IMatchViewSeatPlayer> AlivePlayers { get; }
    }

    public static class MatchViewEnemies
    {
        /// <summary>
        /// 一位棋手在首领回合的分场与半场（组内第 2 位是 'R'，右半场镜像）；不在任何组 / 不是首领回合 ⇒ null。
        /// </summary>
        public static MatchBossGroupRef BossGroupOf(List<MatchBossWaveGroup> bossWaves, string playerId)
        {
            if (bossWaves == null) return null;
            var g = bossWaves.FirstOrDefault(x => x != null && x.Players != null && x.Players.Contains(playerId));
            if (g == null) return null;
            return new MatchBossGroupRef
            {
                Wave = g.Wave,
                Players = g.Players,
                Side = g.Players.IndexOf(playerId) == 1 ? "R" : "L",
            };
        }

        /// <summary>
        /// 这位棋手布阵的那块场地（0.4 infra.js deployFieldOf）：首领回合是它那半场，否则普通带。
        /// </summary>
        public static string DeployFieldOf(List<MatchBossWaveGroup> bossWaves, MatchPlayerState ps)
        {
            var g = BossGroupOf(bossWaves, ps?.playerId);
            return g == null ? "normal" : g.Side == "R" ? "bossR" : "bossL";
        }

        /// <summary>`nextEnemiesFor(ps)`：这位棋手「下一波」的出怪预览（等待区）。</summary>
        public static List<object> NextEnemiesFor(IMatchViewStageHost m, IMatchViewSeatPlayer ps)
        {
            if (!ps.Alive) return new List<object>();
            if (m.BossWaves != null)
            {
                var g = BossGroupOf(m.BossWaves, ps.PlayerId);
                if (g == null) return new List<object>();
                var bossSpawns = new List<object>();
                if (g.Wave != null) bossSpawns.AddRange(g.Wave.spawns);
                bossSpawns.AddRange(MatchWaves.BountySpawns(m.Gd, m.Round, g.Wave, ps.Bounties, ps.PlayerId,
                    m.IsSolo, g.Side));
                return MatchWaves.PreviewOf(bossSpawns);
            }
            if (m.Wave == null) return new List<object>();
            var bounty = MatchWaves.BountySpawns(m.Gd, m.Round, m.Wave, ps.Bounties, ps.PlayerId, m.IsSolo);
            var all = new List<object>();
            all.AddRange(m.Wave.spawns);
            all.AddRange(bounty);
            return MatchWaves.PreviewOf(all);
        }
    }
}
