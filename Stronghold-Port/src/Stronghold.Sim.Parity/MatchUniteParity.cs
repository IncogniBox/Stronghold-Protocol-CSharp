// Stronghold.Sim.Parity / MatchUniteParity.cs
//
// server/match/unite.js + unite100.mjs 的对拍（联防规划 / 帮手排序 / LP 归属 / 100 席按队阶段 1·2）。
// 夹具是 7 位合成棋手（两个小队）+ 每位棋手的战果；敌人记录取真实 enemies.json。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeUniteGd : IMatchGameData
    {
        public Dictionary<string, object> enemies, waves, factions, config;
        public int Difficulty => 2;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string>();
        public Dictionary<string, object> Bond(string id) => null;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> Chess(string id) => null;
        public int PoolCopies(string id) => 1;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> StandIn(string chessId) => null;

        public Dictionary<string, object> Enemy(string key) => Json.Get(enemies, key) as Dictionary<string, object>;
        public Dictionary<string, object> Wave(string id) => Json.Get(waves, id) as Dictionary<string, object>;
        public Dictionary<string, object> Factions => factions;
        public string ModeId => "mode_multi_hard";
        public Dictionary<string, object> Unite => Json.Get(config, "unite") as Dictionary<string, object>
            ?? KitShared.M("maxHelpers", 2.0, "templates", KitShared.M(
                "1", "act1autochess_escaped_single", "2", "act1autochess_escaped_multi"));
    }

    static void CompareMatchUnite(string path, string root)
    {
        var enemies = (Dictionary<string, object>)Json.Parse(File.ReadAllText(
            Path.Combine(root, "reference", "app", "data", "enemies.json")));
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var gd = new FakeUniteGd
        {
            enemies = enemies,
            waves = Load("waves.json"),
            factions = Load("factions.json"),
            config = Load("config.json"),
        };

        MatchPlayerState Mk(int seat, List<Dictionary<string, object>> board,
            Dictionary<string, object> bonds, Dictionary<string, double> layers,
            Dictionary<string, double> pending, List<Dictionary<string, object>> bounties, bool alive = true)
        {
            var ps = new MatchPlayerState
            {
                playerId = "p" + seat, seat = seat, alive = alive,
                bonds = bonds ?? new Dictionary<string, object>(StringComparer.Ordinal),
                layers = layers ?? new Dictionary<string, double>(StringComparer.Ordinal),
                pendingLayerGains = pending,
                bounties = bounties ?? new List<Dictionary<string, object>>(),
            };
            for (int i = 0; i < (board ?? new List<Dictionary<string, object>>()).Count; i++)
                ps.board.Set("k" + i, board[i]);
            return ps;
        }
        Dictionary<string, object> Piece(string kind, double uid) => KitShared.M("kind", kind, "uid", uid);
        Dictionary<string, object> BondRec(bool active, double layers = 0)
            => KitShared.M("active", active, "layers", layers);

        var P = new List<MatchPlayerState>
        {
            Mk(0, new List<Dictionary<string, object>> { Piece("chess", 1), Piece("chess", 2), Piece("token", 3) },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = BondRec(true, 0) },
                new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 0 },
                new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 2 },
                new List<Dictionary<string, object>>
                {
                    KitShared.M("id", "c1", "card",
                        KitShared.M("enemyKey", "enemy_1422_lrsldr", "coin", 5.0, "payout", "kill")),
                }),
            Mk(1, new List<Dictionary<string, object>> { Piece("chess", 4) },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = BondRec(true) },
                new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 1 }, null,
                new List<Dictionary<string, object>>()),
            Mk(2, new List<Dictionary<string, object>>(), null, null, null, null),
            Mk(3, new List<Dictionary<string, object>> { Piece("chess", 7), Piece("chess", 8), Piece("chess", 9) },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["b7"] = BondRec(true, 2) },
                new Dictionary<string, double>(StringComparer.Ordinal), null,
                new List<Dictionary<string, object>>()),
            Mk(4, new List<Dictionary<string, object>> { Piece("chess", 10) }, null, null, null, null),
            Mk(5, new List<Dictionary<string, object>> { Piece("chess", 11), Piece("chess", 12) }, null, null, null, null),
            Mk(6, new List<Dictionary<string, object>> { Piece("chess", 13) }, null, null, null, null),
        };
        var results = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["p0"] = KitShared.M("leaked", new List<object>
            {
                KitShared.M("enemyKey", "enemy_1422_lrsldr", "mods", KitShared.M("bountyId", "c1"), "lpr", 1.0, "tag", "bounty"),
                KitShared.M("enemyKey", "nope"),
                KitShared.M("enemyKey", "enemy_1005_yokai", "counted", false),
            }, "perfect", false),
            ["p1"] = KitShared.M("leaked", new List<object>
            {
                KitShared.M("enemyKey", "enemy_1005_yokai", "mods", KitShared.M("bountyId", "cX")),
                KitShared.M("enemyKey", "enemy_1427_lrnazg", "mods", KitShared.M("bountyCoins", 2.7)),
            }, "perfect", false),
            ["p2"] = KitShared.M("leaked", new List<object>(), "perfect", true, "unitsEnd", new List<object>()),
            ["p3"] = KitShared.M("leaked", new List<object>(), "perfect", true, "unitsEnd", new List<object>
            {
                KitShared.M("uid", 7.0, "alive", true), KitShared.M("uid", 8.0, "alive", false),
            }),
            ["p4"] = KitShared.M("leaked", new List<object> { KitShared.M("enemyKey", "enemy_1005_yokai") }, "perfect", false),
            ["p5"] = KitShared.M("leaked", new List<object>(), "perfect", true, "unitsEnd", new List<object>()),
            ["p6"] = KitShared.M("leaked", new List<object>(), "perfect", true),
        };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = Copy(value);
        static object Copy(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Copy(kv.Value);
                return o;
            }
            if (v is List<object> l) return l.Select(Copy).ToList();
            return v;
        }
        object PlanSummary(MatchUnite.UnitePlan plan) => plan == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["helpers"] = plan.helpers.Select(p => (object)p.playerId).ToList(),
            ["leakers"] = plan.leakers.Select(p => (object)p.playerId).ToList(),
            ["leaked"] = plan.leaked.Cast<object>().ToList(),
            ["notReentered"] = plan.notReentered.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, (double)kv.Value }).ToList(),
        };
        object Stats(MatchUnite.HelperStat s) => KitShared.M(
            "units", s.units, "active", s.active, "layers", s.layers, "standing", s.standing);

        // ---- helperStats / helperOrder ------------------------------------------------------------------------------
        Put("helperStats", P.Select(ps => (object)Stats(MatchUnite.HelperStats(gd, ps, results))).ToList());
        Put("helperOrder", new List<object>
        {
            MatchUnite.HelperOrder(gd, new List<MatchPlayerState> { P[2], P[3] }, results)
                .Select(p => (object)p.playerId).ToList(),
            MatchUnite.HelperOrder(gd, new List<MatchPlayerState> { P[5], P[6] }, results)
                .Select(p => (object)p.playerId).ToList(),
            MatchUnite.HelperOrder(gd, new List<MatchPlayerState> { P[2], P[3], P[5] }, results)
                .Select(p => (object)p.playerId).ToList(),
        });

        // ---- planUnite ----------------------------------------------------------------------------------------------
        var plan = MatchUnite.PlanUnite(gd, false, P, results) as MatchUnite.UnitePlan;
        Put("planUnite", PlanSummary(plan));
        Put("planUnite.solo", MatchUnite.PlanUnite(gd, true, P, results));

        // ---- 联防战场配置 -------------------------------------------------------------------------------------------
        {
            MatchPlayerState Helper(string pid, List<Dictionary<string, object>> board)
            {
                var ps = Mk(0, board, null, null, null, null);
                ps.playerId = pid;
                return ps;
            }
            var h1 = Helper("h1", new List<Dictionary<string, object>>
            {
                Piece("chess", 1), Piece("chess", 2), Piece("token", 3),
            });
            var h2 = Helper("h2", new List<Dictionary<string, object>> { Piece("chess", 7) });
            var lastH1 = KitShared.M("unitsEnd", new List<object>
            {
                KitShared.M("uid", 1.0, "alive", true, "hpPct", 0.4, "sp", 3.0),
                KitShared.M("uid", 3.0, "alive", true, "sp", 2.0),
                KitShared.M("uid", 2.0, "alive", false),
            });
            var leak1 = KitShared.M("enemyKey", "enemy_1422_lrsldr", "mods", KitShared.M("hpMul", 1.5), "sourcePlayerId", "p0");
            var leak2 = KitShared.M("enemyKey", "enemy_1005_yokai", "mods", null, "sourcePlayerId", "p0");

            Dictionary<string, object> In(MatchPlayerState ps, string side, double colOffset,
                Dictionary<double, object> carry, bool reached)
                => KitShared.M("side", side, "colOffset", colOffset,
                    "carry", carry.OrderBy(kv => kv.Key)
                        .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    "reached", reached);

            object OptsCase(MatchUnite.UnitePlan plan,
                Dictionary<string, Dictionary<string, object>> lastResults, string stageId, int round)
            {
                var log = new List<object>();
                var outp = MatchUnite.UniteBattleOpts(gd, round, plan, 120, lastResults, In,
                    (ps, hook, ev) => log.Add(new List<object>
                    {
                        ps.playerId, hook, Json.Get(ev, "kind"), Json.Get(ev, "round"),
                        (double)((List<object>)Json.Get(ev, "spawns")).Count,
                    }));
                var wave = outp["wave"] as Dictionary<string, object>;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["wave"] = KitShared.M("templateId", Json.Get(wave, "templateId"), "spawns", Json.Get(wave, "spawns")),
                    ["players"] = outp["players"],
                    ["log"] = log,
                };
            }
            MatchUnite.UnitePlan Plan(MatchPlayerState[] helpers, List<Dictionary<string, object>> leaks = null)
                => new MatchUnite.UnitePlan
                {
                    helpers = helpers.ToList(),
                    leaked = leaks ?? new List<Dictionary<string, object>> { leak1, leak2 },
                    notReentered = new Dictionary<string, int>(StringComparer.Ordinal),
                };
            var lastMap = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal) { ["h1"] = lastH1 };
            Put("uniteBattleOpts", new List<object>
            {
                OptsCase(Plan(new[] { h1, h2 }), lastMap, null, 5),
                OptsCase(Plan(new[] { h1, h2 }), lastMap, "stage_dual", 5),
                OptsCase(Plan(new[] { h1 }), lastMap, null, 7),
                OptsCase(Plan(new[] { h1, h2 }),
                    new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal), "stage_dual", 9),
                OptsCase(Plan(new MatchPlayerState[0], new List<Dictionary<string, object>>()),
                    new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal), null, 3),
            });
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchunite." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchunite." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchunite 对拍 " + n + " 项");
    }
}
