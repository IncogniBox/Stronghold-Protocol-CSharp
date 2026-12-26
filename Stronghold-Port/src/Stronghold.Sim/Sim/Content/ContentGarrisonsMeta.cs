// Stronghold.Sim / Content/ContentGarrisonsMeta.cs
//
// 逐行移植自原工程 server/sim/content/garrisons/meta.js（准备阶段的 SERVER_* 特质）：
//   HANDLERS（effectKey → handler 对象，键是钩子名：run / onRefresh / onPrice / onSold）
//   requireActiveOf / bondOrder / topActiveBondMeta / chessOnBoard
//   runGarrisonsOf / triggerGainEffects（铃兰-style 再触发，走 ctx.triggerGarrisons）
//
// ctx 与 registry 由比赛层提供（server/match，不在 reference 里）。数字来自特质自己的 bb / bbStr。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一次特质派发的来源（dispatcher 的 ctx.source）。</summary>
    public sealed class GarrisonSource
    {
        public Dictionary<string, object> piece;
        public string garrisonId;
        public Dictionary<string, object> garrison;
        public Dictionary<string, object> bb;
        public Dictionary<string, object> bbStr;
        public string where;
        public Dictionary<string, object> copiedFrom;
    }

    /// <summary>garrisons/meta.js 需要的数据视图。</summary>
    public interface IGarrisonMetaGameData
    {
        Dictionary<string, object> garrison(string id);
        Dictionary<string, object> item(string id);
        Dictionary<string, object> bond(string id);
        /// <summary>数据里的盟约顺序（缺省时退回 data.bonds 的键顺序）。</summary>
        List<object> bondIds { get; }
        /// <summary>免费特殊招募的配置（`{ count }`），没有则为 null。</summary>
        Func<Dictionary<string, object>> rewardOffer { get; }
        /// <summary>`gd.baseIdOf(id)`：升阶前后共用的基础 id。</summary>
        string BaseIdOf(string id);
        /// <summary>`gd.sellPrice(id)`：数据表的卖价。</summary>
        double SellPrice(string id);
    }

    /// <summary>garrisons/meta.js 的 handler ctx。</summary>
    public interface IGarrisonMetaCtx
    {
        Dictionary<string, object> data { get; }
        IGarrisonMetaGameData gd { get; }
        Rng rng { get; }
        GarrisonSource source { get; }
        double round { get; }

        double ShopLevel();
        List<object> Hand();
        List<Dictionary<string, object>> Board();
        Dictionary<string, object> Piece(double uid);
        /// <summary>棋子的实时对象（不是视图）：装备升级 / 卖价写入都要落到它上面。</summary>
        Dictionary<string, object> LivePiece(double uid);
        /// <summary>实时棋子的 `meta`（没有就创建）。</summary>
        Dictionary<string, object> PieceMeta(double uid);
        Dictionary<string, object> ChessRecord(string id);
        List<string> PieceBonds(double uid);
        bool BondActive(string id);
        double Layers(string id);
        double BondCount(string id);
        /// <summary>加层；返回实际加上的总层数（JS 的 addAll 依赖这个返回值）。</summary>
        double AddLayers(string bond, double n, bool requireActive);
        Dictionary<string, object> RoundStats();
        void AddPendingFunds(double n);
        void ModifyPrice(double delta);
        double GrantFreeRefresh(double n);
        void GrantItem(string id, bool? requirePool = null);
        object GrantChess(string id, bool golden = false);
        void OfferChess(List<string> list, double? tier);
        /// <summary>每棋子计数器 +1，返回新值（dispatcher 的 incPieceCounter）。</summary>
        double IncPieceCounter(double uid, string key);
        string RollChess(string bond, double maxTier);
        Dictionary<string, object> RollPool(string poolId);
        string RollItem(double maxTier);
        int TriggerGarrisons(double uid, string eventType, double? asUid);
        /// <summary>棋子视图的卖价（meta 覆盖优先，否则数据表）。</summary>
        double SellPrice(double uid);
        /// <summary>玩家级计数器（准备期跨轮持久）。</summary>
        double Counter(string key);
        double IncCounter(string key, double n = 1);
        /// <summary>一次特殊刷新：下一次摇商店出现 `count` 名该盟约棋子。</summary>
        double GrantBondRefresh(string bond, double count);
        /// <summary>本场临时层数 / 取走至多 n 层（规程转换）。</summary>
        double TempLayers(string bondId);
        double ConvertTempLayers(string bondId, double n);
        /// <summary>把已装备的装备放回手牌 / 临时区（内容层无视房间拆卸许可）。</summary>
        bool UnequipDirect(double itemUid);
    }

    public static class ContentGarrisonsMeta
    {
        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> O(object o, string k) => G(o, k) as Dictionary<string, object>;
        static List<object> LA(object o, string k) => G(o, k) as List<object> ?? new List<object>();
        static string S(object v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        /// <summary>JS 的 `x | 0`。</summary>
        public static double ToI32(object v)
        {
            double n = KitShared.Num(v, 0);
            if (double.IsNaN(n) || double.IsInfinity(n)) return 0;
            double t = Math.Truncate(n);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return m >= 2147483648.0 ? m - 4294967296.0 : m;
        }

        /// <summary>num(v, d)：有限数字原样；非空数字字符串转换；其余取默认。</summary>
        public static double Num(object v, double d = 0)
        {
            if (v is double dd) return double.IsNaN(dd) || double.IsInfinity(dd) ? d : dd;
            if (v is string s && s.Trim().Length > 0 && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var p))
                return double.IsNaN(p) || double.IsInfinity(p) ? d : p;
            return d;
        }

        /// <summary>逗号分隔的 id 列（去空白、去空项）。</summary>
        static List<string> Ids(object v)
            => S(v).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        /// <summary>"（无需激活盟约）" → false；"使已激活的…" / "当前激活且…" → true。</summary>
        public static bool RequireActiveOf(Dictionary<string, object> garrison)
        {
            string d = G(garrison, "desc") as string ?? "";
            if (d.Contains("无需激活")) return false;
            return Regex.IsMatch(d, "已激活|激活且");
        }

        public static List<string> BondOrder(IGarrisonMetaCtx ctx)
        {
            var ids = ctx.gd.bondIds;
            if (ids != null) return ids.Select(x => S(x)).ToList();
            return (O(ctx.data, "bonds") ?? new Dictionary<string, object>()).Keys.ToList();
        }

        /// <summary>激活且层数最多的盟约（并列取数据顺序里的第一个）。</summary>
        public static string TopActiveBondMeta(IGarrisonMetaCtx ctx)
        {
            string best = null;
            double bl = -1;
            foreach (var id in BondOrder(ctx))
            {
                if (!ctx.BondActive(id)) continue;
                double l = ctx.Layers(id);
                if (l > bl) { bl = l; best = id; }
            }
            return best;
        }

        /// <summary>来源棋子在场上的最新视图。</summary>
        static Dictionary<string, object> SelfView(IGarrisonMetaCtx ctx)
        {
            var p = ctx.source?.piece;
            if (p == null) return null;
            double uid = KitShared.Num(G(p, "uid"), double.NaN);
            var v = IsInt(uid) && uid > 0 ? ctx.Piece(uid) : null;
            return v ?? p;
        }

        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        static bool OnBoard(Dictionary<string, object> v)
        {
            if (v == null || G(v, "area") as string != "board") return false;
            double row = KitShared.Num(G(v, "row"), double.NaN);
            return !double.IsNaN(row) && Math.Floor(row) == row;
        }

        public static List<Dictionary<string, object>> ChessOnBoard(IGarrisonMetaCtx ctx)
            => ctx.Board().Where(p => p != null && G(p, "kind") as string == "chess").ToList();

        static double AddAll(IGarrisonMetaCtx ctx, IEnumerable<string> bonds, double n, bool requireActive)
        {
            double total = 0;
            if (!(n > 0)) return 0;
            foreach (var b in bonds) if (!string.IsNullOrEmpty(b)) total += ctx.AddLayers(b, n, requireActive);
            return total;
        }

        static double SameRowCount(IGarrisonMetaCtx ctx, Dictionary<string, object> me)
        {
            if (!OnBoard(me)) return 0;
            double row = KitShared.Num(G(me, "row"), double.NaN);
            return ChessOnBoard(ctx).Count(p => KitShared.Num(G(p, "row"), double.NaN) == row);
        }

        static bool RowCondition(IGarrisonMetaCtx ctx, Dictionary<string, object> me)
        {
            var src = ctx.source;
            var bb = src.bb ?? new Dictionary<string, object>();
            var bbStr = src.bbStr ?? new Dictionary<string, object>();
            // 维护者 2026-10-10（#473 官方录像）：白面鸮复制的歌蕾蒂娅 / 黍 的准备期“获得时”跳过三连门。
            var from = src.copiedFrom;
            if (from != null && G(src.garrison, "eventType") as string == "SERVER_PREP_START"
                && G(ctx.ChessRecord(G(me, "id") as string), "charId") as string == "char_128_plosis"
                && new[] { "char_474_glady", "char_2026_yu" }.Contains(G(ctx.ChessRecord(G(from, "id") as string), "charId") as string))
                return true;
            if (G(bbStr, "conditionkey") as string == "character_same_row")
                return SameRowCount(ctx, me) >= Num(G(bb, "check_count"), 0);
            return true;
        }

        /// <summary>棋子视图的盟约（与比赛层同一口径：live / 记录 / 装备授予 / 特质授予）。</summary>
        static List<string> BondsOf(IGarrisonMetaCtx ctx, Dictionary<string, object> piece)
        {
            if (piece == null) return new List<string>();
            double uid = KitShared.Num(G(piece, "uid"), double.NaN);
            bool hasUid = IsInt(uid) && uid > 0;
            if (hasUid)
            {
                var live = ctx.PieceBonds(uid);
                if (live != null) return live;
            }
            var fresh = hasUid ? ctx.Piece(uid) : null;
            var p = fresh != null && G(fresh, "kind") as string == "chess" ? fresh : piece;
            var rec = ctx.ChessRecord(G(p, "id") as string);
            return ContentSupportMeta.MetaBondsCore(p, rec, null, id => ctx.gd.item(id), id => ctx.gd.bond(id) != null)
                .Select(x => S(x)).ToList();
        }

        static List<Dictionary<string, object>> GarrisonsOfPiece(IGarrisonMetaCtx ctx, Dictionary<string, object> piece)
        {
            var rec = piece != null ? ctx.ChessRecord(G(piece, "id") as string) : null;
            return LA(rec, "garrisonIds").Select(gid => ctx.gd.garrison(S(gid))).Where(g => g != null).ToList();
        }

        static bool HasEvent(IGarrisonMetaCtx ctx, Dictionary<string, object> piece, string eventType)
            => GarrisonsOfPiece(ctx, piece).Any(g => G(g, "eventType") as string == eventType);

        // =============================================================================================================
        // 再触发

        /// <summary>把 `piece` 身上 eventType 的特质再跑一遍（ctx.triggerGarrisons）。返回跑了几条。</summary>
        public static int RunGarrisonsOf(IGarrisonMetaCtx ctx, Dictionary<string, object> piece, string eventType,
            Dictionary<string, object> asPiece = null)
        {
            if (ctx == null || piece == null || G(piece, "kind") as string != "chess") return 0;
            double uid = KitShared.Num(G(piece, "uid"), double.NaN);
            if (!IsInt(uid)) return 0;
            double? asUid = null;
            if (asPiece != null)
            {
                double au = KitShared.Num(G(asPiece, "uid"), double.NaN);
                if (IsInt(au)) asUid = au;
            }
            return ctx.TriggerGarrisons(uid, eventType, asUid);
        }

        /// <summary>把一名已获得棋子的“获得时”特质再跑一遍（×投资人）。返回跑了几条。</summary>
        public static int TriggerGainEffects(IGarrisonMetaCtx ctx, Dictionary<string, object> piece)
        {
            double uid = KitShared.Num(G(piece, "uid"), double.NaN);
            var p = piece != null && IsInt(uid) && uid > 0 ? (ctx.Piece(uid) ?? piece) : piece;
            if (p == null || G(p, "kind") as string != "chess") return 0;
            return RunGarrisonsOf(ctx, p, "SERVER_GAIN");
        }

        // =============================================================================================================
        // handler 表

        static readonly string REFRESH_CNT_KEY = "garrison:SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT:refreshes";

        public static readonly Dictionary<string, Dictionary<string, object>> HANDLERS = BuildHandlers();

        static Dictionary<string, Dictionary<string, object>> BuildHandlers()
        {
            var H = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);

            H["SERVER_ADD_BOND"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bb = src.bb ?? new Dictionary<string, object>();
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    var garrison = src.garrison;
                    var bonds = Ids(G(bbStr, "bond"));
                    // 录武官：同一段文本里被 SERVER_ADD_MULTIPLE_BOND 覆盖的盟约不重复加。
                    var rec = src.piece != null ? ctx.ChessRecord(G(src.piece, "id") as string) : null;
                    var covered = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var gid in LA(rec, "garrisonIds"))
                    {
                        var g = ctx.gd.garrison(S(gid));
                        if (g != null && !ReferenceEquals(g, garrison)
                            && G(g, "effectType") as string == "SERVER_ADD_MULTIPLE_BOND"
                            && G(g, "eventType") as string == G(garrison, "eventType") as string
                            && G(g, "desc") as string == G(garrison, "desc"))
                            foreach (var b in Ids(G(O(g, "bbStr"), "bond"))) covered.Add(b);
                    }
                    AddAll(ctx, bonds.Where(b => !covered.Contains(b)), Num(G(bb, "count")), RequireActiveOf(garrison));
                }));

            H["SERVER_ADD_BOND_CHESS_ALL"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    AddAll(ctx, BondsOf(ctx, ctx.source.piece), Num(G(ctx.source.bb, "count")), RequireActiveOf(ctx.source.garrison));
                }));

            H["SERVER_ADD_BOND_METHOD"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bb = src.bb ?? new Dictionary<string, object>();
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    double multi = Num(G(bb, "multi"), 1);
                    var bonds = Ids(G(bbStr, "bond"));
                    bool ra = RequireActiveOf(src.garrison);
                    var me = SelfView(ctx);
                    // 与上游 JS 一致：bb.max 存在时，本次触发对每条盟约的加层封顶到 max。
                    double Capped(double n) => bb.ContainsKey("max") ? Math.Min(n, Num(G(bb, "max"))) : n;
                    switch (G(bbStr, "add_method") as string)
                    {
                        case "shoplv": AddAll(ctx, bonds, Capped(ctx.ShopLevel() * multi), ra); break;
                        case "round_gain_char": AddAll(ctx, bonds, Capped(ToI32(G(ctx.RoundStats(), "gainedChess")) * multi), ra); break;
                        case "hand_count":
                            AddAll(ctx, bonds, Capped(ctx.Hand().Count(p => p is Dictionary<string, object> pd && G(pd, "kind") as string == "chess") * multi), ra);
                            break;
                        case "same_row": AddAll(ctx, bonds, Capped(SameRowCount(ctx, me) * multi), ra); break;
                        case "same_bond_diff_lv":
                            foreach (var b in bonds)
                                AddAll(ctx, new[] { b },
                                    Capped(ContentSupportMeta.DistinctTiers(AsSupport(ctx), p => BondsOf(ctx, p).Contains(b)).Count * multi), ra);
                            break;
                    }
                }));

            H["SERVER_ADD_MULTIPLE_BOND"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    var bonds = Ids(G(bbStr, "bond"));
                    var counts = Ids(G(bbStr, "count")).Select(x => Num(x)).ToList();
                    // 星尘扩展：整备区干员数 × 每条约定的基础加层（bond/count 用逗号分隔逐条对应）。
                    double mult = 1;
                    if (Equals(G(bbStr, "add_method"), "hand_count"))
                        mult = ctx.Hand().Count(p => p is Dictionary<string, object> pd && G(pd, "kind") as string == "chess");
                    for (int i = 0; i < bonds.Count; i++)
                    {
                        double n = i < counts.Count ? counts[i] : (counts.Count > 0 ? counts[counts.Count - 1] : 0);
                        AddAll(ctx, new[] { bonds[i] }, n * mult, RequireActiveOf(src.garrison));
                    }
                }));

            H["SERVER_ADD_BOND_ACTIVATED_MOST_LAYER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var b = TopActiveBondMeta(ctx);
                    if (b != null) ctx.AddLayers(b, Num(G(ctx.source.bb, "count")), true);
                }));

            // 随机一个已激活盟约 +count 层（rand_count 次）
            H["SERVER_ADD_BOND_ACTIVATED_RANDOM"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var active = BondOrder(ctx).Where(id => ctx.BondActive(id)).ToList();
                    if (active.Count == 0) return;
                    int times = (int)Math.Min(10, Num(G(ctx.source.bb, "rand_count"), 1));
                    for (int i = 0; i < times; i++)
                        ctx.AddLayers(ctx.rng.Pick(active), Num(G(ctx.source.bb, "count")), true);
                }));

            // 使身前（沿自身 dir）所有棋盘干员的盟约各 +count 层
            H["SERVER_ADD_BOND_FRONT_ALL_LAYER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var me = SelfView(ctx);
                    if (!OnBoard(me)) return;
                    string dir = G(me, "dir") as string ?? "RIGHT";
                    foreach (var p in ChessOnBoard(ctx))
                    {
                        bool ahead = dir == "UP"
                            ? Num(G(p, "col")) == Num(G(me, "col")) && Num(G(p, "row")) > Num(G(me, "row"))
                            : dir == "DOWN"
                                ? Num(G(p, "col")) == Num(G(me, "col")) && Num(G(p, "row")) < Num(G(me, "row"))
                                : dir == "LEFT"
                                    ? Num(G(p, "row")) == Num(G(me, "row")) && Num(G(p, "col")) < Num(G(me, "col"))
                                    : Num(G(p, "row")) == Num(G(me, "row")) && Num(G(p, "col")) > Num(G(me, "col"));
                        if (ahead) AddAll(ctx, BondsOf(ctx, p), Num(G(ctx.source.bb, "count")), true);
                    }
                }));

            H["SERVER_ADD_ACT_BOND_DIFF_LV_MOST_LAYER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var b = TopActiveBondMeta(ctx);
                    if (b == null) return;
                    double n = ContentSupportMeta.DistinctTiers(AsSupport(ctx), p => BondsOf(ctx, p).Contains(b)).Count;
                    ctx.AddLayers(b, n * Num(G(ctx.source.bb, "multi"), 1), true);
                }));

            H["SERVER_ADD_BOND_IN_HAND"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    double n = Num(G(ctx.source.bb, "count"));
                    string extraBond = G(ctx.source.bbStr, "extra_bond") as string;
                    foreach (var p in ctx.Hand())
                    {
                        if (!(p is Dictionary<string, object> pd) || G(pd, "kind") as string != "chess") continue;
                        foreach (var b in BondsOf(ctx, pd)) if (ctx.BondActive(b)) ctx.AddLayers(b, n, true);
                        // 额外指定盟约（如淬羽赫默的【莱茵生命】）：每名整备区干员各加一次
                        if (!string.IsNullOrEmpty(extraBond) && ctx.BondActive(extraBond)) ctx.AddLayers(extraBond, n, true);
                    }
                }));

            // 使自身及身后/身前一格干员的已激活盟约分别各层数+N（共享盟约各加一次）
            H["SERVER_ADD_BOND_POSITION"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bb = src.bb ?? new Dictionary<string, object>();
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    var me = SelfView(ctx);
                    if (!OnBoard(me)) return;
                    var other = G(bbStr, "dir") as string == "behind"
                        ? ContentSupportMeta.BehindPiece(AsSupport(ctx), me)
                        : ContentSupportMeta.FrontPiece(AsSupport(ctx), me);
                    var targets = new List<Dictionary<string, object>> { me };
                    if (other != null && G(other, "kind") as string == "chess"
                        && KitShared.Num(G(other, "uid"), -1) != KitShared.Num(G(me, "uid"), -2))
                        targets.Add(other);
                    foreach (var t in targets)
                        foreach (var b in BondsOf(ctx, t))
                            if (ctx.BondActive(b)) ctx.AddLayers(b, Num(G(bb, "count")), true);
                }));

            H["SERVER_ADD_BOND_ROUND_COIN_COST"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    double per = Math.Max(1, Num(G(src.bb, "count"), 1));
                    AddAll(ctx, Ids(G(src.bbStr, "bond")),
                        Math.Floor(ToI32(G(ctx.RoundStats(), "spent")) / per) * Num(G(src.bb, "layer")),
                        RequireActiveOf(src.garrison));
                }));

            H["SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    double n = ToI32(G(ctx.RoundStats(), "refreshes")) * Num(G(src.bb, "multiplier"));
                    if (Num(G(src.bb, "max_layer"), 0) > 0) n = Math.Min(n, Num(G(src.bb, "max_layer")));
                    AddAll(ctx, Ids(G(src.bbStr, "bond")), n, RequireActiveOf(src.garrison));
                }));

            // 拉普兰德：每个副本自己的“本回合主动刷新”计数
            H["SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT"] = KitShared.M(
                "onRefresh", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (ev != null && Json.Truthy(G(ev, "trigger"))) return;
                    var src = ctx.source;
                    var piece = src.piece;
                    double uid = KitShared.Num(G(piece, "uid"), double.NaN);
                    if (piece == null || !IsInt(uid) || uid <= 0) return;
                    if (ctx.IncPieceCounter(uid, REFRESH_CNT_KEY) != Num(G(src.bb, "refresh_cnt"), 1)) return;
                    AddAll(ctx, Ids(G(src.bbStr, "bond")), Num(G(src.bb, "layer")), RequireActiveOf(src.garrison));
                }));

            // 购买价格为 N：bb.price 是相对档位价的折扣
            H["SERVER_CHESS_PRICE"] = KitShared.M(
                "onPrice", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    double p = KitShared.Num(G(ctx.source.bb, "price"), double.NaN);
                    if (double.IsNaN(p) || double.IsInfinity(p) || ev == null) return;
                    ctx.ModifyPrice(-p);
                }));

            H["SERVER_GAIN_CHAR"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    string id = G(ctx.source.bbStr, "chess") as string;
                    int times = (int)Math.Min(10, Num(G(ctx.source.bb, "count"), 1));
                    for (int i = 0; i < times; i++) ctx.GrantChess(id);
                }));

            H["SERVER_GAIN_EQUIP"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    // 0.4 只认单个装备 id（`bbStr.chess` 是一个键，不再按逗号拆）。
                    string id = G(src.bbStr, "chess") as string;
                    if (string.IsNullOrEmpty(id) || ctx.gd.item(id) == null) return;
                    for (int i = 0; i < Math.Min(10, Num(G(src.bb, "count"), 1)); i++)
                        ctx.GrantItem(id, false);
                }));

            H["SERVER_GAIN_FREE_REFRESH_COUNT"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    ctx.GrantFreeRefresh(Num(G(ctx.source.bb, "count"), 1))));

            H["SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var rounds = Ids(G(src.bbStr, "round_list")).Select(x => Num(x, -1)).ToList();
                    if (rounds.Count > 0 && !rounds.Contains(ctx.round)) return;
                    for (int i = 0; i < Math.Min(10, Num(G(src.bb, "count"), 1)); i++)
                    {
                        var r = ctx.RollPool(G(src.bbStr, "pool") as string);
                        string id = r != null && G(r, "kind") as string == "item" ? G(r, "id") as string : ctx.RollItem(ctx.ShopLevel());
                        if (id != null) ctx.GrantItem(id);
                    }
                }));

            H["SERVER_POOL_EQUIP"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    bool golden = Regex.IsMatch(S(src.garrisonId), "_b$");
                    for (int i = 0; i < Math.Min(10, Num(G(src.bb, "count"), 1)); i++)
                    {
                        string id = RollEquip(ctx, G(src.bbStr, "pool") as string, golden);
                        if (id != null) ctx.GrantItem(id);
                    }
                }));

            H["SERVER_POOL_CHAR"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    if (!RowCondition(ctx, SelfView(ctx))) return;
                    for (int i = 0; i < Math.Min(10, Num(G(src.bb, "count"), 1)); i++)
                    {
                        var r = ctx.RollPool(G(src.bbStr, "pool") as string);
                        if (r != null && G(r, "kind") as string == "chess")
                            ctx.GrantChess(G(r, "id") as string, Json.Truthy(G(r, "golden")));
                    }
                }));

            H["SERVER_MOST_BOND"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (!RowCondition(ctx, SelfView(ctx))) return;
                    var best = new List<string>();
                    double bc = 0;
                    foreach (var id in BondOrder(ctx))
                    {
                        double c = ctx.BondCount(id);
                        if (c > bc) { bc = c; best = new List<string> { id }; }
                        else if (c == bc && c > 0) best.Add(id);
                    }
                    var order = best.Count > 1 ? ctx.rng.Shuffle(new List<string>(best)) : best;
                    foreach (var bond in order)
                    {
                        string id = ctx.RollChess(bond, 6);
                        if (id != null && ctx.GrantChess(id) != null) return;
                    }
                }));

            H["SERVER_ONCE_GOLD"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    ctx.AddPendingFunds(Num(G(ctx.source.bb, "count")))));

            H["SERVER_ONCE_GOLD_WITH_BOND_CONDITION"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    if (src.where == "hand" && !Ids(G(src.bbStr, "bond")).Any(ctx.BondActive)) return;
                    ctx.AddPendingFunds(Num(G(src.bb, "count")));
                }));

            H["SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS"] = KitShared.M(
                "onSold", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    string tierPool = G(bbStr, "pool" + ShopLevelText(ctx)) as string;
                    string poolId = !string.IsNullOrEmpty(tierPool) ? tierPool : G(bbStr, "max_pool") as string;
                    var pool = O(G(O(ctx.data, "choices"), "pools"), poolId);
                    double tierN = KitShared.Num(G(pool, "tier"), double.NaN);
                    double? tier = pool != null && !double.IsNaN(tierN) && Math.Floor(tierN) == tierN ? tierN : (double?)null;
                    double count = Math.Max(1, Num(ctx.gd.rewardOffer != null ? G(ctx.gd.rewardOffer(), "count") : null, 3));
                    var list = new List<string>();
                    for (int i = 0; i < count * 4 && list.Count < count; i++)
                    {
                        var r = ctx.RollPool(poolId);
                        string id = r != null && G(r, "kind") as string == "chess" ? G(r, "id") as string : null;
                        if (id != null && !list.Contains(id)) list.Add(id);
                    }
                    if (list.Count > 0) ctx.OfferChess(list, tier);
                    else if (tier != null) ctx.OfferChess(null, tier);
                }));

            H["SERVER_TRIGGER_ANOTHER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bbStr = src.bbStr ?? new Dictionary<string, object>();
                    // event 可以是逗号分隔的多个事件（如 "SERVER_GAIN,SERVER_CHESS_SOLD"）
                    var events = Ids(G(bbStr, "event"));
                    if (events.Count == 0) events.Add("SERVER_GAIN");
                    var self = SelfView(ctx);
                    if (G(bbStr, "scope") as string == "front")
                    {
                        if (!OnBoard(self)) return;
                        var f = ContentSupportMeta.FrontPiece(AsSupport(ctx), self);
                        if (f != null && G(f, "kind") as string == "chess"
                            && KitShared.Num(G(f, "uid"), -1) != KitShared.Num(G(self, "uid"), -2))
                            foreach (var eventName in events) RunGarrisonsOf(ctx, f, eventName);
                        return;
                    }
                    var cands = ChessOnBoard(ctx)
                        .Where(p => (self == null || KitShared.Num(G(p, "uid"), -1) != KitShared.Num(G(self, "uid"), -2))
                                    && events.Any(e => HasEvent(ctx, p, e))).ToList();
                    cands.Sort((a, b) =>
                    {
                        int rc = KitShared.Num(G(b, "row"), 0).CompareTo(KitShared.Num(G(a, "row"), 0));
                        return rc != 0 ? rc : KitShared.Num(G(b, "col"), 0).CompareTo(KitShared.Num(G(a, "col"), 0));
                    });
                    if (cands.Count > 0)
                        foreach (var eventName in events) RunGarrisonsOf(ctx, cands[0], eventName);
                }));

            H["SERVER_TRIGGER_FRONT_COUNT"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var self = SelfView(ctx);
                    if (!OnBoard(self)) return;
                    double max = Math.Min(8, Num(G(src.bb, "count"), 1));
                    var events = Ids(G(src.bbStr, "event"));
                    if (events.Count == 0) events.Add("SERVER_GAIN");
                    for (int k = 1; k <= max; k++)
                    {
                        var f = ContentSupportMeta.FrontPiece(AsSupport(ctx), self, k);
                        if (f != null && G(f, "kind") as string == "chess"
                            && KitShared.Num(G(f, "uid"), -1) != KitShared.Num(G(self, "uid"), -2))
                            foreach (var eventName in events) RunGarrisonsOf(ctx, f, eventName);
                    }
                }));

            H["SERVER_FRONT_SAME_EFFECT_PREP_FIN"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    CopyFront(ctx, "SERVER_PREP_FIN", "SERVER_FRONT_SAME_EFFECT_PREP_FIN")));
            H["SERVER_FRONT_SAME_EFFECT_PREP_START"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    CopyFront(ctx, "SERVER_PREP_START", "SERVER_FRONT_SAME_EFFECT_PREP_START")));

            H["SERVER_ADD_ACTIVATED_BOND_BY_ALIVE_CHAR"] = KitShared.M(
                "onBattleResult", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bb = src.bb ?? new Dictionary<string, object>();
                    int living = LivingOperators(ctx, ev);
                    if (!(living > 0)) return;
                    double counted = bb.ContainsKey("max_count") ? Math.Min(living, Num(G(bb, "max_count"))) : living;
                    double n = counted * Num(G(bb, "count"));
                    // 可选：存活干员属于 extra_bond 时额外加 extra_count
                    string extraBond = G(src.bbStr, "extra_bond") as string;
                    double extraCount = Num(G(bb, "extra_count"));
                    if (!string.IsNullOrEmpty(extraBond) && extraCount > 0)
                    {
                        int extraLiving = 0;
                        foreach (var raw in LA(O(ev, "result"), "unitsEnd"))
                        {
                            if (!(raw is Dictionary<string, object> u) || !Json.Truthy(G(u, "alive"))) continue;
                            string defId = G(u, "defId") as string;
                            var rec = defId != null ? ctx.ChessRecord(defId) : null;
                            if (rec == null) continue;
                            var bl = G(rec, "bonds") as List<object>;
                            if (bl == null) continue;
                            foreach (var b in bl)
                                if (b is string bs && bs == extraBond) { extraLiving++; break; }
                        }
                        n += extraLiving * extraCount;
                    }
                    if (!(n > 0)) return;
                    var listed = Ids(G(src.bbStr, "bond"));
                    IEnumerable<string> bonds = listed.Count == 1 && listed[0] == "SELF"
                        ? BondsOf(ctx, src.piece).Where(ctx.BondActive)
                        : listed.Where(ctx.BondActive);
                    AddAll(ctx, bonds, n, true);
                }));

            // 临时层数转换：SELF 是来源棋子已激活的盟约。0.4.1：进入下一休整期时（onPrepStart）转换。
            H["SERVER_CONVERT_TEMP_BOND"] = KitShared.M(
                "garrisonHooks", (Func<object, List<object>>)(_ => KitShared.L("onPrepStart")),
                "onPrepStart", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    string bond = G(ctx.source.bbStr, "bond") as string;
                    double n = Num(G(ctx.source.bb, "count"));
                    if (string.IsNullOrEmpty(bond) || !(n > 0)) return;
                    double take = ctx.ConvertTempLayers(bond, n);
                    if (take > 0) ctx.AddLayers(bond, take, false);
                }));
            H["SERVER_CONVERT_TEMP_BOND_BY_BOND_CHAR"] = KitShared.M(
                "garrisonHooks", (Func<object, List<object>>)(_ => KitShared.L("onPrepStart")),
                "onPrepStart", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    string pool = G(src.bbStr, "bond") as string;
                    string filter = G(src.bbStr, "bond2") as string ?? pool;
                    if (string.IsNullOrEmpty(pool)) return;
                    int members = ChessOnBoard(ctx).Count(p => BondsOf(ctx, p).Contains(filter));
                    double want = members * Num(G(src.bb, "count"));
                    if (!(want > 0)) return;
                    double take = ctx.ConvertTempLayers(pool, want);
                    if (take > 0) ctx.AddLayers(pool, take, false);
                }));

            // 卖价写入棋子 meta（Sell 时读它）。
            H["SERVER_SELF_SELL_PRICE_DELTA"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var live = RealPiece(ctx);
                    var self = SelfView(ctx);
                    if (live == null || !OnBoard(self)) return;
                    var meta = ctx.PieceMeta(KitShared.Num(G(live, "uid")));
                    if (meta == null) return;
                    double bb = Num(G(ctx.source.bb, "count"));
                    double cur = meta.TryGetValue("sellPrice", out var sv) && !double.IsNaN(Num(sv, double.NaN))
                        ? Num(sv) : ctx.gd.SellPrice(G(live, "id") as string);
                    if (ctx.source.bb != null && ctx.source.bb.ContainsKey("max"))
                        bb = Math.Min(bb, Math.Max(0, Num(G(ctx.source.bb, "max")) - Num(meta.TryGetValue("sellBonus", out var sb) ? sb : null)));
                    bb = Math.Max(0, bb);
                    double next = cur + bb;
                    double? textCap = TextCapOf(ctx.source.garrison);
                    if (textCap != null) next = Math.Min(textCap.Value, next);
                    if (next < cur) next = cur;
                    meta["sellBonus"] = Num(meta.TryGetValue("sellBonus", out var sb2) ? sb2 : null) + (next - cur);
                    meta["sellPrice"] = next;
                }));
            H["SERVER_SELF_SELL_PRICE_FIXED"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var live = RealPiece(ctx);
                    if (live == null) return;
                    var meta = ctx.PieceMeta(KitShared.Num(G(live, "uid")));
                    if (meta == null) return;
                    meta["sellPrice"] = Num(G(ctx.source.bb, "price"));
                    meta["sellBonus"] = 0.0;
                    meta["sellFixed"] = true;
                }));

            H["SERVER_GAIN_RANDOM_EQUIP"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var eqbb = ctx.source.bb;
                    int n = (int)Math.Min(10, Math.Max(0, eqbb != null && eqbb.ContainsKey("count") ? Num(G(eqbb, "count"), 1) : 1));
                    for (int i = 0; i < n; i++)
                    {
                        string id = ctx.RollItem(ctx.ShopLevel());
                        if (id != null) ctx.GrantItem(id);
                    }
                }));
            H["SERVER_GAIN_SPECIAL_REFRESH_BOND_CHAR"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    string bond = G(ctx.source.bbStr, "bond") as string;
                    double count = Num(G(ctx.source.bb, "count"), 1);
                    if (!string.IsNullOrEmpty(bond) && count > 0) ctx.GrantBondRefresh(bond, count);
                }));
            // 售出时随机获得一名指定盟约干员（不超过当前调度中心等级）
            H["SERVER_GAIN_RANDOM_BOND_CHESS"] = KitShared.M(
                "onSold", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    string bond = G(ctx.source.bbStr, "bond") as string;
                    if (string.IsNullOrEmpty(bond)) return;
                    int times = (int)Math.Min(10, Math.Max(1, Num(G(ctx.source.bb, "count"), 1)));
                    double maxTier = ctx.ShopLevel();
                    for (int i = 0; i < times; i++)
                    {
                        string id = ctx.RollChess(bond, maxTier);
                        if (!string.IsNullOrEmpty(id)) ctx.GrantChess(id);
                    }
                }));
            H["SERVER_UPGRADE_SELF_EQUIP"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var live = RealPiece(ctx);
                    if (live == null) return;
                    if (!(G(live, "items") is List<object> items)) return;
                    foreach (var raw in new List<object>(items))
                    {
                        if (!(raw is Dictionary<string, object> it)) continue;
                        var rec = ctx.gd.item(G(it, "id") as string);
                        if (rec == null || Json.Truthy(G(rec, "isGolden"))) continue;
                        string next = (G(rec, "upgradeChessId") ?? G(rec, "goldenId")) as string;
                        if (string.IsNullOrEmpty(next) || ctx.gd.item(next) == null) continue;
                        string previous = G(it, "id") as string;
                        it["id"] = next;
                        double uid = KitShared.Num(G(it, "uid"), double.NaN);
                        if (!ctx.UnequipDirect(uid)) it["id"] = previous;
                    }
                }));

            H["SERVER_ADD_BOND_UPGRADE_LAYER"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (RealPiece(ctx) == null) return;
                    double give = NextUpgradeGive(ctx);
                    if (give > 0) AddAll(ctx, Ids(G(ctx.source.bbStr, "bond")), give, RequireActiveOf(ctx.source.garrison));
                }));
            H["SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (RealPiece(ctx) == null) return;
                    double give = NextUpgradeGive(ctx);
                    if (give > 0) ctx.GrantFreeRefresh(give);
                }));

            H["SERVER_ADD_BOND_BOARD_SELL_PRICE"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    // 0.4.2：bbStr.bond 可列多条（如棘刺 V3_1_1 的 "iberiaShip,arcaneShip"），每条各自领满上限
                    var bonds = Ids(G(src.bbStr, "bond"));
                    if (bonds.Count == 0) return;
                    bool ra = RequireActiveOf(src.garrison);
                    var seen = new HashSet<double>();
                    double sum = 0;
                    foreach (var p in ChessOnBoard(ctx))
                    {
                        double uid = KitShared.Num(G(p, "uid"), double.NaN);
                        if (double.IsNaN(uid) || !seen.Add(uid)) continue;
                        sum += ctx.SellPrice(uid);
                    }
                    double n = sum * Num(G(src.bb, "multi"), 1);
                    if (src.bb != null && src.bb.ContainsKey("max")) n = Math.Min(n, Num(G(src.bb, "max")));
                    if (n > 0) AddAll(ctx, bonds, n, ra);
                }));
            H["SERVER_ADD_BOND_POSITION_COUNT_SELL_PRICE"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var me = SelfView(ctx);
                    if (!OnBoard(me)) return;
                    var src = ctx.source;
                    double multi = Num(G(src.bb, "multi"), 1);
                    var other = (G(src.bbStr, "dir") as string) == "behind"
                        ? ContentSupportMeta.BehindPiece(AsSupport(ctx), me)
                        : ContentSupportMeta.FrontPiece(AsSupport(ctx), me);
                    // 可选：身前一格干员属于 bonus_bond 时，叠加额外 +bonus
                    string bonusBond = G(src.bbStr, "bonus_bond") as string;
                    double bonus = Num(G(src.bb, "bonus"));
                    bool bonusOn = bonus > 0 && !string.IsNullOrEmpty(bonusBond)
                        && other != null && G(other, "kind") as string == "chess"
                        && BondsOf(ctx, other).Contains(bonusBond);
                    var targets = new List<Dictionary<string, object>> { me };
                    if (other != null && G(other, "kind") as string == "chess"
                        && KitShared.Num(G(other, "uid"), -1) != KitShared.Num(G(me, "uid"), -2))
                        targets.Add(other);
                    foreach (var t in targets)
                    {
                        double n = ctx.SellPrice(KitShared.Num(G(t, "uid"))) * multi + (bonusOn ? bonus : 0);
                        if (!(n > 0)) continue;
                        foreach (var b in BondsOf(ctx, t)) if (ctx.BondActive(b)) ctx.AddLayers(b, n, true);
                    }
                }));
            H["SERVER_ADD_BOND_BOARD_EQUIP_CHAR"] = KitShared.M(
                "run", (Action<IGarrisonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var src = ctx.source;
                    var bonds = Ids(G(src.bbStr, "bond"));
                    double n = Num(G(src.bb, "count"));
                    if (!(n > 0) || bonds.Count == 0) return;
                    bool ra = RequireActiveOf(src.garrison);
                    foreach (var p in ChessOnBoard(ctx))
                    {
                        if (!(G(p, "items") is List<object> items) || items.Count == 0) continue;
                        AddAll(ctx, bonds, n, ra);
                    }
                }));

            return H;
        }

        static string ShopLevelText(IGarrisonMetaCtx ctx)
            => Convert.ToString(ctx.ShopLevel(), CultureInfo.InvariantCulture);

        // ---- 规程·序列Ⅰ 的 meta 特质辅助 ----

        /// <summary>来源棋子的实时对象（装备 / meta 写入需要落到实时棋盘对象上）。</summary>
        static Dictionary<string, object> RealPiece(IGarrisonMetaCtx ctx)
        {
            var p = ctx.source?.piece;
            if (p == null) return null;
            double uid = KitShared.Num(G(p, "uid"), double.NaN);
            return IsInt(uid) && uid > 0 ? ctx.LivePiece(uid) ?? p : p;
        }

        /// <summary>描述里的「至多为N」；没有则为 null。</summary>
        static double? TextCapOf(Dictionary<string, object> garrison)
        {
            var m = Regex.Match(G(garrison, "desc") as string ?? "", "至多为(\\d+)");
            return m.Success ? Num(m.Groups[1].Value) : (double?)null;
        }

        /// <summary>战果里仍存活的干员数（有棋子记录才算）。</summary>
        static int LivingOperators(IGarrisonMetaCtx ctx, Dictionary<string, object> ev)
        {
            var units = LA(O(ev, "result"), "unitsEnd");
            int n = 0;
            foreach (var raw in units)
            {
                if (!(raw is Dictionary<string, object> u) || !Json.Truthy(G(u, "alive"))) continue;
                string defId = G(u, "defId") as string;
                if (defId != null && ctx.ChessRecord(defId) != null) n++;
            }
            return n;
        }

        /// <summary>升级特质的持久计数 key（同名基础棋子的普通/精锐/重购共享）。</summary>
        static string UpgradeKey(Dictionary<string, object> garrison, string baseId)
        {
            string effectKey = G(garrison, "effectKey") as string;
            if (effectKey != "SERVER_ADD_BOND_UPGRADE_LAYER" && effectKey != "SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT")
                return null;
            return "garrison:upgrade:" + (baseId ?? "null") + ":" + effectKey;
        }

        /// <summary>`garrisonUpgradeKey(g, baseId)` 的公开读面（展示层按同一键读计数）。</summary>
        public static string UpgradeKeyOf(Dictionary<string, object> garrison, string baseId)
            => UpgradeKey(garrison, baseId);

        /// <summary>`upgradeGive({ fired }, g.bb)`：升级特质下一次触发给多少（只算，不推进计数）。</summary>
        public static double UpgradeGive(Dictionary<string, object> garrison, object fired)
            => NextUpgradePayout(G(garrison, "bb") as Dictionary<string, object>, Num(fired));

        /// <summary>下一次触发给多少（max_count 封顶的是每次增量，不是累计奖励）。</summary>
        static double NextUpgradePayout(Dictionary<string, object> bb, double fired)
        {
            double f = Math.Max(0, Math.Floor(fired));
            double baseN = Num(G(bb, "count")), delta = Num(G(bb, "delta_count"));
            double cap = baseN + (bb != null && bb.ContainsKey("max_count") ? Num(G(bb, "max_count")) : double.PositiveInfinity);
            double interval = Math.Max(1, Math.Floor(Num(G(bb, "n"), 1)));
            return Math.Max(0, Math.Min(baseN + Math.Floor(f / interval) * delta, cap));
        }

        static double NextUpgradeGive(IGarrisonMetaCtx ctx)
        {
            var src = ctx.source;
            string baseId = ctx.gd.BaseIdOf(G(src.copiedFrom ?? src.piece, "id") as string);
            string key = UpgradeKey(src.garrison, baseId);
            double fired = key != null ? ctx.Counter(key) : 0;
            if (key != null) ctx.IncCounter(key);
            return NextUpgradePayout(src.bb, fired);
        }

        /// <summary>装备池的加权抽取；精锐特质使用池的 goldenWeights。</summary>
        static string RollEquip(IGarrisonMetaCtx ctx, string poolId, bool golden)
        {
            var pool = O(G(O(ctx.data, "choices"), "pools"), poolId);
            if (golden && pool != null && G(pool, "weighted") is List<object> weighted
                && G(pool, "goldenWeights") is List<object> goldenWeights && goldenWeights.Count == weighted.Count)
            {
                var pairs = new List<(string id, double w)>();
                for (int i = 0; i < weighted.Count; i++)
                {
                    if (!(weighted[i] is List<object> pair) || pair.Count < 1) continue;
                    string id = S(pair[0]);
                    double w = Math.Max(0, Num(goldenWeights[i]));
                    if (w > 0 && ctx.gd.item(id) != null) pairs.Add((id, w));
                }
                double total = pairs.Sum(p => p.w);
                if (total > 0)
                {
                    double r = ctx.rng.Next() * total;
                    foreach (var p in pairs) { r -= p.w; if (r < 0) return p.id; }
                    return pairs[pairs.Count - 1].id;
                }
            }
            var rr = ctx.RollPool(poolId);
            return rr != null && G(rr, "kind") as string == "item" ? G(rr, "id") as string : null;
        }

        /// <summary>塞雷娅 / 白面鸮：身前一格干员的同类特质按本干员的位置再跑一遍（链式但有上限）。</summary>
        static void CopyFront(IGarrisonMetaCtx ctx, string eventType, string selfKey)
        {
            var self = SelfView(ctx);
            if (!OnBoard(self)) return;
            var target = ContentSupportMeta.FrontPiece(AsSupport(ctx), self);
            for (int i = 0; i < 8 && target != null && G(target, "kind") as string == "chess"; i++)
            {
                var gs = GarrisonsOfPiece(ctx, target).Where(g => G(g, "eventType") as string == eventType).ToList();
                if (gs.Count == 0) return;
                if (!gs.All(g => G(g, "effectKey") as string == selfKey)) break;
                target = ContentSupportMeta.FrontPiece(AsSupport(ctx), target);
            }
            if (target == null || G(target, "kind") as string != "chess"
                || KitShared.Num(G(target, "uid"), -1) == KitShared.Num(G(self, "uid"), -2)) return;
            RunGarrisonsOf(ctx, target, eventType, self);
        }

        /// <summary>把 garrison ctx 适配成 support meta ctx（只用 frontPiece/behindPiece/distinctTiers）。</summary>
        static ISupportMetaCtx AsSupport(IGarrisonMetaCtx ctx) => new GarrisonSupportAdapter(ctx);

        sealed class GarrisonSupportAdapter : ISupportMetaCtx
        {
            readonly IGarrisonMetaCtx c;
            public GarrisonSupportAdapter(IGarrisonMetaCtx c) { this.c = c; }
            public double round => c.round;
            public List<object> Hand() => c.Hand();
            public Dictionary<string, object> RoundStats() => c.RoundStats();
            public List<Dictionary<string, object>> Teammates() => new List<Dictionary<string, object>>();
            public string BandId() => null;
            public double ShopLevel() => c.ShopLevel();
            public double Funds() => 0;
            public bool TeamMedicGranted() => false;
            public List<Dictionary<string, object>> Board() => c.Board();
            public Dictionary<string, object> Piece(double uid) => c.Piece(uid);
            public Dictionary<string, object> ChessRecord(string id) => c.ChessRecord(id);
            public List<string> PieceBonds(double uid, Dictionary<string, object> piece) => c.PieceBonds(uid);
            public IContentGameData Gd => new GameDataAdapter(c.gd);

            sealed class GameDataAdapter : IContentGameData
            {
                readonly IGarrisonMetaGameData d;
                public GameDataAdapter(IGarrisonMetaGameData d) { this.d = d; }
                public Dictionary<string, object> Bond(string id) => d.bond(id);
                public Dictionary<string, object> Item(string id) => d.item(id);
                public object TierOf(string id) => null;
            }
        }

        /// <summary>effectKey → handler（注册出去的那批对象）。</summary>
        public static void RegisterMeta(MetaRegistry registry)
        {
            foreach (var kv in HANDLERS) registry.Garrison(kv.Key, kv.Value);
        }
    }
}
