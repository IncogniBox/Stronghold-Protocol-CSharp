// Stronghold.Sim / Match/MatchContentCtxAdapters.cs
//
// 第 632 批：把 `MatchEffectCtx.Make` 产出的统一 ctx（键值表 + `Func<object[], object>`）适配成
// 内容模块的强类型 ctx —— bands/meta.js（IBandMetaCtx）、items/meta.js（IItemMetaCtx）、
// garrisons/meta.js（IGarrisonMetaCtx）。这一层只做转发，语义仍在 content 侧；gd 视图走 `IMatchGameData`
// （或它的 `Raw`），因此对 MatchGameData / DiyGameDataView 都成立。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    static class MatchContentCtx
    {
        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => ((Func<object[], object>)ctx[key])(args);

        public static object Arg(object v)
            => v is List<object> l ? (l.Count > 0 ? l[0] : null) : v;

        public static Dictionary<string, object> D(object v) => v as Dictionary<string, object>;
        public static object Get(object o, string k)
            => o is Dictionary<string, object> d && k != null && d.TryGetValue(k, out var v) ? v : null;
        public static double Num(object v, double d = 0) => KitShared.Num(v, d);
        public static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>保留手牌 / 临时区的空槽（JS 的数组长度与 null 都算数）。</summary>
        public static List<Dictionary<string, object>> Dicts(object v)
            => (v as List<object>)?.Select(x => x as Dictionary<string, object>).ToList()
                ?? new List<Dictionary<string, object>>();

        public static List<string> Strs(object v)
            => (v as List<object>)?.OfType<string>().ToList() ?? new List<string>();

        public static List<object> Box<T>(IEnumerable<T> xs) => xs == null ? new List<object>() : xs.Cast<object>().ToList();
    }

    // =============================================================================================================
    // bands/meta.js

    /// <summary>统一 ctx 的 `gd` → `IBandMetaGameData`。</summary>
    public sealed class MatchBandGameDataAdapter : IBandMetaGameData
    {
        readonly object _gd;
        public MatchBandGameDataAdapter(object gd) { _gd = gd; }

        IMatchGameData Mg => _gd as IMatchGameData;
        Dictionary<string, object> Raw => Mg?.Raw as Dictionary<string, object>;

        public Dictionary<string, object> item(string id)
            => _gd is IBandMetaGameData b ? b.item(id) : Mg?.Item(id);
        public Dictionary<string, object> chess(string id)
            => _gd is IBandMetaGameData b ? b.chess(id) : Mg?.Chess(id);
        public Dictionary<string, object> enemy(string key)
            => _gd is IBandMetaGameData b ? b.enemy(key)
                : MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "enemies"), key));
        public Dictionary<string, object> bond(string id)
            => _gd is IBandMetaGameData b ? b.bond(id) : Mg?.Bond(id);
        public Dictionary<string, object> band(string id)
        {
            if (_gd is IBandMetaGameData b) return b.band(id);
            return MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "bands"), id));
        }
        public object tierOf(string id)
        {
            if (_gd is IBandMetaGameData b) return b.tierOf(id);
            return Mg != null ? (object)(double)Mg.TierOf(id) : null;
        }
        public string bandEffectId(string bandId)
            => MatchContentCtx.Get(band(bandId), "effectRef") as string ?? bandId;
    }

    /// <summary>`IBandMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchBandCtxAdapter : IBandMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchBandCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        IBandMetaGameData _gd;
        public IBandMetaGameData gd => _gd ??= new MatchBandGameDataAdapter(_ctx["gd"]);
        public Rng rng => _ctx["rng"] as Rng;
        public double round => MatchContentCtx.Num(_ctx["round"]);
        public object playerId => _ctx["playerId"];

        public string BandId() => C("bandId") as string;
        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
        public double Funds() => MatchContentCtx.Num(C("funds"));
        public double Counter(string key) => MatchContentCtx.Num(C("counter", key));
        public void SetCounter(string key, double value) => C("setCounter", key, value);
        public double IncCounter(string key, double n) => MatchContentCtx.Num(C("incCounter", key, n));
        public List<Dictionary<string, object>> ShopSlots() => MatchContentCtx.Dicts(C("shopSlots"));
        public void SetShopSlot(int index, object value) => C("setShopSlot", (double)index, value);
        public List<Dictionary<string, object>> Board() => MatchContentCtx.Dicts(C("board"));
        public Dictionary<string, object> Piece(double uid) => MatchContentCtx.D(C("piece", uid));
        public Dictionary<string, object> ChessRecord(string id) => MatchContentCtx.D(C("chessRecord", id));
        public List<string> PieceBonds(double uid) => MatchContentCtx.Strs(C("pieceBonds", uid, null));
        public Dictionary<string, object> RoundStats() => MatchContentCtx.D(C("roundStats"));
        public Dictionary<string, object> Bonds() => MatchContentCtx.D(C("bonds"));
        public void AddLayers(string bond, double n, bool requireActive, string reason)
            => C("addLayers", bond, n, KitShared.M("requireActive", requireActive, "reason", reason));
        public object GrantItem(string id, Dictionary<string, object> opts = null) => C("grantItem", id, opts);
        public object GrantChess(string id, Dictionary<string, object> opts = null) => C("grantChess", id, opts);
        public void OfferItems(List<string> ids, string source)
            => C("offerItems", MatchContentCtx.Box(ids), KitShared.M("source", source));
        public void SetPrice(double value) => C("setPrice", value);
        public void AddPendingFunds(double n) => C("addPendingFunds", n);
        public List<Dictionary<string, object>> GarrisonsOf(double uid) => MatchContentCtx.Dicts(C("garrisonsOf", uid));
        public int TriggerGarrisons(double uid, string eventType)
            => (int)MatchContentCtx.Num(C("triggerGarrisons", uid, eventType));
        public int TriggerGarrisons(double uid, string eventType, double? asUid)
            => (int)MatchContentCtx.Num(C("triggerGarrisons", uid, eventType,
                KitShared.M("asUid", asUid.HasValue ? (object)asUid.Value : null)));
        public List<IBandMetaCtx> Teammates()
            => MatchContentCtx.Dicts(C("teammates")).Select(c => (IBandMetaCtx)new MatchBandCtxAdapter(c)).ToList();
        public double Layers(string bond) => MatchContentCtx.Num(C("layers", bond));
        public double BondCount(string bond) => MatchContentCtx.Num(C("bondCount", bond));
        public string RollChess(string bond, double maxTier)
            => C("rollChess", KitShared.M("bond", bond, "maxTier", maxTier)) as string;
        public Dictionary<string, object> RollPool(string poolId, List<string> exclude = null)
            => MatchContentCtx.D(C("rollPool", poolId, KitShared.M("exclude", MatchContentCtx.Box(exclude))));
        public string RollItem(double maxTier)
            => C("rollItem", KitShared.M("maxTier", maxTier)) as string;
        public void SetDeviceActive(string alias, bool on) => C("setDeviceActive", alias, on);
    }

    // =============================================================================================================
    // items/meta.js

    /// <summary>统一 ctx 的 `gd` → `IItemMetaGameData`。</summary>
    public sealed class MatchItemGameDataAdapter : IItemMetaGameData
    {
        readonly object _gd;
        public MatchItemGameDataAdapter(object gd) { _gd = gd; }

        IMatchGameData Mg => _gd as IMatchGameData;
        Dictionary<string, object> Raw => Mg?.Raw as Dictionary<string, object>;

        public Dictionary<string, object> item(string id)
            => _gd is IItemMetaGameData i ? i.item(id) : Mg?.Item(id);
        public Dictionary<string, object> chess(string id)
            => _gd is IItemMetaGameData i ? i.chess(id) : Mg?.Chess(id);
        public Dictionary<string, object> enemy(string key)
            => _gd is IItemMetaGameData i ? i.enemy(key) : MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "enemies"), key));
        public Dictionary<string, object> bond(string id)
            => _gd is IItemMetaGameData i ? i.bond(id) : Mg?.Bond(id);
        public HashSet<string> inactiveEnemies
            => _gd is IItemMetaGameData i ? i.inactiveEnemies
                : _gd is MatchGameData mg ? mg.InactiveEnemies
                : new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>`IItemMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchItemCtxAdapter : IItemMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchItemCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        IItemMetaGameData _gd;
        public Dictionary<string, object> data => MatchContentCtx.D(_ctx["data"]);
        public IItemMetaGameData gd => _gd ??= new MatchItemGameDataAdapter(_ctx["gd"]);
        public Rng rng => _ctx["rng"] as Rng;
        public double round => MatchContentCtx.Num(_ctx["round"]);
        public double? seat => _ctx.TryGetValue("seat", out var s) && s is double d && !double.IsNaN(d) ? d : (double?)null;

        public bool BondActive(string bondId) => MatchContentCtx.Truthy(C("bondActive", bondId));
        /// <summary>`isCoreBond(id)`：数据里 `bonds[id].isCore`。</summary>
        public bool IsCoreBond(string bondId) => MatchContentCtx.Truthy(MatchContentCtx.Get(gd.bond(bondId), "isCore"));
        public string ItemKeyOf(string id)
        {
            string key = Convert.ToString(MatchContentCtx.Get(id != null ? gd.item(id) : null, "effectRef"),
                CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(key)) key = id ?? "";
            if (key.Length >= 2 && key[key.Length - 2] == '_' && (key[key.Length - 1] == 'a' || key[key.Length - 1] == 'b'))
                key = key.Substring(0, key.Length - 2);
            return key;
        }
        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
        public List<Dictionary<string, object>> ShopSlots() => MatchContentCtx.Dicts(C("shopSlots"));
        public void SetShopSlot(int index, object value) => C("setShopSlot", (double)index, value);
        public object GrantChess(string id, bool requirePool = true, string source = null)
            => C("grantChess", id, KitShared.M("requirePool", requirePool, "source", source));
        public object GrantItem(string itemId, string source = null)
            => C("grantItem", itemId, KitShared.M("source", source));
        public List<string> PieceBonds(double uid) => MatchContentCtx.Strs(C("pieceBonds", uid, null));
        public Dictionary<string, object> Piece(double uid) => MatchContentCtx.D(C("piece", uid));
        public Dictionary<string, object> ChessRecord(string id) => MatchContentCtx.D(C("chessRecord", id));
        public string RollChess(double maxTier, Func<string, bool> filter)
            => C("rollChess", KitShared.M("maxTier", maxTier, "filter", filter)) as string;
        public void OfferChess(List<string> ids, string source)
            => C("offerChess", MatchContentCtx.Box(ids), KitShared.M("source", source));
        public void Toast(object message, string kind = "info") => C("toast", message, kind);
        public Dictionary<string, object> OfferBountyChoice(List<Dictionary<string, object>> cards, string itemId)
            => MatchContentCtx.D(C("offerBountyChoice", MatchContentCtx.Box(cards), itemId));
        public bool AddBounty(Dictionary<string, object> card) => MatchContentCtx.Truthy(C("addBounty", card));
        public List<ItemTeammate> Teammates()
            => MatchContentCtx.Dicts(C("teammates")).Select(c =>
            {
                var mate = new ItemTeammate
                {
                    seat = c.TryGetValue("seat", out var sv) && sv is double sd && !double.IsNaN(sd) ? sd : (double?)null,
                };
                mate.grantItem = (id, source) => MatchContentCtx.Call(c, "grantItem", id, KitShared.M("source", source));
                return mate;
            }).ToList();
        public Dictionary<string, object> SourcePiece()
            => MatchContentCtx.D(MatchContentCtx.Get(_ctx["source"], "piece"));
        public Dictionary<string, object> SourceHolder()
            => MatchContentCtx.D(MatchContentCtx.Get(_ctx["source"], "holder"));
        public double Counter(string key) => MatchContentCtx.Num(C("counter", key));
        public void IncCounter(string key) => C("incCounter", key, 1.0);
        public void AddFunds(double n, string reason) => C("addFunds", n, reason);
    }

    // =============================================================================================================
    // choices.js 备战侧（Choices.IChoiceMetaCtx）

    /// <summary>`Choices.IChoiceMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchChoiceCtxAdapter : Choices.IChoiceMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchChoiceCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        Dictionary<string, object> Raw => (_ctx["gd"] as IMatchGameData)?.Raw as Dictionary<string, object>;

        public Dictionary<string, object> data => MatchContentCtx.D(_ctx["data"]);
        public Dictionary<string, object> source => MatchContentCtx.D(_ctx["source"]);
        public double round => MatchContentCtx.Num(_ctx["round"]);

        public Dictionary<string, object> Enemy(string key)
            => MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "enemies"), key));
        public Dictionary<string, object> Item(string id) => (_ctx["gd"] as IMatchGameData)?.Item(id);
        public Dictionary<string, object> Effect(string id)
            => MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "effects"), id));
        public List<object> Hand() => C("hand") as List<object> ?? new List<object>();
        public List<object> Temp() => C("temp") as List<object> ?? new List<object>();
        public void AddBounty(Dictionary<string, object> spec) => C("addBounty", spec);
        public void GrantItem(string id, string source) => C("grantItem", id, KitShared.M("source", source));
        public object GrantChess(string id, string source) => C("grantChess", id, KitShared.M("source", source));
        public string RollChess(string bond, double? maxTier = null)
            => C("rollChess", KitShared.M("bond", bond, "maxTier", maxTier.HasValue ? (object)maxTier.Value : null)) as string;
        public Dictionary<string, object> RollPool(string poolId) => MatchContentCtx.D(C("rollPool", poolId));
        public string RollItem(double tier) => C("rollItem", KitShared.M("tier", tier)) as string;
        public double IncCounter(string key, double n) => MatchContentCtx.Num(C("incCounter", key, n));
        public void AddLayers(string bond, double n, bool requireActive, string reason)
            => C("addLayers", bond, n, KitShared.M("requireActive", requireActive, "reason", reason));
        public void AddFunds(double n, string reason) => C("addFunds", n, reason);
        public void GrantFreeRefresh(double n) => C("grantFreeRefresh", n);
        public void AddEffect(Dictionary<string, object> effect) => C("addEffect", effect);
        public void SetDeviceActive(string alias, bool on) => C("setDeviceActive", alias, on);
        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
    }

    // =============================================================================================================
    // support/meta.js

    /// <summary>统一 ctx 的 `gd` → `IContentGameData`。</summary>
    public sealed class MatchSupportGdAdapter : IContentGameData
    {
        readonly object _gd;
        public MatchSupportGdAdapter(object gd) { _gd = gd; }
        IMatchGameData Mg => _gd as IMatchGameData;

        public Dictionary<string, object> Bond(string id)
            => _gd is IContentGameData g ? g.Bond(id) : Mg?.Bond(id);
        public Dictionary<string, object> Item(string id)
            => _gd is IContentGameData g ? g.Item(id) : Mg?.Item(id);
        public object TierOf(string id)
            => _gd is IContentGameData g ? g.TierOf(id) : Mg != null ? (object)(double)Mg.TierOf(id) : null;
    }

    /// <summary>`ISupportMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchSupportCtxAdapter : ISupportMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchSupportCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        IContentGameData _gd;
        public double round => MatchContentCtx.Num(_ctx["round"]);
        public List<object> Hand() => C("hand") as List<object> ?? new List<object>();
        public Dictionary<string, object> RoundStats() => MatchContentCtx.D(C("roundStats"));
        public List<Dictionary<string, object>> Teammates()
            => MatchContentCtx.Dicts(C("teammates")).Select(t => KitShared.M(
                "playerId", MatchContentCtx.Get(t, "playerId"),
                "bandId", t.ContainsKey("bandId") ? Call(t, "bandId") : null)).ToList();
        public string BandId() => C("bandId") as string;
        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
        public double Funds() => MatchContentCtx.Num(C("funds"));
        public bool TeamMedicGranted() => MatchContentCtx.Truthy(C("teamMedicGranted"));
        public List<Dictionary<string, object>> Board() => MatchContentCtx.Dicts(C("board"));
        public Dictionary<string, object> Piece(double uid) => MatchContentCtx.D(C("piece", uid));
        public Dictionary<string, object> ChessRecord(string id) => MatchContentCtx.D(C("chessRecord", id));
        public List<string> PieceBonds(double uid, Dictionary<string, object> piece)
            => MatchContentCtx.Strs(C("pieceBonds", uid, piece));
        public IContentGameData Gd => _gd ??= new MatchSupportGdAdapter(_ctx["gd"]);
    }

    // =============================================================================================================
    // bonds/core.js（维多利亚，IVictoriaMetaCtx）

    /// <summary>`IVictoriaMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchVictoriaCtxAdapter : IVictoriaMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchVictoriaCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        public Dictionary<string, object> data => MatchContentCtx.D(_ctx["data"]);
        public double round => MatchContentCtx.Num(_ctx["round"]);
        public bool BondActive(string bondId) => MatchContentCtx.Truthy(C("bondActive", bondId));
        public double Layers(string bondId) => MatchContentCtx.Num(C("layers", bondId));
        public double Counter(string key) => MatchContentCtx.Num(C("counter", key));
        public void SetCounter(string key, double value) => C("setCounter", key, value);
        public Dictionary<string, object> BondRecord(string bondId)
        {
            var fromData = MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(data, "bonds"), bondId));
            return fromData ?? (_ctx["gd"] as IMatchGameData)?.Bond(bondId);
        }
        public string RollItem(string pool) => C("rollItem", KitShared.M("pool", pool)) as string;
        public object GrantItem(string id, string source) => C("grantItem", id, KitShared.M("source", source));
        public void Toast(object message, string kind = "info") => C("toast", message, kind);
    }

    // =============================================================================================================
    // bonds/addon/meta.js

    /// <summary>`IBondAddonMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchBondAddonCtxAdapter : IBondAddonMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchBondAddonCtxAdapter(Dictionary<string, object> ctx) { _ctx = ctx; }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        public Dictionary<string, object> data => MatchContentCtx.D(_ctx["data"]);
        public string phase => _ctx["phase"] as string;
        public double round => MatchContentCtx.Num(_ctx["round"]);
        public bool BondActive(string bondId) => MatchContentCtx.Truthy(C("bondActive", bondId));
        public Dictionary<string, object> Bond(string bondId) => MatchContentCtx.D(C("bond", bondId));
        public Dictionary<string, object> Bonds() => MatchContentCtx.D(C("bonds"));
        public double Layers(string bondId) => MatchContentCtx.Num(C("layers", bondId));
        public double Counter(string key) => MatchContentCtx.Num(C("counter", key));
        public void SetCounter(string key, double value) => C("setCounter", key, value);
        public void AddPendingFunds(double n) => C("addPendingFunds", n);
        public void AddFunds(double n, string reason) => C("addFunds", n, reason);
        public void Toast(object message, string kind = "info") => C("toast", message, kind);
        public void AddLayers(string bondId, double n, bool requireActive, string reason)
            => C("addLayers", bondId, n, KitShared.M("requireActive", requireActive, "reason", reason));
        public Dictionary<string, object> ChessRecord(string id) => MatchContentCtx.D(C("chessRecord", id));
        public void ModifyPrice(double delta) => C("modifyPrice", delta);
        public double Rng() => ((Rng)_ctx["rng"]).Next();
        public double GrantFreeRefresh(double n) => MatchContentCtx.Num(C("grantFreeRefresh", n));
        public Dictionary<string, object> RoundStats() => MatchContentCtx.D(C("roundStats"));
        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
        public List<Dictionary<string, object>> ShopSlots()
            => (C("shopSlots") as List<object>)?.Select(x => x as Dictionary<string, object>).ToList()
                ?? new List<Dictionary<string, object>>();
        public void SetShopSlot(int index, Dictionary<string, object> slot) => C("setShopSlot", (double)index, slot);
        public string RollChess(int tier) => C("rollChess", KitShared.M("tier", (double)tier)) as string;
    }

    // =============================================================================================================
    // garrisons/meta.js

    /// <summary>统一 ctx 的 `gd` → `IGarrisonMetaGameData`。</summary>
    public sealed class MatchGarrisonGameDataAdapter : IGarrisonMetaGameData
    {
        readonly object _gd;
        public MatchGarrisonGameDataAdapter(object gd) { _gd = gd; }

        IMatchGameData Mg => _gd as IMatchGameData;
        Dictionary<string, object> Raw => Mg?.Raw as Dictionary<string, object>;

        public Dictionary<string, object> garrison(string id)
            => _gd is IGarrisonMetaGameData g ? g.garrison(id)
                : MatchContentCtx.D(MatchContentCtx.Get(MatchContentCtx.Get(Raw, "garrisons"), id));
        public Dictionary<string, object> item(string id)
            => _gd is IGarrisonMetaGameData g ? g.item(id) : Mg?.Item(id);
        public Dictionary<string, object> bond(string id)
            => _gd is IGarrisonMetaGameData g ? g.bond(id) : Mg?.Bond(id);
        public List<object> bondIds
            => _gd is IGarrisonMetaGameData g ? g.bondIds
                : Mg != null ? Mg.BondIds.Cast<object>().ToList() : new List<object>();
        public Func<Dictionary<string, object>> rewardOffer
            => _gd is IGarrisonMetaGameData g ? g.rewardOffer : () => Mg?.RewardOffer();
        public string BaseIdOf(string id)
            => _gd is IGarrisonMetaGameData g ? g.BaseIdOf(id)
                : Mg?.BaseIdOf(id) ?? System.Text.RegularExpressions.Regex.Replace(id ?? "", "_[ab]$", "");
        public double SellPrice(string id)
            => _gd is IGarrisonMetaGameData g ? g.SellPrice(id) : Mg?.SellPrice(id) ?? 1;
    }

    /// <summary>`IGarrisonMetaCtx` 的键值表适配器。</summary>
    public sealed class MatchGarrisonCtxAdapter : IGarrisonMetaCtx
    {
        readonly Dictionary<string, object> _ctx;
        public MatchGarrisonCtxAdapter(Dictionary<string, object> ctx)
        {
            _ctx = ctx;
            var src = MatchContentCtx.D(ctx["source"]);
            source = new GarrisonSource
            {
                piece = MatchContentCtx.D(MatchContentCtx.Get(src, "piece")),
                garrisonId = MatchContentCtx.Get(src, "garrisonId") as string,
                garrison = MatchContentCtx.D(MatchContentCtx.Get(src, "garrison")),
                bb = MatchContentCtx.D(MatchContentCtx.Get(src, "bb")),
                bbStr = MatchContentCtx.D(MatchContentCtx.Get(src, "bbStr")),
                where = MatchContentCtx.Get(src, "where") as string,
                copiedFrom = MatchContentCtx.D(MatchContentCtx.Get(src, "copiedFrom")),
            };
        }

        public static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => MatchContentCtx.Call(ctx, key, args);
        object C(string key, params object[] args) => Call(_ctx, key, args);

        IGarrisonMetaGameData _gd;
        public Dictionary<string, object> data => MatchContentCtx.D(_ctx["data"]);
        public IGarrisonMetaGameData gd => _gd ??= new MatchGarrisonGameDataAdapter(_ctx["gd"]);
        public Rng rng => _ctx["rng"] as Rng;
        public GarrisonSource source { get; private set; }
        public double round => MatchContentCtx.Num(_ctx["round"]);

        public double ShopLevel() => MatchContentCtx.Num(C("shopLevel"));
        public List<object> Hand() => C("hand") as List<object> ?? new List<object>();
        public List<Dictionary<string, object>> Board() => MatchContentCtx.Dicts(C("board"));
        public Dictionary<string, object> Piece(double uid) => MatchContentCtx.D(C("piece", uid));
        public Dictionary<string, object> LivePiece(double uid) => MatchContentCtx.D(C("livePiece", uid));
        public Dictionary<string, object> PieceMeta(double uid) => MatchContentCtx.D(C("pieceMeta", uid));
        public Dictionary<string, object> ChessRecord(string id) => MatchContentCtx.D(C("chessRecord", id));
        public List<string> PieceBonds(double uid) => MatchContentCtx.Strs(C("pieceBonds", uid, null));
        public bool BondActive(string id) => MatchContentCtx.Truthy(C("bondActive", id));
        public double Layers(string id) => MatchContentCtx.Num(C("layers", id));
        public double BondCount(string id) => MatchContentCtx.Num(C("bondCount", id));
        public double AddLayers(string bond, double n, bool requireActive)
            => MatchContentCtx.Num(C("addLayers", bond, n, KitShared.M("requireActive", requireActive)));
        public Dictionary<string, object> RoundStats() => MatchContentCtx.D(C("roundStats"));
        public void AddPendingFunds(double n) => C("addPendingFunds", n);
        public void ModifyPrice(double delta) => C("modifyPrice", delta);
        public double GrantFreeRefresh(double n) => MatchContentCtx.Num(C("grantFreeRefresh", n));
        public void GrantItem(string id, bool? requirePool = null)
            => C("grantItem", id, KitShared.M("requirePool", requirePool));
        public object GrantChess(string id, bool golden = false)
            => C("grantChess", id, KitShared.M("golden", golden));
        public void OfferChess(List<string> list, double? tier)
            => C("offerChess", list == null ? null : MatchContentCtx.Box(list),
                KitShared.M("tier", tier.HasValue ? (object)tier.Value : null));
        public double IncPieceCounter(double uid, string key)
            => MatchContentCtx.Num(C("incPieceCounter", uid, key));
        public string RollChess(string bond, double maxTier)
            => C("rollChess", KitShared.M("bond", bond, "maxTier", maxTier)) as string;
        public Dictionary<string, object> RollPool(string poolId) => MatchContentCtx.D(C("rollPool", poolId));
        public string RollItem(double maxTier) => C("rollItem", KitShared.M("maxTier", maxTier)) as string;
        public int TriggerGarrisons(double uid, string eventType, double? asUid)
            => (int)MatchContentCtx.Num(C("triggerGarrisons", uid, eventType,
                KitShared.M("asUid", asUid.HasValue ? (object)asUid.Value : null)));
        public double SellPrice(double uid) => MatchContentCtx.Num(C("sellPrice", uid));
        public double Counter(string key) => MatchContentCtx.Num(C("counter", key));
        public double IncCounter(string key, double n = 1) => MatchContentCtx.Num(C("incCounter", key, n));
        public double GrantBondRefresh(string bond, double count) => MatchContentCtx.Num(C("grantBondRefresh", bond, count));
        public double TempLayers(string bondId) => MatchContentCtx.Num(C("tempLayers", bondId));
        public double ConvertTempLayers(string bondId, double n) => MatchContentCtx.Num(C("convertTempLayers", bondId, n));
        public bool UnequipDirect(double itemUid) => MatchContentCtx.Truthy(C("unequipDirect", itemUid));
    }
}
