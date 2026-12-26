// Stronghold.Sim / Match/MatchOffers.cs
//
// 逐行移植自原工程 server/match/match/offers.js —— 声明式插件交互窗口（PLUGINS §10b）：
// 开窗（按 offer 的窗口秒数 / 槽位 / 法定人数）、每位棋手的抽签选项、刷新、默认（超时 / bot）落袋、
// 关窗结算、被窗口挡住的续跑（`_offerResume`）与清理。
// 窗口生命周期放在这个类里（JS 里是 Match 的字段），对局面按最小接口 `IMatchOffersHost` 承接
// （定时器 / 时钟 / 玩家列表 / 装备库存 / markPublic）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_offerAvailable` 要读的两张表（JS 的 `ps.gd.item` / `ps.gd.chess`）。</summary>
    public interface IMatchOfferData
    {
        Dictionary<string, object> Item(string id);
        Dictionary<string, object> Chess(string id);
    }

    /// <summary>开窗时需要的一名棋手（JS 的 `ps`）。</summary>
    public interface IMatchOfferPlayer
    {
        string PlayerId { get; }
        int Seat { get; }
        bool Alive { get; }
        bool Left { get; }
        bool BotControlled { get; }
        IMatchOfferData Data { get; }
        Dictionary<string, object> Shop { get; }
        double PendingFunds { get; set; }
        void AddFunds(double n, string reason);
        void AddLayers(string bondId, double n, string reason);
        /// <summary>返回是否落入（JS 的 `acquireItem` 返回 falsy 即失败）。</summary>
        bool AcquireItem(string itemId, string source);
        bool AcquireChess(string chessId, string source);
        void Dirty();
    }

    /// <summary>开窗需要的一局（JS 的 `m`）。</summary>
    public interface IMatchOffersHost
    {
        bool Disposed { get; }
        bool Ended { get; }
        double Now { get; }
        double TimerScale { get; }
        double Seed { get; }
        /// <summary>`this.sched.setTimeout`（受 dispose 跟踪）。</summary>
        object Later(double ms, Action fn);
        void Cancel(object handle);
        void MarkPublic();
        /// <summary>`this.itemPool`。</summary>
        IItemPool ItemPool { get; }
        /// <summary>`this.offers`：本局内容集声明的窗口（已归一化）。</summary>
        List<object> OfferPlugins { get; }
        /// <summary>`this.alivePlayers()`：按座位（对局顺序）的存活棋手。</summary>
        IEnumerable<IMatchOfferPlayer> AlivePlayers();
    }

    /// <summary>一票（JS 的 `{ idx }` / `{ idx, timeout: true }`）。</summary>
    public sealed class MatchOfferPick
    {
        public int? Idx;
        public bool Timeout;
    }

    /// <summary>一扇打开中的窗口。</summary>
    public sealed class MatchOfferWindow
    {
        public string Id;
        public string PluginId;
        public Dictionary<string, object> Offer;
        public string At;
        public int Round;
        public int Seq;
        public int Slots;
        public string Quorum;
        public string OnTimeout;
        public Dictionary<string, object> Refresh;
        public double Deadline;
        public readonly Dictionary<string, List<Dictionary<string, object>>> Options = new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);
        public readonly Dictionary<string, MatchOfferPick> Picks = new Dictionary<string, MatchOfferPick>(StringComparer.Ordinal);
        public readonly Dictionary<string, int[]> RefreshUsed = new Dictionary<string, int[]>(StringComparer.Ordinal);
        public bool Closed;
    }

    public sealed class MatchOffers
    {
        /// <summary>关窗后的几种去向（JS 的 `OFFER_CLOSED`；本模块只用来描述状态）。</summary>
        public static readonly string[] OFFER_CLOSED = { "settled", "timeout", "none" };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;

        readonly IMatchOffersHost h;

        /// <summary>`this.offerWin`：当前还开着的窗口。</summary>
        public readonly List<MatchOfferWindow> OfferWin = new List<MatchOfferWindow>();
        /// <summary>`this._offerTimers`：窗口 → 截止定时器。</summary>
        public readonly Dictionary<MatchOfferWindow, object> Timers = new Dictionary<MatchOfferWindow, object>();
        /// <summary>`this._offerResume`：最后一个窗口关掉后要跑的东西。</summary>
        public Action OfferResume;
        /// <summary>`this._offerResumeTimer`。</summary>
        public object OfferResumeTimer;
        /// <summary>`this.offerSeq`。</summary>
        public int OfferSeq;

        public MatchOffers(IMatchOffersHost host) { h = host; }

        /// <summary>JS `Math.round`（`floor(x + 0.5)`）。</summary>
        static double JsRound(double x) => Math.Floor(x + 0.5);

        /// <summary>`this.scaled(ms)`。</summary>
        public double Scaled(double ms) => Math.Max(0, JsRound(ms * h.TimerScale));

        static string Num(double n) => GameLogicShared.JsNum(n);

        static List<Dictionary<string, object>> CardsOf(Dictionary<string, object> offer)
            => (Arr(Get(offer, "cards")) ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();

        static int IntOf(object v) => (int)Math.Floor(Json.Num(v, 0));

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>返回 'open' 时调用方必须装一个续跑；零秒窗口什么都不建。</summary>
        public string OpenOfferWindow(string at, int round)
        {
            var q = new Dictionary<string, object>(StringComparer.Ordinal) { ["at"] = at, ["round"] = (double)round };
            var declared = Offers.OffersAt(h.OfferPlugins ?? new List<object>(), q);
            var list = declared
                .Select(x => Obj(x))
                .Where(x =>
                {
                    var offer = Obj(Get(x, "offer"));
                    return Json.Num(Get(offer, "windowSec"), 0) > 0
                        && CardsOf(offer).Count >= IntOf(Get(offer, "slots"));
                })
                .ToList();
            var alive = (h.AlivePlayers() ?? Enumerable.Empty<IMatchOfferPlayer>()).Where(p => !p.Left).ToList();
            if (list.Count == 0 || alive.Count == 0) return "none";
            foreach (var entry in list)
            {
                var pluginId = Get(entry, "pluginId") as string;
                var offer = Obj(Get(entry, "offer"));
                var w = new MatchOfferWindow
                {
                    Id = Get(offer, "id") as string,
                    PluginId = pluginId,
                    Offer = offer,
                    At = at,
                    Round = round,
                    Seq = OfferSeq++,
                    Slots = IntOf(Get(offer, "slots")),
                    Quorum = Get(offer, "quorum") as string,
                    OnTimeout = Get(offer, "onTimeout") as string,
                    Refresh = Obj(Get(offer, "refresh")),
                };
                double windowMs = Json.Num(Get(offer, "windowSec"), 0) * 1000;
                w.Deadline = h.Now + Scaled(windowMs);
                foreach (var ps in alive)
                {
                    w.Options[ps.PlayerId] = OfferOptions(w, ps);
                    w.RefreshUsed[ps.PlayerId] = new int[w.Slots];
                }
                OfferWin.Add(w);
                Timers[w] = h.Later(Scaled(windowMs), () => OfferDeadline(w));
                foreach (var ps in alive)
                    if (ps.BotControlled) OfferDefault(ps, w);
                OfferSettleIfDone(w);
            }
            OfferProgress();
            h.MarkPublic();
            return OfferBlocking() ? "open" : "settled";
        }

        public Rng OfferRng(MatchOfferWindow w, IMatchOfferPlayer ps, string salt = "initial")
        {
            string s = "offer:" + w.PluginId + ":" + w.Id + ":" + w.At + ":" + Num(w.Round) + ":" + Num(w.Seq)
                + ":" + Num(ps.Seat) + ":" + salt;
            return Rng.Create(Rng.DeriveSeed(h.Seed, s));
        }

        List<Dictionary<string, object>> OfferOptions(MatchOfferWindow w, IMatchOfferPlayer ps)
        {
            var list = new List<Dictionary<string, object>>(CardsOf(w.Offer));
            OfferRng(w, ps).Shuffle(list);
            return list.Take(w.Slots).ToList();
        }

        List<IMatchOfferPlayer> OfferParticipants(MatchOfferWindow w)
            => (h.AlivePlayers() ?? Enumerable.Empty<IMatchOfferPlayer>())
                .Where(ps => !ps.Left && w.Options.ContainsKey(ps.PlayerId)).ToList();

        List<IMatchOfferPlayer> OfferWaiting(MatchOfferWindow w)
            => OfferParticipants(w).Where(ps => !w.Picks.ContainsKey(ps.PlayerId)).ToList();

        public bool OfferBlocking() => OfferWin.Any(w => !w.Closed && w.Quorum != "none");

        /// <summary>快照（重连与观战同样读它）：永不包含可执行效果。</summary>
        public List<Dictionary<string, object>> OfferViews()
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var w in OfferWin.Where(x => !x.Closed))
            {
                int perSlot = Json.Num(Get(w.Refresh, "perSlot"), 0) > 0 ? IntOf(Get(w.Refresh, "perSlot")) : 0;
                var seats = new List<object>();
                foreach (var ps in OfferParticipants(w))
                {
                    var used = w.RefreshUsed.TryGetValue(ps.PlayerId, out var arr) ? arr : new int[w.Slots];
                    var slots = new List<object>();
                    var opts = w.Options[ps.PlayerId];
                    for (int idx = 0; idx < opts.Count; idx++)
                    {
                        var c = opts[idx];
                        slots.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["idx"] = (double)idx,
                            ["id"] = Get(c, "id"),
                            ["name"] = Get(c, "name"),
                            ["desc"] = Get(c, "desc"),
                            ["icon"] = Get(c, "icon"),
                            ["available"] = OfferAvailable(ps, c),
                            ["remaining"] = (double)Math.Max(0, perSlot - (idx < used.Length ? used[idx] : 0)),
                        });
                    }
                    seats.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = ps.PlayerId,
                        ["picked"] = w.Picks.ContainsKey(ps.PlayerId),
                        ["slots"] = slots,
                    });
                }
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = w.Id,
                    ["pluginId"] = w.PluginId,
                    ["seq"] = (double)w.Seq,
                    ["at"] = w.At,
                    ["round"] = (double)w.Round,
                    ["deadline"] = w.Deadline,
                    ["windowSec"] = Get(w.Offer, "windowSec"),
                    ["quorum"] = w.Quorum,
                    ["waiting"] = (double)OfferWaiting(w).Count,
                    ["players"] = (double)OfferParticipants(w).Count,
                    ["seats"] = seats,
                });
            }
            return outp;
        }

        public Dictionary<string, object> RequestOffer(IMatchOfferPlayer ps, string offerId, int? idx,
            Dictionary<string, object> identity = null)
        {
            var w = OpenOffer(offerId, identity);
            var refusal = OfferCanPick(ps, w, idx, Get(identity, "cardId") as string);
            if (refusal != null) return refusal;
            if (!OfferApply(ps, w, idx.Value)) return MatchCommon.Fail("BAD_TARGET");
            w.Picks[ps.PlayerId] = new MatchOfferPick { Idx = idx };
            OfferSettleIfDone(w);
            OfferProgress();
            return MatchCommon.Ok();
        }

        Dictionary<string, object> OfferCanPick(IMatchOfferPlayer ps, MatchOfferWindow w, int? idx, string cardId)
        {
            if (w == null || h.Disposed || h.Ended || h.Now >= w.Deadline) return MatchCommon.Fail("WRONG_PHASE");
            if (ps == null || !ps.Alive || ps.Left || !w.Options.ContainsKey(ps.PlayerId)) return MatchCommon.Fail("ELIMINATED");
            if (!idx.HasValue || idx.Value < 0 || idx.Value >= w.Slots) return MatchCommon.Fail("BAD_TARGET");
            if (w.Picks.ContainsKey(ps.PlayerId)) return MatchCommon.Fail("ALREADY");
            if (cardId != null && Get(w.Options[ps.PlayerId][idx.Value], "id") as string != cardId)
                return MatchCommon.Fail("BAD_TARGET", "slot changed");
            return null;
        }

        public Dictionary<string, object> RequestOfferRefresh(IMatchOfferPlayer ps, string offerId, int? idx,
            Dictionary<string, object> identity = null)
        {
            var w = OpenOffer(offerId, identity);
            var refusal = OfferCanPick(ps, w, idx, Get(identity, "cardId") as string);
            if (refusal != null) return refusal;
            var used = w.RefreshUsed[ps.PlayerId];
            int perSlot = Json.Num(Get(w.Refresh, "perSlot"), 0) > 0 ? IntOf(Get(w.Refresh, "perSlot")) : 0;
            if (used[idx.Value] >= perSlot) return MatchCommon.Fail("RATE");
            var options = w.Options[ps.PlayerId];
            // [ASSUMED] 优先没见过的卡，否则允许同位换一张；同一张卡永远不收费。
            var pool = CardsOf(w.Offer).Where(c => !options.Any(o => Equals(Get(o, "id"), Get(c, "id")))).ToList();
            if (pool.Count == 0)
                pool = CardsOf(w.Offer).Where(c => !Equals(Get(c, "id"), Get(options[idx.Value], "id"))).ToList();
            if (pool.Count == 0) return MatchCommon.Fail("BAD_TARGET");
            used[idx.Value]++;
            options[idx.Value] = OfferRng(w, ps, "refresh:" + Num(idx.Value) + ":" + Num(used[idx.Value])).Pick(pool);
            h.MarkPublic();
            return MatchCommon.Ok();
        }

        public bool OfferAvailable(IMatchOfferPlayer ps, Dictionary<string, object> card)
        {
            var effect = Obj(Get(card, "effect"));
            var item = Get(effect, "item");
            if (Truthy(item))
            {
                string id = item as string;
                return ps.Data?.Item(id) != null && (h.ItemPool?.CanGain(id) ?? false);
            }
            var chess = Get(effect, "chess");
            if (Truthy(chess))
            {
                var rec = ps.Data?.Chess(chess as string);
                return rec != null && (!Truthy(Get(rec, "isDiy")) || Truthy(Get(rec, "diyFor")));
            }
            return true;
        }

        bool OfferApply(IMatchOfferPlayer ps, MatchOfferWindow w, int idx)
        {
            var card = w.Options[ps.PlayerId][idx];
            if (!OfferAvailable(ps, card)) return false;
            var effect = Obj(Get(card, "effect")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string reason = "offer:" + w.PluginId + ":" + w.Id;
            if (effect.ContainsKey("funds")) ps.AddFunds(Json.Num(Get(effect, "funds"), 0), reason);
            else if (effect.ContainsKey("pendingFunds")) ps.PendingFunds += Json.Num(Get(effect, "pendingFunds"), 0);
            else if (effect.ContainsKey("freeRefresh"))
                ps.Shop["freeRefreshes"] = Json.Num(Get(ps.Shop, "freeRefreshes"), 0) + Json.Num(Get(effect, "freeRefresh"), 0);
            else if (Truthy(Get(effect, "layers")))
            {
                var layers = Obj(Get(effect, "layers"));
                ps.AddLayers(Get(layers, "bond") as string, Json.Num(Get(layers, "count"), 0), reason);
            }
            else if (Truthy(Get(effect, "item")) && !ps.AcquireItem(Get(effect, "item") as string, reason)) return false;
            else if (Truthy(Get(effect, "chess")) && !ps.AcquireChess(Get(effect, "chess") as string, reason)) return false;
            ps.Dirty();
            return true;
        }

        void OfferDefault(IMatchOfferPlayer ps, MatchOfferWindow w)
        {
            if (w.Picks.ContainsKey(ps.PlayerId)) return;
            // [ASSUMED] 依次试当前槽位；都不能给就记一笔明确的「跳过」。
            int? idx = null;
            if (w.OnTimeout != "skip")
            {
                for (int i = 0; i < w.Slots; i++)
                {
                    if (OfferApply(ps, w, i)) { idx = i; break; }
                }
            }
            w.Picks[ps.PlayerId] = new MatchOfferPick { Idx = idx, Timeout = true };
        }

        void OfferSettleIfDone(MatchOfferWindow w)
        {
            if (w.Closed) return;
            int total = OfferParticipants(w).Count;
            var waiting = OfferWaiting(w);
            if (waiting.Count == 0 || (w.Quorum == "majority" && total - waiting.Count > total / 2.0))
                CloseOffer(w);
            h.MarkPublic();
        }

        void OfferDeadline(MatchOfferWindow w)
        {
            CloseOffer(w);
            OfferProgress();
        }

        void CloseOffer(MatchOfferWindow w)
        {
            if (w.Closed) return;
            foreach (var ps in OfferWaiting(w)) OfferDefault(ps, w);
            w.Closed = true;
            if (Timers.TryGetValue(w, out var handle)) h.Cancel(handle);
            Timers.Remove(w);
            h.MarkPublic();
        }

        /// <summary>托管与离席的座位不能让窗口卡住。</summary>
        public void OffersChanged()
        {
            foreach (var w in OfferWin.ToList())
            {
                foreach (var ps in OfferWaiting(w))
                    if (ps.BotControlled) OfferDefault(ps, w);
                OfferSettleIfDone(w);
            }
            OfferProgress();
        }

        void OfferProgress()
        {
            OfferWin.RemoveAll(w => w.Closed);
            if (OfferBlocking() || OfferResume == null) return;
            var resume = OfferResume;
            OfferResume = null;
            OfferResumeTimer = h.Later(0, () => { OfferResumeTimer = null; resume(); });
        }

        MatchOfferWindow OpenOffer(string offerId, Dictionary<string, object> identity)
        {
            var found = OfferWin.Where(w => !w.Closed && w.Id == offerId
                && (identity == null
                    || (Equals(w.PluginId, Get(identity, "pluginId")) && Json.Num(Get(identity, "seq"), 0) == w.Seq)))
                .ToList();
            return found.Count == 1 ? found[0] : null;
        }

        /// <summary>`for (const w of this.offerWin) this._closeOffer(w)`（新回合 / 测试指令关掉旧窗口）。</summary>
        public void CloseOfferWindows()
        {
            foreach (var w in OfferWin.ToList()) CloseOffer(w);
            OfferProgress();
        }

        public void OffersDispose()
        {
            h.Cancel(OfferResumeTimer);
            OfferResumeTimer = null;
            foreach (var timer in Timers.Values.ToList()) h.Cancel(timer);
            Timers.Clear();
            OfferWin.Clear();
            OfferResume = null;
        }

        public bool OffersDeclared(string at, int round)
        {
            var q = new Dictionary<string, object>(StringComparer.Ordinal) { ["at"] = at, ["round"] = (double)round };
            return (h.OfferPlugins ?? new List<object>())
                .OfType<Dictionary<string, object>>()
                .Any(o => Offers.OfferAt(o, q));
        }
    }
}
