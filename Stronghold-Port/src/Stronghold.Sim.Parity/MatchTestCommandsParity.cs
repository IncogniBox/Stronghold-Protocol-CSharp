// Stronghold.Sim.Parity / MatchTestCommandsParity.cs
//
// server/match/match/testCommands.js 的对拍：g.test 的门禁 / 限流 / 审计 / 16 条命令。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeTestField : IMatchTestField { public bool Live { get; set; } }

    sealed class FakeTestPool : IMatchTestBossPool
    {
        public double MaxHp { get; set; }
        public double Hp { get; set; }
    }

    sealed class FakeTestData : IMatchTestData
    {
        public MatchGameData gd;
        public string modeId;
        public Dictionary<string, object> Chess(string id) => gd.Chess(id);
        public Dictionary<string, object> Item(string id) => gd.Item(id);
        public Dictionary<string, object> Bond(string id) => gd.Bond(id);
        public Dictionary<string, object> Enemy(string key) => gd.Enemy(key);
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => gd.PlaceableTokens(chessId, loadout);
        public HashSet<string> ModeInactiveBonds => gd.ModeInactiveBonds;
        public Dictionary<string, object> ShopSlots(double level) => gd.ShopSlots((int)level);
        public bool BandAllowed(string id) => gd.BandAllowed(id);
        public double StartLp(string id) => gd.StartLp(id);
        public HashSet<string> InactiveEnemies => gd.InactiveEnemies;
        public int LastRound => gd.LastRound;
        public int HiddenRound => gd.HiddenRound ?? 0;
        public int BossRound => gd.BossRound;
        public List<int> SpRounds() => gd.SpRounds().Select(x => (int)x).ToList();
        public string ModeId => modeId;
    }

    sealed class FakeTestPlayer : IMatchTestPlayer
    {
        public List<object> log;
        public FakeTestData data;
        public HashSet<string> failGrant = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> failItem = new HashSet<string>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> owned = new List<Dictionary<string, object>>();
        public string PlayerId { get; set; }
        public bool Spectator { get; set; }
        public bool Alive { get; set; }
        public double Funds { get; set; }
        public double Lp { get; set; }
        public string BandId { get; set; }
        public Dictionary<string, double> Layers { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> BondCountBonus { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, object> Shop { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> Hand { get; } = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> Temp { get; } = new List<Dictionary<string, object>>();
        public object TestShopNext { get; set; }
        public IMatchTestData Data => data;

        public double AddFunds(double n, string reason)
        {
            Funds += n;
            log.Add(new List<object> { "addFunds", n, reason });
            return n;
        }
        public bool AcquireChess(string id, string source)
        {
            log.Add(new List<object> { "acquireChess", id, source });
            return !failGrant.Contains(id);
        }
        public bool AcquireItem(string id, string source, bool displayed)
        {
            log.Add(new List<object> { "acquireItem", id, source, displayed });
            return !failItem.Contains(id);
        }
        public Dictionary<string, object> Find(double uid)
        {
            var piece = owned.FirstOrDefault(x => Json.Num(x["uid"]) == uid);
            return piece == null ? null : new Dictionary<string, object>(StringComparer.Ordinal) { ["piece"] = piece };
        }
        public Dictionary<string, object> NewPiece(string kind, string id, double count, double ownerUid)
        {
            log.Add(new List<object> { "newPiece", kind, id, count, ownerUid });
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = kind, ["id"] = id, ["uid"] = 200.0,
            };
        }
        public void Stow(Dictionary<string, object> piece, bool allowTemp)
        {
            log.Add(new List<object> { "stow", piece["id"], allowTemp });
            Hand.Add(piece);
        }
        public void Dirty() => log.Add(new List<object> { "dirty" });
        public double AddLayers(string bondId, double n, string reason)
        {
            double cur = Layers.TryGetValue(bondId, out var v) ? v : 0;
            double got = Constants.LayerGainRoom(cur, n);
            Layers[bondId] = cur + got;
            log.Add(new List<object> { "addLayers", bondId, n, reason, got });
            return got;
        }
        public void Recompute() => log.Add(new List<object> { "recompute" });
        public Dictionary<string, object> LevelUp()
        {
            log.Add(new List<object> { "levelUp" });
            return MatchCommon.Ok();
        }
        public Dictionary<string, object> LoadoutFor(Dictionary<string, object> rec)
            => new Dictionary<string, object>(StringComparer.Ordinal);
        public bool FieldsStandIn(Dictionary<string, object> rec) => false;
    }

    sealed class FakeTestHost : IMatchTestCommandsHost
    {
        public bool HasLiveServerBattle => false;
        public List<object> Log;
        public FakeTestData data;
        public List<FakeTestPlayer> players = new List<FakeTestPlayer>();
        public List<FakeTestField> fields = new List<FakeTestField>();
        public FakeTestPool pool;
        public HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
        public List<int> startedRounds = new List<int>();
        public int? bountyId;
        public bool Test { get; set; }
        public bool Dev { get; set; }
        public void AddDevSpawn(string enemyKey, int count, int routeIndex) { }
        public bool TestTimers { get; set; }
        public MatchTestHeldTimer TestHeld { get; set; }
        public MatchTestHeldTimer TestArmed { get; set; }
        public string Phase { get; set; }
        public string HostId { get; set; }
        public double Now { get; set; }
        public double Deadline { get; set; }
        public object PhaseTimer { get; set; }
        public double? TeamLp { get; set; }
        public int Round { get; set; }
        public int TestSeq { get; set; }
        public List<Dictionary<string, object>> TestLog { get; } = new List<Dictionary<string, object>>();
        public int TestActions { get; set; }
        public Dictionary<string, List<double>> TestRate { get; } = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        public object TestOutcome { get; set; }
        public object TurnTimer { get; set; }
        public string RoomCode => "R1";
        public List<string> SpOrder { get; set; } = new List<string>();
        public Dictionary<string, object> SpPicks { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public bool HasDraft { get; set; }
        public Dictionary<string, object> DraftPicks { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<object> WaveRoutes { get; set; } = new List<object>();
        public IMatchTestData GData => data;
        public List<IMatchTestField> Fields => fields.Cast<IMatchTestField>().ToList();
        public IMatchTestBossPool BossPool => pool;
        public List<IMatchTestPlayer> AlivePlayers() => players.Where(p => p.Alive).Cast<IMatchTestPlayer>().ToList();
        public void MarkPublic() => Log.Add(new List<object> { "markPublic" });
        public void MarkPrivate(IMatchTestPlayer ps) => Log.Add(new List<object> { "markPrivate", ps.PlayerId });
        public void LogInfo(string line) { }
        public void Finish(object outcome) => Log.Add(new List<object> { "finish", outcome });
        public void ReportError(string label, Exception e) => Log.Add(new List<object> { "error", label, e?.Message });
        public void BroadcastPool(bool force) => Log.Add(new List<object> { "broadcastPool", force });
        public void SetDeadline(double seconds, Action fn = null, bool silent = false)
        {
            Log.Add(new List<object> { "setDeadline", seconds, fn != null, silent });
            Deadline = seconds > 0 ? Now + seconds * 1000 : 0;
        }
        public void Cancel(object handle)
        {
            if (handle != null) Log.Add(new List<object> { "cancel" });
        }
        public void EliminateBroken() => Log.Add(new List<object> { "eliminateBroken" });
        public void StartRound(int round, Action after)
        {
            Log.Add(new List<object> { "startRound", (double)round });
            startedRounds.Add(round);
            after?.Invoke();
        }
        public void OpenTeamLp()
        {
            Log.Add(new List<object> { "openTeamLp" });
            if (!TeamLp.HasValue) TeamLp = 30;
        }
        public void FinishBandDraft() => Log.Add(new List<object> { "finishBandDraft" });
        public void EnterPrep() => Log.Add(new List<object> { "enterPrep" });
        public void FinishSpDraft() => Log.Add(new List<object> { "finishSpDraft" });
        public void EnterSpDraft() => Log.Add(new List<object> { "enterSpDraft" });
        public void PrepDeadline() => Log.Add(new List<object> { "prepDeadline" });
        public void SetDraftPick(string playerId, string bandId) => DraftPicks[playerId] = bandId;
        public void SetDraftTurnDeadline(double value) { }
        public Dictionary<string, object> PickBand(IMatchTestPlayer ps, string id)
        {
            Log.Add(new List<object> { "pickBand", ps.PlayerId, id });
            return MatchCommon.Ok();
        }
        public bool BandTaken(string id, string playerId)
        {
            Log.Add(new List<object> { "bandTaken", id, playerId });
            return taken.Contains(id);
        }
        public void BumpTurnToken() { }
        public int AddBounty(IMatchTestPlayer ps, Dictionary<string, object> src)
        {
            Log.Add(new List<object> { "addBounty", ps.PlayerId, src });
            return bountyId ?? 1;
        }
        public Dictionary<string, object> PickPersonalChoice(IMatchTestPlayer ps, object idx, object choiceId)
        {
            Log.Add(new List<object> { "pickPersonalChoice", ps.PlayerId, idx, choiceId });
            return MatchCommon.Ok();
        }
        public Dictionary<string, object> PickCard(IMatchTestPlayer ps, object idx)
        {
            Log.Add(new List<object> { "pickCard", ps.PlayerId, idx });
            return MatchCommon.Ok();
        }
    }

    static void CompareMatchTestCommands(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            string name = c["name"] as string;
            var log = new List<object>();
            var fdata = new FakeTestData { gd = gd, modeId = "mode_multi_hard" };
            var host = new FakeTestHost
            {
                Log = log,
                data = fdata,
                Test = c["test"] is bool t && t,
                Phase = c["phase"] as string,
                HostId = c["hostId"] as string,
                Now = Json.Num(c["now"]),
                Deadline = Json.Num(c["deadline"]),
                TeamLp = c["teamLp"] == null ? (double?)null : Json.Num(c["teamLp"]),
                TestTimers = c["testTimers"] is bool tt && tt,
                bountyId = c["bountyId"] == null ? (int?)null : (int)Json.Num(c["bountyId"]),
            };
            if (c["bossPool"] is Dictionary<string, object> bp)
                host.pool = new FakeTestPool { Hp = Json.Num(bp["hp"]), MaxHp = Json.Num(bp["maxHp"]) };
            foreach (var f in ((List<object>)c["fields"]).Cast<Dictionary<string, object>>())
                host.fields.Add(new FakeTestField { Live = f["live"] is bool lv && lv });
            if (c["sp"] is Dictionary<string, object> sp)
            {
                host.SpOrder = (sp.TryGetValue("order", out var ord) ? ord as List<object> : null)?.OfType<string>().ToList() ?? new List<string>();
                host.SpPicks = sp.TryGetValue("picks", out var pk) ? pk as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
            }
            if (c["draft"] is Dictionary<string, object> dr)
            {
                host.HasDraft = true;
                host.DraftPicks = dr.TryGetValue("picks", out var dp) ? dp as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
            }
            if (c["held"] is Dictionary<string, object> held)
                host.TestHeld = new MatchTestHeldTimer
                {
                    Seconds = Json.Num(held["seconds"]),
                    Silent = held["silent"] is bool hs && hs,
                    Fn = () => log.Add(new List<object> { "heldFn" }),
                };
            if (c["armed"] is Dictionary<string, object> armed)
                host.TestArmed = new MatchTestHeldTimer
                {
                    Seconds = Json.Num(armed["seconds"]),
                    Silent = armed["silent"] is bool asl && asl,
                    Fn = () => log.Add(new List<object> { "armedFn" }),
                };

            var p = new FakeTestPlayer
            {
                log = log,
                data = fdata,
                PlayerId = "p0",
                Spectator = c["spectator"] is bool spec && spec,
                Alive = c["alive"] is bool al && al,
                Funds = Json.Num(c["funds"]),
                Lp = Json.Num(c["lp"]),
                BandId = c["bandId"] as string,
                TestShopNext = null,
            };
            p.Shop["level"] = Json.Num(c["shopLevel"]);
            foreach (var kv in ((Dictionary<string, object>)c["layers"])) p.Layers[kv.Key] = Json.Num(kv.Value);
            foreach (var h in ((List<object>)c["hand"]).Cast<Dictionary<string, object>>()) p.Hand.Add(h);
            foreach (var h in ((List<object>)c["temp"]).Cast<Dictionary<string, object>>()) p.Temp.Add(h);
            foreach (var h in ((List<object>)c["owned"]).Cast<Dictionary<string, object>>()) p.owned.Add(h);
            foreach (var id in ((List<object>)c["failGrant"]).OfType<string>()) p.failGrant.Add(id);
            foreach (var id in ((List<object>)c["failItem"]).OfType<string>()) p.failItem.Add(id);
            foreach (var id in ((List<object>)c["taken"]).OfType<string>()) host.taken.Add(id);
            host.players.Add(p);

            var results = new List<object>();
            foreach (var msg in ((List<object>)c["msgs"]))
            {
                var payload = msg as Dictionary<string, object>;
                var res = MatchTestCommands.ApplyTestCommand(host, p, payload);
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["msg"] = msg, ["res"] = res });
            }

            got["case." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["results"] = results,
                ["final"] = TestCommandsSnapshot(host, p, log),
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchtestcommands." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchtestcommands." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchtestcommands 对拍 " + n + " 项");
    }

    static Dictionary<string, object> TestCommandsSnapshot(FakeTestHost host, FakeTestPlayer p, List<object> log)
    {
        var rate = host.TestRate.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, (double)kv.Value.Count }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["log"] = log,
            ["phase"] = host.Phase,
            ["deadline"] = host.Deadline,
            ["teamLp"] = host.TeamLp.HasValue ? (object)host.TeamLp.Value : null,
            ["bossHp"] = host.pool == null ? null : (object)host.pool.Hp,
            ["testTimers"] = host.TestTimers,
            ["held"] = host.TestHeld == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seconds"] = host.TestHeld.Seconds, ["silent"] = host.TestHeld.Silent,
            },
            ["armed"] = host.TestArmed == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seconds"] = host.TestArmed.Seconds, ["silent"] = host.TestArmed.Silent,
            },
            ["seq"] = (double)host.TestSeq,
            ["actions"] = (double)host.TestActions,
            ["logLen"] = (double)host.TestLog.Count,
            ["rate"] = rate,
            ["startedRounds"] = host.startedRounds.Select(x => (object)(double)x).ToList(),
            ["timers"] = new List<object>(),
            ["player"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["funds"] = p.Funds,
                ["lp"] = p.Lp,
                ["bandId"] = p.BandId,
                ["layers"] = p.Layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["bondCountBonus"] = p.BondCountBonus.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["shopLevel"] = Json.Num(KitShared.Get(p.Shop, "level")),
                ["hand"] = p.Hand.Cast<object>().ToList(),
                ["temp"] = p.Temp.Cast<object>().ToList(),
                ["testShopNext"] = p.TestShopNext,
            },
            ["testLog"] = host.TestLog.Cast<object>().ToList(),
        };
    }
}
