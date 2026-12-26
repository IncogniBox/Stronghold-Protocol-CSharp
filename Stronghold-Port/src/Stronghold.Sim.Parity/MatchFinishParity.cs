// Stronghold.Sim.Parity / MatchFinishParity.cs
//
// server/match/match/settle.js 的终局对拍（第 603 批）：finish()。
// 结算帧用真实的 MatchResults.BuildResult（空玩家表）复算；清理 / 广播 / 重发 / onEnd 都打桩。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FinishHost : IMatchFinishHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId { get; set; }
        public bool Test { get; set; }
        public bool TestApplying { get; set; }
        public Dictionary<string, object> TestOutcome { get; set; }
        public bool Ended { get; set; }
        public bool Disposed { get; set; }
        public object Runner { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public object PhaseTimer { get; } = "pt";
        public object TurnTimer { get; } = "tt";
        public List<object> Timers { get; set; } = new List<object> { "tA", "tB" };
        public string Phase { get; set; } = "COMBAT";
        public double Deadline { get; set; } = 123;
        public bool HiddenReached { get; set; } = true;
        public MatchResults.MatchOutcome Outcome { get; set; }
        public object TestActions { get; set; } = 7.0;
        public bool? TestReplayable { get; set; } = true;
        public object LastResult { get; set; }
        public int ErrorCount { get; } = 3;
        public string RoomCode { get; } = "room1";
        public int Participants { get; } = 2;
        public bool Variant { get; set; }
        public string ModeId => "mode_multi_hard";
        public string Difficulty => Gd.DifficultyName;
        public List<bool> FieldLive { get; set; } = new List<bool> { true, true };
        public List<MatchPlayerState> ViewersList { get; set; } = new List<MatchPlayerState>();

        public readonly List<object> hist = new List<object>();

        public void OffersDispose() => hist.Add(new List<object> { "offersDispose" });
        public void StopRunner()
        {
            if (Runner != null) hist.Add(new List<object> { "runnerStop" });
            Runner = null;
        }
        public void StopClientCombat() => hist.Add(new List<object> { "stopClientCombat" });
        public void Cancel(object handle) { if (handle != null) hist.Add(new List<object> { "cancel", handle }); }
        public void ClearTimeout(object handle) => hist.Add(new List<object> { "clearTimeout", handle });
        public void ClearTimers() => Timers.Clear();
        public void SetFieldsNotLive()
        {
            for (int i = 0; i < FieldLive.Count; i++) FieldLive[i] = false;
        }
        public void ReportError(string label, Exception e)
            => hist.Add(new List<object> { "reportError", label, e.Message });
        public void SetLastResult(object result) => LastResult = result;
        public void MarkPublicFull() => hist.Add(new List<object> { "markPublicFull" });
        public void MarkPublic() => hist.Add(new List<object> { "markPublic" });
        public void Flush(bool full) => hist.Add(new List<object> { "flush", full });
        public List<MatchPlayerState> Viewers() => ViewersList;
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => hist.Add(new List<object> { "sendTo", playerId, KitShared.Get(payload, "playerId"), KitShared.Get(payload, "t") });
        public void LogInfo(string line) => hist.Add(new List<object> { "logInfo", line });
        public void OnEnd(Dictionary<string, object> summary)
            => hist.Add(new List<object> { "onEnd", KitShared.Get(summary, "reason"), KitShared.Get(summary, "errors") });

        public Dictionary<string, object> BuildResult(MatchResults.MatchOutcome outcome)
        {
            var meta = new MatchResults.MatchResultMeta
            {
                round = 10, bossRound = Gd.BossRound, isSolo = false, modeId = ModeId,
                difficulty = Difficulty, stageId = StageId, bossId = "boss_1", hiddenBossId = "boss_2",
                seed = 4242, variant = Variant, test = Test,
                testActions = Json.Num(TestActions), testReplayable = TestReplayable != false,
                teamLp = null, durationMs = 60000,
            };
            return MatchResults.BuildResult(Gd, new List<MatchPlayerState>(), outcome, meta);
        }
    }

    static void CompareMatchFinish(string path, string root)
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
            ["bonds"] = Load("bonds.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var stageId = ((Dictionary<string, object>)data["stages"]).Keys.First();

        FinishHost MkHost(bool test = false, bool testApplying = false, bool ended = false,
            bool disposed = false, bool? testReplayable = true, bool runner = true, List<string> viewers = null)
        {
            var h = new FinishHost
            {
                Gd = gd, StageId = stageId, Test = test, TestApplying = testApplying, Ended = ended,
                Disposed = disposed, TestReplayable = testReplayable,
            };
            if (!runner) h.Runner = null;
            foreach (var pid in viewers ?? new List<string>())
                h.ViewersList.Add(new MatchPlayerState { m = new BossHostPlayer(), playerId = pid });
            return h;
        }

        Dictionary<string, object> State(FinishHost h)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = new List<object>(h.hist),
                ["ended"] = h.Ended, ["disposed"] = h.Disposed,
                ["phase"] = h.Phase, ["deadline"] = h.Deadline,
                ["outcome"] = h.Outcome == null ? null : KitShared.M(
                    "victory", h.Outcome.victory, "hiddenReached", h.Outcome.hiddenReached,
                    "hiddenCleared", h.Outcome.hiddenCleared, "reason", h.Outcome.reason),
                ["last"] = h.LastResult,
                ["testOutcome"] = h.TestOutcome,
                ["fields"] = h.FieldLive.Select(x => (object)x).ToList(),
                ["runner"] = h.Runner,
            };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- normal -----------------------------------------------------------------------------------------------
        {
            var h = MkHost(viewers: new List<string> { "p9" });
            MatchFinish.Finish(h, true, false, "victory");
            got["normal"] = State(h);
        }
        // ---- defeat -----------------------------------------------------------------------------------------------
        {
            var h = MkHost();
            MatchFinish.Finish(h, false, false, "defeat");
            got["defeat"] = State(h);
        }
        // ---- hiddenCleared ----------------------------------------------------------------------------------------
        {
            var h = MkHost();
            MatchFinish.Finish(h, true, true, "victory");
            got["hiddenCleared"] = State(h);
        }
        // ---- test -------------------------------------------------------------------------------------------------
        {
            var h = MkHost(test: true, testReplayable: false);
            MatchFinish.Finish(h, true, false, "test");
            got["test"] = State(h);
        }
        // ---- testApplying -----------------------------------------------------------------------------------------
        {
            var h = MkHost(test: true, testApplying: true, runner: false);
            MatchFinish.Finish(h, false, true, "eliminated");
            got["testApplying"] = State(h);
        }
        // ---- alreadyEnded -----------------------------------------------------------------------------------------
        {
            var h = MkHost(ended: true, runner: false);
            MatchFinish.Finish(h, true, false, "victory");
            got["alreadyEnded"] = State(h);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchfinish." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchfinish." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchfinish 对拍 " + count + " 项");
    }
}
