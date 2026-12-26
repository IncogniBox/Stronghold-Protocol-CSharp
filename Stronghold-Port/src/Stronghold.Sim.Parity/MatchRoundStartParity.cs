// Stronghold.Sim.Parity / MatchRoundStartParity.cs
//
// server/match/match/phases.js 的回合开始对拍（第 599 批）：startRound / _startRoundAfterOffers。
// 纯转交都打桩，只有真实逻辑（关窗顺序、开窗放行、强制战斗类型、首领波次、重构试炼、R1 的两步）参与对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class RoundStartHost : IMatchRoundStartHost, IMatchPhaseFlowHost
    {
        public IMatchGameData Gd { get; set; }
        public bool Dev { get; set; }
        public string Phase { get; set; }
        public int Round { get; set; }
        public bool SoloUntimed { get; set; }
        public Rng RngWaves { get; set; }
        public List<string> Factions { get; set; } = new List<string>();
        public MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        public string StageId { get; set; }
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<MatchPlayerState> AlivePlayers() => Order.Where(p => p != null && p.alive).ToList();
        public string DevRoundKind { get; set; }
        public int? DevBossRound { get; set; }
        public object Wave { get; set; }
        public object Sp { get; set; }
        public List<object> Fields { get; set; } = new List<object>();
        public object BossWaves { get; set; }

        // —— 这一局的两扇旧窗口 / 开窗结果 / 续跑 ——
        public List<string> OfferWindows { get; set; } = new List<string>();
        public string OfferMode { get; set; } = "none";
        public Action Resume;
        public List<MatchPlayerState> ViewersList { get; set; } = new List<MatchPlayerState>();

        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double seconds)> timers = new List<(string, double)>();

        // —— IMatchPhaseFlowHost（PlanBossWaves 复用已移植的那份）——
        public double Seed => 4242;
        public bool IsSolo => false;
        public string BossId { get; set; } = "boss_1";
        public string HiddenBossId { get; set; } = "boss_2";
        public List<List<string>> BossPairs { get; set; }
        public IReadOnlyDictionary<string, string> Env => new Dictionary<string, string>(StringComparer.Ordinal);
        public object InfoAdvanceTimer { get; set; }
        public bool SetupVoteActive => false;
        public void Flush(bool full = false) => log.Add(new List<object> { "flush", full });
        public void EnterBandDraft() => log.Add(new List<object> { "enterBandDraft" });
        public object Later(double ms, Action action) => null;
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "private", ps.playerId });
        public string DefaultBand(string playerId) => "band_default";
        public void EnterBattleCheck() => log.Add(new List<object> { "enterBattleCheck" });
        public void StartRound(int round) => log.Add(new List<object> { "startRoundHost", (double)round });
        public void Toast(MatchPlayerState ps, string kind, object message)
            => log.Add(new List<object> { "toast", ps.playerId, kind, message });

        public void ResetRoundState()
        {
            log.Add(new List<object> { "watchersClear" });
            Fields = new List<object>();
            Wave = null;
            BossWaves = null;
        }
        public void PlanBossWaves() => MatchPhaseFlow.PlanBossWaves(this);
        public object ReconTrialSpawnsFor(int round, bool isBoss)
        {
            log.Add(new List<object> { "reconTrialSpawnsFor", (double)round, isBoss });
            return new List<object> { KitShared.M("key", "recon_trial_x") };
        }
        public void StartPlayerRound(MatchPlayerState ps, int round)
            => log.Add(new List<object> { "startRound", ps.playerId, (double)round });
        public void PrepareSupports(MatchPlayerState ps) => log.Add(new List<object> { "prepareSupports", ps.playerId });
        public void GrantDirectToHand(List<MatchPlayerState> alive)
            => log.Add(new List<object> { "grant", alive.Select(p => (object)p.playerId).ToList() });
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { "dispatch", ps.playerId, hook, KitShared.Get(ev, "round") });
        public void DispatchEliminated(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { "dispatchEliminated", ps.playerId, hook, KitShared.Get(ev, "round") });
        public void RecomputePlayer(MatchPlayerState ps) => log.Add(new List<object> { "recompute", ps.playerId });
        public void SetDeadline(double seconds, Action onExpire) => SetDeadline(seconds, onExpire, false);
        public void SetDeadline(double seconds, Action onExpire, bool silent)
        {
            log.Add(new List<object> { "deadline", seconds, silent });
            timers.Add((null, seconds));
        }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> Viewers() => ViewersList;
        public void FollowScout(MatchPlayerState ps) => log.Add(new List<object> { "followScout", ps.playerId });
        public void CloseOfferWindows()
        {
            foreach (var id in OfferWindows) log.Add(new List<object> { "closeOffer", id });
            OfferWindows = new List<string>();
        }
        public void OffersDispose() => log.Add(new List<object> { "offersDispose" });
        public string OpenOfferWindow(string at, int round)
        {
            log.Add(new List<object> { "openOffer", at, (double)round });
            return OfferMode;
        }
        public void SetOfferResume(Action resume) => Resume = resume;
        public void AfterRoundStart() => log.Add(new List<object> { "afterRoundStart" });
        public void EnterSpDraft() => log.Add(new List<object> { "enterSpDraft" });
        public void EnterPrep() => log.Add(new List<object> { "enterPrep" });
        public void ReportError(string label, Exception e)
            => log.Add(new List<object> { "reportError", label, e.Message });
    }

    static void CompareMatchRoundStart(string path, string root)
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

        MatchPlayerState Ps(string id, bool alive = true, bool bot = false, bool left = false)
            => new MatchPlayerState
            {
                m = new BossHostPlayer(), playerId = id, alive = alive, isBot = bot, left = left,
            };

        RoundStartHost MkHost(List<MatchPlayerState> order, string devRoundKind = null)
            => new RoundStartHost
            {
                Gd = gd, Order = order, StageId = stageId, DevRoundKind = devRoundKind,
                RngWaves = Rng.Create(Rng.DeriveSeed(4242, "waves")),
            };

        Dictionary<string, object> State(RoundStartHost h)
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
            var waveW = h.Wave as MatchWaves.WaveBuild;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = new List<object>(h.log),
                ["timers"] = h.timers.Select(t => (object)(t.id == null
                    ? (object)new List<object> { t.seconds } : (object)t.id)).ToList(),
                ["phase"] = h.Phase, ["round"] = (double)h.Round,
                ["devBossRound"] = h.DevBossRound.HasValue ? (object)(double)h.DevBossRound.Value : null,
                ["devRoundKind"] = h.DevRoundKind,
                ["wave"] = h.Wave == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = waveW?.templateId,
                    ["spawns"] = waveW?.spawns != null ? (object)(double)waveW.spawns.Count : null,
                },
                ["bossWaves"] = waves,
                ["resume"] = h.Resume != null,
                ["fields"] = (double)h.Fields.Count,
                ["sp"] = h.Sp,
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- plain ------------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1", bot: true) });
            MatchRoundStart.StartRound(h, 3, () => h.log.Add(new List<object> { "afterStart" }));
            got["plain"] = State(h);
        }
        // ---- offersOpen -------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0") });
            h.OfferMode = "open";
            h.OfferWindows = new List<string> { "w1", "w2" };
            MatchRoundStart.StartRound(h, 4, () => h.log.Add(new List<object> { "afterStart" }));
            var before = State(h);
            var resume = h.Resume;
            h.Resume = null;
            resume();
            got["offersOpen"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["before"] = before, ["after"] = State(h) };
        }
        // ---- bossRound --------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1") });
            MatchRoundStart.StartRound(h, gd.BossRound);
            got["bossRound"] = State(h);
        }
        // ---- devForcedBoss ----------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0") }, devRoundKind: "boss");
            MatchRoundStart.StartRound(h, 9);
            got["devForcedBoss"] = State(h);
        }
        // ---- devForcedNormal --------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0") }, devRoundKind: "normal");
            MatchRoundStart.StartRound(h, gd.BossRound);
            got["devForcedNormal"] = State(h);
        }
        // ---- round1 -----------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>
            {
                Ps("p0"), Ps("p1", bot: true), Ps("p2", alive: false),
            });
            h.ViewersList = new List<MatchPlayerState> { Ps("p3", alive: false, left: true) };
            MatchRoundStart.StartRound(h, 1);
            got["round1"] = State(h);
        }
        // ---- afterRoundStart：机变回合 → 机变起草 ---------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            h.Round = (int)gd.SpRounds()[0];
            MatchRoundStart.AfterRoundStart(h);
            got["afterSpRound"] = State(h);
        }
        // ---- beforePrepOffers：普通回合 → prep（无窗口） ---------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            h.Round = 2;
            h.Sp = new Dictionary<string, object>(StringComparer.Ordinal) { ["draft"] = true };
            MatchRoundStart.AfterRoundStart(h);
            got["prep"] = State(h);
        }
        // ---- beforePrepOffers：prep 窗口挡住进入休整期 ----------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            h.Round = 2;
            h.OfferMode = "open";
            MatchRoundStart.AfterRoundStart(h);
            var before = State(h);
            var resume = h.Resume;
            h.Resume = null;
            resume();
            got["prepOpen"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["before"] = before, ["after"] = State(h) };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchroundstart." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchroundstart." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchroundstart 对拍 " + count + " 项");
    }
}
