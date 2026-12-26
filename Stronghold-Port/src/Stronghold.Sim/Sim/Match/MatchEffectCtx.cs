// Stronghold.Sim / Match/MatchEffectCtx.cs
//
// 逐行移植自原工程 server/match/effectsMeta.js 的 `makeCtx`（第 627 批）——**读面 / 计数 / 经济 / 价格 / 消息 / 队友**：
//   * 基本信息：hook / source / playerId / seat / name / round / phase / modeId / difficulty / isSolo / isCoop /
//     data / gd / rng / log；
//   * 读 API：funds / lp / alive / bandId / teamMedicGranted / shopLevel / bond / bonds / bondActive / bondCount /
//     layers / board / hand / temp / piece / pieceAt / chessRecord / pieceBonds / garrisonsOf / stats / roundStats /
//     shopSlots；
//   * 计数：counter / setCounter / incCounter / mark / pieceCounter / incPieceCounter / pieceData / setPieceData；
//   * 经济：addFunds / addPendingFunds / spendFunds / grantFreeRefresh / addLp / addLayers；
//   * 价格（onPrice）：modifyPrice / setPrice（改 ev.price）；
//   * 消息：toast / ticker；队友：teammates / player。
// 棋子获得 / 效果 / 悬赏 / 选择那几组（grantChess / addEffect / addBounty …）属于下一批。
//
// C# 的建模与第 626 批的 preview 守卫层一致：ctx = 键值表，函数成员用 `Func<object[], object>`，
// 普通成员按值深拷贝（source / data / gd / rng 这类按原引用放）。预览路（第 6 个参数）最后经
// `MatchPreview.PreviewContext` 收紧成只读代理。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`makeCtx` 要读的一局（JS 的 `m` 里 ctx 用到的那几位）。</summary>
    public interface IMatchEffectCtxHost
    {
        int Round { get; }
        string Phase { get; }
        string ModeId { get; }
        string Difficulty { get; }
        bool IsSolo { get; }
        string RoomCode { get; }
        /// <summary>`m.rngMeta`。</summary>
        Rng RngMeta { get; }
        /// <summary>`m.gd`。</summary>
        IMatchGameData Gd { get; }
        /// <summary>`this.chessExcluded(rec)`（规程下本局盟约禁用）。</summary>
        bool ChessExcluded(Dictionary<string, object> rec) => false;
        bool TeamMedicGranted();
        void LogInfo(string message);
        List<MatchPlayerState> AlivePlayers();
        MatchPlayerState PlayerById(string playerId);
        void Toast(MatchPlayerState ps, string kind, object text);
        void TickerText(object text);

        // ---- 棋子 / 装备 / 效果 / 悬赏（第 628 批） ---------------------------------------------------------------
        /// <summary>`this.itemPool.canGain(id)`。</summary>
        bool ItemCanGain(string id);
        /// <summary>`this.itemPool.pick(rng, ids, weights)`（weights 为 null 时等权）。</summary>
        string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights);
        /// <summary>`this.pool` 的抽签面（`rollPool` 缺省抽源）。</summary>
        IMatchChessDrawPool DrawPool { get; }
        /// <summary>`this.dispatcher.triggerGarrisons(ps, piece, eventType, { asPiece, triggeredBy })`。</summary>
        int TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType,
            Dictionary<string, object> opts);
        /// <summary>`this.addBounty(ps, card)`。</summary>
        string AddBounty(MatchPlayerState ps, Dictionary<string, object> card);
        /// <summary>`this.offerBountyChoice(ps, cards, sourceItemId)`。</summary>
        Dictionary<string, object> OfferBountyChoice(MatchPlayerState ps, List<Dictionary<string, object>> cards,
            string sourceItemId);
        /// <summary>`this.tickerFor(key, args, { to })`。</summary>
        void TickerFor(string key, List<object> args, string toPlayerId);
        /// <summary>`this` 的表情面（`onGiftTicker` 用）。</summary>
        IEmoteMatch EmoteMatch { get; }
    }

    public static class MatchEffectCtx
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        static object Arg(object[] a, int i) => a != null && a.Length > i ? a[i] : null;
        static string ArgS(object[] a, int i) => Arg(a, i) as string;

        /// <summary>`finiteInt`：有限数 → 截断，否则 0。</summary>
        static double FiniteInt(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : Math.Truncate(n);
        }

        /// <summary>`{ ...obj }`：浅拷贝。</summary>
        static Dictionary<string, object> Shallow(Dictionary<string, object> d)
            => d == null ? null : new Dictionary<string, object>(d, StringComparer.Ordinal);

        /// <summary>`makeCtx(m, ps, source, hook, ev, preview)`。</summary>
        public static Dictionary<string, object> Make(IMatchEffectCtxHost m, MatchPlayerState ps,
            Dictionary<string, object> source, string hook, Dictionary<string, object> ev = null,
            MatchPreview.State preview = null)
        {
            var gd = ps.gd ?? m.Gd;
            var rng = preview != null ? preview.rng : m.RngMeta;
            var ctx = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hook"] = hook,
                ["source"] = source,
                ["playerId"] = ps.playerId,
                ["seat"] = (double)ps.seat,
                ["name"] = ps.name,
                ["round"] = (double)m.Round,
                ["phase"] = m.Phase,
                ["modeId"] = m.ModeId,
                ["difficulty"] = m.Difficulty,
                ["isSolo"] = m.IsSolo,
                ["isCoop"] = !m.IsSolo,
                ["data"] = (gd as MatchGameData)?.raw,
                ["gd"] = gd,
                ["rng"] = rng,
                ["log"] = (Func<object[], object>)(a =>
                {
                    m.LogInfo("[meta " + (m.RoomCode ?? "----") + "] " + ps.playerId + ": " + (Arg(a, 0) ?? ""));
                    return null;
                }),
            };

            // ---- 读 ---------------------------------------------------------------------------------------------
            ctx["funds"] = (Func<object[], object>)(_ => ps.funds);
            ctx["lp"] = (Func<object[], object>)(_ => ps.lp);
            ctx["alive"] = (Func<object[], object>)(_ => ps.alive);
            ctx["bandId"] = (Func<object[], object>)(_ => ps.bandId);
            ctx["teamMedicGranted"] = (Func<object[], object>)(_ => m.TeamMedicGranted());
            ctx["shopLevel"] = (Func<object[], object>)(_ => Num(Get(ps.shop, "level")));
            ctx["bond"] = (Func<object[], object>)(a => Shallow(Obj(ps.bonds, ArgS(a, 0))));
            ctx["bonds"] = (Func<object[], object>)(_ =>
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in ps.bonds)
                    if (kv.Value is Dictionary<string, object> b) outp[kv.Key] = Shallow(b);
                return outp;
            });
            ctx["bondActive"] = (Func<object[], object>)(a =>
                Obj(ps.bonds, ArgS(a, 0)) is Dictionary<string, object> b && Truthy(Get(b, "active")));
            ctx["bondCount"] = (Func<object[], object>)(a => Num(Get(Obj(ps.bonds, ArgS(a, 0)), "count")));
            ctx["layers"] = (Func<object[], object>)(a =>
                ps.layers.TryGetValue(ArgS(a, 0) ?? "", out var v) ? v : 0.0);
            ctx["board"] = (Func<object[], object>)(_ =>
                MatchBoard.BoardOrder(ps.board.Entries)
                    .Select(e => (object)ps.PieceView(e.piece, new[] { e.r, e.c })).ToList());
            ctx["hand"] = (Func<object[], object>)(_ => ps.hand.Select(p => (object)(p == null ? null : ps.PieceView(p))).ToList());
            ctx["temp"] = (Func<object[], object>)(_ => ps.temp.Select(p => (object)(p == null ? null : ps.PieceView(p))).ToList());
            ctx["piece"] = (Func<object[], object>)(a => PieceOf(ps, Arg(a, 0)));
            ctx["livePiece"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                return loc != null ? Obj(loc, "piece") : null;
            });
            ctx["pieceMeta"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                var piece = loc != null ? Obj(loc, "piece") : null;
                if (piece == null) return null;
                if (!(Get(piece, "meta") is Dictionary<string, object> meta))
                {
                    meta = new Dictionary<string, object>(StringComparer.Ordinal);
                    piece["meta"] = meta;
                }
                return meta;
            });
            ctx["pieceAt"] = (Func<object[], object>)(a =>
            {
                var r = Arg(a, 0);
                var c = Arg(a, 1);
                if (!MatchBoard.IsInteger(MatchBoard.JsNumber(r)) || !MatchBoard.IsInteger(MatchBoard.JsNumber(c))) return null;
                var p = ps.board.Get(MatchBoard.TileKey(r, c));
                return p == null ? null : ps.PieceView(p, new[] { MatchBoard.JsNumber(r), MatchBoard.JsNumber(c) });
            });
            ctx["chessRecord"] = (Func<object[], object>)(a => gd?.Chess(ArgS(a, 0)));
            // 规程 指令：投机骰子等装备开出指令替换草稿
            ctx["openSkillChangeDraft"] = (Func<object[], object>)(a =>
                MatchBandCommands.OpenSkillChangeDraft(ps, ArgS(a, 0), rng));
            ctx["pieceBonds"] = (Func<object[], object>)(a =>
            {
                var uid = Num(Arg(a, 0), double.NaN);
                var fallback = Arg(a, 1) as Dictionary<string, object>;
                var loc = ps.Find(uid);
                var piece = loc != null ? Obj(loc, "piece")
                    : Get(source, "piece") is Dictionary<string, object> sp && Num(Get(sp, "uid"), double.NaN) == uid ? sp
                    : fallback != null && Num(Get(fallback, "uid"), double.NaN) == uid ? fallback : null;
                return piece != null && Equals(Get(piece, "kind"), "chess")
                    ? MatchBondsMeta.PieceBonds(gd, piece, ps.m?.Rules).Cast<object>().ToList()
                    : new List<object>();
            });
            ctx["garrisonsOf"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                if (loc == null) return new List<object>();
                var piece = Obj(loc, "piece");
                if (!Equals(Get(piece, "kind"), "chess")) return new List<object>();
                var rec = gd?.Chess(Get(piece, "id") as string);
                if (rec == null) return new List<object>();
                var listed = ps.PieceGarrisonIds(piece);
                var ids = listed != null ? listed.Cast<object>().ToList()
                    : (Get(rec, "garrisonIds") as List<object> ?? new List<object>());
                var outp = new List<object>();
                foreach (var raw in ids)
                {
                    var g = gd.Garrison(raw as string);
                    if (g == null) continue;
                    outp.Add(KitShared.M(
                        "garrisonId", Get(g, "garrisonId"), "effectKey", Get(g, "effectKey"),
                        "eventType", Get(g, "eventType"),
                        "bb", Obj(g, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", Obj(g, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "desc", Get(g, "desc") as string ?? ""));
                }
                return outp;
            });
            ctx["stats"] = (Func<object[], object>)(_ => Shallow(ps.stats));
            ctx["roundStats"] = (Func<object[], object>)(_ => Shallow(ps.roundStats));
            ctx["shopSlots"] = (Func<object[], object>)(_ =>
                (Arr(Get(ps.shop, "slots")) ?? new List<object>()).Select(s => (object)(s is Dictionary<string, object> sl
                    ? KitShared.M("kind", Get(sl, "kind"), "id", Get(sl, "id"), "basePrice", Get(sl, "basePrice"),
                        "sold", Truthy(Get(sl, "sold")), "frozen", Truthy(Get(sl, "frozen")))
                    : null)).ToList());

            // ---- 计数（玩家作用域，持久） -------------------------------------------------------------------------
            ctx["counter"] = (Func<object[], object>)(a => CounterOf(ps, ArgS(a, 0)));
            ctx["setCounter"] = (Func<object[], object>)(a =>
            {
                var k = ArgS(a, 0);
                double v = MatchBoard.JsNumber(Arg(a, 1));
                if (k != null && !double.IsNaN(v) && !double.IsInfinity(v)) ps.counters[k] = v;
                return Num(Get(ps.counters, k));
            });
            ctx["incCounter"] = (Func<object[], object>)(a =>
            {
                var k = ArgS(a, 0);
                double n = a != null && a.Length > 1 ? MatchBoard.JsNumber(a[1]) : 1.0;
                if (k == null || double.IsNaN(n) || double.IsInfinity(n)) return 0.0;
                double prev = CounterOf(ps, k);
                ps.counters[k] = prev + n;
                return prev + n;
            });
            ctx["pieceCounter"] = (Func<object[], object>)(a =>
                Counted(ps, source, Num(Arg(a, 0), double.NaN)) is Dictionary<string, object> p
                    ? ps.PieceRoundCount(p, ArgS(a, 1)) : 0.0);
            ctx["incPieceCounter"] = (Func<object[], object>)(a =>
                Counted(ps, source, Num(Arg(a, 0), double.NaN)) is Dictionary<string, object> p
                    ? ps.BumpPieceRoundCount(p, ArgS(a, 1), a != null && a.Length > 2 ? Num(a[2], 1) : 1) : 0.0);

            // ---- 经济 -------------------------------------------------------------------------------------------
            ctx["addFunds"] = (Func<object[], object>)(a => ps.AddFunds(FiniteInt(Arg(a, 0))));
            ctx["addPendingFunds"] = (Func<object[], object>)(a =>
            {
                double v = FiniteInt(Arg(a, 0));
                if (v > 0) { ps.pendingFunds += v; ps.Dirty(); }
                return v > 0 ? v : 0.0;
            });
            ctx["spendFunds"] = (Func<object[], object>)(a =>
            {
                double v = FiniteInt(Arg(a, 0));
                if (!ps.Spend(v)) return false;
                ps.AfterSpend(v, "effect");
                return true;
            });
            ctx["grantFreeRefresh"] = (Func<object[], object>)(a =>
            {
                double v = a != null && a.Length > 0 ? FiniteInt(a[0]) : 1;
                if (v > 0)
                {
                    ps.shop["freeRefreshes"] = Num(Get(ps.shop, "freeRefreshes")) + v;
                    ps.Dirty();
                }
                return Num(Get(ps.shop, "freeRefreshes"));
            });
            // 规程：一次特殊刷新（下一次摇商店出现 count 名该盟约棋子）
            ctx["grantBondRefresh"] = (Func<object[], object>)(a =>
            {
                string bond = ArgS(a, 0);
                double n = FiniteInt(Arg(a, 1));
                if (!(n > 0) || string.IsNullOrEmpty(bond) || gd?.Bond(bond) == null) return 0.0;
                if (!(Get(ps.shop, "bondRefresh") is List<object> list))
                {
                    list = new List<object>();
                    ps.shop["bondRefresh"] = list;
                }
                list.Add(KitShared.M("bond", bond, "count", n));
                ps.Dirty();
                return n;
            });
            // 规程：本场临时层数（仅在 onBattleResult 派发期间有值）
            ctx["tempLayers"] = (Func<object[], object>)(a =>
            {
                string bond = ArgS(a, 0);
                return ps.tempLayers != null && bond != null && ps.tempLayers.TryGetValue(bond, out var v) ? v : 0.0;
            });
            ctx["convertTempLayers"] = (Func<object[], object>)(a =>
            {
                string bond = ArgS(a, 0);
                double n = Num(Arg(a, 1));
                if (ps.tempLayers == null || string.IsNullOrEmpty(bond) || !(n > 0) || double.IsInfinity(n)) return 0.0;
                double have = ps.tempLayers.TryGetValue(bond, out var hv) ? hv : 0;
                if (!(have > 0)) return 0.0;
                double take = Math.Min(Math.Floor(have), Math.Floor(n));
                if (!(take > 0)) return 0.0;
                double left = have - take;
                if (left > 0) ps.tempLayers[bond] = left;
                else ps.tempLayers.Remove(bond);
                return take;
            });
            ctx["sellPrice"] = (Func<object[], object>)(a =>
            {
                double uid = Num(Arg(a, 0));
                var loc = ps.Find(uid);
                var piece = loc != null ? Obj(Get(loc, "piece")) : null;
                if (piece == null && source != null && Num(Get(Obj(Get(source, "piece")), "uid"), double.NaN) == uid)
                    piece = Obj(Get(source, "piece"));
                if (piece == null) return 0.0;
                double ov = Num(Get(Obj(Get(piece, "meta")), "sellPrice"), double.NaN);
                return !double.IsNaN(ov) ? ov : gd.SellPrice(KitShared.Get(piece, "id") as string);
            });
            ctx["unequipDirect"] = (Func<object[], object>)(a => ps.UnequipDirect(Num(Arg(a, 0))));

            // ---- 价格（只有 onPrice；等价于直接写 ev.price） -------------------------------------------------------
            ctx["modifyPrice"] = (Func<object[], object>)(a =>
            {
                if (hook == "onPrice" && ev != null && IsFiniteNum(Arg(a, 0)))
                    ev["price"] = Math.Max(0, Num(Get(ev, "price")) + Num(Arg(a, 0)));
                return ev != null ? Get(ev, "price") : null;
            });
            ctx["setPrice"] = (Func<object[], object>)(a =>
            {
                if (hook == "onPrice" && ev != null && IsFiniteNum(Arg(a, 0)))
                    ev["price"] = Math.Max(0, Num(Arg(a, 0)));
                return ev != null ? Get(ev, "price") : null;
            });

            // ---- 盟约层数 ---------------------------------------------------------------------------------------
            ctx["addLayers"] = (Func<object[], object>)(a =>
            {
                var opts = Arg(a, 2) as Dictionary<string, object>;
                bool requireActive = Truthy(Get(opts, "requireActive"));
                string reason = Get(opts, "reason") as string;
                if (string.IsNullOrEmpty(reason)) reason = Get(source, "key") as string ?? "";
                return ps.AddLayers(ArgS(a, 0), Num(Arg(a, 1)), requireActive, reason);
            });

            // ---- 棋子 -------------------------------------------------------------------------------------------
            ctx["grantChess"] = (Func<object[], object>)(a =>
            {
                if (!ps.alive) return null;
                string id = ArgS(a, 0);
                var o = Arg(a, 1) as Dictionary<string, object>;
                if (Truthy(Get(o, "golden"))) id = gd.GoldenIdOf(id) ?? id;
                if (gd.Chess(id) == null) return null;
                var baseId = gd.BaseIdOf(id);
                // 池里没有空余副本就不发（自选件用玩家自己的库存）
                var pool = ps.PoolOf(baseId);
                if (!Equals(Get(o, "requirePool"), false) && pool != null && pool.Has(baseId) && pool.Left(baseId) < 1)
                    return null;
                var p = ps.AcquireChess(id, Get(o, "source") as string ?? Get(source, "key") as string ?? "effect",
                    Truthy(Get(o, "toTemp")), !Equals(Get(o, "fromPool"), false));
                if (p != null && !Equals(Get(o, "toast"), false))
                {
                    var rec = gd.Chess(KitShared.Get(p, "id") as string);
                    var name = Get(rec, "name") as string;
                    if (!string.IsNullOrEmpty(name))
                    {
                        var who = GrantSpeaker(gd, source);
                        m.Toast(ps, "info", who != null
                            ? I18n.Msg("{who}：获得{name}", KitShared.M("who", I18n.Dn(who), "name", I18n.Dn(name)))
                            : I18n.Msg("获得{name}", KitShared.M("name", I18n.Dn(name))));
                    }
                }
                return p == null ? null : ps.PieceView(p);
            });
            ctx["grantItem"] = (Func<object[], object>)(a =>
            {
                string id = ArgS(a, 0);
                var o = Arg(a, 1) as Dictionary<string, object>;
                if (!ps.alive || gd.Item(id) == null) return null;
                var p = ps.AcquireItem(id,
                    Get(o, "source") as string ?? Get(source, "key") as string ?? "effect",
                    Truthy(Get(o, "toTemp")), silent: false, deferMerge: ps._deferItemMerge > 0,
                    requirePool: !Equals(Get(o, "requirePool"), false));
                return p == null ? null : ps.PieceView(p);
            });
            ctx["rollChess"] = (Func<object[], object>)(a =>
            {
                var o = Arg(a, 0) as Dictionary<string, object>;
                bool Filter(string id)
                {
                    if (Get(o, "bond") is string bond)
                    {
                        var c = gd.Chess(id);
                        if (c == null || !(Get(c, "bonds") is List<object> list) || !list.Contains(bond)) return false;
                    }
                    object f = Get(o, "filter");
                    if (f is Func<string, bool> fs) return fs(id);
                    if (f is Func<object[], object> fa) return Truthy(fa(new object[] { id }));
                    if (f is Delegate d) return Truthy(d.DynamicInvoke(id));
                    return true;
                }
                IMatchChessDrawPool src = ps.MainPoolHook != null
                    ? (IMatchChessDrawPool)new DrawPoolAdapter(ps.MainPoolHook())
                    : m.DrawPool;
                if (src == null) return null;
                int maxTier = IsIntNum(Get(o, "maxTier")) ? (int)Num(Get(o, "maxTier")) : 6;
                var extra = ps.DiyStockEntries();
                // 显式标记的隐藏普通形态可以绕过商店等级门槛（效应层 rollChess 的 tierExemptChess）。
                // [ASSUMED] 混合候选沿用按阶级的副本权重；官方没有公布权重。
                if (Get(o, "tierExemptChess") is List<object> exemptIds)
                {
                    var list = extra != null
                        ? new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>(extra)
                        : new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
                    foreach (var raw in exemptIds.OfType<string>().Distinct())
                    {
                        var rec = gd.Chess(raw);
                        if (!Truthy(Get(rec, "recruitTierExempt")) || !Truthy(Get(rec, "isHidden"))
                            || Truthy(Get(rec, "isGolden")) || Truthy(Get(rec, "isDiy"))) continue;
                        if (ps.m?.MainPool != null && ps.m.MainPool.Has(raw)) continue;
                        if (ps.m == null || ps.m.ChessExcluded(rec)) continue;
                        int left = gd.PoolCopies(raw);
                        if (left <= 0) continue;
                        list.Add(new KeyValuePair<string, MatchPool.SharedPool.Entry>(raw,
                            new MatchPool.SharedPool.Entry { cap = left, left = left, tier = maxTier }));
                    }
                    extra = list;
                }
                return src.Roll(rng, new MatchPool.SharedPool.RollOpts
                {
                    maxTier = maxTier,
                    tier = IsIntNum(Get(o, "tier")) ? (int?)Num(Get(o, "tier")) : null,
                    filter = (id, e) => Filter(id),
                    extra = extra,
                    ignoreCounts = Equals(Get(o, "ignoreCounts"), true),
                });
            });
            var rollHost = new RollHost(m, rng);
            ctx["rollItem"] = (Func<object[], object>)(a => MatchSpDraft.RollItemId(rollHost, RollItemOf(Arg(a, 0))));
            ctx["rollPool"] = (Func<object[], object>)(a =>
                MatchSpDraft.RollPool(rollHost, ArgS(a, 0), RollPoolOf(Arg(a, 1), ps, gd)));
            ctx["triggerGarrisons"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                var piece = Obj(loc, "piece");
                string eventType = ArgS(a, 1);
                if (loc == null || !Equals(Get(piece, "kind"), "chess") || eventType == null) return 0.0;
                var o = Arg(a, 2) as Dictionary<string, object>;
                object asUid = Get(o, "asUid");
                var asLoc = asUid != null ? ps.Find(Num(asUid, double.NaN)) : null;
                if (asUid != null && (asLoc == null || !Equals(Get(Obj(asLoc, "piece"), "kind"), "chess"))) return 0.0;
                return (double)m.TriggerGarrisons(ps, piece, eventType, KitShared.M(
                    "asPiece", asLoc != null ? Obj(asLoc, "piece") : null,
                    "triggeredBy", Get(source, "key")));
            });
            ctx["promote"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                return loc != null && ps.Promote(Obj(loc, "piece"));
            });
            ctx["transform"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                if (loc == null || !Equals(Get(Obj(loc, "piece"), "kind"), "chess")) return null;
                var p = ps.TransformChess(Obj(loc, "piece"), ArgS(a, 1));
                return p == null ? null : ps.PieceView(p);
            });
            ctx["upgradeItem"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                return loc != null && Equals(Get(Obj(loc, "piece"), "kind"), "item") && ps.UpgradeItem(Obj(loc, "piece"));
            });
            ctx["equipDirect"] = (Func<object[], object>)(a =>
            {
                var il = ps.Find(Num(Arg(a, 0), double.NaN));
                var cl = ps.Find(Num(Arg(a, 1), double.NaN));
                if (il == null || !Equals(Get(Obj(il, "piece"), "kind"), "item") || Equals(Get(il, "area"), "equipped")
                    || cl == null || !Equals(Get(Obj(cl, "piece"), "kind"), "chess") || Equals(Get(cl, "area"), "equipped"))
                    return false;
                ps.Detach(il);
                ps.Attach(Obj(cl, "piece"), Obj(il, "piece"));
                ps.CheckItemMerges();
                ps.Recompute();
                return true;
            });
            ctx["destroyPiece"] = (Func<object[], object>)(a =>
            {
                var loc = ps.Find(Num(Arg(a, 0), double.NaN));
                if (loc == null) return false;
                ps.Detach(loc);
                var piece = Obj(loc, "piece");
                if (Equals(Get(piece, "kind"), "chess"))
                {
                    ps.RemoveTokensOf(Num(Get(piece, "uid")));
                    var items = KitShared.Get(piece, "items") as List<object> ?? new List<object>();
                    var lost = new List<Dictionary<string, object>>();
                    foreach (var raw in items)
                        if (raw is Dictionary<string, object> it && ps.Stow(it, allowTemp: true) == null) lost.Add(it);
                    piece["items"] = new List<object>();
                    ps.ReturnCopies(piece);
                    ps.CheckItemMerges();
                    foreach (var it in lost) ps.ReleaseItemStock(it);
                }
                else if (Equals(Get(piece, "kind"), "item")) ps.ReleaseItemStock(piece);
                ps.Recompute();
                return true;
            });
            ctx["offerChess"] = (Func<object[], object>)(a =>
            {
                var o = Arg(a, 1) as Dictionary<string, object>;
                var ids = (Arg(a, 0) as List<object>)?.OfType<string>().ToList() ?? new List<string>();
                var src = Get(o, "source") as string ?? Get(source, "key") as string ?? "effect";
                int? tier = IsIntNum(Get(o, "tier")) ? (int?)Num(Get(o, "tier")) : null;
                var label = Get(o, "label") as string ?? MatchEffectsMeta.OfferLabel(gd, source);
                int? picks = IsIntNum(Get(o, "picks")) ? (int?)Num(Get(o, "picks")) : null;
                return ps.PushRewardOffer(src, tier, ids, label, picks) != null;
            });
            ctx["offerItems"] = (Func<object[], object>)(a =>
            {
                var o = Arg(a, 1) as Dictionary<string, object>;
                var ids = (Arg(a, 0) as List<object>)?.OfType<string>().ToList() ?? new List<string>();
                var src = Get(o, "source") as string ?? Get(source, "key") as string ?? "effect";
                int? tier = IsIntNum(Get(o, "tier")) ? (int?)Num(Get(o, "tier")) : null;
                var label = Get(o, "label") as string ?? MatchEffectsMeta.OfferLabel(gd, source);
                int? picks = IsIntNum(Get(o, "picks")) ? (int?)Num(Get(o, "picks")) : null;
                return ps.PushItemOffer(ids, src, tier, label, picks) != null;
            });
            ctx["setShopSlot"] = (Func<object[], object>)(a =>
            {
                double idx = Num(Arg(a, 0), double.NaN);
                var slots = KitShared.Get(ps.shop, "slots") as List<object>;
                if (!IsIntNum(idx) || idx < 0 || slots == null || idx >= slots.Count) return false;
                var slot = Arg(a, 1) as Dictionary<string, object>;
                if (slot == null) { slots[(int)idx] = null; ps.Dirty(); return true; }
                string kind = Equals(Get(slot, "kind"), "item") ? "item" : "chess";
                string id = Get(slot, "id") as string;
                if (kind == "chess")
                {
                    var rec = gd.Chess(id);
                    if (rec == null || ps.m == null || ps.m.ChessExcluded(rec)) return false;
                }
                else if (gd.Item(id) == null) return false;
                double basePrice = IsFiniteNum(Get(slot, "price"))
                    ? Math.Max(0, Math.Truncate(Num(Get(slot, "price"))))
                    : kind == "chess" ? gd.ChessPrice(id) : gd.ItemPrice(id);
                // 整店冻结时放进去的卡也一起冻结（显式 frozen 优先）
                bool frozen = Get(slot, "frozen") != null
                    ? Truthy(Get(slot, "frozen")) : Truthy(Get(ps.shop, "frozen"));
                slots[(int)idx] = KitShared.M("kind", kind, "id", id, "basePrice", basePrice,
                    "frozen", frozen, "sold", false);
                ps.Dirty();
                return true;
            });
            ctx["addDeployCap"] = (Func<object[], object>)(a =>
            {
                ps.deployCapBonus += (int)FiniteInt(Arg(a, 0));
                ps.Dirty();
                return (double)ps.DeployCap;
            });
            ctx["setDeployCapAtLeast"] = (Func<object[], object>)(a =>
            {
                int v = (int)FiniteInt(Arg(a, 0));
                if (v > ps.deployCapMin)
                {
                    ps.deployCapMin = (int)Math.Min(v, 12);
                    ps.Dirty();
                }
                return (double)ps.DeployCap;
            });
            ctx["setBondCountBonus"] = (Func<object[], object>)(a =>
            {
                var id = ArgS(a, 0);
                object n = Arg(a, 1);
                if (gd.Bond(id) != null && IsIntNum(n))
                {
                    ps.bondCountBonus[id] = Num(n);
                    ps.Recompute();
                }
                return null;
            });
            ctx["setDeviceActive"] = (Func<object[], object>)(a =>
            {
                if (ArgS(a, 0) is string alias)
                {
                    ps.deviceOverrides[alias] = Truthy(Arg(a, 1));
                    ps.InvalidateDeployMap();
                    ps.Dirty();
                }
                return null;
            });
            ctx["setTileOverride"] = (Func<object[], object>)(a =>
            {
                object r = Arg(a, 0), c = Arg(a, 1);
                string cls = ArgS(a, 2);
                if (IsIntNum(r) && IsIntNum(c) && (cls == "melee" || cls == "ranged" || cls == "none"))
                {
                    ps.tileOverrides[MatchBoard.TileKey(r, c)] = cls;
                    ps.InvalidateDeployMap();
                    ps.Dirty();
                }
                return null;
            });

            // ---- 效果（EffectRef） ------------------------------------------------------------------------------
            ctx["addEffect"] = (Func<object[], object>)(a =>
            {
                var r = Arg(a, 0) as Dictionary<string, object>;
                var id = Get(r, "id") as string;
                if (id == null) return null;
                var existing = ps.effects.FirstOrDefault(e => Equals(Get(e, "id"), id));
                if (existing != null)
                {
                    foreach (var kv in r) existing[kv.Key] = kv.Value;
                    ps.Dirty();
                    return existing;
                }
                var e = new Dictionary<string, object>(StringComparer.Ordinal) { ["iconKind"] = "choice", ["battle"] = true };
                foreach (var kv in r) e[kv.Key] = kv.Value;
                ps.effects.Add(e);
                ps.Dirty();
                return e;
            });
            ctx["removeEffect"] = (Func<object[], object>)(a =>
            {
                var id = ArgS(a, 0);
                int i = ps.effects.FindIndex(e => Equals(Get(e, "id"), id));
                if (i < 0) return false;
                ps.effects.RemoveAt(i);
                ps.Dirty();
                return true;
            });
            ctx["effect"] = (Func<object[], object>)(a =>
                ps.effects.FirstOrDefault(e => Equals(Get(e, "id"), ArgS(a, 0))));
            ctx["setEffectCounter"] = (Func<object[], object>)(a =>
            {
                var e = ps.effects.FirstOrDefault(x => Equals(Get(x, "id"), ArgS(a, 0)));
                if (e == null) return false;
                e["counter"] = Arg(a, 1);
                ps.Dirty();
                return true;
            });

            // ---- 悬赏 / 选择 ------------------------------------------------------------------------------------
            ctx["addBounty"] = (Func<object[], object>)(a => m.AddBounty(ps, Arg(a, 0) as Dictionary<string, object>));
            ctx["offerBountyChoice"] = (Func<object[], object>)(a =>
                m.OfferBountyChoice(ps,
                    (Arg(a, 0) as List<object>)?.OfType<Dictionary<string, object>>().ToList() ?? new List<Dictionary<string, object>>(),
                    ArgS(a, 1)));

            // ---- 消息 -------------------------------------------------------------------------------------------
            ctx["toast"] = (Func<object[], object>)(a =>
            {
                var text = Arg(a, 0);
                m.Toast(ps, ArgS(a, 1) ?? "info", text is Dictionary<string, object> ? text : Convert.ToString(text, System.Globalization.CultureInfo.InvariantCulture));
                return null;
            });
            ctx["ticker"] = (Func<object[], object>)(a =>
            {
                var text = Arg(a, 0);
                m.TickerText(text is Dictionary<string, object> ? text : Convert.ToString(text, System.Globalization.CultureInfo.InvariantCulture));
                return null;
            });
            ctx["giftTicker"] = (Func<object[], object>)(a =>
            {
                string chessId = ArgS(a, 1);
                var c = gd?.Chess(chessId);
                var shown = c != null && ps.FieldRecord(c) != null ? ps.FieldRecord(c) : c;
                var shownName = Get(shown, "name") as string ?? chessId ?? "";
                m.TickerFor("CHAR_GIFT",
                    new List<object> { Convert.ToString(Arg(a, 0), System.Globalization.CultureInfo.InvariantCulture) ?? "", shownName },
                    ps.playerId);
                if (m.EmoteMatch != null) MatchBotEmotes.OnGiftTicker(m.EmoteMatch, ps, ArgS(a, 2));
                return null;
            });

            // ---- 队友 -------------------------------------------------------------------------------------------
            ctx["teammates"] = (Func<object[], object>)(_ =>
                m.AlivePlayers().Where(p => p != null && p.playerId != ps.playerId)
                    .Select(p => (object)Make(m, p, source, hook, null, preview)).ToList());
            ctx["player"] = (Func<object[], object>)(a =>
            {
                var p = m.PlayerById(ArgS(a, 0));
                return p != null && p.alive ? Make(m, p, source, hook, null, preview) : null;
            });

            if (preview == null) return ctx;
            // 预览：同样的守卫 + 预览自己的 rng / 数据视图；teammates / player 换成预览里的那份棋手状态。
            Dictionary<string, object> ForPlayer(MatchPlayerState p)
                => Make(m, preview.players != null && preview.players.TryGetValue(p.playerId, out var pp) ? pp : p,
                    source, hook, null, preview);
            return MatchPreview.PreviewContext(ctx, preview,
                _ => m.AlivePlayers().Where(p => p != null && p.playerId != ps.playerId)
                    .Select(p => (object)ForPlayer(p)).ToList(),
                a =>
                {
                    var p = m.PlayerById(ArgS(a, 0));
                    return p != null && p.alive ? ForPlayer(p) : null;
                });
        }

        static bool IsFiniteNum(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return !double.IsNaN(n) && !double.IsInfinity(n);
        }

        /// <summary>`Number.isInteger`。</summary>
        static bool IsIntNum(object v) => v is double d && MatchBoard.IsInteger(d);

        /// <summary>`grantSpeaker(gd, source)`：策略效果名 / 装备名 / 特质干员名 / 机变卡名。</summary>
        static string GrantSpeaker(IMatchGameData gd, Dictionary<string, object> source)
        {
            var label = MatchEffectsMeta.OfferLabel(gd, source);
            if (!string.IsNullOrEmpty(label)) return label;
            if (Equals(Get(source, "kind"), "choice") && Get(source, "card") is Dictionary<string, object> card)
                return Get(card, "name") as string;
            return null;
        }

        /// <summary>`rollItem(opts)` 的实参。</summary>
        static RollItemOptions RollItemOf(object raw)
        {
            var o = raw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            return new RollItemOptions
            {
                pool = Get(o, "pool") as string,
                tier = IsIntNum(Get(o, "tier")) ? Num(Get(o, "tier")) : (double?)null,
                minTier = IsIntNum(Get(o, "minTier")) ? Num(Get(o, "minTier")) : (double?)null,
                maxTier = IsIntNum(Get(o, "maxTier")) ? Num(Get(o, "maxTier")) : 6,
                shopLevel = IsFiniteNum(Get(o, "shopLevel")) ? Num(Get(o, "shopLevel")) : 6,
                exclude = (Get(o, "exclude") as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
            };
        }

        /// <summary>`rollPool(poolId, opts)` 的实参（shopLevel / extra / chessOf / pool 先填，用户 opts 覆盖）。</summary>
        static RollPoolOptions RollPoolOf(object raw, MatchPlayerState ps, IMatchGameData gd)
        {
            var o = raw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = new RollPoolOptions
            {
                shopLevel = Num(Get(ps.shop, "level")),
                extra = ps.DiyStockEntries(),
                chessOf = id => gd?.Chess(id),
                pool = ps.MainPoolHook != null
                    ? new DrawPoolAdapter(ps.MainPoolHook())
                    : (ps.m?.Pool != null ? new DrawPoolAdapter(ps.m.Pool) : null),
                exclude = new List<string>(),
            };
            if (IsFiniteNum(Get(o, "shopLevel"))) outp.shopLevel = Num(Get(o, "shopLevel"));
            if (Get(o, "chessOf") is Func<string, Dictionary<string, object>> chessOf) outp.chessOf = chessOf;
            if (Get(o, "exclude") is List<object> ex) outp.exclude = ex.OfType<string>().ToList();
            return outp;
        }

        /// <summary>`SharedPool` → `IMatchChessDrawPool`（JS 里两者是同一个对象）。</summary>
        sealed class DrawPoolAdapter : IMatchChessDrawPool
        {
            readonly MatchPool.SharedPool _p;
            public DrawPoolAdapter(MatchPool.SharedPool p) { _p = p; }
            public bool Has(string baseId) => _p.Has(baseId);
            public int Left(string baseId) => _p.Left(baseId);
            public string Roll(Rng rng, MatchPool.SharedPool.RollOpts opts) => _p.Roll(rng, opts);
        }

        /// <summary>预览自己的 rng 的那份抽签宿主（`Object.assign(Object.create(m), { rngMeta: rng })`）。</summary>
        sealed class RollHost : IMatchSpRollHost
        {
            readonly IMatchEffectCtxHost _m;
            readonly Rng _rng;
            public RollHost(IMatchEffectCtxHost m, Rng rng) { _m = m; _rng = rng; }
            public IMatchGameData Gd => _m.Gd;
            public Rng RngMeta => _rng;
            public bool ItemCanGain(string id) => _m.ItemCanGain(id);
            public string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights)
                => _m.PickItem(rng, ids, weights);
            public IMatchChessDrawPool Pool => _m.DrawPool;
            public bool ChessExcluded(Dictionary<string, object> rec) => _m.ChessExcluded(rec);
        }

        /// <summary>`(ps.counters[k] ?? 0)`：只认有限数。</summary>
        static double CounterOf(MatchPlayerState ps, string k)
            => IsFiniteNum(Get(ps.counters, k)) ? Num(Get(ps.counters, k)) : 0;

        /// <summary>
        /// `counted(uid)`：持有的那枚棋子；或这次刷新里刚被合成消耗掉的 source 副本（它同样经历了刷新）。
        /// </summary>
        static Dictionary<string, object> Counted(MatchPlayerState ps, Dictionary<string, object> source, double uid)
        {
            var loc = ps.Find(uid);
            if (loc != null) return Obj(loc, "piece");
            var p = Obj(source, "piece");
            return p != null && Num(Get(p, "uid"), double.NaN) == uid && Get(p, "mergedInto") != null ? p : null;
        }

        /// <summary>`ctx.piece(uid)`：持有棋子 + area / holderUid / idx / row / col。</summary>
        static Dictionary<string, object> PieceOf(MatchPlayerState ps, object uidRaw)
        {
            var loc = ps.Find(Num(uidRaw, double.NaN));
            if (loc == null) return null;
            var piece = Obj(loc, "piece");
            string area = Get(loc, "area") as string;
            var v = area == "board"
                ? ps.PieceView(piece, MatchBoard.ParseKey(Get(loc, "key") as string))
                : ps.PieceView(piece);
            v["area"] = area;
            v["holderUid"] = Get(Obj(loc, "holder"), "uid");
            if (area == "hand" || area == "temp") v["idx"] = Get(loc, "idx");
            return v;
        }
    }
}
