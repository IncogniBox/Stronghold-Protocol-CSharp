// Stronghold.Sim.Parity / MatchEffectCtxParity.cs
//
// server/match/effectsMeta.js 的 makeCtx 对拍（第 627 批）：
// 读面 / 计数 / 经济 / 价格 / 消息 / 队友（预览守卫复用第 626 批的 MatchPreview）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class EffectDrawPool : IMatchChessDrawPool
    {
        public MatchPool.SharedPool p;
        public bool Has(string baseId) => p.Has(baseId);
        public int Left(string baseId) => p.Left(baseId);
        public string Roll(Rng rng, MatchPool.SharedPool.RollOpts opts) => p.Roll(rng, opts);
    }

    sealed class EffectCtxHost : IMatchEffectCtxHost, IMatchHost
    {
        public MatchGameData Gd;
        public int Round => 7;
        public string Phase => "PREP";
        public string ModeId => "mode_multi_hard";
        public string Difficulty => "HARD";
        public bool IsSolo => false;
        public string RoomCode => "TEST";
        public Rng RngMeta { get; set; } = Rng.Create(5);
        IMatchGameData IMatchEffectCtxHost.Gd => Gd;
        public bool TeamMedicGranted() => true;
        public readonly List<string> Logs = new List<string>();
        public void LogInfo(string message) => Logs.Add(message);
        public readonly List<MatchPlayerState> Players = new List<MatchPlayerState>();
        public List<MatchPlayerState> AlivePlayers() => Players.Where(p => p != null && p.alive).ToList();
        public MatchPlayerState PlayerById(string playerId) => Players.FirstOrDefault(p => p != null && p.playerId == playerId);
        public readonly List<object> Toasts = new List<object>();
        public void Toast(MatchPlayerState ps, string kind, object text)
            => Toasts.Add(new List<object> { ps.playerId, kind, text });
        public readonly List<object> Tickers = new List<object>();
        public void TickerText(object text) => Tickers.Add(text);

        // ---- 棋子 / 装备 / 效果 / 悬赏 ---------------------------------------------------------------------------
        public MatchPool.SharedItemPool itemPool;
        public MatchPool.SharedPool piecePool;
        /// <summary>`m.pool`：副本归属（PoolOf）与抽签共用的共享池。</summary>
        public MatchPool.SharedPool MainPool => piecePool;
        public IMatchChessDrawPool DrawPool { get; set; }
        public bool ItemCanGain(string id) => itemPool.CanGain(id);
        public string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights)
            => itemPool.Pick(rng, ids, weights);
        public readonly List<object> GarrisonCalls = new List<object>();
        public int TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType,
            Dictionary<string, object> opts)
        {
            GarrisonCalls.Add(new List<object>
            {
                ps.playerId, KitShared.Get(piece, "uid"), eventType,
                KitShared.Get(KitShared.Get(opts, "asPiece"), "uid"), KitShared.Get(opts, "triggeredBy"),
            });
            return 2;
        }
        public readonly List<object> BountyCalls = new List<object>();
        public string AddBounty(MatchPlayerState ps, Dictionary<string, object> card)
        {
            BountyCalls.Add(new List<object> { ps.playerId, card });
            return "bounty_x";
        }
        public readonly List<object> OfferBCalls = new List<object>();
        public Dictionary<string, object> OfferBountyChoice(MatchPlayerState ps, List<Dictionary<string, object>> cards,
            string sourceItemId)
        {
            OfferBCalls.Add(new List<object> { ps.playerId, cards.Cast<object>().ToList(), sourceItemId });
            return KitShared.M("ok", true, "tag", "ob");
        }
        public readonly List<object> TickerFors = new List<object>();
        public void TickerFor(string key, List<object> args, string toPlayerId)
            => TickerFors.Add(new List<object> { key, args, toPlayerId });
        public IEmoteMatch EmoteMatch => null;

        // ---- IMatchHost 的其余默认面（PlayerState 构造 / recompute 用） --------------------------------------------
        public int NextUid() => 100;
        IItemPool IMatchHost.ItemPool => itemPool;
        public MatchPool.SharedPool Pool => piecePool;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchEffectCtx(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"), ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"), ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"), ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"), ["garrisons"] = Load("garrisons.json"),
            ["choices"] = Load("choices.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var host = new EffectCtxHost { Gd = gd };
        host.piecePool = new MatchPool.SharedPool(gd);
        host.itemPool = new MatchPool.SharedItemPool(gd, () => Enumerable.Empty<IMatchOwner>());
        host.DrawPool = new EffectDrawPool { p = host.piecePool };

        double uid = 1;
        Dictionary<string, object> Piece(string id, string kind = "chess")
            => KitShared.M("kind", kind, "id", id, "uid", uid++, "items", new List<object>(), "dir", "RIGHT");
        static void HandPut(MatchPlayerState ps, Dictionary<string, object> p)
            => ps.hand[ps.hand.FindIndex(x => x == null)] = p;

        MatchPlayerState MkPs(string id = "p0", int seat = 0)
        {
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = id, name = id.ToUpperInvariant(), seat = seat,
                alive = true, isBot = true,
                shop = KitShared.M("level", 1.0, "upgradePrice", 0.0,
                    "slots", new List<object>(), "frozen", false, "freeRefreshes", 0.0),
                hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList(),
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList(),
                stats = new Dictionary<string, object>(StringComparer.Ordinal),
                roundStats = new Dictionary<string, object>(StringComparer.Ordinal),
                layers = new Dictionary<string, double>(StringComparer.Ordinal),
            };
            ps.handSize = 10;
            ps.tempSize = 5;
            ps.LoadoutForHook = _ => null;
            ps.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            host.Players.Add(ps);
            return ps;
        }

        void Seed(MatchPlayerState ps)
        {
            uid = 1;
            ps.board.Set("10,4", Piece("chess_char_1_01_a"));
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_item_1_01_e_a", "item"));
            ps.temp[0] = Piece("chess_char_1_02_a");
            ps.shop["level"] = 3.0;
            ps.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "chess_char_1_01_a", "basePrice", 2.0, "sold", false, "frozen", true),
                KitShared.M("kind", "item", "id", "chess_item_1_01_e_a", "basePrice", 2.0, "sold", true, "frozen", false),
                null,
            };
            ps.stats = KitShared.M("a", 1.0);
            ps.roundStats = KitShared.M("b", 2.0);
            ps.layers = new Dictionary<string, double>(StringComparer.Ordinal) { ["yanShip"] = 3.0 };
            ps.Recompute();
        }

        var src = KitShared.M("kind", "band", "key", "band_bldsk");
        var batchKeys = new[]
        {
            "hook", "source", "playerId", "seat", "name", "round", "phase", "modeId", "difficulty", "isSolo", "isCoop",
            "data", "gd", "rng", "log",
            "funds", "lp", "alive", "bandId", "teamMedicGranted", "shopLevel", "bond", "bonds", "bondActive",
            "bondCount", "layers", "board", "hand", "temp", "piece", "pieceAt", "chessRecord", "pieceBonds",
            "garrisonsOf", "stats", "roundStats", "shopSlots",
            "counter", "setCounter", "incCounter", "pieceCounter", "incPieceCounter",
            "addFunds", "addPendingFunds", "spendFunds", "grantFreeRefresh", "modifyPrice", "setPrice", "addLayers", "toast", "ticker", "teammates", "player",
        };

        static object Call(Dictionary<string, object> ctx, string key, params object[] args)
            => ((Func<object[], object>)ctx[key])(args);
        static double CallN(Dictionary<string, object> ctx, string key, params object[] args)
            => KitShared.Num(Call(ctx, key, args));
        static string JsTypeOf(object v)
        {
            if (v is Delegate) return "function";
            if (v is string) return "string";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            return "object";
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- base -------------------------------------------------------------------------------------------------
        {
            host.Logs.Clear();
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onPrepStart");
            Call(c, "log", "hello");
            var types = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in batchKeys) types[k] = JsTypeOf(c[k]);
            got["base"] = KitShared.M(
                "hook", c["hook"], "playerId", c["playerId"], "seat", c["seat"], "name", c["name"],
                "round", c["round"], "phase", c["phase"], "modeId", c["modeId"], "difficulty", c["difficulty"],
                "isSolo", c["isSolo"], "isCoop", c["isCoop"],
                "dataIsRaw", ReferenceEquals(c["data"], gd.raw), "gdSame", ReferenceEquals(c["gd"], gd),
                "rngSame", ReferenceEquals(c["rng"], host.RngMeta),
                "sourceSame", ReferenceEquals(c["source"], src), "logType", JsTypeOf(c["log"]),
                "logLine", host.Logs.LastOrDefault(),
                "hasAll", batchKeys.All(c.ContainsKey), "types", types);
        }

        // ---- reads ------------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            ps.funds = 7; ps.lp = 12; ps.bandId = "band_bldsk";
            var c = MatchEffectCtx.Make(host, ps, src, "onPrepStart");
            got["reads"] = KitShared.M(
                "funds", Call(c, "funds"), "lp", Call(c, "lp"), "alive", Call(c, "alive"),
                "bandId", Call(c, "bandId"), "medic", Call(c, "teamMedicGranted"), "shopLevel", Call(c, "shopLevel"),
                "bondNull", Call(c, "bond", "no_such") == null,
                "bondActive", Call(c, "bondActive", "yanShip"), "bondCount", Call(c, "bondCount", "yanShip"),
                "layers", Call(c, "layers", "yanShip"), "layersMissing", Call(c, "layers", "no_such"),
                "bondsKeys", (double)((Dictionary<string, object>)Call(c, "bonds")).Count);
        }

        // ---- views ------------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onPrepStart");
            got["views"] = KitShared.M(
                "board", Call(c, "board"), "hand", Call(c, "hand"), "temp", Call(c, "temp"),
                "pieceBoard", Call(c, "piece", 1.0), "pieceHand", Call(c, "piece", 2.0), "pieceItem", Call(c, "piece", 3.0),
                "pieceAt", Call(c, "pieceAt", 10.0, 4.0), "pieceAtBad", Call(c, "pieceAt", 1.5, 2.0) == null,
                "record", KitShared.Get((Dictionary<string, object>)Call(c, "chessRecord", "chess_char_1_01_a"), "name"),
                "pieceBonds", Call(c, "pieceBonds", 1.0),
                "garrisons", Call(c, "garrisonsOf", 1.0),
                "stats", Call(c, "stats"), "roundStats", Call(c, "roundStats"), "slots", Call(c, "shopSlots"));
        }

        // ---- counters ---------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onGain");
            got["counters"] = KitShared.M(
                "zero", Call(c, "counter", "k"), "set", Call(c, "setCounter", "k", 4.0), "get", Call(c, "counter", "k"),
                "inc", Call(c, "incCounter", "k"), "inc3", Call(c, "incCounter", "k", 3.0),
                "pieceZero", Call(c, "pieceCounter", 1.0, "x"), "pieceInc", Call(c, "incPieceCounter", 1.0, "x"),
                "pieceGet", Call(c, "pieceCounter", 1.0, "x"));
        }

        // ---- economy ----------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            ps.funds = 3; ps.pendingFunds = 2; ps.lp = 1;
            var c = MatchEffectCtx.Make(host, ps, src, "onIncome");
            got["economy"] = KitShared.M(
                "add", Call(c, "addFunds", 4.0), "funds", Call(c, "funds"),
                "pending", Call(c, "addPendingFunds", 3.0), "pendingField", ps.pendingFunds,
                "spendNo", Call(c, "spendFunds", 100.0), "spendYes", Call(c, "spendFunds", 2.0),
                "fundsAfter", Call(c, "funds"),
                "free", Call(c, "grantFreeRefresh"), "freeAfter", Call(c, "grantFreeRefresh", 2.0));
        }

        // ---- price ------------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var ev = KitShared.M("price", 5.0);
            var c = MatchEffectCtx.Make(host, ps, src, "onPrice", ev);
            var ev2 = KitShared.M("price", 5.0);
            var c2 = MatchEffectCtx.Make(host, ps, src, "onBuy", ev2);
            got["price"] = KitShared.M(
                "mod", Call(c, "modifyPrice", -2.0), "price", ev["price"],
                "set", Call(c, "setPrice", 9.0), "price2", ev["price"],
                "offMod", Call(c2, "modifyPrice", 3.0), "offPrice", ev2["price"]);
        }

        // ---- layers -----------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, KitShared.M("kind", "band", "key", "k"), "onPrepStart");
            got["layers"] = KitShared.M(
                "add", Call(c, "addLayers", "yanShip", 2.0), "value", Call(c, "layers", "yanShip"),
                "missing", Call(c, "addLayers", "no_such", 2.0));
        }

        // ---- messaging --------------------------------------------------------------------------------------------
        {
            host.Toasts.Clear(); host.Tickers.Clear();
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            Call(c, "toast", "hi");
            Call(c, "toast", KitShared.M("msgid", "x"), "warn");
            Call(c, "ticker", "t");
            got["messaging"] = KitShared.M("toasts", host.Toasts.ToList(), "tickers", host.Tickers.ToList());
        }

        // ---- team -------------------------------------------------------------------------------------------------
        {
            host.Players.Clear();
            var ps0 = MkPs("p0", 0); Seed(ps0);
            var ps1 = MkPs("p1", 1); Seed(ps1);
            var c = MatchEffectCtx.Make(host, ps0, src, "onRoundStart");
            var mates = (List<object>)Call(c, "teammates");
            var self = (Dictionary<string, object>)Call(c, "player", "p0");
            var mate = (Dictionary<string, object>)Call(c, "player", "p1");
            ps1.alive = false;
            got["team"] = KitShared.M(
                "n", (double)mates.Count,
                "id", KitShared.Get((Dictionary<string, object>)mates[0], "playerId"),
                "name", KitShared.Get((Dictionary<string, object>)mates[0], "name"),
                "self", self["playerId"], "mate", mate["playerId"],
                "missing", Call(c, "player", "nobody") == null,
                "deadNull", Call(c, "player", "p1") == null);
        }

        static List<object> HandPairs(List<object> hand)
            => hand.Where(o => o != null).Select(o => (object)new List<object>
            {
                KitShared.Get(o, "kind"), KitShared.Get(o, "id"),
            }).ToList();

        // ---- 棋子写入口 -------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            host.Toasts.Clear();
            var granted = (Dictionary<string, object>)Call(c, "grantChess", "chess_char_1_03_a");
            var grantedSilent = (Dictionary<string, object>)Call(c, "grantChess", "chess_char_1_02_a", KitShared.M("toast", false));
            var item = (Dictionary<string, object>)Call(c, "grantItem", "chess_item_1_01_e_a", KitShared.M("toast", false));
            got["writes"] = KitShared.M(
                "granted", granted == null ? null : new List<object>
                {
                    KitShared.Get(granted, "kind"), KitShared.Get(granted, "id"), KitShared.Get(granted, "uid"),
                },
                "grantedSilent", grantedSilent == null ? null : new List<object> { KitShared.Get(grantedSilent, "id") },
                "item", item == null ? null : new List<object>
                {
                    KitShared.Get(item, "kind"), KitShared.Get(item, "id"), KitShared.Get(item, "golden"),
                },
                "toasts", host.Toasts.Select(t =>
                {
                    var l = (List<object>)t;
                    return (object)new List<object> { l[1], l[2] };
                }).ToList(),
                "hand", HandPairs((List<object>)Call(c, "hand")));
        }

        // ---- 抽签 -------------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            host.RngMeta = Rng.Create(4321);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            got["rolls"] = KitShared.M(
                "chess", Call(c, "rollChess", KitShared.M("tier", 1.0)),
                "chessMax", Call(c, "rollChess", KitShared.M("maxTier", 3.0, "bond", "lateranoShip")),
                "item", Call(c, "rollItem", KitShared.M("tier", 2.0)),
                "poolEquip", Call(c, "rollPool", "pool_equip_shop_1", new Dictionary<string, object>(StringComparer.Ordinal)),
                "poolChess", Call(c, "rollPool", "pool_chess_glady", new Dictionary<string, object>(StringComparer.Ordinal)),
                "poolMissing", Call(c, "rollPool", "nope", new Dictionary<string, object>(StringComparer.Ordinal)));
        }

        // ---- 触发 / 变形 / 装备 / 销毁 / 报价 / 槽位 / 上限 ----------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            host.GarrisonCalls.Clear();
            var n = Call(c, "triggerGarrisons", 1.0, "SERVER_GAIN");
            var transformed = (Dictionary<string, object>)Call(c, "transform", 1.0, "chess_char_1_02_a");
            var upgraded = Call(c, "upgradeItem", 3.0);
            var equipped = Call(c, "equipDirect", 3.0, 2.0);
            var promoted = Call(c, "promote", 2.0);
            var offerC = Call(c, "offerChess", new List<object> { "chess_char_1_01_a", "chess_char_1_02_a" });
            var offerI = Call(c, "offerItems", new List<object> { "chess_item_1_01_e_a" });
            var slot = Call(c, "setShopSlot", 0.0, KitShared.M("kind", "item", "id", "chess_item_1_02_e_a",
                "price", 3.5, "frozen", true));
            var cap = Call(c, "addDeployCap", 2.0);
            var capMin = Call(c, "setDeployCapAtLeast", 11.0);
            Call(c, "setBondCountBonus", "yanShip", 2.0);
            Call(c, "setDeviceActive", "dev1", true);
            Call(c, "setTileOverride", 3.0, 4.0, "none");
            var destroyed = Call(c, "destroyPiece", 2.0);
            got["writes2"] = KitShared.M(
                "n", n, "garrisonCalls", host.GarrisonCalls,
                "transformed", transformed == null ? null : new List<object>
                {
                    KitShared.Get(transformed, "kind"), KitShared.Get(transformed, "id"),
                },
                "board", Call(c, "board"), "upgraded", upgraded, "equipped", equipped,
                "itemArea", Call(c, "piece", 3.0) is Dictionary<string, object> ip ? KitShared.Get(ip, "area") : null,
                "promoted", promoted,
                "offerC", offerC, "offerI", offerI, "offers", (double)ps.offers.Count,
                "slot", ((List<object>)Call(c, "shopSlots"))[0], "cap", cap, "capMin", capMin,
                "bondCount", Call(c, "bondCount", "yanShip"),
                "device", ps.deviceOverrides.TryGetValue("dev1", out var dv) ? (object)dv : null,
                "tile", ps.tileOverrides.TryGetValue("3,4", out var tv) ? (object)tv : null,
                "destroyed", destroyed,
                "hand", HandPairs((List<object>)Call(c, "hand")));
        }

        // ---- 效果 / 悬赏 ------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            host.BountyCalls.Clear(); host.OfferBCalls.Clear();
            var e1 = (Dictionary<string, object>)Call(c, "addEffect", KitShared.M("id", "e1", "name", "E", "desc", "D"));
            var e2 = (Dictionary<string, object>)Call(c, "addEffect", KitShared.M("id", "e1", "counter", 3.0));
            var effectGot = (Dictionary<string, object>)Call(c, "effect", "e1");
            var setC = Call(c, "setEffectCounter", "e1", 7.0);
            var removed = Call(c, "removeEffect", "e1");
            var missing = Call(c, "removeEffect", "e1");
            var card = KitShared.M("enemyKey", "enemy_1422_lrsldr", "coin", 3.0, "name", "B",
                "tier", 1.0, "count", 1.0);
            var b = Call(c, "addBounty", card);
            var ob = Call(c, "offerBountyChoice",
                new List<object> { KitShared.M("id", "c1"), KitShared.M("id", "c2") }, "src_item");
            got["effects"] = KitShared.M(
                "e1", new List<object>
                {
                    KitShared.Get(e1, "iconKind"), KitShared.Get(e1, "battle"),
                    KitShared.Get(e1, "name"), KitShared.Get(e1, "desc"),
                },
                "e2", new List<object> { KitShared.Get(e2, "counter") },
                "mergedSame", ReferenceEquals(e1, e2),
                "got", effectGot == null ? null : new List<object>
                {
                    KitShared.Get(effectGot, "id"), KitShared.Get(effectGot, "counter"),
                },
                "setC", setC, "removed", removed, "missing", missing, "b", b, "ob", ob,
                "bountyCalls", host.BountyCalls, "offerBCalls", host.OfferBCalls,
                "effectsLeft", (double)ps.effects.Count);
        }

        // ---- giftTicker -------------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var c = MatchEffectCtx.Make(host, ps, src, "onBuy");
            host.TickerFors.Clear();
            Call(c, "giftTicker", "Bob", "chess_char_1_01_a");
            got["gift"] = KitShared.M("calls", host.TickerFors);
        }

        // ---- preview 守卫 -----------------------------------------------------------------------------------------
        {
            var ps = MkPs(); Seed(ps);
            var prev = new MatchPreview.State
            {
                rng = Rng.Create(9),
                players = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal) { ["p0"] = ps },
            };
            var c = MatchEffectCtx.Make(host, ps, src, "onBattleStart", KitShared.M("preview", true), prev);
            var view = (MatchPreview.DataView)c["gd"];
            int handBefore = ps.hand.Count(p => p != null);
            var grant = Call(c, "grantChess", "chess_char_1_03_a");
            got["preview"] = KitShared.M(
                "guardGd", !ReferenceEquals(c["gd"], gd),
                "dataIsRaw", ReferenceEquals(c["data"], view.Get("raw")),
                "notLive", !ReferenceEquals(c["data"], gd.raw),
                "rng", ReferenceEquals(c["rng"], prev.rng),
                "funds", Call(c, "funds"),
                "noopType", JsTypeOf(c["setCounter"]),
                "noopRet", Call(c, "setCounter", "k", 5.0) == null,
                "counterAfter", !ps.counters.ContainsKey("k"),
                "bondsType", Call(c, "pieceBonds", 1.0) is List<object>,
                "grantNoop", grant == null,
                "handSame", ps.hand.Count(p => p != null) == handBefore,
                "hasAll", batchKeys.All(c.ContainsKey));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matcheffectctx." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matcheffectctx." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matcheffectctx 对拍 " + count + " 项");
    }
}
