// Stronghold.Sim / Match/MatchPreReconHost.cs
//
// 第 655 批：把预重构（`phases.js` 的 enterPreRecon / reconDeadline / maybeEndPreRecon / enterReconSummary /
// reconContinue / maybeFinishReconSummary / finishPreRecon / fillReconChoices / reconChoice，597 批已对拍）接到
// 一局上 —— `MatchSession : IMatchPreReconHost`：
//   * `reconChoices` / `reconSummary` / `reconContinues` / `_reconAdvanceTimer` 的状态面；
//   * 60 秒计时（单人 / 只有一个真人不计时）、全员交齐排总览、总览上等真人点继续；
//   * `applyReconSelfBans` 走 `MatchReconPools`（本批同时把 `m.reconPools` 建起来，供 `mainPool()` 的收窄读面）。
// 非重构对局 `reconPools` 是 null，`mainPool()` / 自主禁用 / 盟约倾向全部原样回退。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchPreReconHost, IMatchReconPoolsHost
    {
        /// <summary>`this._reconAdvanceTimer`。</summary>
        object _reconAdvanceTimer;

        // ---- IMatchPreReconHost --------------------------------------------------------------------------------------
        object IMatchPreReconHost.ReconAdvanceTimer
        {
            get => _reconAdvanceTimer;
            set => _reconAdvanceTimer = value;
        }
        HashSet<string> IMatchPreReconHost.ReconContinues => reconContinues;
        void IMatchPreReconHost.SetDeadline(double seconds, Action onExpire) => SetDeadline(seconds, onExpire, false);
        /// <summary>`this.applyReconSelfBans()`。</summary>
        public void ApplyReconSelfBans() => reconPools?.ApplyReconSelfBans();

        // ---- IMatchReconPoolsHost ------------------------------------------------------------------------------------
        IEnumerable<IMatchReconPlayer> IMatchReconPoolsHost.Order => order;
        List<string> IMatchReconPoolsHost.BannedChess => bannedChess;
        List<string> IMatchReconPoolsHost.SupportSupply => supportSupply;
        bool IMatchReconPoolsHost.HasInitDiyStock(IMatchReconPlayer ps) => ps is MatchPlayerState;
        void IMatchReconPoolsHost.InitDiyStock(IMatchReconPlayer ps, HashSet<string> off)
        {
            if (ps is MatchPlayerState p) p.InitDiyStock(off);
        }

        // ---- IMatchHost：重构收窄的三格（player/rules.js 的 mainPool 读它们） -------------------------------------------
        MatchPool.SharedPool IMatchHost.ReconPoolFor(MatchPlayerState ps) => reconPools?.ReconPoolFor(ps);
        HashSet<string> IMatchHost.ReconSelfBannedChess(MatchPlayerState ps) => reconPools?.ReconSelfBannedChess(ps);
        Dictionary<string, double> IMatchHost.ReconBondLeanWeights(MatchPlayerState ps)
            => reconPools?.ReconBondLeanWeights(ps);
    }
}
