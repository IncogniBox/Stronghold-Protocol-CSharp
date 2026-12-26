// Stronghold.Sim / Content/ContentSupportMeta.cs
//
// 逐行移植自原工程 server/sim/content/support/meta.js（准备阶段 registry 的一半）：
//   registerSupportMeta（global:contentb_info —— 开战时把本局信息写进 ev.input.contentInfo）
//   metaBonds / distinctTiers / boardPieceAt / frontPiece / behindPiece（纯函数）
//
// registry 本身在 server/match（不在 reference 里），这里只落一个最小登记面：按 id 存 handler 对象
// （键是钩子名，值是委托）。handler 的 ctx 由调用方（比赛层）实现 ISupportMetaCtx。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>准备阶段一次性登记表（server/match 的 meta registry 在 sim 侧的最小形态）。</summary>
    public sealed class MetaRegistry
    {
        public readonly Dictionary<string, Dictionary<string, object>> globals = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, object>> bonds = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, object>> garrisons = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, object>> items = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, object>> bands = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly Dictionary<string, Dictionary<string, object>> choices = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);

        public void Global(string id, Dictionary<string, object> handler) => globals[id] = handler;
        public void Bond(string id, Dictionary<string, object> handler) => bonds[id] = handler;
        public void Garrison(string id, Dictionary<string, object> handler) => garrisons[id] = handler;
        public void Item(string id, Dictionary<string, object> handler) => items[id] = handler;
        public void Band(string id, Dictionary<string, object> handler) => bands[id] = handler;
        public void Choice(string id, Dictionary<string, object> handler) => choices[id] = handler;

        /// <summary>`registry.get('&lt;kind&gt;:&lt;id&gt;')`：已有的（内置）handler，没有则 null。</summary>
        public Dictionary<string, object> Get(string key)
        {
            if (key == null) return null;
            Dictionary<string, Dictionary<string, object>> map = null;
            string id = key;
            int at = key.IndexOf(':');
            if (at > 0)
            {
                id = key.Substring(at + 1);
                switch (key.Substring(0, at))
                {
                    case "item": map = items; break;
                    case "bond": map = bonds; break;
                    case "garrison": map = garrisons; break;
                    case "band": map = bands; break;
                    case "choice": map = choices; break;
                    case "global": map = globals; break;
                }
            }
            if (map == null) return items.TryGetValue(key, out var h0) ? h0 : null;
            return map.TryGetValue(id, out var h) ? h : null;
        }
    }

    /// <summary>内容数据的只读视图（meta 侧需要 gd.bond / gd.item / gd.tierOf）。</summary>
    public interface IContentGameData
    {
        Dictionary<string, object> Bond(string id);
        Dictionary<string, object> Item(string id);
        object TierOf(string id);
    }

    /// <summary>准备阶段 handler 的 ctx（server/match → sim 的调用面，只列 meta 用到的成员）。</summary>
    public interface ISupportMetaCtx
    {
        double round { get; }
        List<object> Hand();
        Dictionary<string, object> RoundStats();
        /// <summary>其他存活玩家：每项 {playerId, bandId}。</summary>
        List<Dictionary<string, object>> Teammates();
        string BandId();
        double ShopLevel();
        double Funds();
        bool TeamMedicGranted();
        List<Dictionary<string, object>> Board();
        Dictionary<string, object> Piece(double uid);
        Dictionary<string, object> ChessRecord(string id);
        /// <summary>比赛层已算好的成员资格（没有时返回 null）。</summary>
        List<string> PieceBonds(double uid, Dictionary<string, object> piece);
        IContentGameData Gd { get; }
    }

    public static class ContentSupportMeta
    {
        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static List<object> L(object o)
            => o as List<object> ?? new List<object>();

        /// <summary>JS 的 `x | 0`（ToInt32：截断后按 2^32 回绕）。</summary>
        static double ToI32(object v)
        {
            double n = KitShared.Num(v, 0);
            if (double.IsNaN(n) || double.IsInfinity(n)) return 0;
            double t = Math.Truncate(n);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return m >= 2147483648.0 ? m - 4294967296.0 : m;
        }

        static bool IsChess(object p) => G(p, "kind") as string == "chess";
        static bool IsIntUid(object uid, out double v)
        {
            v = KitShared.Num(uid, double.NaN);
            return !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v && v > 0;
        }

        // =============================================================================================================
        // 登记

        public static void RegisterSupportMeta(MetaRegistry registry)
        {
            registry.Global("contentb_info", KitShared.M(
                "onBattleStart", (Action<ISupportMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var input = G(ev, "input") as Dictionary<string, object>;
                    if (input == null) return;
                    var hand = ctx.Hand();
                    var rs = ctx.RoundStats() ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var mates = ctx.Teammates() ?? new List<Dictionary<string, object>>();
                    var matchBands = new List<object>();
                    void Push(object bandId) { if (Json.Truthy(bandId)) matchBands.Add(bandId); }
                    Push(ctx.BandId());
                    foreach (var t in mates) Push(G(t, "bandId"));
                    // [ASSUMED] 外勤医疗 是本局团队授予，不会因持有者被淘汰而撤销；其他团队策略仍要求玩家存活。
                    if (ctx.TeamMedicGranted() && !matchBands.Contains("band_amedic")) matchBands.Add("band_amedic");
                    var handPieces = new List<object>();
                    for (int slot = 0; slot < hand.Count; slot++)
                    {
                        if (!(hand[slot] is Dictionary<string, object> hp) || !IsChess(hp)) continue;
                        var rec = ctx.ChessRecord(G(hp, "id") as string);
                        string position = G(rec, "position") is string pos && pos.Length > 0 ? pos.ToUpperInvariant() : null;
                        // 0.4 的 handPieces 只有 { slot, id, bonds, position }：id 缺省即不写（JS 的 undefined 被 canon 滤掉）。
                        var pieceInfo = new Dictionary<string, object>(StringComparer.Ordinal) { ["slot"] = (double)slot };
                        if (G(hp, "id") != null) pieceInfo["id"] = G(hp, "id");
                        pieceInfo["bonds"] = MetaBonds(ctx, hp);
                        pieceInfo["position"] = position;
                        handPieces.Add(pieceInfo);
                    }
                    input["contentInfo"] = KitShared.M(
                        "round", ctx.round,
                        "kind", G(ev, "kind"),
                        "shopLevel", ctx.ShopLevel(),
                        "funds", ctx.Funds(),
                        "handUnits", (double)hand.Count(x => Json.Truthy(x)),
                        "handChess", (double)hand.Count(IsChess),
                        "handPieces", handPieces,
                        "roundStats", KitShared.M(
                            "refreshes", ToI32(G(rs, "refreshes")), "buys", ToI32(G(rs, "buys")),
                            "sells", ToI32(G(rs, "sells")), "spent", ToI32(G(rs, "spent")),
                            "gainedChess", ToI32(G(rs, "gainedChess")), "arts", ToI32(G(rs, "arts"))),
                        "matchBands", matchBands,
                        "teammates", mates.Select(t => (object)KitShared.M(
                            "playerId", G(t, "playerId"), "bandId", G(t, "bandId"))).ToList());
                })));
        }

        // =============================================================================================================
        // 纯函数

        /// <summary>一个棋子视图的盟约（自己的 ∪ 变形同构体授予 ∪ 特质授予），与比赛层同一口径。</summary>
        public static List<object> MetaBonds(ISupportMetaCtx ctx, Dictionary<string, object> piece)
        {
            if (piece == null || G(piece, "kind") as string != "chess") return new List<object>();
            if (IsIntUid(G(piece, "uid"), out double uid))
            {
                var live = ctx.PieceBonds(uid, piece);
                if (live != null) return live.Cast<object>().ToList();
            }
            var fresh = IsIntUid(G(piece, "uid"), out double uid2) ? ctx.Piece(uid2) : null;
            var p = fresh != null && G(fresh, "kind") as string == "chess" ? fresh : piece;
            var rec = ctx.ChessRecord(G(p, "id") as string);
            return MetaBondsCore(p, rec, null, id => ctx.Gd.Item(id), id => ctx.Gd.Bond(id) != null);
        }

        /// <summary>
        /// 盟约三条来源的共用实现（比赛层 live 结果 / 记录上的 bonds / 装备授予 / 特质授予）。
        /// `live != null` 时直接返回它（比赛层已算好）。
        /// </summary>
        public static List<object> MetaBondsCore(Dictionary<string, object> piece, Dictionary<string, object> rec,
            List<string> live, Func<string, Dictionary<string, object>> itemRec, Func<string, bool> hasBond)
        {
            if (live != null) return live.Cast<object>().ToList();
            var bonds = new List<object>();
            if (G(rec, "bonds") is List<object> rb) bonds.AddRange(rb);
            return WithGrants(piece, bonds, rec, itemRec, hasBond);
        }

        static List<object> WithGrants(Dictionary<string, object> piece, List<object> bonds,
            Dictionary<string, object> rec, Func<string, Dictionary<string, object>> itemRec, Func<string, bool> hasBond)
        {
            // 0.4 的 metaBonds 只剩「变形同构体」一条腿；特质授予（grantsBonds）已从引擎与数据中移除。
            var items = L(G(piece, "items"));
            if (items.Count < 2) return bonds;
            var recs = items.Select(it => itemRec(G(it, "id") as string)).Where(r => r != null).ToList();
            if (!recs.Any(r => Json.Truthy(G(r, "canGiveBond")))) return bonds;
            var outp = new List<object>(bonds);
            foreach (var r in recs)
            {
                string give = G(r, "giveBondId") as string;
                if (!Json.Truthy(G(r, "canGiveBond")) && give != null && hasBond(give) && !outp.Contains(give))
                    outp.Add(give);
            }
            return outp;
        }

        /// <summary>棋盘上满足 pred 的棋子各自不同的 tier（按插入顺序）。</summary>
        public static List<object> DistinctTiers(ISupportMetaCtx ctx, Func<Dictionary<string, object>, bool> pred = null)
        {
            var tiers = new List<object>();
            foreach (var p in ctx.Board())
            {
                if (p == null || G(p, "kind") as string != "chess") continue;
                if (pred != null && !pred(p)) continue;
                object tier = G(p, "tier") ?? ctx.Gd.TierOf(G(p, "id") as string);
                if (!tiers.Contains(tier)) tiers.Add(tier);
            }
            return tiers;
        }

        public static Dictionary<string, object> BoardPieceAt(ISupportMetaCtx ctx, double row, double col)
        {
            foreach (var p in ctx.Board())
                if (p != null && KitShared.Num(G(p, "row"), double.NaN) == row && KitShared.Num(G(p, "col"), double.NaN) == col)
                    return p;
            return null;
        }

        /// <summary>棋盘上前方 k 格的棋子（沿 `p.dir`，默认 RIGHT = col + k）。</summary>
        public static Dictionary<string, object> FrontPiece(ISupportMetaCtx ctx, Dictionary<string, object> p, int k = 1)
        {
            if (p == null) return null;
            double row = KitShared.Num(G(p, "row"), double.NaN), col = KitShared.Num(G(p, "col"), double.NaN);
            if (double.IsNaN(row) || double.IsNaN(col) || Math.Floor(row) != row || Math.Floor(col) != col) return null;
            var cell = Dir.FrontOf((int)row, (int)col, G(p, "dir") as string, k);
            return BoardPieceAt(ctx, cell.r, cell.c);
        }

        public static Dictionary<string, object> BehindPiece(ISupportMetaCtx ctx, Dictionary<string, object> p, int k = 1)
            => FrontPiece(ctx, p, -k);
    }
}
