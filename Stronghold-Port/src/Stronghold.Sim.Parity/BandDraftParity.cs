// Stronghold.Sim.Parity / BandDraftParity.cs
//
// screens/bandDraft.js 的纯逻辑对拍：allowedBands / timeoutBand / teammateBands / draftSelection /
// autoPickBand / draftClock / draftInfoStatus / draftTip。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBandDraft(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var allowed = new List<object>();
            foreach (var bandsEl in spec.GetProperty("bands").EnumerateArray())
                foreach (var mt in spec.GetProperty("modeTypes").EnumerateArray())
                    allowed.Add(BandDraft.AllowedBands(FromJson(bandsEl) as List<object>,
                        mt.ValueKind == JsonValueKind.Null ? null : mt.GetString()));

            var timeout = spec.GetProperty("timeout").EnumerateArray().Select(t =>
            {
                var taken = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in t.GetProperty("taken").EnumerateArray()) taken.Add(x.GetString());
                string dflt = t.TryGetProperty("defaultId", out var d) ? d.GetString() : BandDraft.DEFAULT_TIMEOUT_BAND;
                return (object)BandDraft.TimeoutBand(FromJson(t.GetProperty("bands")) as List<object>, taken, dflt);
            }).ToList();

            var teammate = spec.GetProperty("teammate").EnumerateArray().Select(t =>
            {
                var picks = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pair in t.GetProperty("picks").EnumerateArray())
                    picks[pair[0].GetString()] = FromJson(pair[1]);
                object myId = t.GetProperty("myId").ValueKind == JsonValueKind.Null ? null : t.GetProperty("myId").GetString();
                var map = BandDraft.TeammateBands(picks, myId);
                return (object)map.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
            }).ToList();

            var selection = spec.GetProperty("selection").EnumerateArray().Select(s =>
            {
                var taken = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in s.GetProperty("taken").EnumerateArray()) taken.Add(x.GetString());
                string dflt = s.TryGetProperty("defaultId", out var d) ? d.GetString() : BandDraft.DEFAULT_TIMEOUT_BAND;
                return (object)BandDraft.DraftSelection(
                    s.GetProperty("sel").ValueKind == JsonValueKind.Null ? null : s.GetProperty("sel").GetString(),
                    FromJson(s.GetProperty("bands")) as List<object>, taken,
                    s.GetProperty("myPick").ValueKind == JsonValueKind.Null ? null : s.GetProperty("myPick").GetString(),
                    s.GetProperty("myTurn").GetBoolean(), dflt);
            }).ToList();

            var auto = spec.GetProperty("auto").EnumerateArray().Select(a =>
            {
                var taken = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in a.GetProperty("taken").EnumerateArray()) taken.Add(x.GetString());
                string dflt = a.TryGetProperty("defaultId", out var d) ? d.GetString() : BandDraft.DEFAULT_TIMEOUT_BAND;
                return (object)BandDraft.AutoPickBand(
                    a.GetProperty("sel").ValueKind == JsonValueKind.Null ? null : a.GetProperty("sel").GetString(),
                    FromJson(a.GetProperty("bands")) as List<object>, taken,
                    a.GetProperty("myPick").ValueKind == JsonValueKind.Null ? null : a.GetProperty("myPick").GetString(),
                    dflt);
            }).ToList();

            var clock = spec.GetProperty("clocks").EnumerateArray()
                .Select(p => (object)BandDraft.DraftClock(FromJson(p) as Dictionary<string, object>)).ToList();

            var info = spec.GetProperty("info").EnumerateArray().Select(v =>
            {
                var o = (Dictionary<string, object>)FromJson(v);
                object G(string k) => o != null && o.TryGetValue(k, out var x) ? x : null;
                return (object)BandDraft.DraftInfoStatus(
                    G("myPick") as string, G("pickName") as string, Json.Truthy(G("myTurn")),
                    G("turnName") as string, G("secs"), Json.Truthy(G("waiting")));
            }).ToList();

            var tip = spec.GetProperty("tips").EnumerateArray().Select(v =>
            {
                var o = (Dictionary<string, object>)FromJson(v);
                object G(string k) => o != null && o.TryGetValue(k, out var x) ? x : null;
                return (object)BandDraft.DraftTip(Json.Truthy(G("timed")), G("turnSeconds"),
                    G("autoName") as string, o == null || !o.ContainsKey("selected") || Json.Truthy(o["selected"]));
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["defaultTimeoutBand"] = BandDraft.DEFAULT_TIMEOUT_BAND,
                ["allowed"] = allowed, ["timeout"] = timeout, ["teammate"] = teammate,
                ["selection"] = selection, ["auto"] = auto, ["clock"] = clock,
                ["info"] = info, ["tip"] = tip,
            };
            CheckStr("banddraft", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("banddraft 对拍 " + n + " 项");
        return n;
    }
}
