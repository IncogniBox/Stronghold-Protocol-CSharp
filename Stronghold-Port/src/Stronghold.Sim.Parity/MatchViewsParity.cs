// Stronghold.Sim.Parity / MatchViewsParity.cs
//
// server/match/match/views.js 的纯前置 + fields.js 的 timelineAt 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeViewPlayer : IMatchViewPlayer
    {
        public string PlayerId { get; set; }
        public int Seat { get; set; }
        public bool Left { get; set; }
        public bool Alive { get; set; }
        public bool InfoReady { get; set; }
        public bool Ready { get; set; }
        public IEnumerable<Dictionary<string, object>> CommandMarks { get; set; }
    }

    sealed class FakeViewField : IMatchViewField
    {
        public string FieldId { get; set; }
        public string Kind { get; set; } = "normal";
        public List<string> Players { get; set; }
        public bool Live { get; set; }
    }

    sealed class FakeViewProgressField : IMatchViewFieldProgress
    {
        public string FieldId { get; set; }
        public string Kind { get; set; } = "normal";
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

    sealed class FakePendingLpField : IMatchPendingLpField
    {
        public string Kind { get; set; } = "normal";
        public List<string> Players { get; set; } = new List<string>();
        public bool Cc { get; set; }
        public bool Done { get; set; }
        public object Result { get; set; }
        public object Progress { get; set; }
        public double? BattleLeaks { get; set; }
    }

    sealed class FakePendingLpHost : IMatchPendingLpHost
    {
        public string Phase { get; set; }
        public double LpCapPerRound { get; set; }
        public Dictionary<string, object> lastResults = new Dictionary<string, object>(StringComparer.Ordinal);
        public double? uniteLeft;
        public List<IMatchPendingLpField> fieldList = new List<IMatchPendingLpField>();
        public bool HasLastResult(string playerId) => lastResults.ContainsKey(playerId);
        public object LastResult(string playerId) => lastResults.TryGetValue(playerId, out var v) ? v : null;
        public double? UniteLeft(IMatchViewPlayer ps) => uniteLeft;
        public List<IMatchPendingLpField> Fields => fieldList;
    }

    sealed class FakeMatchViewsHost : IMatchViewsHost
    {
        public string Phase { get; set; }
        public Dictionary<string, object> draft;
        public Dictionary<string, object> sp;
        public string draftTurn;
        public string spTurn;
        public List<FakeViewField> FieldList = new List<FakeViewField>();
        public bool uniteHelper;
        public bool HasDraft => draft != null;
        public bool DraftHasPick(string playerId)
            => draft != null && KitShared.Get(KitShared.Get(draft, "picks"), playerId) is string s && s.Length > 0;
        public string DraftTurn() => draftTurn;
        public bool HasSp => sp != null;
        public bool SpHasPick(string playerId)
            => sp != null && KitShared.Get(KitShared.Get(sp, "picks"), playerId) != null;
        public string SpTurn() => spTurn;
        public List<IMatchViewField> Fields => FieldList.Cast<IMatchViewField>().ToList();
        public bool IsUniteHelper(IMatchViewPlayer ps) => uniteHelper;
    }

    static void CompareMatchViews(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int ci = 0;
        foreach (var c in ((List<object>)P["clock"]).Cast<Dictionary<string, object>>())
            got["clock." + ci++] = MatchViews.AuditClock(Decode(c["at"]), Decode(c["start"]));

        int fi = 0;
        foreach (var c in ((List<object>)P["finite"]).Cast<Dictionary<string, object>>())
        {
            object v = c["v"];
            if (v is string s && s == "undef") v = null;
            else if (v is string s2 && s2 == "NaN") v = double.NaN;
            double cap = c["cap"] is string cs && cs == "inf" ? double.PositiveInfinity : Json.Num(c["cap"]);
            got["finite." + fi++] = MatchViews.FiniteOrNull(v, cap) is double d ? (object)d : null;
        }

        int ui = 0;
        foreach (var c in ((List<object>)P["cult"]).Cast<Dictionary<string, object>>())
            got["cult." + ui++] = MatchViews.CultivationInfo(c["lo"]);

        int si = 0;
        foreach (var c in ((List<object>)P["status"]).Cast<Dictionary<string, object>>())
        {
            var psSpec = (Dictionary<string, object>)c["ps"];
            var ps = new FakeViewPlayer
            {
                PlayerId = psSpec["playerId"] as string,
                Left = psSpec["left"] is bool l && l,
                Alive = psSpec["alive"] is bool a && a,
                InfoReady = psSpec["infoReady"] is bool ir && ir,
                Ready = psSpec["ready"] is bool rd && rd,
            };
            var host = new FakeMatchViewsHost
            {
                Phase = c["phase"] as string,
                draft = c.TryGetValue("draft", out var dr) ? dr as Dictionary<string, object> : null,
                sp = c.TryGetValue("sp", out var spv) ? spv as Dictionary<string, object> : null,
                draftTurn = c["draftTurn"] as string,
                spTurn = c["spTurn"] as string,
                uniteHelper = c["uniteHelper"] is bool uh && uh,
            };
            if (c.TryGetValue("fields", out var fv) && fv is List<object> fl)
            {
                foreach (var fo in fl.Cast<Dictionary<string, object>>())
                {
                    host.FieldList.Add(new FakeViewField
                    {
                        FieldId = fo["fieldId"] as string,
                        Kind = fo.TryGetValue("kind", out var kd) ? kd as string : "normal",
                        Players = (fo.TryGetValue("players", out var pl) ? pl as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                        Live = fo["live"] is bool lv && lv,
                    });
                }
            }
            got["status." + si] = MatchViews.StatusOf(host, ps);
            got["fieldof." + si] = MatchViews.FieldOf(host, ps);
            si++;
        }

        int ti = 0;
        foreach (var c in ((List<object>)P["timeline"]).Cast<Dictionary<string, object>>())
            got["timeline." + ti++] = MatchFieldsTimeline.TimelineAt(c["timeline"] as List<object>, Json.Num(c["gt"]));

        int pi = 0;
        foreach (var c in ((List<object>)P["fieldProgress"]).Cast<Dictionary<string, object>>())
        {
            var f = (Dictionary<string, object>)c["f"];
            var prog = new FakeViewProgressField
            {
                FieldId = f.TryGetValue("fieldId", out var fid) ? fid as string : "f1",
                Kind = f.TryGetValue("kind", out var kd) ? kd as string : "normal",
                Players = (f.TryGetValue("players", out var pl) ? pl as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                Live = f.TryGetValue("live", out var lv) && lv is bool lvb && lvb,
                Cc = f.TryGetValue("cc", out var cc) && cc is bool ccb && ccb,
                Battle = f.TryGetValue("battle", out var bt) ? bt : null,
                Done = f.TryGetValue("done", out var dn) && dn is bool dnb && dnb,
                Result = f.TryGetValue("result", out var rs) ? rs : null,
                Progress = f.TryGetValue("progress", out var pg) ? pg : null,
                Mode = f.TryGetValue("mode", out var md) ? md as string : null,
                Timeline = f.TryGetValue("timeline", out var tl) ? tl as List<object> : null,
            };
            double elapsed = c.TryGetValue("elapsed", out var el) ? Json.Num(el) : 0;
            got["progress." + pi] = MatchViews.FieldProgress(prog, elapsed);
            got["fieldview." + pi] = MatchViews.PublicFieldView(prog, elapsed);
            pi++;
        }

        int li = 0;
        foreach (var c in ((List<object>)P["lp"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakePendingLpHost
            {
                Phase = c["phase"] as string,
                LpCapPerRound = Json.Num(c["cap"]),
            };
            if (c.TryGetValue("uniteLeft", out var ul) && ul is Dictionary<string, object> uld
                && uld.TryGetValue("p0", out var ulv))
                host.uniteLeft = Json.Num(ulv);
            if (c.TryGetValue("lastResults", out var lr) && lr is Dictionary<string, object> lrd)
                foreach (var kv in lrd) host.lastResults[kv.Key] = kv.Value;
            if (c.TryGetValue("fields", out var fl) && fl is List<object> fll)
                foreach (var fo in fll.Cast<Dictionary<string, object>>())
                    host.fieldList.Add(new FakePendingLpField
                    {
                        Kind = fo.TryGetValue("kind", out var kd) ? kd as string : "normal",
                        Players = (fo.TryGetValue("players", out var pl) ? pl as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                        Cc = fo.TryGetValue("cc", out var cc) && cc is bool ccb && ccb,
                        Done = fo.TryGetValue("done", out var dn) && dn is bool dnb && dnb,
                        Result = fo.TryGetValue("result", out var rs) ? rs : null,
                        Progress = fo.TryGetValue("progress", out var pg) ? pg : null,
                        BattleLeaks = fo.TryGetValue("battle", out var bt) && bt is bool btb && btb ? 0.0 : (double?)null,
                    });
            var psSpec = (Dictionary<string, object>)c["ps"];
            var ps = new FakeViewPlayer
            {
                PlayerId = psSpec["playerId"] as string,
                Alive = psSpec.TryGetValue("alive", out var av) && av is bool avb && avb,
            };
            got["lp." + li++] = MatchViews.PendingLpView(host, ps);
        }

        int pvi = 0;
        foreach (var c in ((List<object>)P["playerView"]).Cast<Dictionary<string, object>>())
        {
            var fieldsRaw = c.TryGetValue("fields", out var fv) && fv is List<object> fvl
                ? fvl.Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
            var viewHost = new FakeMatchViewsHost { Phase = c["phase"] as string };
            var lpHost = new FakePendingLpHost { Phase = c["phase"] as string, LpCapPerRound = Json.Num(c["cap"]) };
            foreach (var fo in fieldsRaw)
            {
                viewHost.FieldList.Add(new FakeViewField
                {
                    FieldId = fo.TryGetValue("fieldId", out var fid) ? fid as string : null,
                    Kind = fo.TryGetValue("kind", out var kd) ? kd as string : "normal",
                    Players = (fo.TryGetValue("players", out var pl) ? pl as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                    Live = fo.TryGetValue("live", out var lv) && lv is bool lvb && lvb,
                });
                lpHost.fieldList.Add(new FakePendingLpField
                {
                    Kind = fo.TryGetValue("kind", out var kd2) ? kd2 as string : "normal",
                    Players = (fo.TryGetValue("players", out var pl2) ? pl2 as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                    Cc = fo.TryGetValue("cc", out var cc2) && cc2 is bool ccb2 && ccb2,
                    Done = fo.TryGetValue("done", out var dn2) && dn2 is bool dnb2 && dnb2,
                    Result = fo.TryGetValue("result", out var rs2) ? rs2 : null,
                    Progress = fo.TryGetValue("progress", out var pg2) ? pg2 : null,
                });
            }
            if (c.TryGetValue("uniteLeft", out var ul) && ul is Dictionary<string, object> uld
                && uld.TryGetValue("p0", out var ulv))
                lpHost.uniteLeft = Json.Num(ulv);
            if (c.TryGetValue("lastResults", out var lr) && lr is Dictionary<string, object> lrd)
                foreach (var kv in lrd) lpHost.lastResults[kv.Key] = kv.Value;

            var gd = new FakeWavesGd
            {
                bondIds = new List<string> { "bond_a", "bond_b" },
                bondRecs = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bond_a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "bond_a" },
                    ["bond_b"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "bond_b" },
                },
            };
            var psSpec = (Dictionary<string, object>)c["ps"];
            var pstate = new MatchPlayerState
            {
                playerId = psSpec["playerId"] as string,
                seat = psSpec.TryGetValue("seat", out var sd) ? (int)Json.Num(sd) : 0,
                name = psSpec.TryGetValue("name", out var nm) ? nm as string : psSpec["playerId"] as string,
                isBot = psSpec.TryGetValue("isBot", out var ib) && ib is bool ibb && ibb,
                connected = !(psSpec.TryGetValue("connected", out var cn) && cn is bool cnb && !cnb),
                left = psSpec.TryGetValue("left", out var lf) && lf is bool lfb && lfb,
                alive = !(psSpec.TryGetValue("alive", out var av) && av is bool avb && !avb),
                lp = psSpec.TryGetValue("lp", out var lpv) ? Json.Num(lpv) : 10,
                bandId = psSpec.TryGetValue("bandId", out var bd) ? bd as string : null,
                autoplay = psSpec.TryGetValue("autoplay", out var ap) && ap is bool apb && apb,
                ready = psSpec.TryGetValue("ready", out var rdy) && rdy is bool rdyb && rdyb,
                infoReady = psSpec.TryGetValue("infoReady", out var ir) && ir is bool irb && irb,
                shop = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["level"] = psSpec.TryGetValue("shopLevel", out var sl) ? Json.Num(sl) : 1.0,
                },
                hand = new List<Dictionary<string, object>>(),
                gd = gd,
            };
            pstate.board.Clear();
            // deployCount 是「棋盘上的棋子数」：按探针的 boardCount 摆几枚空棋子
            int boardCount = psSpec.TryGetValue("boardCount", out var bc) ? (int)Json.Num(bc) : 0;
            for (int bi = 0; bi < boardCount; bi++)
                pstate.board.Set("b" + bi, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["uid"] = (double)bi, ["kind"] = "chess", ["id"] = "c0",
                });
            if (psSpec.TryGetValue("bonds", out var bdv) && bdv is Dictionary<string, object> bdd) pstate.bonds = bdd;
            got["playerView." + pvi++] = MatchViews.PublicPlayerView(viewHost, lpHost, gd, pstate);
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchviews." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchviews." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchviews 对拍 " + n + " 项");
    }

    static object Decode(object v)
    {
        if (v is string s && s == "NaN") return double.NaN;
        return v;
    }
}

