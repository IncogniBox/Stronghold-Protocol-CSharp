// Stronghold.Sim.Parity / MatchSessionParity.cs
//
// server/match/Match.js 构造器的实例装配对拍（第 637 批）：座位 → PlayerState 的字段与容器、
// 观战席、整备区容量、禁用盟约 / 助战 / 池 / 自选库存、对局状态字段。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;
using Ctx = System.Collections.Generic.Dictionary<string, object>;

static partial class Program
{
    static List<object> SessionSeatsOf(int n, int botsFrom)
        => Enumerable.Range(0, n).Select(i => (object)KitShared.M(
            "seat", (double)i, "playerId", "p" + i, "name", "P" + i,
            "isBot", i >= botsFrom, "connected", true)).ToList();

    static List<object> Strs(IEnumerable<string> xs)
        => xs == null ? new List<object>() : xs.Cast<object>().ToList();

    /// <summary>matchsession dump 的 canon 把 undefined 印成 null：战果 leak 里 `boss: e.isBoss || undefined` 要补成 null。</summary>
    static object LeaksSnap(object v)    {
        if (!(v is List<object> list)) return v;
        var outp = new List<object>();
        foreach (var raw in list)
        {
            if (raw is Ctx d)
            {
                var c = new Ctx(d, StringComparer.Ordinal);
                if (!c.ContainsKey("boss")) c["boss"] = null;
                outp.Add(c);
            }
            else outp.Add(raw);
        }
        return outp;
    }

    static Ctx SessionPlayerSnap(MatchPlayerState p) => KitShared.M(
        "playerId", p.playerId, "seat", (double)p.seat, "team", null, "name", p.name,
        "isBot", p.isBot, "connected", p.connected, "left", p.left, "autoplay", p.autoplay,
        "alive", p.alive, "lp", p.lp, "bandId", p.bandId, "funds", p.funds, "pendingFunds", p.pendingFunds,
        "ready", p.ready, "infoReady", p.infoReady,
        "loadout", p.loadout, "ops", p.ops,
        "support", null, "supportGranted", null,
        "standIns", Strs(p.standIns), "diy", p.diy, "diyBanned", Strs(p.diyBanned),
        // 0.4：干员冲突兼容（room.conflict）已退场，座位 / 玩家不再带 conflict（夹具仍按 null 记）
        "conflict", null, "skins", p.skins,
        "shop", p.shop, "handSize", null, "tempSize", null,
        "prepsEnded", (double)p.prepsEnded,
        "handLen", (double)p.hand.Count, "tempLen", (double)p.temp.Count, "boardLen", (double)p.board.Count,
        "layers", p.layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
        "bonds", p.bonds.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        "deployCapBonus", (double)p.deployCapBonus, "deployCapMin", (double)p.deployCapMin,
        "round", p.roundStats, "stats", p.stats,
        "eliminatedRound", p.eliminatedRound.HasValue ? (object)(double)p.eliminatedRound.Value : null,
        "creditedKills", p.creditedKills,
        "lpAtFinal", p.lpAtFinal.HasValue ? (object)p.lpAtFinal.Value : null,
        "counters", p.counters,
        // 0.4：removedBonds（摘除盟约的池策略）随大战场一并退场
        "removedBonds", null);

    static Ctx SessionSnap(MatchSession m) => KitShared.M(
        "room", m.roomCode, "mode", m.mode, "difficulty", m.difficulty, "modeId", m.modeId,
        "seed", m.seed, "isSolo", m.isSolo, "aiPicksLast", m.aiPicksLast,
        // 0.4：seatCap / eliteForm / participants / variant 都已从 Match 上退场
        "seatCap", null,
        "eliteForm", null, "loneHuman", m.loneHuman,
        "participants", null, "variant", null,
        "stageId", m.stageId, "factions", Strs(m.factions), "bossId", m.bossId, "hiddenBossId", m.hiddenBossId,
        "bench", null,
        "uidSeq", (double)m.uidSeq, "phase", m.phase, "round", (double)m.round, "deadline", m.deadline,
        "overtimeAt", m.overtimeAt, "startedAt", m.startedAt, "ended", m.ended, "disposed", m.disposed,
        "disabled", m.disabledBonds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        "staticOff", m.staticInactiveBonds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        "banned", m.bannedChess.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        "removed", new List<object>(),
        "support", new List<object>(),
        "order", m.order.Select(p => (object)KitShared.M("playerId", p.playerId, "seat", (double)p.seat)).ToList(),
        "spectators", m.spectators.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
        "pool", new[] { "chess_char_1_01_a", "chess_char_1_02_a", "chess_char_6_01_a", "chess_char_3_01_a" }
            .Select(id => (object)(double)m.pool.Left(id)).ToList(),
        "players", m.order.Select(p => (object)SessionPlayerSnap(p)).ToList(),
        "public", m.PublicView(),
        "registryKeys", m.registry.Keys().OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());

    static Ctx OffersSnap(MatchSession s)
    {
        var p0 = s.players["p0"];
        string openRes = s.OpenOfferWindow("prep", 1);
        var before = s.OfferViewList().Cast<object>().ToList();
        bool blockingBefore = s.OfferBlocking();
        var pickRes = s.RequestOffer(p0, "o1", 0);
        var after = s.OfferViewList().Cast<object>().ToList();
        bool blockingAfter = s.OfferBlocking();
        if (s.sched is VirtualScheduler vs) vs.Advance(6000);
        var closed = s.OfferViewList().Cast<object>().ToList();
        bool blockingClosed = s.OfferBlocking();
        var pub = s.PublicView();
        return KitShared.M(
            "openRes", openRes, "before", before, "blockingBefore", blockingBefore,
            "pickRes", pickRes, "after", after, "blockingAfter", blockingAfter,
            "closedViews", closed, "blockingClosed", blockingClosed,
            "funds", p0.funds, "pending", p0.pendingFunds,
            "free", KitShared.Num(KitShared.Get(p0.shop, "freeRefreshes")),
            "pubOffers", pub.TryGetValue("offers", out var po) ? po : null,
            "hasOffers", s.HasOffers);
    }

    static Ctx InfraSnap(MatchSession s)
    {
        var p0 = s.order[0];
        var g = s.BossGroupOf(p0);
        var bonds = new List<object>();
        foreach (var id in new[] { "arcaneShip", "victoriaShip", "yanShip" })
            bonds.Add(new List<object> { id, s.BondInPool(id), s.BondLive(id) });
        var map = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in s.DeployMapFor(p0, null)) map[kv.Key] = kv.Value;
        // 0.4：bossArea / deployLayout / normalSide / normalGroups / dualNormal 都不存在（大战场退场）
        return KitShared.M(
            "soloUntimed", s.SoloUntimed,
            // 0.4：hasReadyableHuman / prepUntimed / prepFallbackGuard 都已退场
            "hasReadyableHuman", null,
            "prepUntimed", null, "prepFallbackGuard", null,
            "dualNormal", null,
            "alive", Strs(s.AlivePlayerList().Select(p => p.playerId)),
            "humans", Strs(s.Humans().Select(p => p.playerId)),
            "teamMedic", s.TeamMedicGranted(),
            "bonds", bonds,
            "bossGroup", g == null ? null : KitShared.M("players", Strs(g.Players), "side", g.Side),
            "bossArea", null,
            "deployField", s.DeployFieldOf(p0),
            "deployLayoutIsMap", false,
            "bossRect", null,
            "bossMid", null,
            "normalSide", null,
            "normalGroups", null,
            "deployMap", map,
            "scaled100", s.Scaled(100),
            "deadline", s.deadline,
            "armed", s.HasPhaseTimer);
    }

    static void CompareMatchSession(string path, string root)
    {
        Ctx Load(string file)
            => (Ctx)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", file)));
        var data = new Ctx(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"), ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"), ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"), ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"), ["garrisons"] = Load("garrisons.json"),
            ["choices"] = Load("choices.json"), ["backups"] = Load("backups.json"),
            ["support"] = Load("support.json"),
        };

        Ctx OptionsOf(string name)
        {
            switch (name)
            {
                case "coop":
                    return KitShared.M("seats", SessionSeatsOf(4, 0), "mode", "coop", "difficulty", "NORMAL",
                        "data", data, "seed", 12345.0, "scheduler", new VirtualScheduler(1000));
                case "mixed":
                    return KitShared.M("seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true,
                            "team", 2.0,
                            "loadout", KitShared.M("chess_char_1_01_a",
                                KitShared.M("skill", 1.0, "module", "none")),
                            "ops", KitShared.M("chess_char_1_01_a",
                                KitShared.M("potential", 4.0, "cultivate", 1.0)),
                            "notOwned", new List<object> { "chess_char_5_01_a" },
                            "support", new List<object> { "chess_char_1_01_a" },
                            "diy", new Ctx(StringComparer.Ordinal)),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 3.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", false,
                            "skins", new Ctx(StringComparer.Ordinal),
                            "conflict", new Ctx(StringComparer.Ordinal),
                            "notOwned", new List<object> { "nope" }),
                    }, "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 909.0,
                        "spectators", new List<object> { "s1", "s2" }, "scheduler", new VirtualScheduler(1000));
                case "variant":
                    return KitShared.M("seats", SessionSeatsOf(5, 3), "mode", "coop", "difficulty", "NORMAL",
                        "seatCap", 20.0, "seed", 4242.0, "aiPicksLast", true, "matchNo", 3.0, "timerScale", 2.0,
                        "data", data, "scheduler", new VirtualScheduler(1000));
                case "offers":
                {
                    var rounds = KitShared.M("kind", "list", "rounds", new List<object>());
                    var cards = new List<object>
                    {
                        KitShared.M("id", "c0", "name", "资金 5", "desc", "+5", "icon", "funds",
                            "effect", KitShared.M("funds", 5.0)),
                        KitShared.M("id", "c2", "name", "延迟 3", "desc", "+3 下回合", "icon", "funds",
                            "effect", KitShared.M("pendingFunds", 3.0)),
                        KitShared.M("id", "c3", "name", "刷新 1", "desc", "+1 免费刷新", "icon", "refresh",
                            "effect", KitShared.M("freeRefresh", 1.0)),
                    };
                    var offer = KitShared.M(
                        "pluginId", "pgA", "id", "o1", "rel", "o1",
                        "when", KitShared.M("at", new List<object> { "prep" }, "rounds", rounds),
                        "rounds", rounds, "windowSec", 5.0, "quorum", "all", "onTimeout", "auto",
                        "defer", new List<object>(), "slots", 2.0,
                        "refresh", KitShared.M("perSlot", 1.0), "shared", null,
                        "options", KitShared.M("source", "cards.json"), "cards", cards);
                    return KitShared.M("seats", SessionSeatsOf(4, 0), "mode", "coop", "difficulty", "NORMAL",
                        "data", data, "seed", 555.0, "scheduler", new VirtualScheduler(1000),
                        "offers", new List<object> { offer });
                }
                default:
                    return null;
            }
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            bool infra = name.EndsWith(":infra", StringComparison.Ordinal);
            string baseName = infra ? name.Substring(0, name.Length - ":infra".Length) : name;

            if (baseName == "dispatch")
            {
                var calls = new List<object>();
                var reg = new MatchMetaRegistry();
                reg.Register("global:probe", KitShared.M("onRoundStart",
                    (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    {
                        calls.Add(KitShared.M(
                            "round", ctx.round,
                            "seat", ctx.seat.HasValue ? (object)ctx.seat.Value : null,
                            "shopLevel", ctx.ShopLevel(),
                            "counter", ctx.Counter("probe")));
                        ctx.AddFunds(3, "probe");
                        ctx.Toast("hi", "info");
                        ctx.IncCounter("probe");
                    })));
                reg.Register("global:boom", KitShared.M("onRoundStart",
                    (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    {
                        throw new Exception("kaboom");
                    })));
                var sentD = new List<object>();
                var dOpts = KitShared.M("seats", SessionSeatsOf(4, 0), "mode", "coop", "difficulty", "NORMAL",
                    "data", data, "seed", 321.0, "scheduler", new VirtualScheduler(1000), "registry", reg,
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentD.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(_ => { }),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var ds = new MatchSession(dOpts, data);
                var dp0 = ds.players["p0"];
                var ret = ds.DispatchResult(dp0, "onRoundStart", new Ctx(StringComparer.Ordinal));
                var after1 = KitShared.M("calls", new List<object>(calls), "funds", dp0.funds,
                    "counters", dp0.counters, "sent", new List<object>(sentD));
                ds.DispatchResult(dp0, "onRoundStart", new Ctx(StringComparer.Ordinal));
                var after2 = KitShared.M("calls", (double)calls.Count, "funds", dp0.funds, "counters", dp0.counters);
                var itemRet = ds.DispatchItemResult(dp0, null, null, "onEquip",
                    KitShared.M("x", 1.0));
                var dSnap = KitShared.M(
                    "retKeys", ret.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                    "after1", after1, "after2", after2,
                    "errors", (double)ds.dispatcher.Errors,
                    "errKeys", ds.dispatcher.ErrorsByKey.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                    "itemRet", itemRet);
                string dhave = Canon(dSnap);
                if (dhave != want) Fail("matchsession.dispatch\n  got=" + Cut(dhave) + "\n want=" + Cut(want));
                count++;
                continue;
            }

            if (baseName.StartsWith("platform:", StringComparison.Ordinal))
            {
                var sentP = new List<object>();
                var bcastP = new List<object>();
                var endedP = new List<object>();
                Ctx pdata = data;
                if (baseName == "platform:startError")
                {
                    pdata = new Ctx(data, StringComparer.Ordinal) { ["chess"] = new Ctx(StringComparer.Ordinal) };
                }
                var popts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", pdata, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentP.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastP.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(s => endedP.Add(s)));
                var ps2 = new MatchSession(popts, pdata);
                Ctx Snap() => KitShared.M(
                    "phase", ps2.phase, "disposed", ps2.disposed, "ended", ps2.ended, "deadline", ps2.deadline,
                    "players", ps2.order.Select(p => (object)KitShared.M(
                        "id", p.playerId, "connected", p.connected, "left", p.left, "ready", p.ready,
                        "infoReady", p.infoReady, "bandId", p.bandId, "lp", p.lp, "skins", p.skins,
                        "loadout", p.loadout, "support", null)).ToList(),
                    "sent", new List<object>(sentP), "bcast", new List<object>(bcastP),
                    "ended", new List<object>(endedP));

                Ctx psnap;
                if (baseName == "platform:startInfo")
                {
                    ps2.Platform.Start();
                    ps2.Platform.Start();
                    psnap = Snap();
                }
                else if (baseName == "platform:startError")
                {
                    ps2.Platform.Start();
                    psnap = Snap();
                    psnap["lastResult"] = ps2.lastResultMsg;
                }
                else
                {
                    var outP = new List<object>();
                    void Step(string label, Func<object> fn)
                    {
                        object r;
                        try { r = fn(); }
                        catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                        outP.Add(new List<object> { label, r });
                    }
                    Step("h_none", () => ps2.Platform.Handle("zzz", KitShared.M("t", "g.buy")));
                    Step("h_bot", () => ps2.Platform.Handle("p1", KitShared.M("t", "g.buy")));
                    Step("h_spec", () => ps2.Platform.Handle("s1", KitShared.M("t", "g.buy")));
                    Step("h_badmsg", () => ps2.Platform.Handle("p0", KitShared.M("t", "nope")));
                    Step("h_null", () => ps2.Platform.Handle("p0", null));
                    ps2.ended = true;
                    Step("h_end_rehearsal", () => ps2.Platform.Handle("p0", KitShared.M("t", "b.rehearsalResult")));
                    Step("h_end_progress", () => ps2.Platform.Handle("p0", KitShared.M("t", "b.progress")));
                    Step("h_end_buy", () => ps2.Platform.Handle("p0", KitShared.M("t", "g.buy")));
                    ps2.ended = false;
                    var lo = KitShared.M("chess_char_1_01_a", KitShared.M("skill", 1.0, "module", "none"));
                    Step("lo_lobby", () => ps2.Platform.SetLoadout("p0", lo));
                    ps2.phase = "INFO_CHECK";
                    Step("lo_info", () => ps2.Platform.SetLoadout("p0", lo));
                    Step("lo_info_ops", () => ps2.Platform.SetLoadout("p0", lo,
                        KitShared.M("chess_char_1_01_a", KitShared.M("potential", 3.0, "cultivate", 1.0))));
                    Step("lo_bad", () => ps2.Platform.SetLoadout("p0",
                        KitShared.M("nope", KitShared.M("skill", 1.0, "module", "none"))));
                    Step("lo_bot", () => ps2.Platform.SetLoadout("p1", lo));
                    Step("sup_ok", () => throw new Exception("m.setSupport is not a function"));
                    Step("sup_bad", () => throw new Exception("m.setSupport is not a function"));
                    ps2.phase = "LOBBY";
                    Step("skins_ok", () => ps2.Platform.SetSkins("p0", new Ctx(StringComparer.Ordinal)));
                    Step("skins_bad", () => ps2.Platform.SetSkins("p0", KitShared.M("nope", "x")));
                    Step("skins_bot", () => ps2.Platform.SetSkins("p1", new Ctx(StringComparer.Ordinal)));
                    Step("disc", () => { ps2.Platform.OnDisconnect("p2"); return null; });
                    Step("reconn", () => { ps2.Platform.OnReconnect("p2"); return null; });
                    // 0.4：g.publicFull / resendPublic 已退场（整份状态走 _resync，不从这里进）
                    Step("resend", () => KitShared.M("thrown", "m.resendPublic is not a function"));
                    Step("resend_spec", () => KitShared.M("thrown", "m.resendPublic is not a function"));
                    Step("leave_spec", () => { ps2.Platform.OnLeave("s1"); return null; });
                    Step("disp1", () => { ps2.Platform.Dispose(); return null; });
                    Step("disp2", () => { ps2.Platform.Dispose(); return null; });
                    if (ps2.sched is VirtualScheduler pvs) pvs.Advance(500);
                    psnap = Snap();
                    psnap["out"] = outP;
                }

                string phave = Canon(psnap);
                if (phave != want) Fail("matchsession." + name + "\n  got=" + Cut(phave) + "\n want=" + Cut(want));
                count++;
                continue;
            }

            if (baseName.StartsWith("setupvote:", StringComparison.Ordinal))
            {
                var sentV = new List<object>();
                var bcastV = new List<object>();
                bool solo = baseName == "setupvote:solo";
                var seatsV = new List<object>
                {
                    KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                    KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                };
                if (!solo)
                    seatsV.Add(KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true));
                var vopts = KitShared.M(
                    "seats", seatsV,
                    "spectators", solo ? new List<object>() : new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentV.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastV.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s3 = new MatchSession(vopts, data);
                s3.Platform.Start();
                var outV = new List<object>();
                void StepV(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outV.Add(new List<object> { label, r });
                }
                Ctx VoteSnap()
                {
                    var diy = new List<object>();
                    foreach (var p in s3.order)
                    {
                        if (p.diyStock == null) { diy.Add(null); continue; }
                        var d = new Ctx(StringComparer.Ordinal);
                        foreach (var kv in p.diyStock.Snapshot()) d[kv.Key] = (double)kv.Value;
                        diy.Add(d);
                    }
                    return KitShared.M(
                        "phase", s3.phase, "disposed", s3.disposed, "ended", s3.ended, "deadline", s3.deadline,
                        "players", s3.order.Select(p => (object)KitShared.M(
                            "id", p.playerId, "connected", p.connected, "left", p.left, "ready", p.ready,
                            "infoReady", p.infoReady, "bandId", p.bandId, "lp", p.lp, "skins", p.skins,
                            "loadout", p.loadout, "support", null)).ToList(),
                        "sent", new List<object>(sentV), "bcast", new List<object>(bcastV),
                        "ended", new List<object>(),
                        "revision", s3.setupRevision, "stageId", s3.stageId, "factions", Strs(s3.factions),
                        "bossId", s3.bossId, "hiddenBossId", s3.hiddenBossId,
                        "disabled", s3.disabledBonds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        "staticOff", s3.staticInactiveBonds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        "banned", s3.bannedChess.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        // 0.4：摘除盟约的池策略已退场
                        "removed", null,
                        "pool", new[] { "chess_char_1_01_a", "chess_char_1_02_a", "chess_char_6_01_a", "chess_char_3_01_a" }
                            .Select(id => (object)(double)s3.pool.Left(id)).ToList(),
                        "diy", diy,
                        "pub", s3.PublicView());
                }

                Ctx vsnap;
                if (baseName == "setupvote:flow")
                {
                    StepV("req", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    StepV("req2", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    Ctx voteV = s3.setupVote == null ? null : KitShared.M(
                        "id", s3.setupVote.id, "voters", Strs(s3.setupVote.voters),
                        "agreed", Strs(s3.setupVote.agreed), "remainingMs", s3.setupVote.remainingMs);
                    double voteId = s3.setupVote == null ? 0 : s3.setupVote.id;
                    StepV("vote", () => MatchSetupVote.VoteSetupReroll(s3, s3.players["p2"], (int)voteId, true));
                    StepV("voteStale", () => MatchSetupVote.VoteSetupReroll(s3, s3.players["p2"], (int)voteId, true));
                    StepV("rate", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    vsnap = VoteSnap();
                    vsnap["out"] = outV;
                    vsnap["vote"] = voteV;
                }
                else if (baseName == "setupvote:cancel")
                {
                    StepV("req1", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    int v1 = s3.setupVote == null ? 0 : (int)s3.setupVote.id;
                    if (s3.sched is VirtualScheduler vvs1) vvs1.Advance(1000);
                    StepV("voteNo", () => MatchSetupVote.VoteSetupReroll(s3, s3.players["p2"], v1, false));
                    var afterCancel = KitShared.M(
                        "deadline", s3.deadline, "armed", s3.HasPhaseTimer,
                        "vote", s3.setupVote == null ? null : (object)s3.setupVote.id);
                    StepV("disconnect", () => { s3.Platform.OnDisconnect("p2"); return null; });
                    StepV("notReady", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    StepV("reconnect", () => { s3.Platform.OnReconnect("p2"); return null; });
                    StepV("req2", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    int v2 = s3.setupVote == null ? 0 : (int)s3.setupVote.id;
                    StepV("cancelByOther", () => MatchSetupVote.CancelSetupReroll(s3, "p2", v2));
                    StepV("cancelStale", () => MatchSetupVote.CancelSetupReroll(s3, "p0", v2));
                    vsnap = VoteSnap();
                    vsnap["out"] = outV;
                    vsnap["afterCancel"] = afterCancel;
                }
                else
                {
                    StepV("req", () => MatchSetupVote.RequestSetupReroll(s3, "p0", (int)s3.setupRevision));
                    vsnap = VoteSnap();
                    vsnap["out"] = outV;
                }

                string vhave = Canon(vsnap);
                if (vhave != want) Fail("matchsession." + name + "\n  got=" + Cut(vhave) + "\n want=" + Cut(want));
                count++;
                continue;
            }

            if (baseName.StartsWith("pause:", StringComparison.Ordinal))
            {
                var sentPz = new List<object>();
                var bcastPz = new List<object>();
                bool soloPz = baseName == "pause:solo";
                var seatsPz = new List<object>();
                if (soloPz)
                {
                    seatsPz.Add(KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true));
                }
                else
                {
                    seatsPz.Add(KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true));
                    seatsPz.Add(KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true));
                    seatsPz.Add(KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true));
                }
                var poptsPz = KitShared.M(
                    "seats", seatsPz,
                    "spectators", soloPz ? new List<object>() : new List<object> { "s1" },
                    "mode", soloPz ? "solo" : "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentPz.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastPz.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s4 = new MatchSession(poptsPz, data);
                if (soloPz) s4.Platform.Start();
                var outPz = new List<object>();
                void StepPz(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outPz.Add(new List<object> { label, r });
                }
                Ctx SnapPz() => KitShared.M(
                    "phase", s4.phase, "disposed", s4.disposed, "ended", s4.ended, "deadline", s4.deadline,
                    "players", s4.order.Select(p => (object)KitShared.M(
                        "id", p.playerId, "connected", p.connected, "left", p.left, "ready", p.ready,
                        "infoReady", p.infoReady, "bandId", p.bandId, "lp", p.lp, "skins", p.skins,
                        "loadout", p.loadout, "support", null)).ToList(),
                    "sent", new List<object>(sentPz), "bcast", new List<object>(bcastPz),
                    "ended", new List<object>());

                Ctx pzsnap;
                if (soloPz)
                {
                    var p0 = s4.players["p0"];
                    StepPz("pauseLobby", () => s4.SetPause(p0, true));
                    s4.phase = "COMBAT";
                    StepPz("pauseNoField", () => s4.SetPause(p0, true));
                    StepPz("resumeIdle", () => s4.SetPause(p0, false));
                    s4.paused = true;
                    s4.pausedAt = s4.sched.Now();
                    s4.deadline = 26000;
                    if (s4.sched is VirtualScheduler pvs1) pvs1.Advance(2500);
                    StepPz("resume", () => s4.SetPause(p0, false));
                    var afterResume = KitShared.M(
                        "paused", s4.paused, "pausedMs", s4.pausedMs, "deadline", s4.deadline,
                        "overtimeAt", s4.overtimeAt, "clock", s4.ClockNow());
                    s4.paused = true;
                    s4.pausedAt = s4.sched.Now();
                    if (s4.sched is VirtualScheduler pvs2) pvs2.Advance(500);
                    StepPz("stopCombat", () => { s4.StopClientCombat(); return null; });
                    var afterClear = KitShared.M(
                        "paused", s4.paused, "pausedMs", s4.pausedMs, "clock", s4.ClockNow(), "deadline", s4.deadline);
                    pzsnap = SnapPz();
                    pzsnap["out"] = outPz;
                    pzsnap["afterResume"] = afterResume;
                    pzsnap["afterClear"] = afterClear;
                }
                else
                {
                    s4.phase = "COMBAT";
                    var p0 = s4.players["p0"];
                    StepPz("pauseCoop", () => s4.SetPause(p0, true));
                    StepPz("resumeCoop", () => s4.SetPause(p0, false));
                    pzsnap = SnapPz();
                    pzsnap["out"] = outPz;
                }

                string pzhave = Canon(pzsnap);
                if (pzhave != want)
                {
                    int i = 0;
                    while (i < pzhave.Length && i < want.Length && pzhave[i] == want[i]) i++;
                    int s0 = Math.Max(0, i - 200);
                    Fail("matchsession." + name + "\n  @" + i
                        + "\n  got=" + pzhave.Substring(s0, Math.Min(420, pzhave.Length - s0))
                        + "\n want=" + want.Substring(s0, Math.Min(420, want.Length - s0)));
                }
                count++;
                continue;
            }

            if (baseName == "ccfield:host")
            {
                var sentC = new List<object>();
                var bcastC = new List<object>();
                var copts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentC.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastC.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s5 = new MatchSession(copts, data);
                var fraw = KitShared.M(
                    "cc", true, "fieldId", "f1", "kind", "normal", "players", new List<object> { "p0" },
                    "battleId", "b1", "spec", KitShared.M("timeLimit", 30.0), "battle", null,
                    "live", true, "done", false, "mode", "client", "authority", "p0",
                    "startAt", 1000.0, "result", null, "timeline", null, "endGt", null,
                    "progress", KitShared.M(
                        "gt", 0.0, "killed", 0.0, "total", 3.0, "leaks", 0.0, "resolved", null, "done", false),
                    "lastProgressAt", 1000.0, "demoted", new HashSet<string>(StringComparer.Ordinal));
                s5.fields = new List<Ctx> { fraw };

                double elapsed0 = s5.FieldElapsed(fraw);
                if (s5.sched is VirtualScheduler cvs) cvs.Advance(5000);
                double elapsed1 = s5.FieldElapsed(fraw);
                s5.paused = true;
                s5.pausedAt = s5.sched.Now();
                double elapsedPaused = s5.FieldElapsed(fraw);
                s5.paused = false;
                s5.pausedAt = 0;
                var startP = s5.StartMsg(fraw, "p0");
                var startW = s5.StartMsg(fraw, "p0", true);
                var startSpec = s5.StartMsg(fraw, "s1");
                string auth = s5.AuthorityFor(fraw);
                string authEx = s5.AuthorityFor(fraw, "p0");
                s5.StopClientCombat();
                var fieldsSnap = s5.fields.Select(f => (object)KitShared.M(
                    "live", f["live"], "done", f["done"], "mode", f["mode"], "authority", f["authority"])).ToList();
                var csnap = KitShared.M(
                    "phase", s5.phase, "disposed", s5.disposed, "ended", s5.ended, "deadline", s5.deadline,
                    "players", s5.order.Select(p => (object)KitShared.M(
                        "id", p.playerId, "connected", p.connected, "left", p.left, "ready", p.ready,
                        "infoReady", p.infoReady, "bandId", p.bandId, "lp", p.lp, "skins", p.skins,
                        "loadout", p.loadout, "support", null)).ToList(),
                    "sent", new List<object>(sentC), "bcast", new List<object>(bcastC),
                    "ended", new List<object>(),
                    "elapsed0", elapsed0, "elapsed1", elapsed1, "elapsedPaused", elapsedPaused,
                    "startP", startP, "startW", startW, "startSpec", startSpec,
                    "auth", auth, "authEx", authEx, "fields", fieldsSnap);

                string chave = Canon(csnap);
                if (chave != want)
                {
                    int ci = 0;
                    while (ci < chave.Length && ci < want.Length && chave[ci] == want[ci]) ci++;
                    int c0 = Math.Max(0, ci - 200);
                    Fail("matchsession." + name + "\n  @" + ci
                        + "\n  got=" + chave.Substring(c0, Math.Min(420, chave.Length - c0))
                        + "\n want=" + want.Substring(c0, Math.Min(420, want.Length - c0)));
                }
                count++;
                continue;
            }

            if (baseName == "ccrun:host")
            {
                var sentR = new List<object>();
                var bcastR = new List<object>();
                var ropts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentR.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastR.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s7 = new MatchSession(ropts, data);
                var runOpts = KitShared.M(
                    "seed", 123.0, "kind", "normal", "modeId", "mode_multi_hard", "round", 4.0,
                    "stageId", "act1autochess_m01",
                    "rect", KitShared.M("r0", 9.0, "r1", 12.0, "c0", 0.0, "c1", 10.0),
                    "timeLimit", 60.0,
                    "players", new List<object> { KitShared.M("playerId", "p0", "units", new List<object>()) },
                    "spawns", new List<object>
                    {
                        KitShared.M("enemyKey", "enemy_1422_lrsldr", "time", 1.0, "count", 2.0, "routeIndex", 0.0),
                        KitShared.M("enemyKey", "enemy_1005_yokai", "time", 3.0, "count", 2.0, "routeIndex", 0.0),
                    },
                    "routes", new List<object>(), "flags", new Ctx(), "enemyOverrides", new Ctx(), "waveId", "w1");
                var fr = MatchClientCombat.CcField(s7, "n:p0", "normal", new List<string> { "p0" }, runOpts);
                s7.fields = new List<Ctx> { fr };
                s7.RunOnServer(fr, "no-human");
                if (s7.sched is VirtualScheduler rvs) rvs.Advance(120000);

                var rres = KitShared.Get(fr, "result") as Dictionary<string, object>;
                object resultSnap = null;
                if (rres != null)
                {
                    var per = new List<object>();
                    var perPlayer = KitShared.Get(rres, "perPlayer") as Dictionary<string, object>;
                    foreach (var k in (perPlayer?.Keys ?? Enumerable.Empty<string>())
                        .OrderBy(x => x, StringComparer.Ordinal))
                    {
                        var p = perPlayer[k] as Dictionary<string, object>;
                        per.Add(KitShared.M(
                            "k", k, "perfect", KitShared.Get(p, "perfect"),
                            "resolved", KitShared.Get(p, "resolved"), "killed", KitShared.Get(p, "killed"),
                            "total", KitShared.Get(p, "total"),
                            "killedInTotal", KitShared.Get(p, "killedInTotal"),
                            "leakedInTotal", KitShared.Get(p, "leakedInTotal"),
                            "creditedKills", KitShared.Get(p, "creditedKills"),
                            "leaked", LeaksSnap(KitShared.Get(p, "leaked")),
                            "unitsEnd", KitShared.Get(p, "unitsEnd"),
                            "unitStats", KitShared.Get(p, "unitStats")));
                    }
                    resultSnap = KitShared.M(
                        "time", KitShared.Get(rres, "time"), "reason", KitShared.Get(rres, "reason"),
                        "killed", KitShared.Get(rres, "killed"), "total", KitShared.Get(rres, "total"),
                        "resolved", KitShared.Get(rres, "resolved"), "errors", KitShared.Get(rres, "errors"),
                        "per", per);
                }
                var frun = KitShared.M(
                    "phase", s7.phase, "deadline", s7.deadline,
                    "mode", KitShared.Get(fr, "mode"), "authority", KitShared.Get(fr, "authority"),
                    "resultSource", KitShared.Get(fr, "resultSource"),
                    "endGt", KitShared.Get(fr, "endGt"), "done", Json.Truthy(KitShared.Get(fr, "done")),
                    "live", Json.Truthy(KitShared.Get(fr, "live")),
                    "doneTimer", KitShared.Get(fr, "doneTimer"),
                    "sliceTimer", KitShared.Get(fr, "sliceTimer"),
                    "hasJob", KitShared.Get(fr, "job") != null,
                    "takeovers", (double)s7.takeoverCount,
                    "progressDone", Json.Truthy(KitShared.Get(KitShared.Get(fr, "progress"), "done")),
                    "progress", KitShared.Get(fr, "progress"),
                    "timelineLen", (KitShared.Get(fr, "timeline") as List<object>)?.Count is int tlen
                        ? (object)(double)tlen : null,
                    "result", resultSnap,
                    "fields", s7.fields.Select(x => (object)KitShared.M(
                        "live", KitShared.Get(x, "live"), "done", KitShared.Get(x, "done"),
                        "mode", KitShared.Get(x, "mode"), "authority", KitShared.Get(x, "authority"))).ToList(),
                    "sent", sentR, "bcast", bcastR);

                string rhave = Canon(frun);
                if (rhave != want)
                {
                    int ri = 0;
                    while (ri < rhave.Length && ri < want.Length && rhave[ri] == want[ri]) ri++;
                    int r0 = Math.Max(0, ri - 200);
                    Fail("matchsession." + name + "\n  @" + ri
                        + "\n  got=" + rhave.Substring(r0, Math.Min(420, rhave.Length - r0))
                        + "\n want=" + want.Substring(r0, Math.Min(420, want.Length - r0)));
                }
                count++;
                continue;
            }

            if (baseName == "ccfinish:host")
            {
                var sentF = new List<object>();
                var bcastF = new List<object>();
                var fopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentF.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastF.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s8 = new MatchSession(fopts, data);
                s8.phase = "COMBAT";
                var per0 = KitShared.M(
                    "killed", 2.0, "total", 3.0, "leaked", new List<object>(), "perfect", true,
                    "layerGains", KitShared.M("bond_arcane", 1.0),
                    "coins", 5.0, "damageDealt", 10.0,
                    "unitsEnd", new List<object>(), "unitStats", new List<object>(),
                    "resolved", 3.0, "killedInTotal", 2.0, "leakedInTotal", 1.0,
                    "creditedKills", 2.0, "marks", KitShared.M("counter", 2.0));
                var fdict = KitShared.M(
                    "cc", true, "fieldId", "n:p0", "kind", "normal", "players", new List<object> { "p0" },
                    "battleId", "b1", "spec", KitShared.M("timeLimit", 30.0), "battle", null,
                    "live", true, "done", true, "mode", "server", "authority", null,
                    "startAt", 1000.0, "endGt", 2.0,
                    "result", KitShared.M(
                        "time", 2.0, "reason", "cleared",
                        "perPlayer", KitShared.M("p0", per0),
                        "killed", 2.0, "total", 3.0, "resolved", 3.0, "errors", 0.0),
                    "resultSource", "server", "timeline", null,
                    "progress", KitShared.M(
                        "gt", 2.0, "killed", 2.0, "total", 3.0, "leaks", 0.0, "resolved", 3.0, "done", true),
                    "lastProgressAt", 1000.0, "demoted", new HashSet<string>(StringComparer.Ordinal));
                s8.fields = new List<Ctx> { fdict };
                s8.FinishCombat(f => KitShared.Get(f, "result") as Ctx);
                var p0f = s8.players["p0"];
                Ctx pendingF = null;
                if (p0f.pendingLayerGains != null)
                {
                    pendingF = new Ctx();
                    foreach (var kv in p0f.pendingLayerGains) pendingF[kv.Key] = kv.Value;
                }
                var lastF = s8.lastResults.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                var errF = s8.simErrors.log.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                var fsnap = KitShared.M(
                    "phase", s8.phase, "deadline", s8.deadline,
                    "lastResults", lastF,
                    "pending", pendingF, "marks", p0f.marks,
                    "simErrors", s8.simErrors.total, "simErrorLog", errF,
                    "live", s8.fields.Select(f => (object)Json.Truthy(KitShared.Get(f, "live"))).ToList(),
                    "sent", sentF, "bcast", bcastF);

                string fhave = Canon(fsnap);
                if (fhave != want)
                {
                    int fi = 0;
                    while (fi < fhave.Length && fi < want.Length && fhave[fi] == want[fi]) fi++;
                    int f0 = Math.Max(0, fi - 200);
                    Fail("matchsession." + name + "\n  @" + fi
                        + "\n  got=" + fhave.Substring(f0, Math.Min(420, fhave.Length - f0))
                        + "\n want=" + want.Substring(f0, Math.Min(420, want.Length - f0)));
                }
                count++;
                continue;
            }

            if (baseName == "ccsettle:host")
            {
                var sentS = new List<object>();
                var bcastS = new List<object>();
                var sopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentS.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastS.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s9 = new MatchSession(sopts, data);
                s9.phase = "COMBAT";
                foreach (var p in s9.order) p.lp = 10;
                var per0s = KitShared.M(
                    "killed", 2.0, "total", 3.0, "leaked", new List<object>(), "perfect", true,
                    "layerGains", KitShared.M("bond_arcane", 1.0),
                    "coins", 5.0, "damageDealt", 10.0,
                    "unitsEnd", new List<object>(), "unitStats", new List<object>(),
                    "resolved", 3.0, "killedInTotal", 2.0, "leakedInTotal", 1.0,
                    "creditedKills", 2.0);
                var fdictS = KitShared.M(
                    "cc", true, "fieldId", "n:p0", "kind", "normal", "players", new List<object> { "p0" },
                    "battleId", "b1", "spec", KitShared.M("timeLimit", 30.0), "battle", null,
                    "live", true, "done", true, "mode", "server", "authority", null,
                    "startAt", 1000.0, "endGt", 2.0,
                    "result", KitShared.M(
                        "time", 2.0, "reason", "cleared",
                        "perPlayer", KitShared.M("p0", per0s),
                        "killed", 2.0, "total", 3.0, "resolved", 3.0, "errors", 0.0),
                    "resultSource", "server", "timeline", null,
                    "progress", KitShared.M(
                        "gt", 2.0, "killed", 2.0, "total", 3.0, "leaks", 0.0, "resolved", 3.0, "done", true),
                    "lastProgressAt", 1000.0, "demoted", new HashSet<string>(StringComparer.Ordinal));
                s9.fields = new List<Ctx> { fdictS };
                s9.FinishCombat(f => KitShared.Get(f, "result") as Ctx);
                if (s9.sched is VirtualScheduler svs) svs.Advance(1500);
                var playersS = s9.order.Select(p =>
                {
                    var layers = new Ctx();
                    foreach (var kv in p.layers.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                        layers[kv.Key] = kv.Value;
                    object Stat(string k) => KitShared.Get(p.stats, k);
                    return (object)KitShared.M(
                        "id", p.playerId, "alive", p.alive, "lp", p.lp, "pendingFunds", p.pendingFunds,
                        "creditedKills", p.creditedKills, "layers", layers,
                        "stats", KitShared.M(
                            "lpLost", Stat("lpLost"), "leaks", Stat("leaks"), "kills", Stat("kills"),
                            "dmgDealt", Stat("dmgDealt"), "fundsGained", Stat("fundsGained"),
                            "perfectRounds", Stat("perfectRounds")));
                }).ToList();
                var ssnap = KitShared.M(
                    "phase", s9.phase, "deadline", s9.deadline, "unite", s9.uniteResultView,
                    "fields", (double)s9.fields.Count, "fieldsLen", (double)s9.fields.Count,
                    "players", playersS, "sent", sentS, "bcast", bcastS);

                string shave = Canon(ssnap);
                if (shave != want)
                {
                    int si = 0;
                    while (si < shave.Length && si < want.Length && shave[si] == want[si]) si++;
                    int s0 = Math.Max(0, si - 200);
                    Fail("matchsession." + name + "\n  @" + si
                        + "\n  got=" + shave.Substring(s0, Math.Min(420, shave.Length - s0))
                        + "\n want=" + want.Substring(s0, Math.Min(420, want.Length - s0)));
                }
                count++;
                continue;
            }

            if (baseName == "ccunite:host")
            {
                var sentU = new List<object>();
                var bcastU = new List<object>();
                var uopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentU.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastU.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var su = new MatchSession(uopts, data);
                su.phase = "COMBAT";
                su.lastResults["p0"] = KitShared.M(
                    "killed", 0.0, "total", 1.0,
                    "leaked", new List<object>
                    {
                        KitShared.M("enemyKey", "enemy_1422_lrsldr", "counted", true, "lpr", 1.0),
                    },
                    "perfect", false, "layerGains", new Ctx(), "coins", 0.0, "damageDealt", 0.0,
                    "unitsEnd", new List<object>(), "unitStats", new List<object>());
                su.lastResults["p2"] = KitShared.M(
                    "killed", 1.0, "total", 1.0, "leaked", new List<object>(), "perfect", true,
                    "layerGains", new Ctx(), "coins", 0.0, "damageDealt", 0.0,
                    "unitsEnd", new List<object>(), "unitStats", new List<object>());
                su.AfterCombat();

                object planU = null;
                if (su.unitePlanObj != null)
                {
                    var nrU = new Ctx();
                    foreach (var kv in su.unitePlanObj.notReentered) nrU[kv.Key] = (double)kv.Value;
                    planU = KitShared.M(
                        "helpers", su.unitePlanObj.helpers.Select(p => (object)p.playerId).ToList(),
                        "leakers", su.unitePlanObj.leakers.Select(p => (object)p.playerId).ToList(),
                        "leaked", su.unitePlanObj.leaked.Cast<object>().ToList(),
                        "notReentered", nrU);
                }
                var fieldsU = su.fields.Select(f => (object)KitShared.M(
                    "fieldId", KitShared.Get(f, "fieldId"), "kind", KitShared.Get(f, "kind"),
                    "players", KitShared.Get(f, "players"), "mode", KitShared.Get(f, "mode"),
                    "authority", KitShared.Get(f, "authority"), "live", Json.Truthy(KitShared.Get(f, "live")),
                    "hasSpec", KitShared.Get(f, "spec") != null, "battleId", KitShared.Get(f, "battleId"))).ToList();
                var watchersU = su.watchers.Entries
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                var usnap = KitShared.M(
                    "phase", su.phase, "deadline", su.deadline, "plan", planU,
                    "fields", fieldsU, "watchers", watchersU,
                    "sent", sentU, "bcast", bcastU);

                string uhave = Canon(usnap);
                if (uhave != want)
                {
                    int ui = 0;
                    while (ui < uhave.Length && ui < want.Length && uhave[ui] == want[ui]) ui++;
                    int u0 = Math.Max(0, ui - 200);
                    Fail("matchsession." + name + "\n  @" + ui
                        + "\n  got=" + uhave.Substring(u0, Math.Min(420, uhave.Length - u0))
                        + "\n want=" + want.Substring(u0, Math.Min(420, want.Length - u0)));
                }
                count++;
                continue;
            }

            if (baseName == "round:host")
            {
                var sentR2 = new List<object>();
                var bcastR2 = new List<object>();
                var ropts2 = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", false, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentR2.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastR2.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s10 = new MatchSession(ropts2, data);
                s10.StartRound(1);
                var w10 = s10.wave;
                var players10 = s10.order.Select(p => (object)KitShared.M(
                    "id", p.playerId, "funds", p.funds,
                    "shopLevel", KitShared.Get(p.shop, "level"),
                    "hand", (double)p.hand.Count(x => x != null),
                    "support", null)).ToList();
                var afterStart = KitShared.M(
                    "phase", s10.phase, "round", (double)s10.round, "deadline", s10.deadline,
                    "wave", w10 == null ? null : KitShared.M(
                        "templateId", w10.templateId, "timeLimit", w10.timeLimit,
                        "spawnLen", (double)w10.spawns.Count, "routeLen", (double)w10.routes.Count,
                        "spawns", w10.spawns.OfType<Dictionary<string, object>>()
                            .Select(sp => (object)KitShared.M(
                                "k", KitShared.Get(sp, "enemyKey"), "t", KitShared.Get(sp, "time"),
                                "c", KitShared.Get(sp, "count"))).ToList()),
                    "fields", (double)s10.fields.Count,
                    "players", players10,
                    "pub", s10.PublicView(), "sent", new List<object>(sentR2), "bcast", new List<object>(bcastR2));
                if (s10.sched is VirtualScheduler rvs2) rvs2.Advance(2000);
                var snapR = KitShared.M(
                    "_wave", w10 == null ? null : KitShared.M(
                        "templateId", w10.templateId, "pick", w10.pick?.ToDict(), "spawns", w10.spawns),
                    "afterStart", afterStart,
                    "prep", KitShared.M(
                        "phase", s10.phase, "deadline", s10.deadline,
                        "ready", s10.order.Select(p => (object)p.ready).ToList(),
                        "sent", sentR2, "bcast", bcastR2));

                string rhave2 = Canon(snapR);
                if (rhave2 != want)
                {
                    int ri2 = 0;
                    while (ri2 < rhave2.Length && ri2 < want.Length && rhave2[ri2] == want[ri2]) ri2++;
                    int r02 = Math.Max(0, ri2 - 200);
                    Fail("matchsession." + name + "\n  @" + ri2
                        + "\n  got=" + rhave2.Substring(r02, Math.Min(420, rhave2.Length - r02))
                        + "\n want=" + want.Substring(r02, Math.Min(420, want.Length - r02)));
                }
                count++;
                continue;
            }

            if (baseName == "prepBot:host")
            {
                var sentB = new List<object>();
                var bcastB = new List<object>();
                var bopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentB.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastB.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s11 = new MatchSession(bopts, data);
                s11.StartRound(1);
                if (s11.sched is VirtualScheduler bvs)
                {
                    bvs.Advance(2000);
                    bvs.Advance(3000);
                }
                var b1 = s11.players["p1"];
                var handB = b1.hand.Where(x => x != null).Select(x => (object)KitShared.M(
                    "id", KitShared.Get(x, "id"), "uid", KitShared.Get(x, "uid"),
                    "kind", KitShared.Get(x, "kind"))).ToList();
                var boardB = b1.board.Entries.Select(kv => (object)kv.Key).ToList();
                var botSnap = KitShared.M(
                    "ready", b1.ready, "funds", b1.funds, "level", KitShared.Get(b1.shop, "level"),
                    "hand", handB, "board", boardB,
                    "tempLen", (double)b1.temp.Count(x => x != null),
                    "stats", KitShared.M(
                        "buys", KitShared.Get(b1.stats, "buys"), "sells", KitShared.Get(b1.stats, "sells"),
                        "refreshes", KitShared.Get(b1.stats, "refreshes"), "spent", KitShared.Get(b1.stats, "spent")),
                    "bonds", b1.bonds.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
                var bsnap = KitShared.M(
                    "phase", s11.phase, "round", (double)s11.round, "deadline", s11.deadline,
                    "bot", botSnap, "sent", sentB, "bcast", bcastB);

                string bhave = Canon(bsnap);
                if (bhave != want)
                {
                    int bi = 0;
                    while (bi < bhave.Length && bi < want.Length && bhave[bi] == want[bi]) bi++;
                    int b0 = Math.Max(0, bi - 200);
                    Fail("matchsession." + name + "\n  @" + bi
                        + "\n  got=" + bhave.Substring(b0, Math.Min(420, bhave.Length - b0))
                        + "\n want=" + want.Substring(b0, Math.Min(420, want.Length - b0)));
                }
                count++;
                continue;
            }

            if (baseName.StartsWith("bandDraft:", StringComparison.Ordinal))
            {
                var sentD = new List<object>();
                var bcastD = new List<object>();
                var dopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", false, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", true, "connected", true),
                    },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 4242.0,
                    "aiPicksLast", true,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentD.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastD.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sd = new MatchSession(dopts, data);
                var vd = (VirtualScheduler)sd.sched;
                var ids = sd.boot.gd.BandIds();

                object DraftStateSnap()
                {
                    var d = sd.draft;
                    if (d == null) return null;
                    var picks = new Ctx(StringComparer.Ordinal);
                    foreach (var kv in d.picks) picks[kv.Key] = kv.Value;
                    var skips = new Ctx(StringComparer.Ordinal);
                    foreach (var kv in d.skipsLeft) skips[kv.Key] = (double)kv.Value;
                    var focus = d.focus == null ? null : d.focus
                        .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                    return KitShared.M(
                        "order", d.order.Cast<object>().ToList(), "idx", (double)d.idx, "turn", sd.DraftTurn(),
                        "picks", picks, "skipsLeft", skips, "turnDeadline", d.turnDeadline,
                        "untimed", d.untimed, "focus", focus);
                }
                Ctx DraftSnap() => KitShared.M(
                    "phase", sd.phase, "deadline", sd.deadline,
                    "turnToken", (double)((IMatchBandDraftFlowHost)sd).TurnToken,
                    "draft", DraftStateSnap(),
                    "bands", sd.order.Select(p => (object)KitShared.M(
                        "id", p.playerId, "band", p.bandId, "lp", p.lp)).ToList(),
                    "pubDraft", KitShared.Get(sd.PublicView(), "draft"));
                void ToDraft()
                {
                    sd.Platform.Start();
                    sd.Platform.Handle("p0", KitShared.M("t", "g.infoReady", "setupRevision", 0.0));
                    sd.Platform.Handle("p1", KitShared.M("t", "g.infoReady", "setupRevision", 0.0));
                    vd.Advance(0);
                }

                Ctx dsnap;
                if (baseName == "bandDraft:host")
                {
                    var outD = new List<object>();
                    void StepD(string label, Func<object> fn)
                    {
                        object r;
                        try { r = fn(); }
                        catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                        outD.Add(new List<object> { label, r });
                    }
                    ToDraft();
                    var start = DraftSnap();
                    string t0 = sd.DraftTurn();
                    string other = sd.order.First(p => p.playerId != t0).playerId;
                    string focusId = ids.Count > 2 ? ids[2] : ids[0];
                    StepD("focus", () => sd.Platform.Handle(t0,
                        KitShared.M("t", "g.bandFocus", "bandId", focusId)));
                    StepD("focusBad", () => sd.Platform.Handle(t0,
                        KitShared.M("t", "g.bandFocus", "bandId", "nope")));
                    StepD("notTurn", () => sd.Platform.Handle(other,
                        KitShared.M("t", "g.band", "bandId", ids[1])));
                    StepD("badBand", () => sd.Platform.Handle(t0,
                        KitShared.M("t", "g.band", "bandId", "nope")));
                    StepD("pick", () => sd.Platform.Handle(t0,
                        KitShared.M("t", "g.band", "bandId", ids[1])));
                    var afterPick = DraftSnap();
                    string t1 = sd.DraftTurn();
                    StepD("skip", () => sd.Platform.Handle(t1, KitShared.M("t", "g.bandSkip")));
                    var afterSkip = DraftSnap();
                    vd.Advance(0);
                    var afterBot = DraftSnap();
                    string t2 = sd.DraftTurn();
                    var taken = new HashSet<string>(sd.draft.picks.Values);
                    string pick2 = ids.FirstOrDefault(x => !taken.Contains(x)) ?? ids[0];
                    if (t2 != null && !sd.players[t2].isBot)
                        StepD("pick2", () => sd.Platform.Handle(t2,
                            KitShared.M("t", "g.band", "bandId", pick2)));
                    vd.Advance(0);
                    var done = DraftSnap();
                    dsnap = KitShared.M(
                        "start", start, "afterPick", afterPick, "afterSkip", afterSkip,
                        "afterBot", afterBot, "done", done, "out", outD,
                        "sentLen", (double)sentD.Count, "bcastLen", (double)bcastD.Count);
                }
                else if (baseName == "bandDraft:timeout")
                {
                    ToDraft();
                    var start = DraftSnap();
                    string t0 = sd.DraftTurn();
                    string focusId = ids.Count > 2 ? ids[2] : ids[0];
                    sd.Platform.Handle(t0, KitShared.M("t", "g.bandFocus", "bandId", focusId));
                    vd.Advance(50000);
                    var afterT0 = DraftSnap();
                    vd.Advance(50000);
                    var afterT1 = DraftSnap();
                    vd.Advance(0);
                    var afterBot = DraftSnap();
                    vd.Advance(0);
                    var done = DraftSnap();
                    dsnap = KitShared.M(
                        "start", start, "afterT0", afterT0, "afterT1", afterT1,
                        "afterBot", afterBot, "done", done,
                        "sentLen", (double)sentD.Count, "bcastLen", (double)bcastD.Count);
                }
                else
                {
                    ToDraft();
                    var start = DraftSnap();
                    string t0 = sd.DraftTurn();
                    sd.Platform.OnLeave(t0);
                    var afterQuit = DraftSnap();
                    dsnap = KitShared.M(
                        "start", start, "afterQuit", afterQuit,
                        "sentLen", (double)sentD.Count, "bcastLen", (double)bcastD.Count);
                }

                string dhave = Canon(dsnap);
                if (dhave != want)
                {
                    int di = 0;
                    while (di < dhave.Length && di < want.Length && dhave[di] == want[di]) di++;
                    int d0 = Math.Max(0, di - 200);
                    Fail("matchsession." + name + "\n  @" + di
                        + "\n  got=" + dhave.Substring(d0, Math.Min(420, dhave.Length - d0))
                        + "\n want=" + want.Substring(d0, Math.Min(420, want.Length - d0)));
                }
                count++;
                continue;
            }

            if (baseName == "spDraft:host")
            {
                var sentS = new List<object>();
                var bcastS = new List<object>();
                var sopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", false, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", true, "connected", true),
                    },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 4242.0,
                    "aiPicksLast", true,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentS.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastS.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var ss = new MatchSession(sopts, data);
                var vsp = (VirtualScheduler)ss.sched;

                Ctx SpSnap()
                {
                    Ctx spo = null;
                    if (ss.sp != null)
                    {
                        var picks = new Ctx(StringComparer.Ordinal);
                        foreach (var kv in ss.sp.picks) picks[kv.Key] = (double)kv.Value;
                        var taken = new Ctx(StringComparer.Ordinal);
                        foreach (var kv in ss.sp.taken) taken[kv.Key.ToString()] = kv.Value;
                        spo = KitShared.M(
                            "family", ss.sp.family, "name", ss.sp.name, "desc", ss.sp.desc,
                            "eventId", ss.sp.eventId,
                            "order", ss.sp.order.Cast<object>().ToList(), "idx", (double)ss.sp.idx,
                            "turn", ss.SpTurn(), "picks", picks, "taken", taken,
                            "untimed", ss.sp.untimed, "turnDeadline", ss.sp.turnDeadline,
                            "cards", ss.sp.cards.Select(c => (object)KitShared.M(
                                "idx", KitShared.Get(c, "idx"), "id", KitShared.Get(c, "id"),
                                "kind", KitShared.Get(c, "kind"))).ToList());
                    }
                    return KitShared.M("phase", ss.phase, "deadline", ss.deadline, "sp", spo,
                        "pubSp", KitShared.Get(ss.PublicView(), "sp"));
                }
                List<int> Avail() => ss.sp == null ? new List<int>() : ss.sp.cards
                    .Where(c => MatchSpDraft.SpCardAvailable(ss, c))
                    .Select(c => (int)KitShared.Num(KitShared.Get(c, "idx"))).ToList();
                var outS = new List<object>();
                void StepS(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outS.Add(new List<object> { label, r });
                }
                ((IMatchRoundStartHost)ss).EnterSpDraft();
                var start = SpSnap();
                string t0 = ss.SpTurn();
                string other = ss.order.First(p => p.playerId != t0).playerId;
                StepS("notTurn", () => ss.Platform.Handle(other,
                    KitShared.M("t", "g.choice", "idx", (double)Avail()[0])));
                StepS("badIdx", () => ss.Platform.Handle(t0,
                    KitShared.M("t", "g.choice", "idx", 99.0)));
                StepS("pick0", () => ss.Platform.Handle(t0,
                    KitShared.M("t", "g.choice", "idx", (double)Avail()[0])));
                var afterPick = SpSnap();
                for (int k = 0; k < 12 && ss.phase == "SP_DRAFT"; k++)
                {
                    string t = ss.SpTurn();
                    if (t == null) break;
                    if (ss.players[t].isBot) vsp.Advance(900);
                    else ss.Platform.Handle(t, KitShared.M("t", "g.choice", "idx", (double)Avail()[0]));
                }
                vsp.Advance(0);
                var doneS = SpSnap();
                var ssnap = KitShared.M(
                    "start", start, "afterPick", afterPick, "done", doneS, "out", outS,
                    "sentLen", (double)sentS.Count, "bcastLen", (double)bcastS.Count);

                string shave = Canon(ssnap);
                if (shave != want)
                {
                    int si = 0;
                    while (si < shave.Length && si < want.Length && shave[si] == want[si]) si++;
                    int s0 = Math.Max(0, si - 200);
                    Fail("matchsession." + name + "\n  @" + si
                        + "\n  got=" + shave.Substring(s0, Math.Min(420, shave.Length - s0))
                        + "\n want=" + want.Substring(s0, Math.Min(420, want.Length - s0)));
                }
                count++;
                continue;
            }

            if (baseName == "prepEnd:host")
            {
                var sentE = new List<object>();
                var bcastE = new List<object>();
                var eopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", false, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", true, "connected", true),
                    },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentE.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastE.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var se = new MatchSession(eopts, data);
                var ve = (VirtualScheduler)se.sched;

                Ctx PrepSnap()
                {
                    var pub = se.PublicView();
                    return KitShared.M(
                        "phase", se.phase, "deadline", se.deadline, "round", (double)se.round,
                        "ready", se.order.Select(p => (object)KitShared.M(
                            "id", p.playerId, "ready", p.ready)).ToList(),
                        "funds", se.order.Select(p => (object)KitShared.M(
                            "id", p.playerId, "funds", p.funds, "pending", p.pendingFunds,
                            "temp", (double)p.temp.Count(x => x != null))).ToList(),
                        "fields", se.fields.Select(f => (object)KitShared.M(
                            "fieldId", KitShared.Get(f, "fieldId"), "kind", KitShared.Get(f, "kind"),
                            "players", (KitShared.Get(f, "players") as List<object>)?.ToList() ?? new List<object>(),
                            "live", Json.Truthy(KitShared.Get(f, "live")),
                            "mode", KitShared.Get(f, "mode"))).ToList(),
                        "pub", KitShared.M(
                            "phase", KitShared.Get(pub, "phase"), "deadline", KitShared.Get(pub, "deadline"),
                            "fields", (double)((KitShared.Get(pub, "fields") as List<object>)?.Count ?? 0)));
                }
                var outE = new List<object>();
                void StepE(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outE.Add(new List<object> { label, r });
                }
                se.StartRound(1);
                ve.Advance(2000);
                ve.Advance(3000);
                var atPrep = PrepSnap();
                StepE("ready0", () => se.Platform.Handle("p0", KitShared.M("t", "g.ready", "ready", true)));
                StepE("ready1", () => se.Platform.Handle("p1", KitShared.M("t", "g.ready", "ready", true)));
                var queued = KitShared.M(
                    "phase", se.phase, "deadline", se.deadline,
                    "ready", se.order.Select(p => (object)(p.ready ? 1.0 : 0.0)).ToList(),
                    "queued", se.prepEndQueued);
                ve.Advance(0);
                var doneE = PrepSnap();
                var esnap = KitShared.M(
                    "atPrep", atPrep, "queued", queued, "done", doneE, "out", outE,
                    "sentLen", (double)sentE.Count, "bcastLen", (double)bcastE.Count);

                string ehave = Canon(esnap);
                if (ehave != want)
                {
                    int ei = 0;
                    while (ei < ehave.Length && ei < want.Length && ehave[ei] == want[ei]) ei++;
                    int e0 = Math.Max(0, ei - 200);
                    Fail("matchsession." + name + "\n  @" + ei
                        + "\n  got=" + ehave.Substring(e0, Math.Min(420, ehave.Length - e0))
                        + "\n want=" + want.Substring(e0, Math.Min(420, want.Length - e0)));
                }
                count++;
                continue;
            }

            if (baseName == "final:host")
            {
                var sentF = new List<object>();
                var bcastF = new List<object>();
                var fopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", false, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", true, "connected", true),
                    },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentF.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastF.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sf = new MatchSession(fopts, data);
                var vf = (VirtualScheduler)sf.sched;

                Ctx FSnap()
                {
                    var pub = sf.PublicView();
                    var by = new Ctx(StringComparer.Ordinal);
                    if (sf.bossPool != null)
                        foreach (var kv in sf.bossPool.ByPlayer.OrderBy(k => k.Key, StringComparer.Ordinal))
                            by[kv.Key] = kv.Value;
                    return KitShared.M(
                        "phase", sf.phase, "deadline", sf.deadline, "overtimeAt", sf.overtimeAt,
                        "round", (double)sf.round, "teamLp", sf.teamLp,
                        "pairs", sf.bossPairs?.Select(g => (object)g.Cast<object>().ToList()).ToList(),
                        "pool", sf.bossPool == null ? null : KitShared.M(
                            "hp", sf.bossPool.Hp, "max", sf.bossPool.MaxHp, "by", by),
                        "fields", sf.fields.Select(f => (object)KitShared.M(
                            "fieldId", KitShared.Get(f, "fieldId"), "kind", KitShared.Get(f, "kind"),
                            "players", (KitShared.Get(f, "players") as List<object>)?.ToList() ?? new List<object>(),
                            "live", Json.Truthy(KitShared.Get(f, "live")), "mode", KitShared.Get(f, "mode"),
                            "cc", Json.Truthy(KitShared.Get(f, "cc")),
                            "hasSpec", KitShared.Get(f, "spec") != null,
                            "authority", KitShared.Get(f, "authority"))).ToList(),
                        "pub", KitShared.M(
                            "phase", KitShared.Get(pub, "phase"), "bossHp", KitShared.Get(pub, "bossHp"),
                            "teamLp", KitShared.Get(pub, "teamLp"),
                            "fields", (double)((KitShared.Get(pub, "fields") as List<object>)?.Count ?? 0)),
                        "bossClockOn", sf.bossClockOn, "bossStartAt", sf.bossStartAt ?? 0,
                        "sentLen", (double)sentF.Count, "bcastLen", (double)bcastF.Count);
                }
                sf.round = sf.boot.gd.BossRound;
                foreach (var p in sf.order) p.lp = 10;
                MatchBossRounds.StartFinalAssault(sf, false);
                var snapF = FSnap();
                vf.Advance(250);
                var afterTick = KitShared.M(
                    "phase", sf.phase, "bossClockOn", sf.bossClockOn, "teamLp", sf.teamLp,
                    "poolHp", sf.bossPool?.Hp,
                    "fields", sf.fields.Select(f => (object)KitShared.M(
                        "fieldId", KitShared.Get(f, "fieldId"), "live", Json.Truthy(KitShared.Get(f, "live")),
                        "done", Json.Truthy(KitShared.Get(f, "done")))).ToList());
                var fsnap = KitShared.M(
                    "snap", snapF, "afterTick", afterTick,
                    "out", new List<object> { new List<object> { "tick", null } });

                string fhave = Canon(fsnap);
                if (fhave != want)
                {
                    int fi = 0;
                    while (fi < fhave.Length && fi < want.Length && fhave[fi] == want[fi]) fi++;
                    int f0 = Math.Max(0, fi - 200);
                    Fail("matchsession." + name + "\n  @" + fi
                        + "\n  got=" + fhave.Substring(f0, Math.Min(420, fhave.Length - f0))
                        + "\n want=" + want.Substring(f0, Math.Min(420, want.Length - f0)));
                }
                count++;
                continue;
            }

            if (baseName == "bossReport:host")
            {
                var sentB = new List<object>();
                var bcastB = new List<object>();
                var bopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentB.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastB.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sb = new MatchSession(bopts, data);
                var vb = (VirtualScheduler)sb.sched;

                Ctx BSnap()
                {
                    var pool = new Ctx(StringComparer.Ordinal);
                    if (sb.bossPool != null)
                        foreach (var kv in sb.bossPool.ByPlayer.OrderBy(k => k.Key, StringComparer.Ordinal))
                            pool[kv.Key] = kv.Value;
                    return KitShared.M(
                        "phase", sb.phase, "ended", sb.ended, "finalEnding", sb.finalEnding,
                        "teamLp", sb.teamLp,
                        "pool", sb.bossPool == null ? null : KitShared.M(
                            "hp", sb.bossPool.Hp, "max", sb.bossPool.MaxHp, "by", pool),
                        "fields", sb.fields.Select(f => (object)KitShared.M(
                            "fieldId", KitShared.Get(f, "fieldId"), "kind", KitShared.Get(f, "kind"),
                            "done", Json.Truthy(KitShared.Get(f, "done")),
                            "live", Json.Truthy(KitShared.Get(f, "live")),
                            "authority", KitShared.Get(f, "authority"), "mode", KitShared.Get(f, "mode"),
                            "bossAcked", KitShared.Get(f, "bossAcked"),
                            "lpAcked", KitShared.Get(f, "lpAcked"), "lpReported", KitShared.Get(f, "lpReported"),
                            "held", KitShared.Get(KitShared.Get(f, "heldResult") as Dictionary<string, object>, "reason"),
                            "resultReason", KitShared.Get(KitShared.Get(f, "result") as Dictionary<string, object>, "reason"),
                            "resultSource", KitShared.Get(f, "resultSource"),
                            "progress", KitShared.M(
                                "gt", KitShared.Get(KitShared.Get(f, "progress"), "gt"),
                                "total", KitShared.Get(KitShared.Get(f, "progress"), "total"),
                                "killed", KitShared.Get(KitShared.Get(f, "progress"), "killed"),
                                "resolved", KitShared.Get(KitShared.Get(f, "progress"), "resolved")))).ToList(),
                        "verifyStats", KitShared.M(
                            "checked", (double)sb.verifyStats.@checked,
                            "mismatches", (double)sb.verifyStats.mismatches,
                            "rejected", (double)sb.verifyStats.rejected,
                            "takeovers", (double)sb.verifyStats.takeovers),
                        "sentLen", (double)sentB.Count, "bcastLen", (double)bcastB.Count);
                }

                sb.round = sb.boot.gd.BossRound;
                foreach (var p in sb.order) p.lp = 10;
                MatchBossRounds.StartFinalAssault(sb, false);
                var bf = sb.fields.First(f => KitShared.Get(f, "authority") is string);
                string auth = KitShared.Get(bf, "authority") as string;
                string other = sb.order.First(p => !p.isBot && p.playerId != auth).playerId;
                var per = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pid in (KitShared.Get(bf, "players") as List<object>).OfType<string>())
                    per[pid] = KitShared.M(
                        "killed", 0.0, "total", 0.0, "leaked", new List<object>(), "perfect", true,
                        "layerGains", new Dictionary<string, object>(StringComparer.Ordinal), "coins", 0.0,
                        "damageDealt", 0.0, "bossDamage", 1e9, "healingDone", 0.0, "deaths", 0.0,
                        "unitsEnd", new List<object>(), "unitStats", new List<object>());
                var cleared = KitShared.M(
                    "time", 1.0, "reason", "cleared",
                    "perPlayer", per);
                string battleId = KitShared.Get(bf, "battleId") as string;
                var outB = new List<object>();
                void StepB(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outB.Add(new List<object> { label, r });
                }
                vb.Advance(1000);
                var startB = BSnap();
                StepB("impersonate", () => sb.Platform.Handle(other, KitShared.M(
                    "t", "b.progress", "battleId", battleId, "gt", 2.0, "total", 10.0, "killed", 2.0,
                    "resolved", 2.0, "bossDmg", 9e8,
                    "by", KitShared.M(other, 9e8), "leaks", 1.0,
                    "leaksBy", KitShared.M(other, 1.0))));
                StepB("progress", () => sb.Platform.Handle(auth, KitShared.M(
                    "t", "b.progress", "battleId", battleId, "gt", 2.0, "total", 10.0, "killed", 2.0,
                    "resolved", 2.0, "bossDmg", 1000.0,
                    "by", KitShared.M(auth, 1000.0), "leaks", 1.0,
                    "leaksBy", KitShared.M(auth, 1.0))));
                var afterProgress = BSnap();
                StepB("resultOther", () => sb.Platform.Handle(other, KitShared.M(
                    "t", "b.result", "battleId", battleId, "result", cleared)));
                StepB("resultHeld", () => sb.Platform.Handle(auth, KitShared.M(
                    "t", "b.result", "battleId", battleId, "result", cleared)));
                var afterResult = BSnap();
                StepB("drain", () =>
                {
                    var pid0 = (KitShared.Get(bf, "players") as List<object>).OfType<string>().First();
                    sb.bossPool.Damage(pid0, sb.bossPool.Hp);
                    sb.CheckFinalEnd();
                    return null;
                });
                var afterEnd = BSnap();
                vb.Advance(6000);
                var doneB = BSnap();
                var bsnap = KitShared.M(
                    "auth", auth, "other", other, "start", startB, "afterProgress", afterProgress,
                    "afterResult", afterResult, "afterEnd", afterEnd, "done", doneB, "out", outB,
                    "sentLen", (double)sentB.Count, "bcastLen", (double)bcastB.Count);

                string bhave = Canon(bsnap);
                if (bhave != want)
                {
                    int bi = 0;
                    while (bi < bhave.Length && bi < want.Length && bhave[bi] == want[bi]) bi++;
                    int b0 = Math.Max(0, bi - 200);
                    Fail("matchsession." + name + "\n  @" + bi
                        + "\n  got=" + bhave.Substring(b0, Math.Min(420, bhave.Length - b0))
                        + "\n want=" + want.Substring(b0, Math.Min(420, want.Length - b0)));
                }
                count++;
                continue;
            }

            if (baseName == "test:host")
            {
                var sentT = new List<object>();
                var bcastT = new List<object>();
                var topts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "test", true, "hostId", "p0",
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentT.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastT.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var st2 = new MatchSession(topts, data);
                var tp0 = st2.players["p0"];
                string chessId = st2.boot.gd.VisibleChess[0];
                const string itemId = "chess_item_1_01_e_a";
                string bondId = st2.boot.gd.BondIds.First(id => !st2.boot.gd.ModeInactiveBonds.Contains(id));

                Dictionary<string, object> TMsg(string cmd, Dictionary<string, object> args = null)
                    => args == null
                        ? KitShared.M("t", "g.test", "cmd", cmd)
                        : KitShared.M("t", "g.test", "cmd", cmd, "args", args);

                Ctx TSnap()
                {
                    var held = st2.TestHeldView;
                    var armed = st2.TestArmedView;
                    var layers = new Ctx(StringComparer.Ordinal);
                    foreach (var kv in tp0.layers.OrderBy(k => k.Key, StringComparer.Ordinal)) layers[kv.Key] = kv.Value;
                    var bonus = new Ctx(StringComparer.Ordinal);
                    foreach (var kv in tp0.bondCountBonus.OrderBy(k => k.Key, StringComparer.Ordinal)) bonus[kv.Key] = kv.Value;
                    return KitShared.M(
                        "phase", st2.phase, "deadline", st2.deadline, "testTimers", st2.testTimers,
                        "held", held == null ? null : KitShared.M("s", held.Seconds, "silent", held.Silent),
                        "armed", armed == null ? null : KitShared.M("s", armed.Seconds, "silent", armed.Silent),
                        "actions", (double)st2.testActions,
                        "log", st2.testLog.Select(e => (object)KitShared.M(
                            "seq", KitShared.Get(e, "seq"), "cmd", KitShared.Get(e, "cmd"),
                            "ok", Json.Truthy(KitShared.Get(e, "ok")), "code", KitShared.Get(e, "code"),
                            "args", KitShared.Get(e, "args"))).ToList(),
                        "p0", KitShared.M(
                            "funds", tp0.funds, "lp", tp0.lp, "band", tp0.bandId,
                            "hand", tp0.hand.Where(x => x != null).Select(x => (object)KitShared.M(
                                "kind", KitShared.Get(x, "kind"), "id", KitShared.Get(x, "id"))).ToList(),
                            "temp", tp0.temp.Where(x => x != null).Select(x => (object)KitShared.M(
                                "kind", KitShared.Get(x, "kind"), "id", KitShared.Get(x, "id"))).ToList(),
                            "layers", layers, "bonus", bonus),
                        "sentLen", (double)sentT.Count, "bcastLen", (double)bcastT.Count);
                }

                var outT = new List<object>();
                void StepT(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outT.Add(new List<object> { label, r });
                }
                st2.Platform.Start();
                var startT = TSnap();
                StepT("bot", () => st2.Platform.Handle("p1", TMsg("funds", KitShared.M("amount", 10.0))));
                StepT("spec", () => st2.Platform.Handle("s1", TMsg("funds", KitShared.M("amount", 10.0))));
                StepT("funds", () => st2.Platform.Handle("p0", TMsg("funds", KitShared.M("amount", 10.0))));
                StepT("chess", () => st2.Platform.Handle("p0", TMsg("chess", KitShared.M("id", chessId))));
                StepT("item", () => st2.Platform.Handle("p0", TMsg("item", KitShared.M("id", itemId))));
                StepT("lp", () => st2.Platform.Handle("p0", TMsg("lp", KitShared.M("value", 7.0))));
                StepT("bond", () => st2.Platform.Handle("p0", TMsg("bond", KitShared.M("id", bondId, "layers", 2.0))));
                StepT("badCmd", () => st2.Platform.Handle("p0", TMsg("nope", new Dictionary<string, object>(StringComparer.Ordinal))));
                var afterCmdsT = TSnap();
                StepT("timersOff", () => st2.Platform.Handle("p0", TMsg("timers", KitShared.M("on", false))));
                var heldT = TSnap();
                StepT("advance", () => st2.Platform.Handle("p0", TMsg("advance")));
                var afterAdvanceT = TSnap();
                for (int i = 0; i < 8; i++)
                    StepT("rate" + i, () => st2.Platform.Handle("p0", TMsg("funds", KitShared.M("amount", 10.0))));
                var doneT = TSnap();
                var tsnap = KitShared.M(
                    "start", startT, "afterCmds", afterCmdsT, "held", heldT,
                    "afterAdvance", afterAdvanceT, "done", doneT, "out", outT,
                    "sentLen", (double)sentT.Count, "bcastLen", (double)bcastT.Count);

                string thave = Canon(tsnap);
                if (thave != want)
                {
                    int ti = 0;
                    while (ti < thave.Length && ti < want.Length && thave[ti] == want[ti]) ti++;
                    int t0 = Math.Max(0, ti - 200);
                    Fail("matchsession." + name + "\n  @" + ti
                        + "\n  got=" + thave.Substring(t0, Math.Min(420, thave.Length - t0))
                        + "\n want=" + want.Substring(t0, Math.Min(420, want.Length - t0)));
                }
                count++;
                continue;
            }

            if (baseName == "unitStats:host")
            {
                var sentU = new List<object>();
                var bcastU = new List<object>();
                var uopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentU.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastU.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var su = new MatchSession(uopts, data);
                var vu = (VirtualScheduler)su.sched;
                var up1 = su.players["p1"];
                var outU = new List<object>();
                void StepU(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outU.Add(new List<object> { label, r });
                }
                StepU("early", () => su.UnitStats(up1, 3.0));
                su.StartRound(1);
                vu.Advance(2000);
                vu.Advance(3000);
                StepU("ok", () => su.UnitStats(up1, 7.0));
                StepU("cached", () => su.UnitStats(up1, null));
                StepU("emptyBoard", () => su.UnitStats(su.players["p0"], 8.0));
                var usnap = KitShared.M(
                    "phase", su.phase, "round", (double)su.round,
                    "sent", new List<object>(sentU), "out", outU,
                    "sentLen", (double)sentU.Count, "bcastLen", (double)bcastU.Count);

                string uhave = Canon(usnap);
                if (uhave != want)
                {
                    int ui = 0;
                    while (ui < uhave.Length && ui < want.Length && uhave[ui] == want[ui]) ui++;
                    int u0 = Math.Max(0, ui - 200);
                    Fail("matchsession." + name + "\n  @" + ui
                        + "\n  got=" + uhave.Substring(u0, Math.Min(420, uhave.Length - u0))
                        + "\n want=" + want.Substring(u0, Math.Min(420, want.Length - u0)));
                }
                count++;
                continue;
            }

            if (baseName == "rehearsal:host" || baseName == "rehearsal:takeover")
            {
                var sentR = new List<object>();
                var bcastR = new List<object>();
                var ropts2 = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "hostId", "p0", "botRehearsalDelegate", true, "botRehearsalDelegateMs", 3000.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentR.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastR.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sr = new MatchSession(ropts2, data);
                var vr = (VirtualScheduler)sr.sched;
                var rp1 = sr.players["p1"];

                Ctx RSnap()
                {
                    var tasks = sr.rehearsalState.tasks.Values
                        .OrderBy(t => t.id, StringComparer.Ordinal)
                        .Select(t => (object)KitShared.M(
                            "id", t.id, "exec", t.executor, "pending", t.job.pending, "done", t.job.done,
                            "inputs", (double)(t.job.inputs?.Count ?? 0), "plans", (double)t.job.plans.Count))
                        .ToList();
                    List<object> Frames(string t) => sentR
                        .Where(x => Equals(KitShared.Get(KitShared.Get(x, "msg"), "t"), t))
                        .Select(x =>
                        {
                            var msg = KitShared.Get(x, "msg");
                            if (t == "b.rehearsal")
                                return (object)KitShared.M(
                                    "to", KitShared.Get(x, "id"),
                                    "taskId", KitShared.Get(msg, "taskId"),
                                    "playerId", KitShared.Get(msg, "playerId"),
                                    "cap", KitShared.Get(msg, "cap"),
                                    "specs", (double)((KitShared.Get(msg, "specs") as List<object>)?.Count ?? 0));
                            return KitShared.M(
                                "to", KitShared.Get(x, "id"),
                                "taskId", KitShared.Get(msg, "taskId"));
                        })
                        .ToList();
                    return KitShared.M(
                        "phase", sr.phase, "round", (double)sr.round,
                        "tasks", tasks,
                        "stats", KitShared.M(
                            "delegated", sr.rehearsalState.stats.delegated,
                            "answered", sr.rehearsalState.stats.answered,
                            "takeovers", sr.rehearsalState.stats.takeovers),
                        "ready", sr.order.Select(p => (object)KitShared.M(
                            "id", p.playerId, "ready", p.ready)).ToList(),
                        "board", MatchBoard.BoardOrder(rp1.board.Entries)
                            .Select(e => (object)MatchBoard.TileKey(e.r, e.c))
                            .OrderBy(k => (string)k, StringComparer.Ordinal).ToList(),
                        "rehFrames", Frames("b.rehearsal"),
                        "cancelFrames", Frames("b.rehearsalCancel"),
                        "sentLen", (double)sentR.Count, "bcastLen", (double)bcastR.Count);
                }

                var outR = new List<object>();
                void StepR(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outR.Add(new List<object> { label, r });
                }
                sr.StartRound(1);
                vr.Advance(2000);
                vr.Advance(3000);
                var pendingR = RSnap();
                if (baseName == "rehearsal:host")
                {
                    var task = sr.rehearsalState.tasks.Values.OrderBy(t => t.id, StringComparer.Ordinal).First();
                    int inputs = task.job.inputs?.Count ?? 0;
                    double choice = Math.Min(1, Math.Max(0, inputs - 1));
                    StepR("answer", () => sr.Platform.Handle("p0", KitShared.M(
                        "t", "b.rehearsalResult", "taskId", task.id, "choice", choice)));
                    var doneR = RSnap();
                    var rsnap2 = KitShared.M("pending", pendingR, "done", doneR, "out", outR);
                    string rhave2 = Canon(rsnap2);
                    if (rhave2 != want)
                    {
                        int ri2 = 0;
                        while (ri2 < rhave2.Length && ri2 < want.Length && rhave2[ri2] == want[ri2]) ri2++;
                        int r02 = Math.Max(0, ri2 - 200);
                        Fail("matchsession." + name + "\n  @" + ri2
                            + "\n  got=" + rhave2.Substring(r02, Math.Min(420, rhave2.Length - r02))
                            + "\n want=" + want.Substring(r02, Math.Min(420, want.Length - r02)));
                    }
                    count++;
                    continue;
                }
                StepR("setHost", () => { sr.SetHost("p2"); return null; });
                var afterHostR = RSnap();
                vr.Advance(0);
                var doneTk = RSnap();
                var tksnap = KitShared.M("pending", pendingR, "afterHost", afterHostR, "done", doneTk, "out", outR);
                string thave2 = Canon(tksnap);
                if (thave2 != want)
                {
                    int ti2 = 0;
                    while (ti2 < thave2.Length && ti2 < want.Length && thave2[ti2] == want[ti2]) ti2++;
                    int t02 = Math.Max(0, ti2 - 200);
                    Fail("matchsession." + name + "\n  @" + ti2
                        + "\n  got=" + thave2.Substring(t02, Math.Min(420, thave2.Length - t02))
                        + "\n want=" + want.Substring(t02, Math.Min(420, want.Length - t02)));
                }
                count++;
                continue;
            }

            if (baseName == "dev:host")
            {
                var sentD = new List<object>();
                var bcastD = new List<object>();
                var dopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "dev", true,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentD.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastD.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sd = new MatchSession(dopts, data);
                var dp0 = sd.players["p0"];
                string chessId = sd.boot.gd.VisibleChess[0];
                const string itemId = "chess_item_1_01_e_a";
                string bondId = sd.boot.gd.BondIds.First(id => !sd.boot.gd.ModeInactiveBonds.Contains(id));
                string bandId = sd.boot.gd.BandIds()[0];
                string enemyKey = ((Ctx)data["enemies"]).Keys.First();
                string bossId = ((Ctx)data["bosses"]).Keys.First();
                string stageId = ((Ctx)data["stages"]).Keys.First(k => k != sd.stageId);

                Ctx DSnap()
                {
                    var extra = sd.devExtraEnemies.Select(e => (object)KitShared.M(
                        "enemyKey", KitShared.Get(e, "enemyKey"),
                        "time", KitShared.Get(e, "time"),
                        "count", KitShared.Get(e, "count"),
                        "interval", KitShared.Get(e, "interval"),
                        "routeIndex", KitShared.Get(e, "routeIndex"))).ToList();
                    var layers = new Ctx(StringComparer.Ordinal);
                    foreach (var kv in dp0.layers.OrderBy(k => k.Key, StringComparer.Ordinal)) layers[kv.Key] = kv.Value;
                    List<object> Pieces(List<Dictionary<string, object>> xs)
                        => xs.Where(x => x != null).Select(x => (object)KitShared.M(
                            "kind", KitShared.Get(x, "kind"), "id", KitShared.Get(x, "id"))).ToList();
                    var devExt = new Ctx(StringComparer.Ordinal);
                    foreach (var x in dp0.hand.Concat(dp0.temp).Where(x => x != null))
                    {
                        var md = KitShared.Get(KitShared.Get(x, "meta") as Dictionary<string, object>, "data")
                            as Dictionary<string, object>;
                        if (md != null && KitShared.Get(md, "devExt") is Dictionary<string, object> ext)
                            devExt[KitShared.Get(x, "id") as string] = ext;
                    }
                    List<object> bossPairs = null;
                    if (sd.bossPairs != null)
                        bossPairs = sd.bossPairs.Select(g => (object)g.Cast<object>().ToList()).ToList();
                    var toasts = sentD
                        .Where(x => Equals(KitShared.Get(KitShared.Get(x, "msg"), "t"), "m.toast"))
                        .Select(x =>
                        {
                            var mm = KitShared.Get(x, "msg");
                            return (object)KitShared.M(
                                "to", KitShared.Get(x, "id"), "kind", KitShared.Get(mm, "kind"),
                                "msgid", KitShared.Get(mm, "msgid"), "text", KitShared.Get(mm, "text"));
                        })
                        .ToList();
                    return KitShared.M(
                        "phase", sd.phase, "round", (double)sd.round, "dev", false, "stageId", sd.stageId,
                        "devRoundKind", null,
                        "bossId", sd.bossId, "hiddenBossId", sd.hiddenBossId,
                        "extra", extra,
                        "enemyOv", sd.devEnemyOverrides.Keys.OrderBy(k => k, StringComparer.Ordinal)
                            .Cast<object>().ToList(),
                        "bossOv", sd.devBossOverrides.Keys.OrderBy(k => k, StringComparer.Ordinal)
                            .Cast<object>().ToList(),
                        "shopOverride", sd.boot.gd.shopSlotOverride,
                        "bossPairs", bossPairs,
                        "bossWaves", sd.bossWaves == null ? null : (object)(double)sd.bossWaves.Count,
                        "p0", KitShared.M(
                            "funds", dp0.funds, "lp", dp0.lp, "band", dp0.bandId,
                            "level", KitShared.Get(dp0.shop, "level"),
                            "hand", Pieces(dp0.hand), "temp", Pieces(dp0.temp),
                            "layers", layers, "devExt", devExt),
                        "toasts", toasts,
                        "sentLen", (double)sentD.Count, "bcastLen", (double)bcastD.Count);
                }

                var outD = new List<object>();
                void StepD(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outD.Add(new List<object> { label, r });
                }
                sd.Platform.Start();
                var startD = DSnap();
                StepD("bad", () => sd.Platform.Handle("p0", KitShared.M("t", "g.dev", "action", "nope")));
                StepD("fundsZero", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "funds", "funds", 0.0)));
                StepD("fundsFrac", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "funds", "funds", 2.5)));
                StepD("funds", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "funds", "funds", 25.0)));
                StepD("legacyFunds", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "funds", 5.0)));
                var afterFundsD = DSnap();
                StepD("lpBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "lp", "lp", "x")));
                StepD("lp", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "lp", "lp", 120.0)));
                StepD("lpLow", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "lp", "lp", -3.0)));
                StepD("shopLevelBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "shopLevel", "shopLevel", "x")));
                StepD("shopLevel", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "shopLevel", "shopLevel", 99.0)));
                StepD("shopSlotsBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "shopSlots")));
                StepD("shopSlots", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "shopSlots", "chessSlots", 5.0, "itemSlots", 2.0)));
                StepD("layersBad", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "layers", "bondId", 5.0, "layers", 2.0)));
                StepD("layers", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "layers", "bondId", bondId, "layers", 3.0)));
                StepD("bandBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "band", "bandId", "nope")));
                StepD("band", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "band", "bandId", bandId)));
                StepD("itemBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "item", "itemId", "nope")));
                StepD("item", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "item", "itemId", itemId)));
                StepD("chessBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "grantChess", "chessId", "nope")));
                StepD("chess", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "grantChess", "chessId", chessId,
                    "overrides", KitShared.M("atk", 5.0, "hp", 99.0))));
                StepD("enemyBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "spawnEnemy", "enemyKey", "nope")));
                StepD("enemy1", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "spawnEnemy", "enemyKey", enemyKey, "count", 2.0,
                    "overrides", KitShared.M("atk", 3.0))));
                StepD("enemy2", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "spawnEnemy", "enemyKey", enemyKey, "routeIndex", 1.0)));
                StepD("enemyOverride", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "enemyOverride", "enemyKey", enemyKey,
                    "overrides", KitShared.M("atk", 7.0))));
                StepD("roundKindBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "roundKind", "kind", "x")));
                StepD("roundKind", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "roundKind", "kind", "boss")));
                StepD("stageBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "stage", "stageId", "nope")));
                StepD("stage", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "stage", "stageId", stageId)));
                StepD("bossBad", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "boss", "bossId", "nope")));
                StepD("boss", () => sd.Platform.Handle("p0", KitShared.M(
                    "t", "g.dev", "action", "boss", "bossId", bossId,
                    "overrides", KitShared.M("stats", KitShared.M("maxHp", 654.0)))));
                sd.round = sd.boot.gd.BossRound;
                StepD("bossNow", () => sd.Platform.Handle("p0",
                    KitShared.M("t", "g.dev", "action", "boss", "bossId", bossId)));
                var doneD = DSnap();
                var dsnap = KitShared.M("start", startD, "afterFunds", afterFundsD, "done", doneD, "out", outD);

                string dhave = Canon(dsnap);
                if (dhave != want)
                {
                    int di = 0;
                    while (di < dhave.Length && di < want.Length && dhave[di] == want[di]) di++;
                    int d0 = Math.Max(0, di - 200);
                    Fail("matchsession." + name + "\n  @" + di
                        + "\n  got=" + dhave.Substring(d0, Math.Min(420, dhave.Length - d0))
                        + "\n want=" + want.Substring(d0, Math.Min(420, want.Length - d0)));
                }
                count++;
                continue;
            }


            if (baseName == "audit:host")
            {
                var sentA = new List<object>();
                var bcastA = new List<object>();
                var aopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object>(),
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentA.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastA.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var sa = new MatchSession(aopts, data);
                var auditA = MatchAudit.Attach(sa, false);
                var ap0 = sa.players["p0"];
                var outA = new List<object>();
                void StepA(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outA.Add(new List<object> { label, r });
                }
                sa.Platform.Start();
                StepA("band", () => { sa.EnterBandDraft(); return null; });
                StepA("battleCheck", () => { sa.EnterBattleCheck(); return null; });
                StepA("round", () => { sa.StartRound(1); return null; });
                sa.phase = "PREP";
                StepA("buy", () => sa.Platform.Handle("p0", KitShared.M("t", "g.buy", "slot", 0.0)));
                var boughtA = ap0.hand.FirstOrDefault(x => x != null);
                StepA("sell", () => sa.Platform.Handle("p0", KitShared.M("t", "g.sell",
                    "uid", boughtA == null ? (object)(-1.0) : KitShared.Get(boughtA, "uid"))));
                StepA("refresh", () => sa.Platform.Handle("p0", KitShared.M("t", "g.refresh")));
                StepA("levelUp", () => sa.Platform.Handle("p0", KitShared.M("t", "g.levelUp")));
                StepA("merges", () =>
                {
                    string id = sa.boot.gd.VisibleChess[0];
                    for (int i = 0; i < 3; i++) ap0.AcquireChess(id, source: "test", silent: true);
                    return null;
                });
                StepA("ready", () => sa.Platform.Handle("p0", KitShared.M("t", "g.ready", "ready", true)));
                var asnap = KitShared.M(
                    "checks", (double)auditA.checks, "phases", (double)auditA.phases,
                    "violations", auditA.violations.Cast<object>().ToList(),
                    "odds", auditA.odds, "out", outA,
                    "sentLen", (double)sentA.Count, "bcastLen", (double)bcastA.Count);

                string ah = Canon(asnap);
                if (ah != want)
                {
                    int ai = 0;
                    while (ai < ah.Length && ai < want.Length && ah[ai] == want[ai]) ai++;
                    int a0 = Math.Max(0, ai - 200);
                    Fail("matchsession." + name + "\n  @" + ai
                        + "\n  got=" + ah.Substring(a0, Math.Min(420, ah.Length - a0))
                        + "\n want=" + want.Substring(a0, Math.Min(420, want.Length - a0)));
                }
                count++;
                continue;
            }

            if (baseName == "intents:prep")
            {
                var sentI = new List<object>();
                var bcastI = new List<object>();
                var iopts = KitShared.M(
                    "seats", new List<object>
                    {
                        KitShared.M("seat", 0.0, "playerId", "p0", "name", "P0", "isBot", false, "connected", true),
                        KitShared.M("seat", 1.0, "playerId", "p1", "name", "P1", "isBot", true, "connected", true),
                        KitShared.M("seat", 2.0, "playerId", "p2", "name", "P2", "isBot", false, "connected", true),
                    },
                    "spectators", new List<object> { "s1" },
                    "mode", "coop", "difficulty", "NORMAL", "data", data, "seed", 777.0,
                    "scheduler", new VirtualScheduler(1000),
                    "send", (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
                    {
                        sentI.Add(KitShared.M("id", id, "msg", msg));
                        return true;
                    }),
                    "broadcast", (Action<Dictionary<string, object>>)(msg => bcastI.Add(msg)),
                    "onEnd", (Action<Dictionary<string, object>>)(_ => { }));
                var s6 = new MatchSession(iopts, data);
                var ip0 = s6.players["p0"];
                ip0.funds = 30;
                var outI = new List<object>();
                void StepI(string label, Func<object> fn)
                {
                    object r;
                    try { r = fn(); }
                    catch (Exception e) { r = KitShared.M("thrown", e.Message); }
                    outI.Add(new List<object> { label, r });
                }
                Ctx P0Snap(MatchPlayerState p) => KitShared.M(
                    "funds", p.funds, "pending", p.pendingFunds, "ready", p.ready, "infoReady", p.infoReady,
                    "autoplay", p.autoplay, "lastEmoteAt", p.lastEmoteAt,
                    "level", KitShared.Num(KitShared.Get(p.shop, "level")),
                    "slots", ((KitShared.Get(p.shop, "slots") as List<object>) ?? new List<object>()).Select(s =>
                        s is Ctx sd ? (object)KitShared.M(
                            "id", KitShared.Get(sd, "id"), "sold", Json.Truthy(KitShared.Get(sd, "sold")))
                        : null).ToList(),
                    "hand", p.hand.Select(x => x == null ? null : (object)KitShared.M(
                        "id", KitShared.Get(x, "id"), "uid", KitShared.Get(x, "uid"), "kind", KitShared.Get(x, "kind"))).ToList(),
                    "temp", p.temp.Select(x => x == null ? null : (object)KitShared.M(
                        "id", KitShared.Get(x, "id"), "uid", KitShared.Get(x, "uid"), "kind", KitShared.Get(x, "kind"))).ToList(),
                    "board", MatchBoard.BoardOrder(p.board.Entries).Select(e => (object)MatchBoard.TileKey(e.r, e.c)).ToList(),
                    "stats", KitShared.M(
                        "buys", KitShared.Get(p.stats, "buys"), "sells", KitShared.Get(p.stats, "sells"),
                        "refreshes", KitShared.Get(p.stats, "refreshes"), "spent", KitShared.Get(p.stats, "spent")));

                StepI("autoplayOn", () => s6.Platform.Handle("p0", KitShared.M("t", "g.autoplay", "on", true)));
                StepI("autoplayOff", () => s6.Platform.Handle("p0", KitShared.M("t", "g.autoplay", "on", false)));
                s6.phase = "INFO_CHECK";
                StepI("infoBadRev", () => s6.Platform.Handle("p0", KitShared.M("t", "g.infoReady", "setupRevision", 9.0)));
                StepI("infoOk", () => s6.Platform.Handle("p0", KitShared.M("t", "g.infoReady", "setupRevision", 0.0)));
                StepI("infoAgain", () => s6.Platform.Handle("p0", KitShared.M("t", "g.infoReady", "setupRevision", 0.0)));
                s6.phase = "PREP";
                StepI("pause", () => s6.Platform.Handle("p0", KitShared.M("t", "g.pause", "on", true)));
                StepI("buy0", () => s6.Platform.Handle("p0", KitShared.M("t", "g.buy", "slot", 0.0)));
                var bought = ip0.hand.FirstOrDefault(x => x != null);
                StepI("sell", () => s6.Platform.Handle("p0", KitShared.M("t", "g.sell",
                    "uid", bought == null ? (object)(-1.0) : KitShared.Get(bought, "uid"))));
                StepI("refresh", () => s6.Platform.Handle("p0", KitShared.M("t", "g.refresh")));
                StepI("freeze", () => s6.Platform.Handle("p0", KitShared.M("t", "g.freeze")));
                StepI("levelUp", () => s6.Platform.Handle("p0", KitShared.M("t", "g.levelUp")));
                StepI("ready", () => s6.Platform.Handle("p0", KitShared.M("t", "g.ready", "ready", true)));
                StepI("publicFull", () => s6.Platform.Handle("p0", KitShared.M("t", "g.publicFull")));
                StepI("emote", () => s6.Platform.Handle("p0",
                    KitShared.M("t", "g.emote", "id", "autochess_battle_happy")));
                StepI("unknown", () => s6.Platform.Handle("p0", KitShared.M("t", "g.bogus")));

                var isnap = KitShared.M(
                    "out", outI, "p0", P0Snap(ip0), "pub", s6.PublicView(),
                    "sent", new List<object>(sentI), "bcast", new List<object>(bcastI));
                string ihave = Canon(isnap);
                if (ihave != want)
                {
                    int ii = 0;
                    while (ii < ihave.Length && ii < want.Length && ihave[ii] == want[ii]) ii++;
                    int i0 = Math.Max(0, ii - 200);
                    Fail("matchsession." + name + "\n  @" + ii
                        + "\n  got=" + ihave.Substring(i0, Math.Min(420, ihave.Length - i0))
                        + "\n want=" + want.Substring(i0, Math.Min(420, want.Length - i0)));
                }
                count++;
                continue;
            }

            var opts = OptionsOf(baseName);
            if (opts == null)
            {
                Fail("matchsession." + name + " (missing scenario)");
                continue;
            }
            var sent = new List<object>();
            var bcast = new List<object>();
            opts["send"] = (Func<string, Dictionary<string, object>, bool>)((id, msg) =>
            {
                sent.Add(KitShared.M("to", id, "msg", msg));
                return true;
            });
            opts["broadcast"] = (Action<Dictionary<string, object>>)(msg => bcast.Add(msg));
            opts["onEnd"] = (Action<Dictionary<string, object>>)(_ => { });

            if (name == "offers")
            {
                var offersSession = new MatchSession(opts, data);
                string ohave = Canon(OffersSnap(offersSession));
                if (ohave != want) Fail("matchsession.offers\n  got=" + Cut(ohave) + "\n want=" + Cut(want));
                count++;
                continue;
            }

            var session = new MatchSession(opts, data);
            var snap = SessionSnap(session);
            snap["sendHuman"] = session.TrySendTo("p0", KitShared.M("t", "probe"));
            snap["sendBot"] = session.TrySendTo("p1", KitShared.M("t", "probe"));
            snap["sendNone"] = session.TrySendTo("nope", KitShared.M("t", "probe"));
            session.Toast(session.players["p0"], "info", "hi");
            session.MarkPrivate(session.players["p0"]);
            session.Flush(true);
            snap["sent"] = sent;
            snap["bcast"] = bcast;

            int fired = 0;
            session.SetDeadline(2, () => fired++);
            Ctx infraSnap = InfraSnap(session);
            if (session.sched is VirtualScheduler vs) vs.Advance(2500);
            infraSnap["fired"] = (double)fired;
            infraSnap["armedAfterFire"] = session.HasPhaseTimer;
            infraSnap["deadlineAfter"] = session.deadline;
            session.CancelPhaseTimer();
            infraSnap["armedAfterCancel"] = session.HasPhaseTimer;

            string have = Canon(infra ? infraSnap : snap);
            if (have != want)
            {
                int di = 0;
                while (di < have.Length && di < want.Length && have[di] == want[di]) di++;
                int d0 = Math.Max(0, di - 120);
                Fail("matchsession." + name + "\n  @" + di
                    + "\n  got=" + Cut(have.Substring(d0, Math.Min(300, have.Length - d0)))
                    + "\n want=" + Cut(want.Substring(d0, Math.Min(300, want.Length - d0))));
            }
            count++;
        }
        Console.WriteLine("matchsession 对拍 " + count + " 项");
    }
}
