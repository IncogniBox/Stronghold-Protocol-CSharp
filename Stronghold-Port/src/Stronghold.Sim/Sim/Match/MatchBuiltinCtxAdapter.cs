// Stronghold.Sim / Match/MatchBuiltinCtxAdapter.cs
//
// 第 631 批：把 `MatchEffectCtx.Make` 产出的统一 ctx（键值表 + `Func<object[], object>`）适配成
// `IBuiltinMetaCtx`（builtinMeta.js 的处理器签名），让内置装备 / 法术处理器能经 `EffectDispatcher` 真正跑起来。
// 这一层只做「统一 ctx → 模块强类型 ctx」的转发，语义仍在 effectsMeta / builtinMeta 两侧。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`IBuiltinMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchBuiltinCtxAdapter : IBuiltinMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchBuiltinCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => ((Func<object[], object>)ctx[key])(args);

        object C(string key, params object[] args) => Call(_ctx, key, args);
        static Dictionary<string, object> D(object v) => v as Dictionary<string, object>;
        /// <summary>保留手牌 / 临时区的空槽（JS 的数组长度与 null 都算数）。</summary>
        static List<Dictionary<string, object>> Dicts(object v)
            => (v as List<object>)?.Select(x => x as Dictionary<string, object>).ToList()
                ?? new List<Dictionary<string, object>>();
        static bool Truthy(object v) => Json.Truthy(v);

        public IMatchGameData gd => _ctx["gd"] as IMatchGameData;
        public Rng rng => _ctx["rng"] as Rng;
        public Dictionary<string, object> data => D(_ctx["data"]);
        public Dictionary<string, object> source => D(_ctx["source"]);
        public string name => _ctx["name"] as string;
        public string playerId => _ctx["playerId"] as string;

        public void toast(object message, string kind) => C("toast", message, kind);
        public void addFunds(double n, string reason) => C("addFunds", n, reason);
        public void addPendingFunds(double n) => C("addPendingFunds", n);
        public void addLayers(string bond, double n, Dictionary<string, object> opts) => C("addLayers", bond, n, opts);
        public List<string> pieceBonds(double uid) => (C("pieceBonds", uid) as List<object>)?.OfType<string>().ToList() ?? new List<string>();
        public List<Dictionary<string, object>> shopSlots() => Dicts(C("shopSlots"));
        public void setShopSlot(int idx, Dictionary<string, object> slot) => C("setShopSlot", (double)idx, slot);
        public Dictionary<string, object> grantChess(string id, BuiltinGrantOpts opts = null)
            => D(C("grantChess", id, opts == null ? null : KitShared.M("requirePool", opts.requirePool)));
        public Dictionary<string, object> grantItem(string id) => D(C("grantItem", id));
        public void addEffect(Dictionary<string, object> eff) => C("addEffect", eff);
        public void addDeployCap(double n) => C("addDeployCap", n);
        public bool promote(double uid) => Truthy(C("promote", uid));
        public void destroyPiece(double uid) => C("destroyPiece", uid);
        public void equipDirect(double itemUid, double holderUid) => C("equipDirect", itemUid, holderUid);
        public string rollChess(BuiltinRollOpts opts)
            => C("rollChess", opts == null ? null : KitShared.M(
                "maxTier", opts.maxTier.HasValue ? (object)(double)opts.maxTier.Value : null,
                "tier", opts.tier.HasValue ? (object)(double)opts.tier.Value : null,
                "ignoreCounts", opts.ignoreCounts,
                "tierExemptChess", opts.tierExempt != null ? opts.tierExempt.Cast<object>().ToList() : null,
                "filter", opts.filter)) as string;
        public void offerChess(List<string> ids, Dictionary<string, object> opts)
            => C("offerChess", ids.Cast<object>().ToList(), opts);
        public List<Dictionary<string, object>> board() => Dicts(C("board"));
        public List<Dictionary<string, object>> hand() => Dicts(C("hand"));
        public List<Dictionary<string, object>> temp() => Dicts(C("temp"));
        public Dictionary<string, object> piece(double uid) => D(C("piece", uid));
        public Dictionary<string, object> chessRecord(string id) => D(C("chessRecord", id));
        public double shopLevel() => KitShared.Num(C("shopLevel"));
        public double incCounter(string k, double n = 1) => KitShared.Num(C("incCounter", k, n));
        public double setCounter(string k, double v) => KitShared.Num(C("setCounter", k, v));
        public double counter(string k) => KitShared.Num(C("counter", k));
        public void setDeployCapAtLeast(double n) => C("setDeployCapAtLeast", n);
        public List<IBuiltinMate> teammates()
            => Dicts(C("teammates")).Select(c => (IBuiltinMate)new MatchBuiltinMateAdapter(c)).ToList();
        public IBuiltinMate player(string pid)
            => D(C("player", pid)) is Dictionary<string, object> p ? new MatchBuiltinMateAdapter(p) : null;
        public void removeEffect(string id) => C("removeEffect", id);
        public bool upgradeItem(double uid) => Truthy(C("upgradeItem", uid));
        public void transform(double uid, string baseId) => C("transform", uid, baseId);
        public void addBounty(Dictionary<string, object> card) => C("addBounty", card);
        public void openSkillChangeDraft(string choiceId) => C("openSkillChangeDraft", choiceId);
    }

    /// <summary>`IBuiltinMate`（队友面）的键值表适配器。</summary>
    public sealed class MatchBuiltinMateAdapter : IBuiltinMate
    {
        readonly Dictionary<string, object> _ctx;
        public MatchBuiltinMateAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        object C(string key, params object[] args) => MatchBuiltinCtxAdapter.Call(_ctx, key, args);

        public string PlayerId => _ctx["playerId"] as string;
        public double BondCount(string bond) => KitShared.Num(C("bondCount", bond));
        public bool GrantChess(string chessId) => C("grantChess", chessId) != null;
        public void GiftTicker(string name, string chessId, string fromPlayerId) => C("giftTicker", name, chessId, fromPlayerId);
    }
}
