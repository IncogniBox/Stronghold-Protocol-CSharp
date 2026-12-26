// Stronghold.Sim / Match/MatchDispatchHost.cs
//
// 第 642 批：把 `EffectDispatcher`（629）接到一局上：
//   · 注册表：`opts.registry` 或 `MatchDefaultRegistry.Create(data)`（内置 + 内容）；
//   · `IMatchEffectDispatcherHost`：Gd / Round / RoomCode / rngMeta / log.warn / reportError / hasHook / invoke /
//     makeCtx / pluginIdOf；`invoke` 按处理器委托的强类型 ctx 选适配器（builtin / band / item / garrison / choice /
//     support / victoria / bondAddon / DSL 特质）；
//   · `IMatchEffectCtxHost`：makeCtx 要读的一局（棋子 / 装备 / 发放 / 悬赏 / 点击表情 / 通告）；
//   · `IEmoteMatch`：botEmotes 的读面（礼物答谢等）；
//   · `dispatch` / `dispatchItem`（infra.js 的隔离包装；返回值的版本叫 `DispatchResult` / `DispatchItemResult`，
//     因为 `IMatchHost` 上的同名成员是 void）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchEffectDispatcherHost, IMatchEffectCtxHost, IEmoteMatch
    {
        /// <summary>`this.pool` 的抽签面。</summary>
        sealed class SessionDrawPool : IMatchChessDrawPool
        {
            readonly MatchPool.SharedPool p;
            public SessionDrawPool(MatchPool.SharedPool p) { this.p = p; }
            public bool Has(string baseId) => p.Has(baseId);
            public int Left(string baseId) => p.Left(baseId);
            public string Roll(Rng rng, MatchPool.SharedPool.RollOpts opts) => p.Roll(rng, opts);
        }

        public readonly MatchMetaRegistry registry;
        public readonly MatchEffectDispatcher dispatcher;
        readonly List<string> _metaInfos = new List<string>();
        SessionDrawPool _drawPool;

        /// <summary>`this._botEmotesSettledRound` / `this._botEmotesMerges`。</summary>
        public int? botEmotesSettledRound;
        public Dictionary<string, int> botEmotesMerges = new Dictionary<string, int>(StringComparer.Ordinal);

        // ---- IMatchEffectDispatcherHost ------------------------------------------------------------------------------
        public Rng RngMeta => rngMeta;
        public void LogWarn(string message) => Warn(message);
        public Dictionary<string, object> MakeCtx(MatchPlayerState ps, Dictionary<string, object> source, string hook,
            Dictionary<string, object> ev, MatchPreview.State preview)
            => MatchEffectCtx.Make(this, ps, source, hook, ev, preview);

        public bool HasHook(Dictionary<string, object> handler, string hook, Dictionary<string, object> source)
        {
            if (handler == null || hook == null) return false;
            if (handler.TryGetValue(hook, out var fn) && fn is Delegate) return true;
            return Equals(KitShared.Get(source, "kind"), "garrison")
                && handler.TryGetValue("run", out var run) && run is Delegate;
        }

        public string PluginIdOf(Dictionary<string, object> handler)
            => registry.OwnerOf(handler) ?? Extensions.ExtensionMetaOwner(handler);

        public void Invoke(Dictionary<string, object> handler, string hook, Dictionary<string, object> ctx,
            Dictionary<string, object> ev)
        {
            Delegate fn = null;
            if (handler.TryGetValue(hook, out var v) && v is Delegate dv) fn = dv;
            else if (handler.TryGetValue("run", out var v2) && v2 is Delegate dr) fn = dr;
            if (fn == null) return;
            switch (fn)
            {
                case Action<IBuiltinMetaCtx, Dictionary<string, object>> f:
                    f(new MatchBuiltinCtxAdapter(ctx), ev); break;
                case Action<IBandMetaCtx, Dictionary<string, object>> f:
                    f(new MatchBandCtxAdapter(ctx), ev); break;
                case Action<IItemMetaCtx, Dictionary<string, object>> f:
                    f(new MatchItemCtxAdapter(ctx), ev); break;
                case Action<IGarrisonMetaCtx, Dictionary<string, object>> f:
                    f(new MatchGarrisonCtxAdapter(ctx), ev); break;
                case Action<Choices.IChoiceMetaCtx, Dictionary<string, object>> f:
                    f(new MatchChoiceCtxAdapter(ctx), ev); break;
                case Action<ISupportMetaCtx, Dictionary<string, object>> f:
                    f(new MatchSupportCtxAdapter(ctx), ev); break;
                case Action<IVictoriaMetaCtx, Dictionary<string, object>> f:
                    f(new MatchVictoriaCtxAdapter(ctx), ev); break;
                case Action<IBondAddonMetaCtx, Dictionary<string, object>> f:
                    f(new MatchBondAddonCtxAdapter(ctx), ev); break;
                case Action<DslMetaCtx, Dictionary<string, object>> f:
                    f(DslCtxOf(ctx), ev); break;
                default:
                    Warn("[match " + roomCode + "] meta handler " + hook + ": unsupported delegate "
                        + fn.GetType().Name);
                    break;
            }
        }

        static object CallCtx(Dictionary<string, object> ctx, string key, params object[] args)
            => ((Func<object[], object>)ctx[key])(args);

        /// <summary>统一 ctx → `DslMetaCtx`（干员特质的 DSL 处理器）。</summary>
        static DslMetaCtx DslCtxOf(Dictionary<string, object> ctx) => new DslMetaCtx
        {
            round = KitShared.Num(KitShared.Get(ctx, "round")),
            rng = KitShared.Get(ctx, "rng") as Rng,
            bond = id => CallCtx(ctx, "bond", id) as Dictionary<string, object>,
            bonds = CallCtx(ctx, "bonds") as Dictionary<string, object>,
            bondActive = id => Json.Truthy(CallCtx(ctx, "bondActive", id)),
            addFunds = n => CallCtx(ctx, "addFunds", n),
            addLayers = (bond, n, opts) => CallCtx(ctx, "addLayers", bond, n, opts),
            grantItem = (id, opts) => CallCtx(ctx, "grantItem", id, opts),
        };

        // ---- IMatchEffectCtxHost -------------------------------------------------------------------------------------
        public void LogInfo(string message) { if (message != null && _metaInfos.Count < 200) _metaInfos.Add(message); }
        List<MatchPlayerState> IMatchEffectCtxHost.AlivePlayers() => AlivePlayerList();
        public void TickerText(object text) => MatchMessaging.TickerText(this, text);
        public string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights)
            => itemPool.Pick(rng, ids, weights);
        public IMatchChessDrawPool DrawPool => _drawPool ??= new SessionDrawPool(pool);
        public int TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType,
            Dictionary<string, object> opts)
            => dispatcher.TriggerGarrisons(ps, piece, eventType, opts);
        public string AddBounty(MatchPlayerState ps, Dictionary<string, object> card)
            => MatchSpDraft.AddBounty(this, ps, card);
        public Dictionary<string, object> OfferBountyChoice(MatchPlayerState ps,
            List<Dictionary<string, object>> cards, string sourceItemId)
            => MatchSpDraft.OfferBountyChoice(this, ps, cards, sourceItemId);
        public void TickerFor(string key, List<object> args, string toPlayerId)
            => MatchMessaging.TickerFor(this, key, args, null, toPlayerId);
        public IEmoteMatch EmoteMatch => this;

        // ---- IEmoteMatch ----------------------------------------------------------------------------------------------
        List<MatchPlayerState> IEmoteMatch.AlivePlayers() => AlivePlayerList();
        double IEmoteMatch.Now => sched.Now();
        void IEmoteMatch.Broadcast(Dictionary<string, object> payload) => MatchMessaging.Broadcast(this, payload);
        Dictionary<string, object> IEmoteMatch.LastResultOf(string playerId)
            => lastResults.TryGetValue(playerId, out var r) ? r as Dictionary<string, object> : null;
        int? IEmoteMatch.SettledRound { get => botEmotesSettledRound; set => botEmotesSettledRound = value; }
        Dictionary<string, int> IEmoteMatch.MergeCounts { get => botEmotesMerges; set => botEmotesMerges = value; }

        // ---- infra.js 的隔离包装 -------------------------------------------------------------------------------------
        /// <summary>`dispatch(ps, hook, ev, { quiet, skipKey })`（返回值版）。</summary>
        public Dictionary<string, object> DispatchResult(MatchPlayerState ps, string hook,
            Dictionary<string, object> ev = null, bool quiet = false, string skipKey = null)
        {
            if (hook == "onIncome" && ev != null && ps != null) audit?.OnIncome(ps, ev);
            try { return dispatcher.Dispatch(ps, hook, ev, quiet, skipKey); }
            catch (Exception e) { ReportError("dispatch " + hook, e); return ev; }
        }

        /// <summary>`dispatchItem(ps, item, holder, hook, ev)`（返回值版）。</summary>
        public Dictionary<string, object> DispatchItemResult(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
        {
            try { return dispatcher.DispatchItem(ps, item, holder, hook, ev); }
            catch (Exception e) { ReportError("dispatchItem " + hook, e); return ev; }
        }

        void IMatchHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => DispatchResult(ps, hook, ctx);
        void IMatchHost.DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
            => DispatchItemResult(ps, item, holder, hook, ev);

        /// <summary>
        /// `m.registry.has(key)`：`PlayerItems.equip` 用它判断「装备时销毁」的消耗型装备有没有处理器。
        /// 不实现就等于接口缺省值 false —— 那件装备永远装不上去，界面只提示「无效的目标」。
        /// </summary>
        public bool RegistryHas(string key) => registry.Has(key);
    }
}
