// Stronghold.Sim.Parity / MatchBandDraftFlowParity.cs
//
// server/match/match/phases.js 的信息确认 / 策略起草**编排**对拍（第 600 批）：
// enterInfoCheck / maybeEndInfo / enterBandDraft / startDraftTurn / scheduleBandBot / finishBandDraft。
// 以及 bot.js 的 botPickBand（AI 席位的挑法）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BandDraftFlowHost : IMatchBandDraftFlowHost, IMatchBotPickHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; }
        public MatchBandDraftState Draft { get; set; }
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public MatchPlayerState PlayerById(string playerId) => Order.FirstOrDefault(p => p.playerId == playerId);
        public bool SoloUntimed { get; set; }
        public bool SetupVote { get; set; }
        public bool Test { get; set; }
        public bool AiPicksLast { get; set; }
        public bool IsSolo { get; set; }
        public string Difficulty { get; set; } = "NORMAL";
        public IEnumerable<MatchPlayerState> OrderPlayers => Order;
        public bool BandPicked(string playerId) => Draft != null && Draft.picks.ContainsKey(playerId);
        public bool IsBot(string playerId) => PlayerById(playerId)?.isBot == true;
        public bool BotControlled(string playerId) => Controlled.Contains(playerId);
        public HashSet<string> Controlled { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public Rng RngDraft { get; set; }
        public double Deadline { get; set; }
        public double TimerScale { get; set; } = 1;
        public object InfoAdvanceTimer { get; set; }
        public object TurnTimer { get; set; }
        public int TurnToken { get; set; }
        public double Now => 1000;
        public double Scaled(double ms) => ms;

        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double ms, Action fn)> timers = new List<(string, double, Action)>();

        public List<MatchPlayerState> AlivePlayers() => Order.Where(p => p != null && p.alive).ToList();
        public double RngBots() => 0.37;

        public void SetDeadline(double seconds, Action onExpire) => log.Add(new List<object> { "deadline", seconds });
        public void SetDeadline(double seconds) => log.Add(new List<object> { "deadline", seconds });
        public object Later(double ms, Action fn)
        {
            string id = "t" + (timers.Count + 1);
            timers.Add((id, ms, fn));
            return id;
        }
        public void Cancel(object handle)
        {
            if (handle != null) log.Add(new List<object> { "cancel", handle });
        }
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "private", ps.playerId });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void Flush(bool full) => log.Add(new List<object> { "flush", full });
        public void MaybeEndInfo() => MatchBandDraft.MaybeEndInfo(this);
        public void StartDraftTurn() => MatchBandDraft.StartDraftTurn(this);
        public void ScheduleBandBot() => MatchBandDraft.ScheduleBandBot(this);
        public void EnterCustomCheck() => log.Add(new List<object> { "enterCustomCheck" });
        public void EnterBattleCheck() => log.Add(new List<object> { "enterBattleCheck" });
        public string BotPickBand(MatchPlayerState ps) => MatchBot.PickBand(this, ps);
    }

    static void CompareMatchBandDraftFlow(string path, string root)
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
            ["bands"] = Load("bands.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var gdRecon = new MatchGameData(data, "mode_recon_abyss");
        var bandIds = gd.BandIds();

        MatchPlayerState Ps(string id, bool bot = false, bool controlled = false)
            => new MatchPlayerState
            {
                m = new BossHostPlayer(), playerId = id, alive = true, isBot = bot,
                bandId = null, lp = 0, infoReady = false,
            };

        BandDraftFlowHost MkHost(List<MatchPlayerState> order, string phase = null)
        {
            var h = new BandDraftFlowHost
            {
                Gd = gd, Order = order, Phase = phase,
                RngDraft = Rng.Create(Rng.DeriveSeed(4242, "draft")),
            };
            foreach (var p in order) if (p.isBot) h.Controlled.Add(p.playerId);
            return h;
        }

        void Fire(BandDraftFlowHost h, object id) => h.timers.First(t => t.id == (string)id).fn();

        Dictionary<string, object> State(BandDraftFlowHost h)
        {
            var d = h.Draft;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = new List<object>(h.log),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.id, t.ms }).ToList(),
                ["phase"] = h.Phase, ["deadline"] = h.Deadline, ["setupVote"] = h.SetupVote,
                ["draft"] = d == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["order"] = d.order.Select(x => (object)x).ToList(),
                    ["idx"] = (double)d.idx,
                    ["picks"] = d.picks.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                    ["skipsLeft"] = d.skipsLeft.ToDictionary(kv => kv.Key, kv => (object)(double)kv.Value, StringComparer.Ordinal),
                    ["untimed"] = d.untimed,
                    ["turnDeadline"] = d.turnDeadline,
                    ["focus"] = (d.focus ?? new Dictionary<string, string>(StringComparer.Ordinal))
                        .ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                },
                ["ps"] = h.Order.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = p.playerId, ["bandId"] = p.bandId, ["lp"] = (double)p.lp, ["ready"] = p.infoReady,
                }).ToList(),
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- info -------------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1", bot: true, controlled: true) });
            MatchBandDraft.EnterInfoCheck(h);
            got["info"] = State(h);
        }
        // ---- infoAllBots ------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>
            {
                Ps("p0", bot: true, controlled: true), Ps("p1", bot: true, controlled: true),
            });
            MatchBandDraft.EnterInfoCheck(h);
            var before = State(h);
            Fire(h, h.InfoAdvanceTimer);
            got["infoAllBots"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["before"] = before, ["after"] = State(h) };
        }
        // ---- bandDraft --------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1", bot: true, controlled: true), Ps("p2") },
                phase: "INFO_CHECK");
            h.AiPicksLast = true;
            MatchBandDraft.EnterBandDraft(h);
            got["bandDraft"] = State(h);
        }
        // ---- draftTimeout -----------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1") });
            h.Phase = "BAND_DRAFT";
            h.Draft = new MatchBandDraftState
            {
                order = new List<string> { "p0", "p1" }, idx = 0,
                untimed = false, turnDeadline = 0,
                focus = new Dictionary<string, string>(StringComparer.Ordinal) { ["p0"] = bandIds[2] },
            };
            h.Draft.skipsLeft["p0"] = 1;
            h.Draft.skipsLeft["p1"] = 1;
            MatchBandDraft.StartDraftTurn(h);
            var before = State(h);
            Fire(h, h.TurnTimer);
            got["draftTimeout"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["before"] = before, ["after"] = State(h) };
        }
        // ---- botTurn ----------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1", bot: true, controlled: true) });
            h.Phase = "BAND_DRAFT";
            h.Draft = new MatchBandDraftState
            {
                order = new List<string> { "p1", "p0" }, idx = 0,
                untimed = false, turnDeadline = 0,
                focus = new Dictionary<string, string>(StringComparer.Ordinal),
            };
            h.Draft.picks["p0"] = KitShared.Get(gd.BandDraft, "timeoutBandId") as string;
            h.Draft.skipsLeft["p0"] = 1;
            h.Draft.skipsLeft["p1"] = 1;
            MatchBandDraft.StartDraftTurn(h);
            Fire(h, h.timers[h.timers.Count - 1].id);
            got["botTurn"] = State(h);
        }
        // ---- finish -----------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0"), Ps("p1"), Ps("p2") });
            h.Phase = "BAND_DRAFT";
            h.Draft = new MatchBandDraftState
            {
                order = new List<string> { "p0", "p1", "p2" }, idx = 1,
                untimed = false, turnDeadline = 0,
                focus = new Dictionary<string, string>(StringComparer.Ordinal),
            };
            h.Draft.picks["p0"] = bandIds[0];
            foreach (var pid in h.Draft.order) h.Draft.skipsLeft[pid] = 1;
            MatchBandDraft.FinishBandDraft(h, false);
            got["finish"] = State(h);
        }
        // ---- finishRecon ------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0") });
            h.Gd = gdRecon;
            h.Phase = "BAND_DRAFT";
            h.Draft = new MatchBandDraftState
            {
                order = new List<string> { "p0" }, idx = 1,
                untimed = false, turnDeadline = 0,
                focus = new Dictionary<string, string>(StringComparer.Ordinal),
            };
            h.Draft.skipsLeft["p0"] = 0;
            MatchBandDraft.FinishBandDraft(h, false);
            got["finishRecon"] = State(h);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbanddraftflow." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbanddraftflow." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbanddraftflow 对拍 " + count + " 项");
    }
}
