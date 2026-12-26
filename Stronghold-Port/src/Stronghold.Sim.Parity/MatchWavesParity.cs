// Stronghold.Sim.Parity / MatchWavesParity.cs
//
// server/match/waves.js 的对拍（第 525 批：纯工具 / 路线 / 联防）。夹具是真实 data/*.json +
// 一张 45×60 的自绘地图（8 条路线，其中 2 条落在 boss 区域里）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeWavesGd : IMatchGameData
    {
        public string modeId = "mode_multi_hard";
        public Dictionary<string, object> enemies, stages, waves, factions, config, bosses;

        public int Difficulty => 2;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> bondIds = new List<string>();
        public Dictionary<string, object> bondRecs = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<string> BondIds => bondIds;
        public Dictionary<string, object> Bond(string id)
            => bondRecs.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> chessRecs;
        public Dictionary<string, object> Chess(string id)
            => chessRecs != null && chessRecs.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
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

        public Dictionary<string, object> tokens;
        public Dictionary<string, object> Token(string id)
            => tokens != null && tokens.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

        public Dictionary<string, object> Enemy(string key) => Json.Get(enemies, key) as Dictionary<string, object>;
        public Dictionary<string, object> Wave(string id) => Json.Get(waves, id) as Dictionary<string, object>;
        public Dictionary<string, object> Stage(string id) => Json.Get(stages, id) as Dictionary<string, object>;
        public Dictionary<string, object> Factions => factions;
        public Dictionary<string, object> Unite => Json.Get(config, "unite") as Dictionary<string, object>;

        // ---- gamedata.js 里 waves.js 用到的那几项（夹具按原实现复刻） ------------------------------------------------
        Dictionary<string, object> ModeRec
            => Json.Get(Json.Get(config, "modes") as Dictionary<string, object>, modeId) as Dictionary<string, object>;
        public Dictionary<string, object> Mode => ModeRec;
        public Dictionary<string, object> Boss(string id) => Json.Get(bosses, id) as Dictionary<string, object>;
        public HashSet<string> InactiveEnemies
        {
            get
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                if (Json.Get(ModeRec, "inactiveEnemyKeys") is List<object> list)
                    foreach (var x in list) if (x is string k) set.Add(k);
                return set;
            }
        }
        public IEnumerable<string> StageIds => stages.Keys;
        public List<KeyValuePair<string, object>> BossWeights(bool hidden)
        {
            var outp = new List<KeyValuePair<string, object>>();
            var w = Json.Get(ModeRec, hidden ? "hiddenBossWeights" : "bossWeights") as Dictionary<string, object>;
            if (w == null) return outp;
            foreach (var kv in w)
                if (Boss(kv.Key) != null && Json.Num(kv.Value) > 0)
                    outp.Add(new KeyValuePair<string, object>(kv.Key, kv.Value));
            return outp;
        }
        public int? HiddenRound
        {
            get
            {
                var v = Json.Get(ModeRec, "hiddenRound");
                return v is double d && MatchBoard.IsInteger(d) && d > 0 ? (int)d : (int?)null;
            }
        }
        int LastRound => Json.Get(ModeRec, "lastRound") is double d && MatchBoard.IsInteger(d) && d > 0
            ? (int)d : (modeId == "mode_single_funny" ? 9 : 14);
        public int BossRound => Json.Get(ModeRec, "bossRound") is double d && MatchBoard.IsInteger(d) && d > 0
            ? (int)d : LastRound;
        public Dictionary<string, object> RoundCfg(int round)
            => Json.Get(Json.Get(ModeRec, "rounds") as Dictionary<string, object>, round.ToString()) as Dictionary<string, object>;
        double CombatTimeScale
        {
            get
            {
                var v = Json.Get(config, "combatTimeScale");
                double k = v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 2;
                return k > 0 ? k : 2;
            }
        }
        double CombatTimeLimitReal(int round)
        {
            var v = Json.Get(RoundCfg(round), "combatTimeLimit");
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0) return d;
            var m = Json.Get(Json.Get(ModeRec, "combatTimeLimit") as Dictionary<string, object>, round.ToString());
            return m is double md && !double.IsNaN(md) && !double.IsInfinity(md) && md > 0 ? md : 60;
        }
        public double CombatTimeLimit(int round) => CombatTimeLimitReal(round) * CombatTimeScale;
        public Dictionary<string, object> EnemyScale(int round)
        {
            double NumOr(object v, double dfl)
                => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : dfl;
            var e = Json.Get(Json.Get(ModeRec, "enemyScale") as Dictionary<string, object>, round.ToString())
                as Dictionary<string, object>;
            if (e == null) return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hpMul"] = 1.0, ["atkMul"] = 1.0, ["speedMul"] = 1.0,
            };
            double supply = NumOr(Json.Get(e, "supplyHp"), 1);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hpMul"] = Math.Max(0.01, NumOr(Json.Get(e, "hp"), 1)),
                ["atkMul"] = Math.Max(0, NumOr(Json.Get(e, "atk"), 1)),
                ["speedMul"] = Math.Max(0.01, NumOr(Json.Get(e, "speed"), 1)),
            };
            if (supply > 0 && supply != 1) outp["supplyHpMul"] = supply;
            return outp;
        }
    }

    // ---- 自绘地图夹具（与 tools/dump-matchwaves.mjs 里的同名常量逐项一致） -------------------------------------------
    static List<object> D(params double[] xs) => xs.Select(x => (object)x).ToList();

    static Dictionary<string, object> WaveRoute(string motion, double[] start, double[] end, List<object> cps = null)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["motion"] = motion,
            ["start"] = start.Select(x => (object)x).ToList(),
            ["end"] = end.Select(x => (object)x).ToList(),
            ["checkpoints"] = cps ?? new List<object>(),
        };

    static (Dictionary<string, object> own, Dictionary<string, object> bossOnly) FixtureStages()
    {
        var r = new List<object>
        {
            WaveRoute("WALK", new double[] { 40, 3 }, new double[] { 35, 3 }),
            WaveRoute("WALK", new double[] { 30, 5 }, new double[] { 35, 5 }),
            WaveRoute("WALK", new double[] { 44, 30 }, new double[] { 35, 30 }),
            WaveRoute("WALK", new double[] { 38, 40 }, new double[] { 35, 40 }),
            WaveRoute("FLY", new double[] { 42, 8 }, new double[] { 35, 8 }, new List<object> { D(42, 7), D(36, 7) }),
            WaveRoute("WALK", new double[] { 3, 12 }, new double[] { 3, 12 }),
            WaveRoute("WALK", new double[] { 4, 50 }, new double[] { 4, 50 }),
            WaveRoute("E_NUM", new double[] { 41, 2 }, new double[] { 35, 2 }),
        };
        var own = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = "stage_fixture",
            ["size"] = D(45, 60),
            ["routes"] = r,
        };
        var bossOnly = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = "stage_boss_only",
            ["size"] = D(45, 60),
            ["routes"] = new List<object> { r[5], r[6] },
        };
        return (own, bossOnly);
    }

    static void CompareMatchWaves(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var (own, bossOnly) = FixtureStages();
        var stages = Load("stages.json");
        stages["stage_fixture"] = own;
        stages["stage_boss_only"] = bossOnly;
        var gd = new FakeWavesGd
        {
            enemies = Load("enemies.json"),
            stages = stages,
            waves = Load("waves.json"),
            factions = Load("factions.json"),
            config = Load("config.json"),
            bosses = Load("bosses.json"),
        };
        var gdMulti = new FakeWavesGd
        {
            modeId = "mode_multi_hard",
            enemies = gd.enemies, stages = gd.stages, waves = gd.waves,
            factions = gd.factions, config = gd.config, bosses = gd.bosses,
        };
        var gdSolo = new FakeWavesGd
        {
            modeId = "mode_single_funny",
            enemies = gd.enemies, stages = gd.stages, waves = gd.waves,
            factions = gd.factions, config = gd.config, bosses = gd.bosses,
        };
        var ownRoutes = Json.Get(own, "routes") as List<object>;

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
        static List<object> IdxOf(List<object> list, List<object> all)
            => list == null ? null : list.Select(r => (object)(double)all.IndexOf(r)).ToList();

        // ---- 纯函数 -------------------------------------------------------------------------------------------------
        Put("roundHalfEven", new List<object>
        {
            MatchWaves.RoundHalfEven(-2.5), MatchWaves.RoundHalfEven(-1.5), MatchWaves.RoundHalfEven(-0.5),
            MatchWaves.RoundHalfEven(0.5), MatchWaves.RoundHalfEven(1.5), MatchWaves.RoundHalfEven(2.5),
            MatchWaves.RoundHalfEven(3.4999), MatchWaves.RoundHalfEven(1.2), MatchWaves.RoundHalfEven(0),
            MatchWaves.RoundHalfEven(10),
        });
        {
            var rng = Rng.Create(1234);
            var pairs = new List<KeyValuePair<string, object>>
            {
                new KeyValuePair<string, object>("a", 3.0), new KeyValuePair<string, object>("b", 1.0),
                new KeyValuePair<string, object>("c", "2"), new KeyValuePair<string, object>("d", 0.0),
                new KeyValuePair<string, object>("e", -1.0), new KeyValuePair<string, object>("f", 4.0),
            };
            Put("weightedPick", new List<object>
            {
                MatchWaves.WeightedPick(rng, pairs), MatchWaves.WeightedPick(rng, pairs), MatchWaves.WeightedPick(rng, pairs),
                MatchWaves.WeightedPick(rng, new List<KeyValuePair<string, object>>()),
                MatchWaves.WeightedPick(rng, new List<KeyValuePair<string, object>> { new KeyValuePair<string, object>("z", 0.0) }),
                MatchWaves.WeightedPick(rng, new List<KeyValuePair<string, object>>
                {
                    new KeyValuePair<string, object>("y", null), new KeyValuePair<string, object>("x", 1.0),
                }),
            });
        }

        // ---- 敌方属性 -----------------------------------------------------------------------------------------------
        var keys = new[]
        {
            "enemy_1422_lrsldr", "enemy_1427_lrnazg", "enemy_1425_lrcmra", "enemy_1005_yokai",
            "enemy_1042_frostd", "enemy_1040_bombd", "enemy_1000_gopro_2", "enemy_1041_lazerd",
            "enemy_1069_icebrk_2", "enemy_1269_nhfly", "enemy_1001_bigbo", "enemy_9012_acloon", "nope",
        };
        Put("isFlyKey", keys.Select(k => (object)new List<object> { k, MatchWaves.IsFlyKey(gd, k) }).ToList());
        Put("attrPower", keys.Select(k => (object)new List<object> { k, MatchWaves.AttrPower(gd, k) }).ToList());
        Put("classOf", keys.Select(k => (object)new List<object> { k, MatchWaves.ClassOf(gd, k) }).ToList());
        Put("replacedCount", new List<object>
        {
            new List<object> { "N->NF", MatchWaves.ReplacedCount(gd, "enemy_1422_lrsldr", 5, "enemy_1005_yokai") },
            new List<object> { "N->E", MatchWaves.ReplacedCount(gd, "enemy_1422_lrsldr", 5, "enemy_1427_lrnazg") },
            new List<object> { "NF->N", MatchWaves.ReplacedCount(gd, "enemy_1005_yokai", 5, "enemy_1422_lrsldr") },
            new List<object> { "NF->EF", MatchWaves.ReplacedCount(gd, "enemy_1005_yokai", 5, "enemy_1042_frostd") },
            new List<object> { "E->boss", MatchWaves.ReplacedCount(gd, "enemy_1427_lrnazg", 3, "enemy_1001_bigbo") },
            new List<object> { "tok", MatchWaves.ReplacedCount(gd, "enemy_1069_icebrk_2", 5, "enemy_1269_nhfly") },
            new List<object> { "missing", MatchWaves.ReplacedCount(gd, "enemy_1422_lrsldr", 5, "nope") },
        });

        // ---- 预览 ---------------------------------------------------------------------------------------------------
        object Gate(object start, bool? leader) => MatchWaves.GateOf(start, leader);
        Put("gateOf", new List<object>
        {
            Gate(D(9, 10), null), Gate(D(12, 10), null), Gate(D(3, 10), null), Gate(D(3, 10), true),
            Gate(D(3, 10), false), Gate(D(18, 2), null), Gate(D(20, 2), false), Gate(null, null),
            Gate(D(25.5, 1), null), Gate(D(12, 4), true),
        });
        var routes = Json.Get(gd.Wave("act1autochess_escaped_single"), "routes") as List<object>;

        // ---- 路线 ---------------------------------------------------------------------------------------------------
        Put("routeByMotion", new List<object>
        {
            (double)MatchWaves.RouteByMotion(routes, true), (double)MatchWaves.RouteByMotion(routes, false),
            (double)MatchWaves.RouteByMotion(routes, true, "L"), (double)MatchWaves.RouteByMotion(routes, false, "R"),
            (double)MatchWaves.RouteByMotion(ownRoutes, false, "R"), (double)MatchWaves.RouteByMotion(ownRoutes, true, "L"),
            (double)MatchWaves.RouteByMotion(ownRoutes, true, "R"),
            (double)MatchWaves.RouteByMotion(new List<object>(), false),
        });

        // ---- 联防出怪 -----------------------------------------------------------------------------------------------
        var leaked = new List<Dictionary<string, object>>
        {
            KitShared.M("enemyKey", "enemy_1422_lrsldr", "mods", null, "sourcePlayerId", "p1"),
            KitShared.M("enemyKey", "enemy_1422_lrsldr", "mods", KitShared.M("hpMul", 1.2, "slot", "N"), "sourcePlayerId", "p1"),
            KitShared.M("enemyKey", "enemy_1422_lrsldr", "mods", null, "sourcePlayerId", "p2",
                "bounty", KitShared.M("coins", 3.0, "ownerPlayerId", "p2"), "tag", "bounty"),
            KitShared.M("enemyKey", "enemy_1005_yokai", "mods", null, "sourcePlayerId", "p2"),
            KitShared.M("enemyKey", "enemy_1042_frostd", "mods", null, "sourcePlayerId", "p1", "isToken", false),
            KitShared.M("enemyKey", "enemy_1069_icebrk_2", "mods", null, "sourcePlayerId", "p1"),
            KitShared.M("enemyKey", "enemy_1269_nhfly", "mods", null, "sourcePlayerId", "p2"),
            KitShared.M("enemyKey", "enemy_1001_bigbo", "mods", null, "sourcePlayerId", "p2"),
            KitShared.M("enemyKey", "nope", "mods", null, "sourcePlayerId", "p1"),
            KitShared.M("enemyKey", "enemy_9012_acloon", "mods", null, "sourcePlayerId", "p1", "isToken", true),
        };
        Put("buildUniteWave", new List<object>
        {
            MatchWaves.BuildUniteWave(gd, leaked, 1, 120),
            MatchWaves.BuildUniteWave(gd, leaked, 2, 120),
            MatchWaves.BuildUniteWave(gd, leaked, 1, 120),
            MatchWaves.BuildUniteWave(gd, leaked, 2, 120),
            MatchWaves.BuildUniteWave(gd, new List<Dictionary<string, object>>(), 1, 120),
            MatchWaves.BuildUniteWave(gd, leaked, 1, 120),
        });

        // ---- 预告 ---------------------------------------------------------------------------------------------------
        {
            var built = MatchWaves.BuildUniteWave(gd, leaked, 2, 120);
            var spawns = ((List<object>)built["spawns"]).Take(8).ToList();
            spawns.Add(KitShared.M("enemyKey", "enemy_1001_bigbo", "count", 1.0, "time", 0.0, "tag", "boss",
                "preview", KitShared.M("gate", "upper", "start", D(3, 12), "fly", false, "elite", true, "boss", true)));
            spawns.Add(KitShared.M("enemyKey", "enemy_1001_bigbo", "count", 2.0, "time", 1.0, "tag", "part",
                "preview", KitShared.M("gate", "lower", "start", D(4, 20), "fly", false, "elite", true, "boss", false)));
            spawns.Add(KitShared.M("enemyKey", "enemy_1422_lrsldr", "count", 2.7, "time", 0.0, "source", "bounty",
                "preview", KitShared.M("gate", "upper", "start", D(30, 4), "fly", false, "elite", false, "boss", false)));
            Put("previewOf", new List<object>
            {
                MatchWaves.PreviewOf(spawns),
                MatchWaves.PreviewOf(spawns),
                MatchWaves.PreviewOf(new List<object>()),
            });
        }

        // ---- 模式抽取 / 回合表（第 526 批） -------------------------------------------------------------------------
        object SetupDict(MatchWaves.MatchWavesSetup s) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["stageId"] = s.stageId,
            ["factions"] = s.factions.Cast<object>().ToList(),
            ["bossId"] = s.bossId,
            ["hiddenBossId"] = s.hiddenBossId,
            ["typeSlots"] = s.typeSlots.Cast<object>().ToList(),
            ["picks"] = s.picks.Select(p => (object)p?.ToDict()).ToList(),
        };
        object PickDict(MatchWaves.RoundPickInfo p) => p?.ToDict();
        object WaveDict(MatchWaves.WaveBuild w) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["templateId"] = w.templateId,
            ["spawns"] = w.spawns,
            ["routes"] = w.routes,
            ["extraRoutes"] = w.extraRoutes,
            ["timeLimit"] = w.timeLimit,
            ["overrides"] = w.overrides,
            ["pick"] = PickDict(w.pick),
            ["entries"] = w.entries,
            ["actions"] = w.actions,
        };
        Put("setupMatchWaves", new List<object>
        {
            SetupDict(MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(1))),
            SetupDict(MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(2))),
            SetupDict(MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(3))),
            SetupDict(MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(4))),
            SetupDict(MatchWaves.SetupMatchWaves(gdSolo, Rng.Create(11))),
            SetupDict(MatchWaves.SetupMatchWaves(gdSolo, Rng.Create(12))),
        });
        var sMulti = MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(2));
        var sSolo = MatchWaves.SetupMatchWaves(gdSolo, Rng.Create(3));
        var sPick = MatchWaves.SetupMatchWaves(gdMulti, Rng.Create(11));
        {
            var rng = Rng.Create(99);
            var picks = Enumerable.Range(0, 15)
                .Select(i => PickDict(MatchWaves.PickRoundEntry(gdMulti, rng, sPick.typeSlots[i], i + 1)))
                .ToList();
            picks.Add(PickDict(MatchWaves.PickRoundEntry(gdMulti, rng, "NOSUCH", 3)));
            picks.Add(PickDict(MatchWaves.PickRoundEntry(gdMulti, rng, "DOT", 20)));
            Put("pickRoundEntry", picks);
        }
        Put("makeTypeSchedule", new[] { 1, 2, 3 }.Select(seed =>
            (object)MatchWaves.MakeTypeSchedule(gdMulti, Rng.Create(seed),
                new List<string> { "FLY", "TIMES", "ELEMENT" }).Cast<object>().ToList()).ToList());
        Put("roundPick.plain", Enumerable.Range(0, 5).Select(i =>
            (object)PickDict(MatchWaves.RoundPick(gdMulti, Rng.Create(300 + i),
                new List<string> { "FLY", "TIMES", "ELEMENT" }, i + 1))).ToList());
        Put("roundPick.setup", Enumerable.Range(0, 15).Select(i =>
            (object)PickDict(MatchWaves.RoundPick(sPick, i + 1))).ToList());
        Put("scale", new[] { 1, 5, 9, 14, 15 }.Select(r =>
            (object)MatchWaves.RoundMods(MatchWaves.ScaleFor(gdMulti, r))).ToList());

        // ---- 普通 / boss 波次 ---------------------------------------------------------------------------------------
        Put("buildNormalWave", new[] { 1, 2, 5, 7, 9, 13, 14, 15 }.Select(r => (object)WaveDict(
                MatchWaves.BuildNormalWave(gdMulti, Rng.Create(1000 + r), sMulti, r)))
            .Concat(new[] { 1, 5, 9 }.Select(r => (object)WaveDict(
                MatchWaves.BuildNormalWave(gdSolo, Rng.Create(1000 + r), sSolo, r))))
            .ToList());
        Put("buildNormalWave.plain", new List<object>
        {
            WaveDict(MatchWaves.BuildNormalWave(gdMulti, Rng.Create(77),
                new List<string> { "FLY", "TIMES", "ELEMENT" }, 4)),
        });
        Put("buildBossWave", new List<object>
        {
            WaveDict(MatchWaves.BuildBossWave(gdMulti, Rng.Create(7), sMulti, 14, sMulti.bossId, false)),
            WaveDict(MatchWaves.BuildBossWave(gdMulti, Rng.Create(7), sMulti, 14, sMulti.bossId, true)),
            WaveDict(MatchWaves.BuildBossWave(gdMulti, Rng.Create(8), sMulti, 15, sMulti.hiddenBossId, false)),
            WaveDict(MatchWaves.BuildBossWave(gdMulti, Rng.Create(8), sMulti, 15, sMulti.hiddenBossId, true)),
            WaveDict(MatchWaves.BuildBossWave(gdSolo, Rng.Create(9), sSolo, 9, sSolo.bossId, true)),
        });
        {
            var wave = MatchWaves.BuildNormalWave(gdMulti, Rng.Create(3), sMulti, 5);
            var bounties = new List<Dictionary<string, object>>
            {
                KitShared.M("id", "b1", "card", KitShared.M("enemyKey", "enemy_1422_lrsldr", "count", 2.0, "coin", 5.0)),
                KitShared.M("id", "b2", "card", KitShared.M("enemyKey", "enemy_1005_yokai", "count", 3.0, "coin", 0.0,
                    "payout", "perfect")),
                KitShared.M("id", "b3", "card", KitShared.M("enemyKey", "enemy_1427_lrnazg", "count", 1.5, "coin", 2.7)),
                KitShared.M("id", "b4", "card", KitShared.M("enemyKey", "nope", "count", 1.0)),
                KitShared.M("id", "b5", "card", KitShared.M("enemyKey", "enemy_1069_icebrk_2", "count", 1.0)),
            };
            Put("bounty", new List<object>
            {
                MatchWaves.BountySpawns(gdMulti, 5, wave, bounties, "p1"),
                MatchWaves.BountySpawns(gdMulti, 5, wave, bounties, "p2", true, "L"),
                MatchWaves.WithBounties(gdMulti, 5, wave, bounties, "p1"),
                MatchWaves.WithBounties(gdMulti, 5, wave, bounties, "p2", "R"),
                MatchWaves.WithBounties(gdMulti, 5, wave, new List<Dictionary<string, object>>(), "p1"),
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
                Fail("matchwaves." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchwaves." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchwaves 对拍 " + n + " 项");
    }
}
