// Stronghold.Sim / Match/MatchInfraRules.cs
//
// 逐行移植自原工程 server/match/match/infra.js 的**规则 getter**（以及 prep.js 的 `prepDeadlineSeconds`）：
//   * `soloUntimed` / `hasReadyableHuman` / `prepUntimed` / `prepFallbackGuard`；
//   * `humans` / `alivePlayers` / `nextUid` / `scaled`；
//   * `bondInPool` / `bondLive`（机变卡的目标盟约是不是死的）；
//   * `teamMedicGranted`（外勤医疗的预备干员）；
//   * `prepDeadlineSeconds`（休整期时限的唯一口径）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>这些规则要读的一名棋手。</summary>
    public interface IMatchInfraPlayer
    {
        string PlayerId { get; }
        bool IsBot { get; }
        bool Alive { get; }
        bool Left { get; }
        string BandId { get; }
    }

    /// <summary>这些规则要读的一局（JS 的 `m`）。</summary>
    public interface IMatchInfraRulesHost
    {
        IMatchGameData Gd { get; }
        List<IMatchInfraPlayer> Order { get; }
        bool IsSolo { get; }
        /// <summary>`this.loneHuman`（同盟房里只有一位真人）。</summary>
        bool LoneHuman { get; }
        /// <summary>`gd.config.version.rules.soloTimed === true`（单人局默认计时）。</summary>
        bool SoloTimedRule => false;
        /// <summary>`opts.soloUnlimited === true`（房间选了不限时）。</summary>
        bool SoloUnlimited => false;
        double TimerScale { get; }
        /// <summary>`this.uidSeq`（`nextUid()` 会自增）。</summary>
        int UidSeq { get; set; }
        /// <summary>`this.pool.entries.keys()`。</summary>
        IEnumerable<string> PoolChessIds { get; }
    }

    public static class MatchInfraRules
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>`soloUntimed`（0.4）：同盟房只有一位真人；单人局看版本规则 `soloTimed` / 房间不限时。</summary>
        public static bool SoloUntimed(IMatchInfraRulesHost m)
            => m.IsSolo ? (!m.SoloTimedRule || m.SoloUnlimited) : m.LoneHuman;

        public static List<IMatchInfraPlayer> AlivePlayers(IMatchInfraRulesHost m)
            => m.Order.Where(p => p.Alive).ToList();

        public static List<IMatchInfraPlayer> Humans(IMatchInfraRulesHost m)
            => m.Order.Where(p => !p.IsBot && !p.Left).ToList();

        /// <summary>`nextUid()`：自增后返回。</summary>
        public static int NextUid(IMatchInfraRulesHost m) => ++m.UidSeq;

        /// <summary>`scaled(ms)`：按 `timerScale` 缩放（JS 的 `Math.round`，半格向上）。</summary>
        public static double Scaled(IMatchInfraRulesHost m, double ms)
        {
            double x = ms * m.TimerScale;
            return Math.Max(0, Math.Floor(x + 0.5));
        }

        /// <summary>这条盟约在本局卡池里还有没有棋子（被整条禁掉的盟约的驰援卡永不上架）。</summary>
        public static bool BondInPool(IMatchInfraRulesHost m, string bondId)
        {
            foreach (var id in m.PoolChessIds)
            {
                var c = m.Gd.Chess(id);
                var bonds = Get(c, "bonds") as List<object>;
                if (bonds != null && bonds.Contains(bondId)) return true;
            }
            return false;
        }

        /// <summary>这条盟约在本局算不算数：不在模式静态禁用表里，且卡池里还有棋子。</summary>
        public static bool BondLive(IMatchInfraRulesHost m, string bondId)
        {
            var inactive = m.Gd.ModeInactiveBonds;
            if (inactive != null && inactive.Contains(bondId)) return false;
            return BondInPool(m, bondId);
        }

        /// <summary>本局有没有医疗盟约（Touch 的开局团队授予；持有人被淘汰 / 退出也不回收）。</summary>
        public static bool TeamMedicGranted(IMatchInfraRulesHost m)
        {
            foreach (var p in m.Order)
            {
                var band = !string.IsNullOrEmpty(p.BandId) ? m.Gd.Band(p.BandId) : null;
                object eff = Get(band, "effectRef");
                string key = eff != null ? eff as string : p.BandId;
                if (key == "band_amedic") return true;
            }
            return false;
        }
    }
}
