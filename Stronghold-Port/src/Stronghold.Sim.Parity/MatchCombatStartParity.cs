// Stronghold.Sim.Parity / MatchCombatStartParity.cs
//
// server/match/match/combat.js 的 `newBattle` / `_normalBattle` / `startCombat` / `combatDone` 对拍（第 584 批）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.IO;
using Stronghold.Sim;

static partial class Program
{
    sealed class CombatStartBattle : IMatchSimBattle
    {
        public string fieldId;
        public string kind = "normal";
        public int steps;
        public double time;
        public bool finished;
        public bool Finished => finished;
        public double Time => time;
        public double TickCount => steps;
        public double Total => 0;
        public double Killed => 0;
        public double? Resolved => 0;
        public string Kind => kind;
        public string FieldId => fieldId;
        public void Step()
        {
            steps++;
            time = steps / 30.0;
            if (steps >= 2) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result()
            => KitShared.M("time", time, "perPlayer", new Dictionary<string, object>(StringComparer.Ordinal));
        public Dictionary<string, object> Snapshot()
            => KitShared.M("fieldId", fieldId, "t", time, "units", KitShared.L(), "dp", 0.0,
                "killed", 0.0, "total", 0.0, "resolved", 0.0);
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class CombatStartHost : IMatchCombatStartHost, IMatchFieldRunnerHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId => null;
        public string ModeId => "mode_multi_hard";
        public int Round => 1;
        public bool Dev => false;
        public double Seed => 0;
        public MatchWaves.WaveBuild Wave { get; set; }
        public List<object> DevExtraEnemies => new List<object>();
        public Dictionary<string, object> DevEnemyOverrides => null;
        public double? BossHitLimit { get; set; } = 7;
        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset)
            => KitShared.M("side", side, "colOffset", colOffset);
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { "dispatch", ps.playerId, hook });
        public MatchPlayerState PreviewPlayer(MatchPlayerState ps, object board) => ps;
        public void PreviewDispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev) { }

        public bool ClientCombat => false;
        public string Phase { get; set; } = "PREP";
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public List<RunnerField> RuntimeFields { get; set; } = new List<RunnerField>();
        public object RuntimeRunner { get; set; }
        public IMatchFieldRunnerHost RunnerHost => this;
        public Dictionary<string, object> BattleOptsOwner { get; set; }
        public object Rules { get; set; }
        public bool InstantScheduler { get; set; }
        public double clk = 1000;
        public double Now() => clk;
        public double GameSpeed => 2;
        public double Deadline { get; set; }
        public void DefaultWatch() => log.Add(new List<object> { "defaultWatch" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void CombatDone(MatchFieldRunner runner)
        {
            log.Add(new List<object> { "combatDone" });
            doneSum = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ticks"] = (double)runner.ticks,
                ["done"] = runner.done,
                ["fields"] = runner.fields.Select(f => (object)f.live).ToList(),
            };
        }
        public void ReportError(string label, Exception e)
            => log.Add(new List<object> { "reportError", label, e.Message });
        public List<MatchPlayerState> AlivePlayers() => alive;

        public readonly List<object> log = new List<object>();
        public readonly List<(string id, Action action)> timers = new List<(string, Action)>();
        public readonly List<MatchPlayerState> alive = new List<MatchPlayerState>();
        public object doneSum;
        int seq;

        public object SetInterval(Action action, double ms)
        {
            var id = "i" + (++seq);
            timers.Add((id, action));
            return id;
        }
        public void ClearInterval(object handle) => log.Add(new List<object> { "clearInterval", handle });
        public void Guard(Action action) => action();
        public object Later0(Action action)
        {
            var id = "t" + (++seq);
            timers.Add((id, action));
            return id;
        }
        public List<string> WatchersOf(string fieldId) => new List<string>();
        public void SendTo(string playerId, Dictionary<string, object> payload) { }
        public bool Paused => false;
    }

    static void CompareMatchCombatStart(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"), ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        Dictionary<string, object> Owner() => KitShared.M(
            "ds", "DS", "battleContent", "kits", "log", KitShared.M("warn", new Dictionary<string, object>(StringComparer.Ordinal)),
            "workshopKits", KitShared.M("k", 1.0), "bossHitLimit", 7.0, "morphPairing", "custom");

        object OptSum(Dictionary<string, object> o)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["keys"] = o.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                ["data"] = o.ContainsKey("data") ? o["data"] : null,
                ["content"] = o.ContainsKey("content") ? o["content"] : null,
                ["logger"] = o.ContainsKey("logger") ? o["logger"] : null,
                ["quiet"] = o.ContainsKey("quiet") ? o["quiet"] : null,
                ["kits"] = o.ContainsKey("kits") ? o["kits"] : null,
                ["tokenKits"] = o.ContainsKey("tokenKits") ? o["tokenKits"] : null,
                ["kitOwners"] = o.ContainsKey("kitOwners") ? o["kitOwners"] : null,
                ["bossHitLimit"] = o.ContainsKey("bossHitLimit") ? o["bossHitLimit"] : null,
                ["morphPairing"] = o.ContainsKey("morphPairing") ? o["morphPairing"] : null,
                ["seed"] = o.ContainsKey("seed") ? o["seed"] : null,
            };
            return d;
        }

        // ---- newBattle 选项合并 ------------------------------------------------------------------------------------
        {
            var h = new CombatStartHost
            {
                Gd = gd, Rules = KitShared.M("morphPairing", "plus"),
                BattleOptsOwner = Owner(),
            };
            Dictionary<string, object> captured = null;
            IMatchSimBattle Make(Dictionary<string, object> full)
            {
                captured = full;
                var b = new CombatStartBattle { fieldId = full["fieldId"] as string, finished = false };
                return b;
            }
            MatchCombat.NewBattle(h.BattleOptsOwner, KitShared.M("fieldId", "n:p0", "kind", "normal", "seed", 42.0),
                h.Rules, false, h.ReportError, Make);
            got["new.0"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["opts"] = OptSum(captured), ["log"] = h.log.ToList() };
        }
        {
            var h = new CombatStartHost
            {
                Gd = gd, Rules = null, BattleOptsOwner = Owner(),
            };
            Dictionary<string, object> captured = null;
            IMatchSimBattle Make(Dictionary<string, object> full) { captured = full; return new CombatStartBattle { fieldId = "n:p1" }; }
            MatchCombat.NewBattle(h.BattleOptsOwner,
                KitShared.M("fieldId", "n:p1", "kind", "normal", "kits", KitShared.M("own", 2.0)),
                h.Rules, true, h.ReportError, Make);
            got["new.1"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["opts"] = OptSum(captured), ["log"] = h.log.ToList() };
        }
        {
            var h = new CombatStartHost
            {
                Gd = gd, Rules = null, BattleOptsOwner = Owner(),
            };
            IMatchSimBattle Throw(Dictionary<string, object> full) => throw new Exception("boom");
            var b = MatchCombat.NewBattle(h.BattleOptsOwner, KitShared.M("fieldId", "n:p2", "kind", "normal"),
                h.Rules, false, h.ReportError, Throw);
            got["new.err"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["isDead"] = b is MatchDeadBattle && b.Finished && ((MatchDeadBattle)b).errorCount == 1,
                ["reason"] = KitShared.Get(b.Result(), "reason"),
                ["log"] = h.log.ToList(),
            };
            var b2 = MatchCombat.NewBattle(h.BattleOptsOwner, KitShared.M("fieldId", "n:p3", "kind", "normal"),
                h.Rules, true, h.ReportError, Throw);
            got["new.errPreview"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["isDead"] = b2 is MatchDeadBattle, ["log"] = h.log.ToList() };
        }

        // ---- startCombat -------------------------------------------------------------------------------------------
        {
            var h = new CombatStartHost
            {
                Gd = gd, Rules = null, BattleOptsOwner = Owner(),
                InstantScheduler = true,
                Wave = new MatchWaves.WaveBuild { timeLimit = 90, spawns = new List<object>(), routes = new List<object>() },
            };
            for (int s = 0; s < 3; s++)
                h.alive.Add(new MatchPlayerState { playerId = "p" + s, seat = s, alive = true, connected = true });
            IMatchSimBattle Make(Dictionary<string, object> full)
                => new CombatStartBattle
                {
                    fieldId = KitShared.Get(full, "fieldId") as string,
                    kind = KitShared.Get(full, "kind") as string ?? "normal",
                };
            MatchCombat.StartCombat(h, Make);
            h.timers[0].action();
            var b0 = h.RuntimeFields.Count > 0 ? h.RuntimeFields[0].battle as CombatStartBattle : null;
            got["start"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["phase"] = h.Phase,
                ["deadline"] = h.Deadline,
                ["fields"] = h.RuntimeFields.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = f.fieldId, ["kind"] = f.kind, ["players"] = f.players.Cast<object>().ToList(),
                    ["live"] = f.live,
                }).ToList(),
                ["runner"] = h.RuntimeRunner is MatchFieldRunner rr
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["ticks"] = (double)rr.ticks, ["done"] = rr.done } : null,
                ["done"] = h.doneSum,
                ["log"] = h.log.ToList(),
                ["lastResults"] = (double)h.LastResults.Count,
            };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchcombatstart." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchcombatstart." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchcombatstart 对拍 " + n + " 项");
    }
}

