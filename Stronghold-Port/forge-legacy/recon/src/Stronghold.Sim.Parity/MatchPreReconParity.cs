// Stronghold.Sim.Parity / MatchPreReconParity.cs
//
// server/match/match/phases.js 的预重构阶段对拍（第 597 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PreReconHost : IMatchPreReconHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; } = "BAND_DRAFT";
        public bool SoloUntimed { get; set; }
        public double Seed => 4242;
        public Dictionary<string, object> ReconChoices { get; set; }
        public bool ReconSummary { get; set; }
        public HashSet<string> ReconContinues { get; } = new HashSet<string>(StringComparer.Ordinal);
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public object ReconAdvanceTimer { get; set; }
        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double ms, Action fn)> timers = new List<(string, double, Action)>();
        public void SetDeadline(double seconds, Action onExpire) => log.Add(new List<object> { "deadline", seconds });
        public object Later(double ms, Action action)
        {
            var id = "t" + (timers.Count + 1);
            timers.Add((id, ms, action));
            return id;
        }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void Flush(bool full = false) => log.Add(new List<object> { "flush", full });
        public void ApplyReconSelfBans() => log.Add(new List<object> { "applyBans" });
        public void EnterBattleCheck() => log.Add(new List<object> { "enterBattleCheck" });
    }

    static void CompareMatchPreRecon(string path, string root)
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
        var gd = new MatchGameData(data, "mode_recon_x");
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        MatchPlayerState Ps(string id, bool bot = false, bool left = false, bool alive = true)
            => new MatchPlayerState
            { m = new BossHostPlayer(), playerId = id, isBot = bot, left = left, alive = alive };

        PreReconHost MkHost(List<MatchPlayerState> order, string phase = "BAND_DRAFT",
            Dictionary<string, object> choices = null, bool summary = false)
        {
            var h = new PreReconHost { Gd = gd, Phase = phase, Order = order, ReconChoices = choices, ReconSummary = summary };
            return h;
        }

        List<object> Continues(PreReconHost h) => h.ReconContinues.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

        Dictionary<string, object> Choices(PreReconHost h)
        {
            if (h.ReconChoices == null) return null;
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in h.ReconChoices) d[kv.Key] = kv.Value;
            return d;
        }

        Dictionary<string, object> State(PreReconHost h) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["log"] = h.log,
            ["timers"] = h.timers.Select(t => (object)new List<object> { t.id, t.ms }).ToList(),
            ["phase"] = h.Phase,
            ["choices"] = Choices(h),
            ["summary"] = h.ReconSummary,
            ["continues"] = Continues(h),
            ["adv"] = h.ReconAdvanceTimer,
        };

        // ---- enterPreRecon -----------------------------------------------------------------------------------------
        {
            var bot = Ps("bot", bot: true);
            var human = Ps("human");
            var h = MkHost(new List<MatchPlayerState> { bot, human });
            MatchPreRecon.EnterPreRecon(h);
            got["enterPreRecon"] = State(h);
        }
        // ---- fill --------------------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var p1 = Ps("p1");
            var h = MkHost(new List<MatchPlayerState> { p0, p1 }, "PRE_RECON",
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["p0"] = KitShared.M("assist", "recon_assist_bond"),
                    ["p1"] = KitShared.M("assist", "bogus"),
                });
            MatchPreRecon.FillReconChoices(h);
            got["fill"] = State(h);
        }
        // ---- deadline.summary --------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState> { Ps("p0") }, "PRE_RECON", null, summary: true);
            MatchPreRecon.ReconDeadline(h);
            got["deadline.summary"] = State(h);
        }
        // ---- deadline.force ----------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 }, "PRE_RECON",
                new Dictionary<string, object>(StringComparer.Ordinal) { ["p0"] = KitShared.M() });
            MatchPreRecon.ReconDeadline(h);
            var entered = State(h);
            h.timers[0].fn();
            got["deadline.force"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["entered"] = entered, ["forced"] = State(h) };
        }
        // ---- maybeEnd ----------------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 }, "PRE_RECON",
                new Dictionary<string, object>(StringComparer.Ordinal)
                { ["p0"] = KitShared.M("major", new List<object> { "a" }) });
            MatchPreRecon.MaybeEndPreRecon(h);
            var scheduled = State(h);
            h.timers[0].fn();
            got["maybeEnd"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["scheduled"] = scheduled, ["after"] = State(h) };
        }
        // ---- summary -----------------------------------------------------------------------------------------------
        {
            var bot = Ps("bot", bot: true);
            var human = Ps("human");
            var h = MkHost(new List<MatchPlayerState> { bot, human }, "PRE_RECON",
                new Dictionary<string, object>(StringComparer.Ordinal)
                { ["bot"] = KitShared.M(), ["human"] = KitShared.M() });
            MatchPreRecon.EnterReconSummary(h);
            var entered = State(h);
            var r1 = MatchPreRecon.ReconContinue(h, human);
            got["summary"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["entered"] = entered, ["continue"] = r1, ["after"] = State(h) };
        }
        // ---- choice ------------------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 }, "PRE_RECON",
                new Dictionary<string, object>(StringComparer.Ordinal));
            var r1 = MatchPreRecon.ReconChoice(h, p0, KitShared.M(
                "major", new List<object> { "m1" }, "assist", "recon_assist_data"));
            var r2 = MatchPreRecon.ReconChoice(h, p0, KitShared.M(
                "minor", new List<object> { "m2" }, "bosses", KitShared.M("boss_1", true)));
            h.ReconSummary = true;
            var r3 = MatchPreRecon.ReconChoice(h, p0, KitShared.M("story", "x"));
            got["choice"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["r1"] = r1, ["r2"] = r2, ["r3"] = r3, ["state"] = State(h) };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchprerecon." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchprerecon." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchprerecon 对拍 " + count + " 项");
    }
}
