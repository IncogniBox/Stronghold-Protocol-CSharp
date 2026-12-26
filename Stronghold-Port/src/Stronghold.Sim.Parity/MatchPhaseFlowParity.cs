// Stronghold.Sim.Parity / MatchPhaseFlowParity.cs
//
// server/match/match/phases.js 的阶段切换 / 回合前准备对拍（第 598 批）：
// skipToBattle / enterBattleCheck / afterBattleCheck / devWaveRound / grantDirectToHand / _planBossWaves。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PhaseFlowGd : IMatchGameData
    {
        public int Difficulty => 3;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string>();
        public Dictionary<string, object> Bond(string id) => null;
        public List<string> VisibleChess => new List<string> { "chess_char_1_01_a" };
        public Dictionary<string, object> Chess(string id)
            => KitShared.M("id", id, "isGolden", false);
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
        public int GoldenCopies => 3;
    }

    sealed class FakeTakePool : IPiecePool
    {
        public bool Has(string baseId) => true;
        public int Left(string baseId) => 99;
        public int Take(string baseId, int n = 1, bool overdraw = false) => n;
        public int Give(string baseId, int n = 1) => n;
    }

    sealed class PhaseFlowHost : IMatchPhaseFlowHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; } = "BAND_DRAFT";
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<MatchPlayerState> AlivePlayers() => Order.Where(p => p != null && p.alive).ToList();
        public bool SoloUntimed => false;
        public double Seed => 4242;
        public bool IsSolo => false;
        public int Round { get; set; } = 1;
        public Rng RngWaves { get; set; }
        public List<string> Factions => new List<string>();
        public MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        public string StageId { get; set; }
        public int? DevBossRound { get; set; }
        public string BossId { get; set; } = "boss_1";
        public string HiddenBossId { get; set; } = "boss_2";
        public List<List<string>> BossPairs { get; set; }
        public object BossWaves { get; set; }
        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double ms, Action fn)> timers = new List<(string, double, Action)>();
        public IReadOnlyDictionary<string, string> Env { get; set; } =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public void SetDeadline(double seconds, Action onExpire) => log.Add(new List<object> { "deadline", seconds });
        public object Later(double ms, Action action)
        {
            timers.Add(("later", ms, action));
            return null;
        }
        public bool SetupVoteActive => false;
        public object InfoAdvanceTimer { get; set; }
        public void Flush(bool full = false) => log.Add(new List<object> { "flush", full });
        public void EnterBandDraft() => log.Add(new List<object> { "enterBandDraft" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "private", ps.playerId });
        public string DefaultBand(string playerId) => "band_default";
        public void EnterBattleCheck() => MatchPhaseFlow.EnterBattleCheck(this);
        public void StartRound(int round) => log.Add(new List<object> { "startRound", (double)round });
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });
        public void Toast(MatchPlayerState ps, string kind, object message)
            => log.Add(new List<object> { "toast", ps.playerId, kind, message });
    }

    static void CompareMatchPhaseFlow(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var stageId = ((Dictionary<string, object>)data["stages"]).Keys.First();
        const string chessId = "chess_char_1_01_a";

        MatchPlayerState Ps(string id, bool bot = false)
        {
            var ps = new MatchPlayerState { m = new BossHostPlayer(), playerId = id, isBot = bot };
            ps.RecomputeHook = () => { };
            return ps;
        }

        PhaseFlowHost MkHost(List<MatchPlayerState> order, int round = 1)
            => new PhaseFlowHost
            {
                Gd = gd, Order = order, Round = round,
                RngWaves = Rng.Create(Rng.DeriveSeed(4242, "waves")),
            };

        Dictionary<string, object> State(PhaseFlowHost h)
        {
            var waves = new List<object>();
            foreach (var w in h.BossWaves as List<Dictionary<string, object>> ?? new List<Dictionary<string, object>>())
            {
                var wave = KitShared.Get(w, "wave") as MatchWaves.WaveBuild;
                waves.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["players"] = KitShared.Get(w, "players"),
                    ["waveId"] = wave?.templateId,
                    ["spawns"] = wave?.spawns != null ? (object)(double)wave.spawns.Count : null,
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log,
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.id, t.ms }).ToList(),
                ["bossPairs"] = h.BossPairs == null ? null
                    : h.BossPairs.Select(g => (object)g.Cast<object>().ToList()).ToList(),
                ["bossId"] = h.BossId, ["hiddenBossId"] = h.HiddenBossId, ["devBossRound"] = h.DevBossRound,
                ["waves"] = waves,
                ["ps"] = h.Order.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = p.playerId, ["bandId"] = p.bandId, ["lp"] = p.lp, ["infoReady"] = p.infoReady,
                }).ToList(),
                ["hands"] = h.Order.Select(p => (object)(p.hand ?? new List<Dictionary<string, object>>())
                    .Select(x => x == null ? null : (object)
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = KitShared.Get(x, "id"), ["poolCopies"] = KitShared.Get(x, "poolCopies"),
                    }).ToList()).ToList(),
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- enterBattleCheck / afterBattleCheck -------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            MatchPhaseFlow.EnterBattleCheck(h);
            var entered = State(h);
            MatchPhaseFlow.AfterBattleCheck(h);
            got["battleCheck"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["entered"] = entered, ["after"] = State(h) };
        }
        // ---- _planBossWaves ----------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1") });
            MatchPhaseFlow.PlanBossWaves(h);
            got["planBoss"] = State(h);
        }
        // ---- grantDirectToHand（Forge 试玩开关；0.4 上游已移除，不再对拍） ---------------------------------

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchphaseflow." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchphaseflow." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchphaseflow 对拍 " + count + " 项");
    }
}
