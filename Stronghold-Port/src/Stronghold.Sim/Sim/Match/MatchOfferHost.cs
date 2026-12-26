// Stronghold.Sim / Match/MatchOfferHost.cs
//
// 第 641 批：把 `match/match/offers.js` 的 MatchOffers 接到真实对局上（宿主 + 玩家适配）。
// 开窗 / 投票 / 刷新 / 超时 / 续跑的判据全在 MatchOffers.cs（已对拍）；本文件只提供它读的那几格：
// `now` / `scaled` / `later` / `cancel` / `markPublic` / `itemPool` / 声明的窗口 / 存活棋手（含
// `data.item` / `data.chess` 与 `acquire*` / `addFunds` / `addLayers` / `dirty`）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchOffersHost
    {
        /// <summary>`m.offers` 声明里的 `data`（`ps.data`）。</summary>
        sealed class OfferData : IMatchOfferData
        {
            readonly IMatchGameData gd;
            public OfferData(IMatchGameData gd) { this.gd = gd; }
            public Dictionary<string, object> Item(string id) => gd?.Item(id);
            public Dictionary<string, object> Chess(string id) => gd?.Chess(id);
        }

        /// <summary>`ps` 在开窗里的面。</summary>
        sealed class OfferPlayer : IMatchOfferPlayer
        {
            readonly MatchPlayerState ps;
            readonly OfferData data;
            public OfferPlayer(MatchPlayerState ps)
            {
                this.ps = ps;
                data = new OfferData(ps.gd ?? ps.m?.GData);
            }
            public string PlayerId => ps.playerId;
            public int Seat => ps.seat;
            public bool Alive => ps.alive;
            public bool Left => ps.left;
            public bool BotControlled => ps.BotControlled;
            public IMatchOfferData Data => data;
            public Dictionary<string, object> Shop => ps.shop;
            public double PendingFunds { get => ps.pendingFunds; set => ps.pendingFunds = value; }
            public void AddFunds(double n, string reason) => ps.AddFunds(n);
            public void AddLayers(string bondId, double n, string reason) => ps.AddLayers(bondId, n, false, reason);
            public bool AcquireItem(string itemId, string source) => ps.AcquireItem(itemId, source) != null;
            public bool AcquireChess(string chessId, string source) => ps.AcquireChess(chessId, source) != null;
            public void Dirty() => ps.Dirty();
        }

        // ---- IMatchOffersHost -----------------------------------------------------------------------------------------
        bool IMatchOffersHost.Disposed => disposed;
        bool IMatchOffersHost.Ended => ended;
        double IMatchOffersHost.Now => sched.Now();
        double IMatchOffersHost.TimerScale => timerScale;
        double IMatchOffersHost.Seed => seed;
        object IMatchOffersHost.Later(double ms, Action fn) => Later(ms, fn);
        void IMatchOffersHost.Cancel(object handle) => Cancel(handle);
        void IMatchOffersHost.MarkPublic() => MatchMessaging.MarkPublic(msg);
        IItemPool IMatchOffersHost.ItemPool => itemPool;
        List<object> IMatchOffersHost.OfferPlugins => offers;
        IEnumerable<IMatchOfferPlayer> IMatchOffersHost.AlivePlayers()
            => order.Where(p => p.alive).Select(p => (IMatchOfferPlayer)new OfferPlayer(p)).ToList();

        // ---- 对局侧的入口（阶段流转 / intent 批次调用） --------------------------------------------------------------
        /// <summary>`openOfferWindow(at, round)`。</summary>
        public string OpenOfferWindow(string at, int round) => offersMgr.OpenOfferWindow(at, round);
        /// <summary>`requestOffer(ps, offerId, idx, identity)`。</summary>
        public Dictionary<string, object> RequestOffer(MatchPlayerState ps, string offerId, int? idx,
            Dictionary<string, object> identity = null)
            => ps == null ? MatchCommon.Fail("ELIMINATED") : offersMgr.RequestOffer(new OfferPlayer(ps), offerId, idx, identity);
        /// <summary>`requestOfferRefresh(ps, offerId, idx, identity)`。</summary>
        public Dictionary<string, object> RequestOfferRefresh(MatchPlayerState ps, string offerId, int? idx,
            Dictionary<string, object> identity = null)
            => ps == null ? MatchCommon.Fail("ELIMINATED")
                : offersMgr.RequestOfferRefresh(new OfferPlayer(ps), offerId, idx, identity);
        /// <summary>`offerBlocking()`：还有等着的窗口。</summary>
        public bool OfferBlocking() => offersMgr.OfferBlocking();
        /// <summary>`offerViews()`。</summary>
        public List<Dictionary<string, object>> OfferViewList() => offersMgr.OfferViews();
    }
}
