// Stronghold.Sim.Parity / MatchEffectDispatcherParity.cs
//
// server/match/effectsMeta.js 的 EffectDispatcher 对拍（第 629 批）：
// 派发顺序 / onPrice 先跑 / onGain 投资人重复 / onRefresh 快照 / 装备专属钩子 / 被淘汰者 / 触发特质 /
// runKey / 深度上限 / 错误槽 / 预览隔离。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;
using Ctx = System.Collections.Generic.Dictionary<string, object>;
using Handler = System.Collections.Generic.Dictionary<string, object>;
using HookFn = System.Action<System.Collections.Generic.Dictionary<string, object>,
    System.Collections.Generic.Dictionary<string, object>>;

static partial class Program
{

    sealed class DispatchHost : IMatchEffectDispatcherHost
    {
        public MatchGameData Gd;
        public Rng Rng;
        public int Round => 7;
        public string RoomCode => "TEST";
        public EffectCtxHost CtxHost;
        public readonly List<object> Calls = new List<object>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Reports = new List<string>();

        IMatchGameData IMatchEffectDispatcherHost.Gd => Gd;
        public Rng RngMeta => Rng;
        public void LogWarn(string message) => Warnings.Add(message);
        public void ReportError(string label, Exception e) => Reports.Add(label + ": " + (e == null ? "" : e.Message));

        public bool HasHook(Handler handler, string hook, Ctx source)
            => handler.ContainsKey(hook) || (Equals(KitShared.Get(source, "kind"), "garrison") && handler.ContainsKey("run"));

        public void Invoke(Handler handler, string hook, Ctx ctx, Ctx ev)
        {
            var fn = handler.ContainsKey(hook) ? handler[hook] : handler["run"];
            if (fn is HookFn recFn) { recFn(ctx, ev); return; }
            if (fn is Action<IBuiltinMetaCtx, Ctx> builtin) { builtin(new MatchBuiltinCtxAdapter(ctx), ev); return; }
            if (fn is Action<IBandMetaCtx, Ctx> band) { band(new MatchBandCtxAdapter(ctx), ev); return; }
            if (fn is Action<IItemMetaCtx, Ctx> item) { item(new MatchItemCtxAdapter(ctx), ev); return; }
            if (fn is Action<IGarrisonMetaCtx, Ctx> garrison) { garrison(new MatchGarrisonCtxAdapter(ctx), ev); return; }
            if (fn is Action<Choices.IChoiceMetaCtx, Ctx> choice) { choice(new MatchChoiceCtxAdapter(ctx), ev); return; }
            if (fn is Action<ISupportMetaCtx, Ctx> support) { support(new MatchSupportCtxAdapter(ctx), ev); return; }
            if (fn is Action<IVictoriaMetaCtx, Ctx> victoria) { victoria(new MatchVictoriaCtxAdapter(ctx), ev); return; }
            if (fn is Action<IBondAddonMetaCtx, Ctx> bondAddon) { bondAddon(new MatchBondAddonCtxAdapter(ctx), ev); return; }
            // 内容模块 / 干员特质的强类型处理器：统一 ctx → DslMetaCtx（批 630 的适配示例）
            if (fn is Action<DslMetaCtx, Ctx> dsl)
            {
                object C(string k, params object[] args) => ((Func<object[], object>)ctx[k])(args);
                dsl(new DslMetaCtx
                {
                    round = KitShared.Num(ctx["round"]),
                    rng = ctx["rng"] as Rng,
                    bond = id => C("bond", id) as Ctx,
                    bonds = C("bonds") as Ctx,
                    bondActive = id => Json.Truthy(C("bondActive", id)),
                    addFunds = n => { C("addFunds", n); },
                    addLayers = (b, n, o) => { C("addLayers", b, n, o); },
                    grantItem = (id, o) => { C("grantItem", id, o); },
                }, ev);
            }
        }

        public Ctx MakeCtx(MatchPlayerState ps, Ctx source, string hook, Ctx ev, MatchPreview.State preview)
            => MatchEffectCtx.Make(CtxHost, ps, source, hook, ev, preview);

        public string PluginIdOf(Handler handler) => Extensions.ExtensionMetaOwner(handler);
    }

    static void CompareMatchEffectDispatcher(string path, string root)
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
        // 注入两条 operatorTrait（正式数据里没有；charId 取自 3_01_a）
        var traitChar = KitShared.Get((Handler)((Handler)data["chess"])["chess_char_3_01_a"], "charId") as string;
        var garrisons = (Handler)data["garrisons"];
        garrisons["g_disp"] = KitShared.M("garrisonId", "g_disp", "operatorTrait", KitShared.M(
            "charId", traitChar, "elite", false, "pluginId", "fx",
            "spec", KitShared.M("meta", KitShared.M("on", new List<object>
            {
                KitShared.M("when", "roundStart", "do", new List<object>
                {
                    KitShared.M("funds", KitShared.M("amount", 1.0)),
                }),
            }))));
        garrisons["g_disp_elite"] = KitShared.M("garrisonId", "g_disp_elite", "operatorTrait", KitShared.M(
            "charId", traitChar, "elite", true, "pluginId", "fx",
            "spec", KitShared.M("meta", KitShared.M("on", new List<object>
            {
                KitShared.M("when", "roundStart", "do", new List<object>
                {
                    KitShared.M("funds", KitShared.M("amount", 10.0)),
                }),
            }))));

        var gd = new MatchGameData(data, "mode_multi_hard");
        var ctxHost = new EffectCtxHost
        {
            Gd = gd,
            itemPool = new MatchPool.SharedItemPool(gd, () => Enumerable.Empty<IMatchOwner>()),
        };
        ctxHost.piecePool = new MatchPool.SharedPool(gd);
        ctxHost.DrawPool = new EffectDrawPool { p = ctxHost.piecePool };
        var rng = Rng.Create(5);
        ctxHost.RngMeta = rng;
        var host = new DispatchHost { Gd = gd, Rng = rng, CtxHost = ctxHost };

        var hooks = new[]
        {
            "onRoundStart", "onGain", "onSold", "onRefresh", "onPrice", "onGainItem",
            "onEquip", "onArt", "onDestroy", "onChoicePick",
        };
        void Rec(string label, Ctx ctx, Ctx ev)
        {
            var src = ctx["source"] as Ctx;
            var piece = KitShared.Get(src, "piece");
            host.Calls.Add(new List<object>
            {
                label, ctx["hook"], ctx["playerId"], KitShared.Get(src, "kind"), KitShared.Get(src, "key"),
                KitShared.Get(src, "bondId"), KitShared.Get(src, "where"),
                piece is Ctx pd ? KitShared.Get(pd, "uid") : null,
                ev != null && ev.ContainsKey("tag") ? ev["tag"] : null,
                ReferenceEquals(ctx["gd"], gd) ? "live" : "view",
                ReferenceEquals(ctx["rng"], host.RngMeta) ? "live" : "other",
            });
        }
        Handler H(string label)
        {
            var h = new Handler(StringComparer.Ordinal);
            HookFn fn = (ctx, ev) => Rec(label, ctx, ev);
            foreach (var hook in hooks) h[hook] = fn;
            return h;
        }

        var reg = new MatchMetaRegistry();
        reg.Global("g1", H("global1"));
        reg.Global("g2", H("global2"));
        reg.Band("band_bldsk", H("band"));
        reg.Bond("lateranoShip", H("bondL"));
        reg.Bond("swiftShip", H("bondS"));
        reg.Garrison(gd.Garrison("garrison_80_a")["effectKey"] as string, H("garrisonA"));
        reg.Garrison(gd.Garrison("garrison_04_a")["effectKey"] as string, H("garrisonP"));
        reg.Garrison(gd.Garrison("garrison_123_a")["effectKey"] as string, H("garrisonR"));
        reg.Item("chess_item_1_01_e_a", H("item"));
        reg.Effect("e1", H("e1"));
        reg.Effect("e2", H("e2"));
        var e9 = H("e9");
        e9["afterElimination"] = true;
        reg.Effect("e9", e9);
        reg.Choice("c1", H("choice"));

        double uid = 1;
        Handler Piece(string id, string kind = "chess")
            => KitShared.M("kind", kind, "id", id, "uid", uid++, "items", new List<object>(), "dir", "RIGHT");
        MatchPlayerState MkPs()
        {
            var ps = new MatchPlayerState
            {
                m = ctxHost, gd = gd, playerId = "p0", name = "P0", seat = 0, alive = true, isBot = true,
                shop = KitShared.M("level", 1.0, "upgradePrice", 0.0,
                    "slots", new List<object>(), "frozen", false, "freeRefreshes", 0.0),
                hand = Enumerable.Repeat<Handler>(null, 10).ToList(),
                temp = Enumerable.Repeat<Handler>(null, 5).ToList(),
                stats = new Dictionary<string, object>(StringComparer.Ordinal),
                roundStats = new Dictionary<string, object>(StringComparer.Ordinal),
                layers = new Dictionary<string, double>(StringComparer.Ordinal),
            };
            ps.handSize = 10;
            ps.tempSize = 5;
            ps.LoadoutForHook = _ => null;
            ps.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            ctxHost.Players.Add(ps);
            return ps;
        }
        void Seed(MatchPlayerState ps)
        {
            uid = 1;
            var boardPiece = Piece("chess_char_2_02_a");
            var gainPiece = Piece("chess_char_1_02_a");
            var refreshPiece = Piece("chess_char_2_16_a");
            var item = Piece("chess_item_1_01_e_a", "item");
            ps.board.Set("10,4", boardPiece);
            ps.hand[0] = gainPiece;
            ps.hand[1] = refreshPiece;
            ps.hand[2] = item;
            ((List<object>)boardPiece["items"]).Add(item);
            ps.bandId = "band_bldsk";
            ps.effects = new List<Handler>
            {
                KitShared.M("id", "e1", "key", "effect:e1"),
                KitShared.M("id", "e2", "key", "effect:e2"),
                KitShared.M("id", "e9", "key", "effect:e9"),
            };
            ps.Recompute();
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- order ------------------------------------------------------------------------------------------------
        {
            host.Calls.Clear(); host.Warnings.Clear(); host.Reports.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            var ev = KitShared.M("tag", "t1");
            d.Dispatch(ps, "onRoundStart", ev);
            got["order"] = KitShared.M("calls", host.Calls.ToList(), "depth", (double)d.Depth,
                "errors", (double)d.Errors, "warnings", host.Warnings.Cast<object>().ToList(), "tag", ev["tag"]);
        }

        // ---- onPrice ----------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onPrice", KitShared.M("tag", "t2",
                "slot", KitShared.M("kind", "chess", "id", "chess_char_1_05_a"), "price", 5.0));
            got["price"] = KitShared.M("calls", host.Calls.ToList(),
                "first", host.Calls.Count > 0 ? host.Calls[0] : null);
        }

        // ---- onGain -----------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            ps.bonds["investShip"] = KitShared.M("count", 3.0, "tier", 1.0, "active", true, "layers", 100.0);
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onGain", KitShared.M("tag", "t3", "piece", ps.hand[0]));
            var garrisonCalls = host.Calls.Where(c => Equals(((List<object>)c)[0], "garrisonA")).ToList();
            got["gain"] = KitShared.M("garrisonCalls", (double)garrisonCalls.Count, "calls", garrisonCalls);
        }

        // ---- onRefresh --------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var handPiece = ps.hand[1];
            reg.Global("grow", new Handler(StringComparer.Ordinal)
            {
                ["onRefresh"] = (HookFn)((ctx, ev) =>
                {
                    host.Calls.Add(new List<object> { "grow" });
                    int i = ps.hand.IndexOf(handPiece);
                    ps.hand[i] = null;
                    handPiece["mergedInto"] = 999.0;
                    ps.hand[ps.hand.FindIndex(x => x == null)] = KitShared.M(
                        "kind", "chess", "id", "chess_char_2_16_a", "uid", 50.0, "items", new List<object>());
                }),
            });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRefresh", KitShared.M("tag", "t4"));
            reg.Unregister("global:grow");
            var garrison = host.Calls.Where(c => Equals(((List<object>)c)[0], "garrisonR"))
                .Select(c => (object)new List<object> { ((List<object>)c)[6], ((List<object>)c)[7] }).ToList();
            got["refresh"] = KitShared.M("garrison", garrison);
        }

        // ---- item hooks -------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            var boardPiece = (Handler)ps.board.Get("10,4");
            var item = (Handler)((List<object>)boardPiece["items"])[0];
            d.DispatchItem(ps, item, boardPiece, "onEquip", KitShared.M("tag", "t5"));
            var itemCalls = host.Calls.Select(c => ((List<object>)c)[0]).ToList();
            host.Calls.Clear();
            d.Dispatch(ps, "onEquip", KitShared.M("tag", "t6"));
            var dispatchCalls = host.Calls.Select(c => ((List<object>)c)[0]).ToList();
            got["itemHooks"] = KitShared.M("item", itemCalls, "dispatch", dispatchCalls);
        }

        // ---- eliminated -------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            d.DispatchEliminated(ps, "onRoundStart", KitShared.M("tag", "t7"));
            var aliveCalls = host.Calls.Select(c => ((List<object>)c)[0]).ToList();
            int n = host.Calls.Count;
            ps.alive = false;
            d.DispatchEliminated(ps, "onRoundStart", KitShared.M("tag", "t8"));
            var deadCalls = host.Calls.Skip(n).Select(c => ((List<object>)c)[0]).ToList();
            got["eliminated"] = KitShared.M("alive", aliveCalls, "dead", deadCalls);
        }

        // ---- triggerGarrisons -------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            int n = d.TriggerGarrisons(ps, ps.hand[0], "SERVER_GAIN", KitShared.M("triggeredBy", "x"));
            int price = d.TriggerGarrisons(ps, ps.hand[0], "SERVER_PRICE", KitShared.M());
            got["trigger"] = KitShared.M("n", (double)n, "price", (double)price, "calls", host.Calls.ToList());
        }

        // ---- runKey -----------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg);
            bool hit = d.RunKey(ps, "choice:c1", "onChoicePick",
                KitShared.M("kind", "choice", "card", KitShared.M("id", "c1")), KitShared.M("tag", "t9"));
            bool miss = d.RunKey(ps, "choice:nope", "onChoicePick", KitShared.M("kind", "choice"), KitShared.M());
            bool noHook = d.RunKey(ps, "effect:e1", "onChoicePick", KitShared.M("kind", "effect"), KitShared.M());
            got["runKey"] = KitShared.M("hit", hit, "miss", miss, "noHook", noHook, "calls", host.Calls.ToList());
        }

        // ---- depth ------------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            var d = new MatchEffectDispatcher(host, reg) { Depth = MatchMetaRegistry.MAX_DEPTH };
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "t10"));
            got["depth"] = KitShared.M("calls", host.Calls.ToList(), "depthAfter", (double)d.Depth);
        }

        // ---- errors -----------------------------------------------------------------------------------------------
        {
            host.Calls.Clear(); host.Reports.Clear();
            var ps = MkPs(); Seed(ps);
            reg.Global("boom", new Handler(StringComparer.Ordinal)
            {
                ["onRoundStart"] = (HookFn)((ctx, ev) => throw new InvalidOperationException("boom")),
            });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "t11"));
            var first = KitShared.M("errors", (double)d.Errors,
                "keys", d.ErrorsByKey.Keys.Cast<object>().ToList(), "reports", (double)host.Reports.Count);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "t12"));
            reg.Unregister("global:boom");
            var rec = d.ErrorsByKey.Values.First();
            got["errors"] = KitShared.M("first", first, "second", KitShared.M(
                "errors", (double)d.Errors, "count", (double)rec.count, "reports", (double)host.Reports.Count));
        }

        // ---- preview ----------------------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            reg.Global("inject", new Handler(StringComparer.Ordinal)
            {
                ["onRoundStart"] = (HookFn)((ctx, ev) => { ev["injected"] = 1.0; }),
            });
            var d = new MatchEffectDispatcher(host, reg);
            var ev = KitShared.M("tag", "t13", "preview", true);
            d.Dispatch(ps, "onRoundStart", ev);
            reg.Unregister("global:inject");
            got["preview"] = KitShared.M("calls", host.Calls.ToList(), "errors", (double)d.Errors,
                "injected", ev.ContainsKey("injected") ? ev["injected"] : null, "depth", (double)d.Depth);
        }

        // ---- 内置 ctx 适配（统一 ctx → IBuiltinMetaCtx） -------------------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            var ps1 = MkPs(); ps1.playerId = "p1"; ps1.name = "P1"; ps1.seat = 1;
            ps.funds = 0; ps.pendingFunds = 0;
            var builtinLog = new List<object>();
            Action<IBuiltinMetaCtx, Ctx> typed = (b, ev2) =>
            {
                var log = new List<object>();
                b.toast("T", "warn");
                b.addFunds(3, "x");
                b.addPendingFunds(2);
                b.addLayers("yanShip", 1, KitShared.M("requireActive", false));
                b.setShopSlot(0, KitShared.M("kind", "item", "id", "chess_item_1_02_e_a", "price", 4.0));
                var g = b.grantChess("chess_char_1_03_a");
                log.Add(new List<object> { "chess", g == null ? null : g["id"] });
                var it = b.grantItem("chess_item_1_02_e_a");
                log.Add(new List<object> { "item", it == null ? null : it["id"] });
                b.addEffect(KitShared.M("id", "ee", "name", "E"));
                b.addDeployCap(1);
                log.Add(new List<object> { "roll", b.rollChess(new BuiltinRollOpts { tier = 1 }) });
                b.offerChess(new List<string> { "chess_char_1_02_a" }, null);
                log.Add(new List<object> { "counts", (double)b.board().Count, (double)b.hand().Count, (double)b.temp().Count });
                var pc = b.piece(1);
                log.Add(new List<object> { "piece", pc == null ? null : pc["id"] });
                log.Add(new List<object> { "record", KitShared.Get(b.chessRecord("chess_char_1_01_a"), "name") });
                log.Add(new List<object> { "level", b.shopLevel() });
                log.Add(new List<object> { "counter", b.incCounter("c"), b.setCounter("c", 5) });
                var mates = b.teammates();
                log.Add(new List<object>
                {
                    "mates", (double)mates.Count, mates.Count > 0 ? mates[0].PlayerId : null,
                    mates.Count > 0 ? (object)mates[0].BondCount("yanShip") : null,
                });
                var pl = b.player("p1");
                log.Add(new List<object>
                {
                    "pl", pl == null ? null : pl.PlayerId, pl == null ? null : (object)pl.GrantChess("chess_char_1_02_a"),
                });
                log.Add(new List<object> { "upgrade", b.upgradeItem(4) });
                b.removeEffect("ee");
                builtinLog = log;
            };
            ps.effects.Add(KitShared.M("id", "builtin", "key", "effect:builtin"));
            reg.Effect("builtin", new Handler(StringComparer.Ordinal) { ["onRoundStart"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "tb"));
            reg.Unregister("effect:builtin");
            var hand = ps.hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") })
                .OrderBy(o => string.Join(",", ((List<object>)o).Select(x => Convert.ToString(x))), StringComparer.Ordinal)
                .ToList();
            var slots = (List<object>)ps.shop["slots"];
            got["builtinAdapter"] = KitShared.M(
                "toasts", ctxHost.Toasts.ToList(),
                "funds", ps.funds, "pending", ps.pendingFunds,
                "layers", ps.layers.TryGetValue("yanShip", out var lv) ? (object)lv : null,
                "deployCap", (double)ps.DeployCap,
                "effects", ps.effects.Select(e => (object)KitShared.Get(e, "id")).ToList(),
                "slot0", slots.Count > 0 && slots[0] is Handler s0
                    ? new List<object> { KitShared.Get(s0, "kind"), KitShared.Get(s0, "id"), KitShared.Get(s0, "basePrice") }
                    : null,
                "hand", hand, "offers", (double)ps.offers.Count, "log", builtinLog);
        }

        // ---- operatorTrait 派发 -----------------------------------------------------------------------------------
        {
            host.Calls.Clear();
            var ps = MkPs(); Seed(ps);
            ps.board.Set("11,5", KitShared.M("kind", "chess", "id", "chess_char_3_01_a", "uid", 60.0,
                "items", new List<object>(), "dir", "RIGHT"));
            ps.Recompute();
            ps.funds = 0;
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "tt"));
            double afterRound = ps.funds;
            d.Dispatch(ps, "onTraitGain", KitShared.M("tag", "tg", "piece", KitShared.M(
                "kind", "chess", "id", "chess_char_3_01_a", "uid", 61.0, "items", new List<object>())));
            got["traits"] = KitShared.M("afterRound", afterRound, "afterGain", ps.funds);
        }

        // ---- extensionMetaOwner（注册表拿到的是副本） ---------------------------------------------------------------
        {
            var h = new Handler(StringComparer.Ordinal) { ["onRoundStart"] = (HookFn)((ctx, ev) => { }) };
            Extensions.RegisterMeta(new ExtPlugin { id = "fx" }, "effect:fx_test", h);
            var stored = Extensions.MetaHandler("effect:fx_test");
            got["owner"] = KitShared.M(
                "owner", Extensions.ExtensionMetaOwner(stored),
                "copy", !ReferenceEquals(stored, h),
                "hasHook", stored["onRoundStart"] is Delegate ? "function" : "object");
            Extensions.Reset();
        }

        // ---- 内容 ctx 适配：IBandMetaCtx（bands/meta.js） ---------------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            ps.funds = 10; ps.pendingFunds = 0; ps.counters.Clear();
            ps.roundStats = KitShared.M("refreshes", 0.0, "buys", 0.0, "sells", 0.0,
                "spent", 0.0, "gainedChess", 0.0, "arts", 0.0);
            ps.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "chess_char_1_05_a", "basePrice", 2.0, "price", 2.0,
                    "sold", false, "frozen", false),
                null,
            };
            List<object> bandLog = null;
            double? priceLog = null;
            Action<IBandMetaCtx, Ctx> typed = (b, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object>
                {
                    "gd", b.gd.band("band_bldsk") != null, b.gd.tierOf("chess_char_1_01_a"), b.gd.bandEffectId("band_bldsk"),
                });
                l.Add(new List<object> { "id", b.BandId(), b.ShopLevel(), b.Funds() });
                l.Add(new List<object> { "cnt", b.Counter("bc"), b.IncCounter("bc", 2), b.Counter("bc") });
                b.SetCounter("bc", 7);
                l.Add(new List<object> { "cnt2", b.Counter("bc") });
                var slotsNow = b.ShopSlots();
                l.Add(new List<object> { "slots", (double)slotsNow.Count, slotsNow.Count > 0 ? slotsNow[0]["id"] : null });
                b.SetShopSlot(0, KitShared.M("kind", "item", "id", "chess_item_1_02_e_a", "price", 4.0));
                var liveSlots = (List<object>)ps.shop["slots"];
                var s0 = liveSlots.Count > 0 ? liveSlots[0] as Handler : null;
                l.Add(new List<object> { "slot0", KitShared.Get(s0, "kind"), KitShared.Get(s0, "id"), KitShared.Get(s0, "basePrice") });
                var bd = b.Board();
                l.Add(new List<object> { "board", (double)bd.Count, bd.Count > 0 ? bd[0]["id"] : null });
                var p3 = b.Piece(3);
                l.Add(new List<object> { "piece", p3 == null ? null : p3["id"] });
                l.Add(new List<object>
                {
                    "rec", KitShared.Get(b.ChessRecord("chess_char_1_01_a"), "name"),
                    b.PieceBonds(3).Cast<object>().ToList(),
                });
                var bondsNow = b.Bonds();
                Handler yb = null;
                if (bondsNow != null && bondsNow.TryGetValue("yanShip", out var ybv)) yb = ybv as Handler;
                l.Add(new List<object> { "bond", yb == null ? null : KitShared.Get(yb, "active"), b.BondCount("yanShip"), b.Layers("yanShip") });
                b.AddLayers("yanShip", 2, false, "probe");
                l.Add(new List<object> { "layers2", b.Layers("yanShip") });
                var gi = b.GrantItem("chess_item_1_02_e_a", KitShared.M("source", "probe"));
                l.Add(new List<object> { "item", KitShared.Get(gi, "id") });
                var gc = b.GrantChess("chess_char_1_03_a", KitShared.M("source", "probe"));
                l.Add(new List<object> { "chess", KitShared.Get(gc, "id") });
                b.OfferItems(new List<string> { "chess_item_1_02_e_a" }, "probe");
                var mates = b.Teammates();
                l.Add(new List<object> { "mates", (double)mates.Count, mates.Count > 0 ? mates[0].BandId() : null });
                l.Add(new List<object> { "garrisons", (double)b.GarrisonsOf(1).Count });
                l.Add(new List<object> { "stats", (double)(b.RoundStats()?.Count ?? 0) });
                b.AddPendingFunds(3);
                bandLog = l;
            };
            Action<IBandMetaCtx, Ctx> priceTyped = (b, ev2) =>
            {
                b.SetPrice(Math.Min(KitShared.Num(ev2["price"]), 3));
                priceLog = KitShared.Num(ev2["price"]);
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeBand", "key", "effect:probeBand") };
            reg.Effect("probeBand", new Handler(StringComparer.Ordinal)
            {
                ["onRoundStart"] = (object)typed,
                ["onPrice"] = (object)priceTyped,
            });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "pb"));
            d.RunKey(ps, "effect:probeBand", "onPrice", KitShared.M("kind", "effect"), KitShared.M("price", 9.0));
            reg.Unregister("effect:probeBand");
            var finalSlots = (List<object>)ps.shop["slots"];
            var f0 = finalSlots.Count > 0 ? finalSlots[0] as Handler : null;
            var bandHand = ps.hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") }).ToList();
            got["bandCtx"] = KitShared.M(
                "log", bandLog, "priceLog", priceLog,
                "funds", ps.funds, "pending", ps.pendingFunds,
                "counter", ps.counters.TryGetValue("bc", out var bc) ? (object)bc : null,
                "layers", ps.layers.TryGetValue("yanShip", out var ly) ? (object)ly : null,
                "slot0", f0 == null ? null : new List<object> { KitShared.Get(f0, "kind"), KitShared.Get(f0, "id"), KitShared.Get(f0, "basePrice") },
                "hand", bandHand, "offers", (double)ps.offers.Count, "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：IItemMetaCtx（items/meta.js） ----------------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            var p1 = ctxHost.Players.FirstOrDefault(x => x.playerId == "p1");
            if (p1 == null) { p1 = MkPs(); p1.playerId = "p1"; p1.name = "P1"; p1.seat = 1; }
            ps.funds = 5; ps.pendingFunds = 0; ps.counters.Clear();
            ps.bonds["yanShip"] = KitShared.M("count", 2.0, "tier", 1.0, "active", true, "layers", 3.0);
            ps.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "chess_char_1_05_a", "basePrice", 2.0, "price", 2.0,
                    "sold", false, "frozen", false),
                null,
            };
            List<object> itemLog = null, itemSrcLog = null;
            Action<IItemMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object>
                {
                    "gd", c.gd.item("chess_item_1_02_e_a") != null, c.gd.chess("chess_char_1_01_a") != null,
                    c.gd.enemy("enemy_1000_gopro_2") != null, c.gd.bond("yanShip") != null,
                    c.gd.inactiveEnemies.Contains("enemy_1000_gopro_2"),
                });
                l.Add(new List<object> { "key", c.ItemKeyOf("chess_item_1_01_e_a"), c.ItemKeyOf("chess_item_1_01_e_b") });
                l.Add(new List<object> { "bond", c.BondActive("yanShip"), c.IsCoreBond("yanShip"), c.IsCoreBond("visiShip") });
                l.Add(new List<object> { "lvl", c.ShopLevel(), c.seat });
                l.Add(new List<object> { "slots", (double)c.ShopSlots().Count });
                c.SetShopSlot(1, KitShared.M("kind", "item", "id", "chess_item_1_02_e_a"));
                var liveSlots = (List<object>)ps.shop["slots"];
                var s1 = liveSlots.Count > 1 ? liveSlots[1] as Handler : null;
                l.Add(new List<object> { "slot1", KitShared.Get(s1, "id") });
                var g = c.GrantChess("chess_char_1_03_a", false, "probe");
                l.Add(new List<object> { "chess", KitShared.Get(g, "id") });
                var it = c.GrantItem("chess_item_1_02_e_a", "probe");
                l.Add(new List<object> { "item", KitShared.Get(it, "id") });
                l.Add(new List<object> { "bonds", c.PieceBonds(3).Cast<object>().ToList() });
                var p3 = c.Piece(3);
                l.Add(new List<object> { "piece", p3 == null ? null : p3["id"] });
                l.Add(new List<object> { "rec", KitShared.Get(c.ChessRecord("chess_char_1_01_a"), "name") });
                l.Add(new List<object> { "roll", c.RollChess(2, x => x.Contains("char_1_")) });
                c.OfferChess(new List<string> { "chess_char_1_02_a" }, "probe");
                c.Toast("T", "warn");
                var mates = c.Teammates();
                l.Add(new List<object> { "mates", (double)mates.Count, mates.Count > 0 ? mates[0].seat : null });
                if (mates.Count > 0) mates[0].grantItem("chess_item_1_02_e_a", "probe");
                double c0 = c.Counter("ic");
                c.IncCounter("ic");
                l.Add(new List<object> { "cnt", c0, c.Counter("ic"), c.Counter("ic") });
                c.AddFunds(2, "probe");
                itemLog = l;
            };
            Action<IItemMetaCtx, Ctx> typedSrc = (c, ev2) =>
            {
                var piece = c.SourcePiece();
                var holder = c.SourceHolder();
                itemSrcLog = new List<object>
                {
                    piece == null ? null : piece["id"], holder == null ? null : holder["id"],
                };
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeItem", "key", "effect:probeItem") };
            reg.Effect("probeItem", new Handler(StringComparer.Ordinal)
            {
                ["onRoundStart"] = (object)typed,
                ["onGain"] = (object)typedSrc,
            });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "pi"));
            d.RunKey(ps, "effect:probeItem", "onGain", KitShared.M("kind", "garrison",
                "piece", ps.board.Get("10,4"), "holder", ps.board.Get("10,4")), KitShared.M());
            reg.Unregister("effect:probeItem");
            var finalSlots = (List<object>)ps.shop["slots"];
            var f1 = finalSlots.Count > 1 ? finalSlots[1] as Handler : null;
            List<object> HandOf(List<Handler> hand) => hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") }).ToList();
            got["itemCtx"] = KitShared.M(
                "log", itemLog, "srcLog", itemSrcLog,
                "funds", ps.funds, "counter", ps.counters.TryGetValue("ic", out var ic) ? (object)ic : null,
                "slot1", f1 == null ? null : new List<object> { KitShared.Get(f1, "kind"), KitShared.Get(f1, "id") },
                "hand", HandOf(ps.hand), "mateHand", HandOf(p1.hand),
                "offers", (double)ps.offers.Count, "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：IGarrisonMetaCtx（garrisons/meta.js） -------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            ps.funds = 0; ps.pendingFunds = 0; ps.counters.Clear();
            ps.roundStats = KitShared.M("refreshes", 0.0, "buys", 0.0, "sells", 0.0,
                "spent", 0.0, "gainedChess", 0.0, "arts", 0.0);
            List<object> gLog = null;
            var boardPiece = ps.board.Get("10,4");
            var gdata = KitShared.M("garrisonId", "g_probe", "eventType", "SERVER_PREP_START", "effectKey", "g_probe",
                "bb", KitShared.M("count", 2.0), "bbStr", KitShared.M("pool", "pool_equip_normal"));
            var src = KitShared.M("kind", "garrison", "piece", boardPiece, "garrisonId", "g_probe",
                "garrison", gdata, "bb", gdata["bb"], "bbStr", gdata["bbStr"], "where", "board");
            Action<IGarrisonMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object>
                {
                    "src", c.source.garrisonId, c.source.where, KitShared.Get(c.source.bb, "count"),
                    KitShared.Get(c.source.bbStr, "pool"), c.source.copiedFrom != null ? 1.0 : null,
                });
                var ro = c.gd.rewardOffer?.Invoke();
                l.Add(new List<object>
                {
                    "gd", c.gd.garrison("garrison_80_a") != null, c.gd.item("chess_item_1_02_e_a") != null,
                    c.gd.bond("yanShip") != null, (double)c.gd.bondIds.Count, ro != null ? KitShared.Get(ro, "count") : null,
                });
                var p3 = c.Piece(3);
                l.Add(new List<object>
                {
                    "read", c.ShopLevel(), (double)c.Hand().Count, (double)c.Board().Count, p3 == null ? null : p3["id"],
                });
                l.Add(new List<object>
                {
                    "rec", KitShared.Get(c.ChessRecord("chess_char_1_01_a"), "name"),
                    c.PieceBonds(3).Cast<object>().ToList(), c.BondActive("yanShip"),
                    c.Layers("yanShip"), c.BondCount("yanShip"),
                });
                l.Add(new List<object> { "add", c.AddLayers("yanShip", 2, false), c.Layers("yanShip") });
                l.Add(new List<object> { "stats", (double)(c.RoundStats()?.Count ?? 0) });
                c.AddPendingFunds(3);
                l.Add(new List<object> { "refresh", c.GrantFreeRefresh(2) });
                c.GrantItem("chess_item_1_02_e_a", false);
                var gc = c.GrantChess("chess_char_1_03_a", true);
                l.Add(new List<object> { "golden", KitShared.Get(gc, "id") });
                c.OfferChess(new List<string> { "chess_char_1_02_a" }, 2);
                double pc1 = c.IncPieceCounter(1, "k");
                double pc2 = c.IncPieceCounter(1, "k");
                l.Add(new List<object> { "pc", pc1, pc2 });
                l.Add(new List<object> { "roll", c.RollChess("yanShip", 6) });
                gLog = l;
            };
            reg.Garrison("g_probe", new Handler(StringComparer.Ordinal) { ["run"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            d.RunKey(ps, "garrison:g_probe", "run", src, KitShared.M());
            reg.Unregister("garrison:g_probe");
            var gHand = ps.hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") }).ToList();
            got["garrisonCtx"] = KitShared.M(
                "log", gLog, "pending", ps.pendingFunds,
                "layers", ps.layers.TryGetValue("yanShip", out var ly) ? (object)ly : null,
                "free", KitShared.Get(ps.shop, "freeRefreshes"),
                "hand", gHand, "offers", (double)ps.offers.Count, "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：Choices.IChoiceMetaCtx（choices.js 备战侧） -----------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            ps.funds = 0; ps.pendingFunds = 0; ps.counters.Clear();
            List<object> choiceLog = null;
            Action<Choices.IChoiceMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                var eff = c.Effect("e1");
                l.Add(new List<object>
                {
                    "base", c.data != null, eff == null ? null : KitShared.Get(eff, "name"),
                    KitShared.Get(c.source, "kind"), c.round,
                });
                l.Add(new List<object>
                {
                    "gd", c.Enemy("enemy_1000_gopro_2") != null, c.Item("chess_item_1_02_e_a") != null,
                });
                l.Add(new List<object> { "bench", (double)c.Hand().Count, (double)c.Temp().Count });
                var g = c.GrantChess("chess_char_1_03_a", "probe");
                l.Add(new List<object> { "chess", KitShared.Get(g, "id") });
                c.GrantItem("chess_item_1_02_e_a", "probe");
                l.Add(new List<object> { "roll", c.RollChess("yanShip", 2) });
                c.AddLayers("yanShip", 1, false, "probe");
                c.AddFunds(2, "probe");
                c.GrantFreeRefresh(1);
                c.AddEffect(KitShared.M("id", "ce1", "name", "CE"));
                c.SetDeviceActive("cathy", true);
                l.Add(new List<object> { "cnt", c.IncCounter("cc", 3) });
                l.Add(new List<object> { "lvl", c.ShopLevel() });
                choiceLog = l;
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeChoice", "key", "effect:probeChoice") };
            reg.Effect("probeChoice", new Handler(StringComparer.Ordinal) { ["onRoundStart"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "pc"));
            reg.Unregister("effect:probeChoice");
            var cHand = ps.hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") }).ToList();
            got["choiceCtx"] = KitShared.M(
                "log", choiceLog, "funds", ps.funds,
                "layers", ps.layers.TryGetValue("yanShip", out var cly) ? (object)cly : null,
                "free", KitShared.Get(ps.shop, "freeRefreshes"),
                "effects", ps.effects.Select(e => (object)KitShared.Get(e, "id")).ToList(),
                "device", ps.deviceOverrides.TryGetValue("cathy", out var dev) && dev ? 1.0 : 0.0,
                "hand", cHand, "offers", (double)ps.offers.Count, "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：ISupportMetaCtx（support/meta.js） -----------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            var p1 = ctxHost.Players.FirstOrDefault(x => x.playerId == "p1");
            if (p1 == null) { p1 = MkPs(); p1.playerId = "p1"; p1.name = "P1"; p1.seat = 1; }
            ps.roundStats = KitShared.M("refreshes", 0.0, "buys", 0.0, "sells", 0.0,
                "spent", 0.0, "gainedChess", 0.0, "arts", 0.0);
            ps.funds = 6;
            List<object> supportLog = null;
            Action<ISupportMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object>
                {
                    "base", c.round, c.BandId(), c.ShopLevel(), c.Funds(), c.TeamMedicGranted(),
                });
                l.Add(new List<object>
                {
                    "lists", (double)c.Hand().Count, (double)c.Board().Count, (double)(c.RoundStats()?.Count ?? 0),
                });
                var mates = c.Teammates();
                l.Add(new List<object>
                {
                    "mates", (double)mates.Count,
                    mates.Count > 0 ? KitShared.Get(mates[0], "playerId") : null,
                    mates.Count > 0 ? KitShared.Get(mates[0], "bandId") : null,
                });
                var p3 = c.Piece(3);
                l.Add(new List<object>
                {
                    "piece", p3 == null ? null : p3["id"],
                    KitShared.Get(c.ChessRecord("chess_char_1_01_a"), "name"),
                    c.PieceBonds(3, p3).Cast<object>().ToList(),
                });
                l.Add(new List<object>
                {
                    "gd", c.Gd.Bond("yanShip") != null, c.Gd.Item("chess_item_1_02_e_a") != null,
                    c.Gd.TierOf("chess_char_1_01_a"),
                });
                supportLog = l;
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeSupport", "key", "effect:probeSupport") };
            reg.Effect("probeSupport", new Handler(StringComparer.Ordinal) { ["onRoundStart"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "ps"));
            reg.Unregister("effect:probeSupport");
            got["supportCtx"] = KitShared.M("log", supportLog, "funds", ps.funds,
                "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：IVictoriaMetaCtx（bonds/core.js） ------------------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            ps.funds = 0; ps.pendingFunds = 0; ps.counters.Clear();
            ps.bonds["victoriaShip"] = KitShared.M("count", 2.0, "tier", 1.0, "active", true, "layers", 6.0);
            List<object> vLog = null;
            Action<IVictoriaMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object> { "base", c.round, c.BondActive("victoriaShip"), c.Layers("victoriaShip") });
                l.Add(new List<object> { "cnt", c.Counter("vc"), c.Counter("vc") });
                c.SetCounter("vc", 4);
                l.Add(new List<object> { "c2", c.Counter("vc") });
                var rec = c.BondRecord("victoriaShip");
                l.Add(new List<object> { "rec", rec == null ? null : KitShared.Get(rec, "name") });
                var it = c.GrantItem("chess_item_1_02_e_a", "probe");
                l.Add(new List<object> { "item", KitShared.Get(it, "id") });
                c.Toast("T", "info");
                vLog = l;
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeVictoria", "key", "effect:probeVictoria") };
            reg.Effect("probeVictoria", new Handler(StringComparer.Ordinal) { ["onRoundStart"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            d.Dispatch(ps, "onRoundStart", KitShared.M("tag", "pv"));
            reg.Unregister("effect:probeVictoria");
            var vHand = ps.hand.Where(p => p != null)
                .Select(p => (object)new List<object> { KitShared.Get(p, "kind"), KitShared.Get(p, "id") }).ToList();
            got["victoriaCtx"] = KitShared.M(
                "log", vLog, "counter", ps.counters.TryGetValue("vc", out var vc) ? (object)vc : null,
                "hand", vHand, "toasts", (double)ctxHost.Toasts.Count);
        }

        // ---- 内容 ctx 适配：IBondAddonMetaCtx（bonds/addon/meta.js） ----------------------------------------------
        {
            host.Calls.Clear(); ctxHost.Toasts.Clear();
            var ps = MkPs(); Seed(ps);
            ps.funds = 0; ps.pendingFunds = 0; ps.counters.Clear();
            List<object> baLog = null;
            Action<IBondAddonMetaCtx, Ctx> typed = (c, ev2) =>
            {
                var l = new List<object>();
                l.Add(new List<object> { "base", c.phase, c.round, c.BondActive("yanShip"), c.Layers("yanShip") });
                var bonds = c.Bonds();
                Handler yb = null;
                if (bonds != null && bonds.TryGetValue("yanShip", out var ybv)) yb = ybv as Handler;
                l.Add(new List<object>
                {
                    "bonds", (double)(bonds?.Count ?? 0), yb == null ? null : (object)Json.Truthy(KitShared.Get(yb, "active")),
                });
                l.Add(new List<object> { "cnt", c.Counter("bc") });
                c.SetCounter("bc", 2);
                l.Add(new List<object> { "c2", c.Counter("bc") });
                c.AddPendingFunds(2);
                c.AddFunds(3, "probe");
                c.AddLayers("yanShip", 1, false, "probe");
                l.Add(new List<object> { "layers2", c.Layers("yanShip") });
                l.Add(new List<object> { "rec", KitShared.Get(c.ChessRecord("chess_char_1_01_a"), "name") });
                c.ModifyPrice(-2);
                l.Add(new List<object> { "price", ev2["price"] });
                l.Add(new List<object> { "rng", c.Rng() });
                l.Add(new List<object> { "free", c.GrantFreeRefresh(1) });
                c.Toast("T", "info");
                baLog = l;
            };
            ps.effects = new List<Handler> { KitShared.M("id", "probeBA", "key", "effect:probeBA") };
            reg.Effect("probeBA", new Handler(StringComparer.Ordinal) { ["onPrice"] = (object)typed });
            var d = new MatchEffectDispatcher(host, reg);
            var ev = KitShared.M("kind", "effect", "price", 5.0);
            d.RunKey(ps, "effect:probeBA", "onPrice", KitShared.M("kind", "effect"), ev);
            reg.Unregister("effect:probeBA");
            got["bondAddonCtx"] = KitShared.M(
                "log", baLog, "funds", ps.funds, "pending", ps.pendingFunds,
                "counter", ps.counters.TryGetValue("bc", out var bbc) ? (object)bbc : null,
                "layers", ps.layers.TryGetValue("yanShip", out var bly) ? (object)bly : null,
                "free", KitShared.Get(ps.shop, "freeRefreshes"), "price", ev["price"],
                "toasts", (double)ctxHost.Toasts.Count);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matcheffectdispatcher." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matcheffectdispatcher." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matcheffectdispatcher 对拍 " + count + " 项");
    }
}
