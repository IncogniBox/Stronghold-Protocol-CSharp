// Stronghold.Sim.Parity / MatchCombatClientParity.cs
//
// server/match/match/combat.js 的 `_startCombatClient`（客户端开战 / 观战分配）对拍（第 586 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class ClientCombatHost : IMatchCombatClientStartHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId => null;
        public string ModeId => "mode_multi_hard";
        public int Round => 1;
        public bool Dev => false;
        public double Seed => 42;
        public MatchWaves.WaveBuild Wave { get; set; } = new MatchWaves.WaveBuild
        { timeLimit = 90, spawns = new List<object>(), routes = new List<object>() };
        public List<object> DevExtraEnemies => new List<object>();
        public Dictionary<string, object> DevEnemyOverrides => null;
        public double? BossHitLimit => null;
        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset)
            => KitShared.M("side", side, "colOffset", colOffset);
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { "dispatch", ps.playerId, hook });
        public MatchPlayerState PreviewPlayer(MatchPlayerState ps, object board) => ps;
        public void PreviewDispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev) { }

        public bool ClientCombat => true;
        public string Phase { get; set; } = "PREP";
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public IMatchFieldRunnerHost RunnerHost => null;
        public List<RunnerField> RuntimeFields { get; set; } = new List<RunnerField>();
        public object RuntimeRunner { get; set; }
        public Dictionary<string, object> BattleOptsOwner { get; set; } = KitShared.M(
            "ds", "DS", "battleContent", "kits");
        public object Rules => null;
        public bool InstantScheduler { get; set; }
        public double Now() => 1000;
        public double ClockNow() => 1000;
        public double GameSpeed => 2;
        public double Deadline { get; set; }
        public void DefaultWatch() { }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void CombatDone(MatchFieldRunner runner) { }
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });
        public List<MatchPlayerState> AlivePlayers() => alive;

        // IMatchClientCombatHost
        public string BattlePrefix => "b";
        public int NextBattleSeq() => ++seq;
        public string BattleContent => "kits";
        public List<object> WorkshopKitModules => null;
        public List<object> WorkshopBattleModules => null;
        public Dictionary<string, object> Mods => null;
        public string MorphPairing => "official";
        public string Cs => "cs";
        public string Vs => "vs";
        public Dictionary<string, MatchPlayerState> Players { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public Dictionary<string, MatchPlayerState> Spectators { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public bool IsSpectator(string pid) => Spectators.ContainsKey(pid ?? "");
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f)
            => f != null && f.ContainsKey("spec") ? f["spec"] as Dictionary<string, object> : null;

        // IMatchClientCombatSchedHost
        public bool Paused => false;
        public object ProgressTimer { get; set; }
        public object Later(double delayMs, Action action) => "t" + delayMs;
        public void Cancel(object timer) { }
        public void RunOnServer(Dictionary<string, object> f, string reason)
            => log.Add(new List<object> { "runOnServer", KitShared.Get(f, "fieldId"), reason });
        public void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }
        public void FinishUniteClient() { }
        public void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }

        // IMatchClientCombatRunHost
        public string RoomCode => "R1";
        public double HeadlessSliceMs => double.PositiveInfinity;
        public MatchTestTrace.Slice TestSliceControl => null;
        public void CountTakeover() { }
        public void LogInfo(string message) => log.Add(new List<object> { "info", message });
        public bool SendMessage(string playerId, Dictionary<string, object> payload)
        {
            log.Add(new List<object>
            {
                "send", playerId, KitShared.Get(payload, "t"), KitShared.Get(payload, "fieldId"),
                Json.Truthy(KitShared.Get(payload, "watch")),
            });
            return true;
        }
        public void BossServerRun(Dictionary<string, object> f) { }

        // 观战分配
        public readonly Dictionary<string, string> watchers = new Dictionary<string, string>(StringComparer.Ordinal);
        public Dictionary<string, string> watchPref = new Dictionary<string, string>(StringComparer.Ordinal);
        public void ClearWatchers() => watchers.Clear();
        public void SetWatcher(string playerId, string fieldId) => watchers[playerId] = fieldId;
        public bool HasWatcher(string playerId) => watchers.ContainsKey(playerId ?? "");
        public List<MatchPlayerState> Viewers()
        {
            var outp = order.Where(p => !p.isBot && !p.left).ToList();
            outp.AddRange(Spectators.Values);
            return outp;
        }
        public string WatchTargetFieldId(MatchPlayerState ps, List<Dictionary<string, object>> fields)
        {
            bool Ok(string pid)
                => pid != null && pid != ps.playerId && Players.TryGetValue(pid, out var t)
                   && t != null && t.alive && !t.left;
            watchPref.TryGetValue(ps.playerId ?? "", out var pref);
            string target = Ok(pref) ? pref : order.FirstOrDefault(q => Ok(q.playerId))?.playerId;
            if (target == null) return null;
            var f = fields.FirstOrDefault(x => (KitShared.Get(x, "players") as List<object> ?? new List<object>())
                .OfType<string>().Contains(target));
            return f != null ? KitShared.Get(f, "fieldId") as string : null;
        }

        public readonly List<MatchPlayerState> alive = new List<MatchPlayerState>();
        public readonly List<MatchPlayerState> order = new List<MatchPlayerState>();
        public readonly List<object> log = new List<object>();
        int seq;
    }

    static void CompareMatchCombatClient(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var gd = new MatchGameData(new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"), ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
        }, "mode_multi_hard");

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        MatchPlayerState Ps(string id, int seat, bool bot = false, bool alive = true)
            => new MatchPlayerState
            {
                playerId = id, seat = seat, alive = alive, isBot = bot, connected = true, left = false,
                name = id, gd = gd,
            };


        // 注意：C# 的 CcField 场地是字典，StartCombatClient 用的是它；这里用 m.Fields（RunnerField）汇总不到，
        // 因此改从字段字典重建摘要（与 JS 的字段摘要字段一一对应）。
        void RunCase(string name, ClientCombatHost h, bool instant = false)
        {
            h.Gd = gd; h.InstantScheduler = instant;
            MatchCombat.StartCombatClient(h);
            got[name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["phase"] = h.Phase,
                ["deadline"] = h.Deadline,
                ["lastResults"] = (double)h.LastResults.Count,
                ["fields"] = ((IMatchClientCombatSchedHost)h).Fields.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = KitShared.Get(f, "fieldId"), ["kind"] = KitShared.Get(f, "kind"),
                ["players"] = KitShared.Get(f, "players"),
                ["mode"] = KitShared.Get(f, "mode"), ["authority"] = KitShared.Get(f, "authority"),
                ["battleId"] = KitShared.Get(f, "battleId"),
                ["hasSpec"] = KitShared.Get(f, "spec") != null, ["live"] = Json.Truthy(KitShared.Get(f, "live")),
            }).ToList(),
                ["watchers"] = h.watchers.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                ["log"] = h.log.Where(x => !(x is List<object> l && l.Count > 0 && Equals(l[0], "dispatch"))).ToList(),
            };
        }

        // ---- client.base -------------------------------------------------------------------------------------------
        {
            var h = new ClientCombatHost();
            var p0 = Ps("p0", 0); var p1 = Ps("p1", 1); var p9 = Ps("p9", 9, alive: false);
            h.Players["p0"] = p0; h.Players["p1"] = p1; h.Players["p9"] = p9;
            h.alive.Add(p0); h.alive.Add(p1);
            h.order.Add(p0); h.order.Add(p1); h.order.Add(p9);
            RunCase("client.base", h);
        }
        // ---- client.follow -----------------------------------------------------------------------------------------
        {
            var h = new ClientCombatHost();
            var p0 = Ps("p0", 0); var p1 = Ps("p1", 1); var p9 = Ps("p9", 9, alive: false);
            h.Players["p0"] = p0; h.Players["p1"] = p1; h.Players["p9"] = p9;
            h.alive.Add(p0); h.alive.Add(p1);
            h.order.Add(p0); h.order.Add(p1); h.order.Add(p9);
            h.watchPref["p9"] = "p1";
            RunCase("client.follow", h);
        }
        // ---- client.bots -------------------------------------------------------------------------------------------
        {
            var h = new ClientCombatHost();
            var p0 = Ps("p0", 0, bot: true); var p1 = Ps("p1", 1, bot: true);
            h.Players["p0"] = p0; h.Players["p1"] = p1;
            h.alive.Add(p0); h.alive.Add(p1);
            h.order.Add(p0); h.order.Add(p1);
            RunCase("client.bots", h);
        }
        // ---- client.instant ----------------------------------------------------------------------------------------
        {
            var h = new ClientCombatHost();
            var p0 = Ps("p0", 0);
            h.Players["p0"] = p0; h.alive.Add(p0); h.order.Add(p0);
            RunCase("client.instant", h, true);
            got["client.instant"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deadline"] = h.Deadline,
                ["watchers"] = h.watchers.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                ["log"] = h.log.Where(x => !(x is List<object> l && l.Count > 0 && Equals(l[0], "dispatch"))).ToList(),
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
                Fail("matchcombatclient." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchcombatclient." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchcombatclient 对拍 " + n + " 项");
    }
}

