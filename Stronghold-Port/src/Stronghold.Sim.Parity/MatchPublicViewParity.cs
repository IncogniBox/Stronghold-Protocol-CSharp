// Stronghold.Sim.Parity / MatchPublicViewParity.cs
//
// server/match/match/views.js 的 `publicView()` 整帧对拍（第 574 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PubViewField : IMatchViewFieldProgress
    {
        public string FieldId { get; set; }
        public string Kind { get; set; }
        public List<string> Players { get; set; } = new List<string>();
        public bool Live { get; set; }
        public bool Cc { get; set; }
        public object Battle { get; set; }
        public bool Done { get; set; }
        public object Result { get; set; }
        public object Progress { get; set; }
        public string Mode { get; set; }
        public List<object> Timeline { get; set; }
    }

    sealed class PubLpField : IMatchPendingLpField
    {
        public string Kind { get; set; }
        public List<string> Players { get; set; } = new List<string>();
        public bool Cc { get; set; }
        public bool Done { get; set; }
        public object Result { get; set; }
        public object Progress { get; set; }
        public double? BattleLeaks { get; set; }
    }

    sealed class PubViewHost : IMatchViewsHost, IMatchPendingLpHost, IMatchPublicViewHost
    {
        public IMatchGameData Gd { get; set; }
        public bool Dev { get; set; }
        public string Phase { get; set; }
        public int Round { get; set; } = 4;
        public double Deadline { get; set; }
        public double now = 1000;
        public double Now() => now;
        public string ModeId { get; set; }
        public string Difficulty { get; set; } = "HARD";
        public string StageId { get; set; } = "act1autochess_m01";
        public double SetupRevision { get; set; }
        public MatchSetupVoteView SetupVote { get; set; }
        public List<string> Factions { get; set; } = new List<string>();
        public List<string> DisabledBonds { get; set; } = new List<string>();
        public List<string> StaticInactiveBonds { get; set; } = new List<string>();
        public List<string> BannedChess { get; set; } = new List<string>();
        public string BossId { get; set; } = "boss_x";
        public string HiddenBossId { get; set; }
        public int? DevBossRound { get; set; }
        public List<List<string>> BossWaves { get; set; }
        public List<List<string>> BossPairs { get; set; }
        public bool ClientCombat { get; set; }
        public bool Paused { get; set; }
        public string DevRoundKind { get; set; }
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<IMatchViewFieldProgress> PublicFields { get; set; } = new List<IMatchViewFieldProgress>();
        public double elapsed = 3;
        public double FieldElapsed(IMatchViewFieldProgress f) => elapsed;
        public bool HasOffers { get; set; }
        public List<object> offerViews = new List<object>();
        public List<object> OfferViews() => offerViews;
        public double? TeamLp { get; set; }
        public double? OvertimeAt { get; set; }
        public bool SoloUntimed { get; set; }
        public Dictionary<string, double> BossPool { get; set; }
        public Dictionary<string, object> Draft { get; set; }
        public string draftTurn;
        public string DraftTurn() => draftTurn;
        public double BandTurnMs() => 50000;
        public Dictionary<string, object> Sp { get; set; }
        public string spTurn;
        public string SpTurn() => spTurn;
        public HashSet<string> canGain = new HashSet<string>(StringComparer.Ordinal);
        public bool ItemCanGain(string id) => canGain.Contains(id ?? "");
        public Dictionary<string, object> UnitePlan { get; set; }
        public Dictionary<string, object> UniteResultView { get; set; }
        public bool Test { get; set; }
        public int TestActions { get; set; }
        public bool TestTimers { get; set; } = true;
        public List<Dictionary<string, object>> TestLog { get; set; } = new List<Dictionary<string, object>>();
        public double StartedAt { get; set; }

        // ---- IMatchViewsHost / IMatchPendingLpHost ----
        public IMatchViewsHost Views => this;
        public IMatchPendingLpHost Lp => this;
        List<IMatchViewField> IMatchViewsHost.Fields => PublicFields.Cast<IMatchViewField>().ToList();
        public List<PubLpField> lpFields = new List<PubLpField>();
        List<IMatchPendingLpField> IMatchPendingLpHost.Fields => lpFields.Cast<IMatchPendingLpField>().ToList();
        public bool DraftHasPick(string playerId)
            => Draft != null && Draft.TryGetValue("picks", out var pk) && Json.Truthy(KitShared.Get(pk, playerId));
        public bool HasDraft => Draft != null;
        public bool SpHasPick(string playerId)
            => Sp != null && Sp.TryGetValue("picks", out var pk) && KitShared.Get(pk, playerId) != null;
        public bool HasSp => Sp != null;
        public bool IsUniteHelper(IMatchViewPlayer ps)
        {
            var helpers = UnitePlan != null ? KitShared.Get(UnitePlan, "helpers") as List<object> : null;
            return helpers != null && helpers.Any(h => h is MatchPlayerState mp && mp.playerId == ps.PlayerId);
        }
        public double LpCapPerRound => Gd.LpCapPerRound;
        public Dictionary<string, Dictionary<string, object>> lastResults =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public bool HasLastResult(string playerId) => lastResults.ContainsKey(playerId);
        public object LastResult(string playerId) => lastResults.TryGetValue(playerId, out var r) ? r : null;
        public Dictionary<string, double> uniteLeft = new Dictionary<string, double>(StringComparer.Ordinal);
        public double? UniteLeft(IMatchViewPlayer ps)
            => uniteLeft.TryGetValue(ps.PlayerId, out var v) ? v : (double?)null;
    }

    static void CompareMatchPublicView(string path, string root)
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
            ["tokens"] = Load("tokens.json"),
            ["chess"] = Load("chess.json"),
            ["choices"] = Load("choices.json"),
            ["items"] = Load("items.json"),
            ["bands"] = Load("bands.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        object Copy(object v)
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
        static List<string> StrArr(object v) => (v as List<object>)?.OfType<string>().ToList() ?? new List<string>();
        static double D(object v, double dfl = 0) => v is double x ? x : dfl;
        static List<List<string>> Pairs(object v, bool waves)
        {
            if (!(v is List<object> list)) return null;
            var outp = new List<List<string>>();
            foreach (var o in list)
                outp.Add(waves ? StrArr(KitShared.Get(o, "players")) : StrArr(o));
            return outp;
        }

        int vi = 0;
        foreach (var c in ((List<object>)P["view"]).Cast<Dictionary<string, object>>())
        {
            var host = new PubViewHost
            {
                Gd = gd,
                Phase = c["phase"] as string,
                Round = (int)D(c.TryGetValue("round", out var rd) ? rd : 4, 4),
                Deadline = D(c.TryGetValue("deadline", out var dl) ? dl : 0),
                now = D(c.TryGetValue("now", out var nw) ? nw : 1000, 1000),
                ModeId = gd.ModeId,
                Difficulty = c["difficulty"] as string ?? "HARD",
                SetupRevision = D(c.TryGetValue("setupRevision", out var sr) ? sr : 0),
                Factions = StrArr(c.TryGetValue("factions", out var fa) ? fa : null),
                DisabledBonds = StrArr(c.TryGetValue("disabledBonds", out var db) ? db : null),
                StaticInactiveBonds = StrArr(c.TryGetValue("staticInactiveBonds", out var sb) ? sb : null),
                BannedChess = StrArr(c.TryGetValue("bannedChess", out var bc) ? bc : null),
                HiddenBossId = c["hiddenBossId"] as string,
                BossWaves = Pairs(c.TryGetValue("bossWaves", out var bws) ? bws : null, true),
                BossPairs = Pairs(c.TryGetValue("bossPairs", out var bps) ? bps : null, false),
                DevBossRound = c.TryGetValue("devBossRound", out var dbr) && dbr is double dbrv ? (int)dbrv : (int?)null,
                ClientCombat = c.TryGetValue("clientCombat", out var cc) && Json.Truthy(cc),
                Paused = c.TryGetValue("paused", out var pz) && Json.Truthy(pz),
                DevRoundKind = c["devRoundKind"] as string,
                TeamLp = c.TryGetValue("teamLp", out var tl) && tl is double tlv ? tlv : (double?)null,
                OvertimeAt = c.TryGetValue("overtimeAt", out var oa) && oa is double oav ? oav : (double?)null,
                elapsed = D(c.TryGetValue("elapsed", out var el) ? el : 3, 3),
                Test = c.TryGetValue("test", out var ts) && Json.Truthy(ts),
                TestActions = (int)D(c.TryGetValue("testActions", out var ta) ? ta : 0),
                TestTimers = !(c.TryGetValue("testTimers", out var tt) && tt is bool ttb && !ttb),
                StartedAt = D(c.TryGetValue("startedAt", out var st) ? st : 0),
            };

            // setupVote
            if (c["setupVote"] is Dictionary<string, object> sv)
                host.SetupVote = new MatchSetupVoteView
                {
                    id = Json.Num(sv["id"]),
                    proposerId = sv["proposerId"] as string,
                    voters = StrArr(sv["voters"]),
                    agreed = StrArr(sv["agreed"]),
                };

            // players
            int seat = 0;
            var byId = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
            foreach (var raw in (List<object>)c["players"])
            {
                var p = raw as Dictionary<string, object>;
                var ps = new MatchPlayerState
                {
                    playerId = p["id"] as string,
                    seat = p.TryGetValue("seat", out var s2) ? (int)Json.Num(s2) : 0,
                    name = p.TryGetValue("name", out var nm) ? nm as string : "P" + (p["id"] as string),
                    isBot = p.TryGetValue("bot", out var bt) && Json.Truthy(bt),
                    connected = !(p.TryGetValue("connected", out var cn) && cn is bool cb && !cb),
                    left = p.TryGetValue("left", out var lf) && Json.Truthy(lf),
                    alive = !(p.TryGetValue("alive", out var al) && al is bool ab && !ab),
                    infoReady = p.TryGetValue("infoReady", out var ir) && Json.Truthy(ir),
                    ready = p.TryGetValue("ready", out var rdy) && Json.Truthy(rdy),
                    lp = p.TryGetValue("lp", out var lp) ? Json.Num(lp) : 20,
                    bandId = p.TryGetValue("bandId", out var bi) ? bi as string : "band_a",
                    autoplay = p.TryGetValue("autoplay", out var ap) && Json.Truthy(ap),
                    gd = gd,
                    skins = p.TryGetValue("skins", out var sk) ? Copy(sk) as Dictionary<string, object>
                        : new Dictionary<string, object>(StringComparer.Ordinal),
                    shop = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["level"] = p.TryGetValue("level", out var lv) ? Json.Num(lv) : 3.0,
                    },
                };
                int units = (int)D(p.TryGetValue("units", out var un) ? un : 0);
                for (int k = 0; k < units; k++)
                    ps.board.Set("9:" + k, KitShared.M("kind", "chess", "uid", (double)(100 + k), "id", "char_x"));
                seat++;
                host.Order.Add(ps);
                byId[ps.playerId] = ps;
            }

            // fields
            foreach (var raw in c.TryGetValue("fields", out var fld) ? fld as List<object> ?? new List<object>()
                : new List<object>())
            {
                var f = raw as Dictionary<string, object>;
                var pf = new PubViewField
                {
                    FieldId = f["fieldId"] as string,
                    Kind = f["kind"] as string,
                    Players = StrArr(f["players"]),
                    Live = f.TryGetValue("live", out var lv2) && Json.Truthy(lv2),
                    Cc = f.TryGetValue("cc", out var ccv) && Json.Truthy(ccv),
                    Battle = Copy(f.TryGetValue("battle", out var bt2) ? bt2 : null),
                    Done = f.TryGetValue("done", out var dn) && Json.Truthy(dn),
                    Result = Copy(f.TryGetValue("result", out var rs2) ? rs2 : null),
                    Progress = Copy(f.TryGetValue("progress", out var pr2) ? pr2 : null),
                    Mode = f.TryGetValue("mode", out var md) ? md as string : null,
                    Timeline = Copy(f.TryGetValue("timeline", out var tml) ? tml : null) as List<object>,
                };
                host.PublicFields.Add(pf);
                host.lpFields.Add(new PubLpField
                {
                    Kind = pf.Kind, Players = pf.Players, Cc = pf.Cc, Done = pf.Done,
                    Result = pf.Result, Progress = pf.Progress,
                    BattleLeaks = pf.Cc ? (double?)null : 0,
                });
            }

            host.HasOffers = c.TryGetValue("offers", out var of) && of is List<object> ofl && ofl.Count > 0;
            host.offerViews = Copy(c.TryGetValue("offerViews", out var ovs) ? ovs : null) as List<object>
                ?? new List<object>();

            if (c.TryGetValue("bossPool", out var bp) && bp is Dictionary<string, object> bpd)
                host.BossPool = new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["hp"] = Json.Num(bpd["hp"]), ["maxHp"] = Json.Num(bpd["maxHp"]),
                };

            if (c.TryGetValue("draft", out var dr) && dr is Dictionary<string, object> drd)
            {
                host.Draft = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["order"] = Copy(drd["order"]),
                    ["picks"] = Copy(drd.TryGetValue("picks", out var dp) ? dp : null),
                    ["skipsLeft"] = Copy(drd.TryGetValue("skipsLeft", out var skv) ? skv : null),
                    ["turnDeadline"] = drd.TryGetValue("turnDeadline", out var td) ? td : null,
                    ["untimed"] = drd.TryGetValue("untimed", out var ud) && Json.Truthy(ud),
                };
            }
            host.draftTurn = c["draftTurn"] as string;

            if (c.TryGetValue("sp", out var sp) && sp is Dictionary<string, object> spd)
            {
                host.Sp = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["family"] = spd["family"],
                    ["name"] = spd["name"],
                    ["desc"] = spd["desc"],
                    ["eventId"] = spd["eventId"],
                    ["cards"] = Copy(spd["cards"]),
                    ["order"] = Copy(spd["order"]),
                    ["picks"] = Copy(spd["picks"]),
                    ["taken"] = Copy(spd["taken"]),
                    ["untimed"] = spd.TryGetValue("untimed", out var ud2) && Json.Truthy(ud2),
                };
            }
            host.spTurn = c["spTurn"] as string;
            foreach (var id in StrArr(c.TryGetValue("canGain", out var cg) ? cg : null)) host.canGain.Add(id);

            if (c.TryGetValue("unitePlan", out var up) && up is Dictionary<string, object> upd)
            {
                List<object> MapPs(object arr)
                    => (arr as List<object> ?? new List<object>())
                        .Select(o => (object)(o is Dictionary<string, object> od && od["playerId"] is string pid
                            && byId.TryGetValue(pid, out var pps) ? pps : null))
                        .Where(x => x != null).ToList();
                host.UnitePlan = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["helpers"] = MapPs(upd["helpers"]),
                    ["leakers"] = MapPs(upd["leakers"]),
                };
            }
            if (c.TryGetValue("uniteLeft", out var ul) && ul is Dictionary<string, object> uld)
                foreach (var kv in uld) host.uniteLeft[kv.Key] = Json.Num(kv.Value);

            if (c.TryGetValue("uniteResultView", out var ur) && ur is Dictionary<string, object> urd)
                host.UniteResultView = Copy(urd) as Dictionary<string, object>;

            foreach (var raw in c.TryGetValue("lastResults", out var lr) ? lr as List<object> ?? new List<object>()
                : new List<object>())
            {
                var pair = raw as List<object>;
                if (pair == null || pair.Count < 2) continue;
                host.lastResults[pair[0] as string] = Copy(pair[1]) as Dictionary<string, object>;
            }

            foreach (var raw in c.TryGetValue("testLog", out var tlg) ? tlg as List<object> ?? new List<object>()
                : new List<object>())
                if (raw is Dictionary<string, object> le)
                    host.TestLog.Add(Copy(le) as Dictionary<string, object>);

            got["view." + vi] = MatchPublicView.PublicView(host);
            vi++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchpublicview." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int i = 0;
                while (i < have.Length && i < want.Length && have[i] == want[i]) i++;
                int s0 = Math.Max(0, i - 200);
                Fail("matchpublicview." + name + "\n  @" + i
                    + "\n  got=" + have.Substring(s0, Math.Min(420, have.Length - s0))
                    + "\n want=" + want.Substring(s0, Math.Min(420, want.Length - s0)));
            }
            n++;
        }
        Console.WriteLine("matchpublicview 对拍 " + n + " 项");
    }
}
