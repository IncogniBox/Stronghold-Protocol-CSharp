// Stronghold.Sim.Parity / MatchBandDraftParity.cs
//
// server/match/match/phases.js 的策略起草助手对拍（gd 用真实 MatchGameData）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeBandDraftHost : IMatchBandDraftHost
    {
        public string Phase { get; set; }
        public bool AiPicksLast { get; set; }
        public bool IsSolo { get; set; }
        public IMatchGameData Gd { get; set; }
        public MatchBandDraftState Draft { get; set; }
        public HashSet<string> bots = new HashSet<string>(StringComparer.Ordinal);
        public double timerScale = 1;
        public List<object> log = new List<object>();
        public bool IsBot(string playerId) => bots.Contains(playerId);
        /// <summary>JS 的 `Math.round`（半格向上）。</summary>
        public double Scaled(double ms) => Math.Max(0, Math.Floor(ms * timerScale + 0.5));
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "markPrivate", ps.playerId });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void StartDraftTurn() => log.Add(new List<object> { "startDraftTurn" });
    }

    static void CompareMatchBandDraft(string path, string root)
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

        int ci = 0;
        foreach (var c in ((List<object>)P["cases"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeBandDraftHost
            {
                Phase = c["phase"] as string,
                AiPicksLast = c["aiPicksLast"] is bool ap && ap,
                IsSolo = c["isSolo"] is bool iso && iso,
                Gd = gd,
                timerScale = Json.Num(c["timerScale"]),
                bots = new HashSet<string>(((List<object>)c["bots"]).OfType<string>(), StringComparer.Ordinal),
            };
            var psById = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
            foreach (var po in ((List<object>)c["players"]).Cast<Dictionary<string, object>>())
            {
                var ps = new MatchPlayerState
                {
                    playerId = po["playerId"] as string,
                    isBot = po["isBot"] is bool ib && ib,
                };
                psById[ps.playerId] = ps;
            }
            if (c["draft"] is Dictionary<string, object> dd)
            {
                host.Draft = new MatchBandDraftState
                {
                    order = (dd["order"] as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                    idx = (int)Json.Num(dd["idx"]),
                };
                if (dd["picks"] is Dictionary<string, object> pk)
                    foreach (var kv in pk) host.Draft.picks[kv.Key] = kv.Value as string;
                if (dd["skipsLeft"] is Dictionary<string, object> sk)
                    foreach (var kv in sk) host.Draft.skipsLeft[kv.Key] = (int)Json.Num(kv.Value);
            }
            MatchPlayerState PsOf(string pid)
            {
                if (!psById.TryGetValue(pid, out var ps))
                {
                    ps = new MatchPlayerState { playerId = pid, isBot = host.bots.Contains(pid) };
                    psById[pid] = ps;
                }
                return ps;
            }
            var outs = new List<object>();
            foreach (var opRaw in (List<object>)c["ops"])
            {
                var op = (Dictionary<string, object>)opRaw;
                switch (op["op"] as string)
                {
                    case "humans":
                        outs.Add(new List<object> { "humans", MatchBandDraft.HumansFirst(host, host.Draft.order).Cast<object>().ToList() });
                        break;
                    case "turn":
                        if (op.TryGetValue("idx", out var idxv)) host.Draft.idx = (int)Json.Num(idxv);
                        outs.Add(new List<object> { "turn", MatchBandDraft.DraftTurn(host) });
                        break;
                    case "turnms":
                        host.timerScale = Json.Num(op["scale"]);
                        outs.Add(new List<object> { "turnms", MatchBandDraft.BandTurnMs(host) });
                        break;
                    case "taken":
                        outs.Add(new List<object> { "taken", MatchBandDraft.BandTaken(host, op["bandId"] as string, op["pid"] as string) });
                        break;
                    case "default":
                        outs.Add(new List<object> { "default", MatchBandDraft.DefaultBand(host, op["pid"] as string) });
                        break;
                    case "timeout":
                        outs.Add(new List<object> { "timeout", MatchBandDraft.TimeoutBand(host, op["pid"] as string) });
                        break;
                    case "focus":
                        outs.Add(new List<object> { "focus", MatchBandDraft.BandFocus(host, PsOf(op["pid"] as string), op.TryGetValue("bandId", out var fb) ? fb : null) });
                        break;
                    case "pick":
                        outs.Add(new List<object> { "pick", MatchBandDraft.PickBand(host, PsOf(op["pid"] as string), op["bandId"]) });
                        break;
                    case "skip":
                        outs.Add(new List<object> { "skip", MatchBandDraft.SkipBand(host, PsOf(op["pid"] as string)) });
                        break;
                    case "apply":
                        MatchBandDraft.ApplyBand(host, PsOf(op["pid"] as string), op["bandId"] as string, op["dedupe"] is bool dd0 && dd0);
                        outs.Add(new List<object> { "apply", op["pid"], op["bandId"] });
                        break;
                    default:
                        throw new Exception("unknown op " + op["op"]);
                }
            }
            var state = new Dictionary<string, object>(StringComparer.Ordinal);
            var d = host.Draft;   // 与 apply 分支里的模式变量无关（那一处已改名为 dd0）
            state["order"] = d?.order.Cast<object>().ToList();
            state["idx"] = d != null ? (double)d.idx : (object)null;
            var picks = new List<object>();
            if (d != null)
                foreach (var kv in d.picks.OrderBy(x => x.Key, StringComparer.Ordinal))
                    picks.Add(new List<object> { kv.Key, kv.Value });
            state["picks"] = d != null ? picks : null;
            var skips = new List<object>();
            if (d != null)
                foreach (var kv in d.skipsLeft.OrderBy(x => x.Key, StringComparer.Ordinal))
                    skips.Add(new List<object> { kv.Key, (double)kv.Value });
            state["skipsLeft"] = d != null ? skips : null;
            List<object> focus = null;
            if (d != null && d.focus != null)
            {
                focus = new List<object>();
                foreach (var kv in d.focus.OrderBy(x => x.Key, StringComparer.Ordinal))
                    focus.Add(new List<object> { kv.Key, kv.Value });
            }
            state["focus"] = focus;
            state["players"] = psById.Values.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = p.playerId,
                ["bandId"] = p.bandId,
                ["lp"] = p.lp,
            }).ToList();
            state["log"] = host.log;
            got["band." + ci++] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["outs"] = outs,
                ["state"] = state,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbanddraft." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbanddraft." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchbanddraft 对拍 " + n + " 项");
    }
}
