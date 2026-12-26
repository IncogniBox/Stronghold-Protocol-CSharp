// Stronghold.Sim.Parity / MatchResultsParity.cs
//
// server/match/results.js 的对拍（评语分配 / MVP / 奖杯 / 奖励 / m.result 结算帧）。
// 真实 config.json（titles / trophies / rewards）+ tuning.json 的评语覆盖；三位合成棋手。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeResultsGd : IMatchGameData
    {
        public Dictionary<string, object> config, tuning, bonds, chess;
        public bool solo;
        public int Difficulty => 3;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string> { "b1", "b2" };
        public Dictionary<string, object> Bond(string id) => Json.Get(bonds, id) as Dictionary<string, object>;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> Chess(string id) => Json.Get(chess, id) as Dictionary<string, object>;
        public int PoolCopies(string id) => 1;
        public int TierOf(string id) => (int)Json.Num(Json.Get(Chess(id), "tier"), 1);
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => id != null && id.EndsWith("_b", StringComparison.Ordinal);
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> StandIn(string chessId)
            => chessId == "c3" ? KitShared.M("standInFor", "ch3") : null;
        public bool IsSolo => solo;
        public Dictionary<string, object> Config => config;
        public List<object> Titles
        {
            get
            {
                var list = KitShared.Get(config, "titles") as List<object> ?? new List<object>();
                var ov = KitShared.Get(tuning, "titles") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var outp = new List<object>();
                foreach (var o in list)
                {
                    var t = o as Dictionary<string, object>;
                    if (t == null || !(KitShared.Get(t, "id") is string id)
                        || !(KitShared.Get(ov, id) is Dictionary<string, object> o2))
                    {
                        outp.Add(o);
                        continue;
                    }
                    var copy = new Dictionary<string, object>(t, StringComparer.Ordinal);
                    if (KitShared.Get(o2, "stat") is string st) copy["stat"] = st;
                    var rule = KitShared.Get(o2, "rule") as string;
                    if (rule == "max" || rule == "min") copy["rule"] = rule;
                    outp.Add(copy);
                }
                return outp;
            }
        }
    }

    static void CompareMatchResults(string path, string root)
    {
        Dictionary<string, object> Load(string f)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", f)));
        var gd = new FakeResultsGd
        {
            config = Load("config.json"),
            tuning = Load("tuning.json"),
            bonds = KitShared.M("b1", KitShared.M("identifier", 1.0, "name", "B1"),
                "b2", KitShared.M("identifier", 2.0, "name", "B2")),
            chess = KitShared.M(
                "c1", KitShared.M("baseId", "c1", "chessId", "c1", "charId", "ch1", "tier", 3.0,
                    "bonds", new List<object> { "b1" }),
                "c2", KitShared.M("baseId", "c2", "chessId", "c2", "charId", "ch2", "tier", 2.0,
                    "bonds", new List<object>()),
                "c3", KitShared.M("baseId", "c3", "chessId", "c3", "charId", "ch3", "tier", 4.0,
                    "bonds", new List<object> { "b2" })),
        };
        var gdSolo = new FakeResultsGd
        {
            config = gd.config, tuning = gd.tuning, bonds = gd.bonds, chess = gd.chess, solo = true,
        };

        Dictionary<string, object> BaseStats(Dictionary<string, object> o)
        {
            var d = KitShared.M(
                "dmgDealt", 0.0, "kills", 0.0, "leaks", 0.0, "gold", 0.0, "refreshes", 0.0, "merges", 0.0,
                "itemsEquipped", 0.0, "bossDamage", 0.0, "lpLost", 0.0, "perfectRounds", 0.0,
                "unitStats", new Dictionary<string, object>(StringComparer.Ordinal));
            if (o != null) foreach (var kv in o) d[kv.Key] = kv.Value;
            return d;
        }
        MatchPlayerState Mk(int seat, Action<MatchPlayerState> setup)
        {
            var ps = new MatchPlayerState
            {
                playerId = "p" + seat, seat = seat, alive = true, isBot = false, left = false,
                name = "N" + seat, lp = 10, bandId = "band_bldsk", creditedKills = 0,
                gd = gd,
                stats = BaseStats(null),
                bonds = new Dictionary<string, object>(StringComparer.Ordinal),
                standIns = new List<string>(),
                _standInSet = new HashSet<string>(StringComparer.Ordinal),
                _diyRecords = new JsMap<Dictionary<string, object>>(),
                diy = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            setup?.Invoke(ps);
            return ps;
        }

        var P = new List<MatchPlayerState>
        {
            Mk(0, ps =>
            {
                ps.lp = 12; ps.creditedKills = 7;
                ps.stats = BaseStats(KitShared.M(
                    "dmgDealt", 1234.6, "kills", 9.0, "leaks", 1.0, "gold", 40.0, "refreshes", 4.0,
                    "merges", 3.0, "itemsEquipped", 2.0, "bossDamage", 500.4, "lpLost", 3.0, "perfectRounds", 2.0,
                    "unitStats", new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["c1"] = KitShared.M("dmg", 100.0, "kills", 2.0),
                        ["c3"] = KitShared.M("dmg", 100.0, "kills", 3.0),
                        ["c2"] = KitShared.M("dmg", 0.0, "kills", 0.0),
                    }));
                ps.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["b1"] = KitShared.M("active", true, "count", 2.0, "layers", 1.0, "tier", 1.0),
                    ["b2"] = KitShared.M("active", false, "count", 0.0, "layers", 0.0),
                };
                ps.board.Set("10,4", KitShared.M("kind", "chess", "id", "c1", "uid", 1.0, "dir", "UP",
                    "items", new List<object> { KitShared.M("id", "e1") }));
                ps.board.Set("11,5", KitShared.M("kind", "chess", "id", "c3", "uid", 2.0, "dir", "DOWN",
                    "items", new List<object>()));
                ps.board.Set("12,6", KitShared.M("kind", "token", "id", "tk", "uid", 3.0,
                    "items", new List<object>()));
                ps.DiyPickOfHook = id => id == "c1"
                    ? KitShared.M("charId", "ch1", "skillIndex", 2.0, "uniEquipId", "m1") : null;
                ps.standIns = new List<string> { "c3" };
                ps._standInSet = new HashSet<string>(StringComparer.Ordinal) { "c3" };
            }),
            Mk(1, ps =>
            {
                ps.alive = false; ps.eliminatedRound = 8; ps.lp = 0;
                ps.stats = BaseStats(KitShared.M(
                    "dmgDealt", 300.0, "kills", 2.0, "merges", 1.0, "lpLost", 9.0));
                ps.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["b1"] = KitShared.M("active", true, "count", 1.0, "layers", 0.0, "tier", 1.0),
                };
            }),
            Mk(2, ps =>
            {
                ps.lp = 20; ps.lpAtFinal = 7;
                ps.stats = BaseStats(KitShared.M(
                    "dmgDealt", 50.0, "kills", 1.0, "bossDamage", 900.0, "lpLost", 1.0, "gold", 12.0));
            }),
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
        Put("assignTitles.win", MatchResults.AssignTitles(gd, P, true)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList());
        Put("assignTitles.lose", MatchResults.AssignTitles(gd, P, false)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList());

        MatchResults.MatchResultMeta Meta(string difficulty = "HARD", string modeId = "mode_multi_hard",
            int round = 14, double? teamLp = 120.7, bool test = false, double testActions = 0,
            bool testReplayable = true, int bossRound = 14)
            => new MatchResults.MatchResultMeta
            {
                round = round, bossRound = bossRound, isSolo = difficulty == "FUNNY",
                modeId = modeId, difficulty = difficulty, stageId = "act1autochess_m02",
                bossId = "boss_1", hiddenBossId = "boss_8", seed = 42, variant = false,
                test = test, testActions = testActions, testReplayable = testReplayable,
                teamLp = teamLp, durationMs = 4000,
            };
        var win = new MatchResults.MatchOutcome
        {
            victory = true, hiddenReached = true, hiddenCleared = true, reason = "CLEAR",
        };
        Put("buildResult.win", MatchResults.BuildResult(gd, P, win, Meta()));
        Put("buildResult.lose", MatchResults.BuildResult(gd, P, new MatchResults.MatchOutcome
        {
            victory = false, hiddenReached = false, hiddenCleared = false, reason = "LP",
        }, Meta(round: 9, teamLp: null)));
        Put("buildResult.test", MatchResults.BuildResult(gd, P, new MatchResults.MatchOutcome
        {
            victory = true, hiddenReached = false, hiddenCleared = false, reason = "CLEAR",
        }, Meta(teamLp: null, test: true, testActions: 12, testReplayable: false)));
        Put("buildResult.solo", MatchResults.BuildResult(gdSolo, P, win,
            Meta(difficulty: "FUNNY", modeId: "mode_single_funny", teamLp: null, bossRound: 9)));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchresults." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchresults." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchresults 对拍 " + n + " 项");
    }
}
