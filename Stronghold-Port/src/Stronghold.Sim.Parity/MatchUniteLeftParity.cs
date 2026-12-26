// Stronghold.Sim.Parity / MatchUniteLeftParity.cs
//
// server/match/match/unitePhase.js 的 `_uniteLeft`（+ `_unitePlanFor` / `_uniteFieldFor`）对拍。
// 计费边界由夹具直接给；`uniteLeft(battle)` 的值由 dump 侧用真实的 spec.js 算好放进探针。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeUniteLeftField : IMatchUniteLeftField
    {
        public string Kind { get; set; } = "unite";
        public bool Cc { get; set; }
        public bool Done { get; set; }
        public Dictionary<string, object> Result { get; set; }
        public bool HasBattle { get; set; }
        public bool BattleFinished { get; set; }
        public Dictionary<string, object> BattleResult { get; set; }
        public Dictionary<string, object> BattleLeft { get; set; }
        public string Mode { get; set; }
        public List<object> Timeline { get; set; }
        public Dictionary<string, object> Progress { get; set; }
        public double elapsed;
        public double FieldElapsed() => elapsed;
    }

    sealed class FakeUniteLeftHost : IMatchUniteLeftHost
    {
        public string Phase { get; set; }
        public IMatchGameData Gd { get; set; }
        public List<MatchUnite.UnitePlan> UnitePlans { get; set; }
        public MatchUnite.UnitePlan UnitePlan { get; set; }
        public List<IMatchUniteLeftField> Fields { get; set; }
        public Dictionary<string, object> lastResults = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, int> bounds;
        public object LastResult(string playerId) => lastResults.TryGetValue(playerId, out var v) ? v : null;
        public Dictionary<string, int> UniteBoundsFor(MatchUnite.UnitePlan plan) => bounds;
    }

    static void CompareMatchUniteLeft(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int ci = 0;
        foreach (var c in ((List<object>)P["cases"]).Cast<Dictionary<string, object>>())
        {
            var psById = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
            MatchPlayerState PsOf(string id)
            {
                if (!psById.TryGetValue(id, out var ps))
                {
                    ps = new MatchPlayerState { playerId = id, alive = true };
                    psById[id] = ps;
                }
                return ps;
            }
            var plans = ((List<object>)c["plans"]).Cast<Dictionary<string, object>>().Select(p => new MatchUnite.UnitePlan
            {
                leakers = ((p["leakers"] as List<object>) ?? new List<object>()).OfType<string>().Select(PsOf).ToList(),
                leaked = ((p["leaked"] as List<object>) ?? new List<object>()).Cast<Dictionary<string, object>>().ToList(),
                notReentered = ((p["notReentered"] as Dictionary<string, object>) ?? new Dictionary<string, object>())
                    .ToDictionary(kv => kv.Key, kv => (int)Json.Num(kv.Value), StringComparer.Ordinal),
            }).ToList();
            var fields = ((List<object>)c["fields"]).Cast<Dictionary<string, object>>().Select(f =>
            {
                var battle = f["battle"] as Dictionary<string, object>;
                return new FakeUniteLeftField
                {
                    Kind = f["kind"] as string,
                    Cc = f["cc"] is bool cc && cc,
                    Done = f["done"] is bool dn && dn,
                    Result = f["result"] as Dictionary<string, object>,
                    HasBattle = battle != null,
                    BattleFinished = battle != null && battle["finished"] is bool bf && bf,
                    BattleResult = battle != null ? battle["result"] as Dictionary<string, object> : null,
                    BattleLeft = battle != null ? battle["left"] as Dictionary<string, object> : null,
                    Mode = f["mode"] as string,
                    Timeline = f["timeline"] as List<object>,
                    Progress = f["progress"] as Dictionary<string, object>,
                    elapsed = Json.Num(c["elapsed"]),
                };
            }).ToList();
            var host = new FakeUniteLeftHost
            {
                Phase = c["phase"] as string,
                UnitePlans = c["variant"] is bool v && v ? plans : null,
                UnitePlan = c["variant"] is bool v2 && v2 ? null : (plans.Count > 0 ? plans[0] : null),
                Fields = fields.Cast<IMatchUniteLeftField>().ToList(),
            };
            if (c["bounds"] is Dictionary<string, object> bd)
                host.bounds = bd.ToDictionary(kv => kv.Key, kv => (int)Json.Num(kv.Value), StringComparer.Ordinal);
            if (c["lastResults"] is Dictionary<string, object> lr)
                foreach (var kv in lr) host.lastResults[kv.Key] = kv.Value;
            var target = PsOf(c["target"] as string);
            got["uniteLeft." + ci] = MatchUniteLeft.UniteLeft(host, target) is double d ? (object)d : null;
            ci++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchuniteleft." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchuniteleft." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchuniteleft 对拍 " + n + " 项");
    }
}
