// Stronghold.Sim.Parity / UiPhasesParity.cs
//
// public/js/ui/gameLogic/phases.js + ui/matchStatus.js(bossLevelSeconds) + ui/gameLogic/draft.js(normalizeSp) 的对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double UPNum(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Null: case JsonValueKind.Undefined: return 0;
            case JsonValueKind.True: return 1;
            case JsonValueKind.False: return 0;
            case JsonValueKind.Number: return el.GetDouble();
            case JsonValueKind.String:
            {
                var s = el.GetString().Trim();
                if (s.Length == 0) return 0;
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
            }
            default: return double.NaN;
        }
    }

    static List<object> UPDoubles(List<double> xs) => xs.Select(x => (object)x).ToList();

    static object UPSpOut(SpState s)
    {
        if (s == null) return null;
        var cards = new List<object>();
        foreach (var c in s.cards)
        {
            var rec = new Dictionary<string, object>(c.rec, StringComparer.Ordinal)
            {
                ["idx"] = c.idx,
                ["takenBy"] = c.takenBy,
            };
            cards.Add(rec);
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["family"] = s.family, ["name"] = s.name, ["desc"] = s.desc, ["untimed"] = s.untimed,
            ["cards"] = cards,
            ["order"] = s.order.Cast<object>().ToList(),
            ["turnPid"] = s.turnPid,
            ["pickOf"] = s.pickOf.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["takenBy"] = s.takenBy.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["pickedCount"] = s.pickedCount,
        };
    }

    static int CompareUiPhases(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var phases = spec.GetProperty("phases").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList();
            var pub = (Dictionary<string, object>)FromJson(spec.GetProperty("pub"));
            var config = (Dictionary<string, object>)FromJson(spec.GetProperty("config"));
            var players = FromJson(spec.GetProperty("players")) as List<object>;

            var modes = phases.Select(p => Phases.PhaseMode(p)).Cast<object>().ToList();
            var combat = phases.Select(p => (object)Phases.IsCombatPhase(p)).ToList();
            var dead = phases.Select(p => (object)new List<object> { Phases.ShowDeadPill(true, p), Phases.ShowDeadPill(false, p) }).ToList();
            var boss = phases.Select(p => (object)Phases.IsBossPhase(p)).ToList();
            var banners = phases.Select(p => (object)Phases.PhaseBanner(p, pub)).ToList();

            var viewer = new List<object>
            {
                Phases.PhaseBanner("ROUND_START", pub, alive: false),
                Phases.PhaseBanner("ROUND_START", pub, spectator: true),
                Phases.PhaseBanner("UNITE", (Dictionary<string, object>)FromJson(JsonDocument.Parse(
                    "{\"round\":1,\"players\":[{\"playerId\":\"p1\",\"name\":\"甲\"}],\"unite\":{\"helpers\":[\"p1\"]}}").RootElement)),
                Phases.PhaseBanner("UNITE", (Dictionary<string, object>)FromJson(JsonDocument.Parse(
                    "{\"round\":1,\"players\":[],\"unite\":{\"helpers\":[\"zz\"]}}").RootElement)),
            };

            var loss = spec.GetProperty("costs").EnumerateArray()
                .Select(x => Phases.OwnRoundLoss(FromJson(x) as Dictionary<string, object>) is double d ? (object)d : null).ToList();

            var sfx = spec.GetProperty("sfx").EnumerateArray().Select(pair =>
            {
                var cost = FromJson(pair[0]) as Dictionary<string, object>;
                double? ul = pair[1].ValueKind == JsonValueKind.Null ? (double?)null : UPNum(pair[1]);
                return (object)Phases.BattleOverSfx(cost, ul);
            }).ToList();

            var boxes = new[] { 0.0, 2.0, 2.9, -1.0 }.Select(x => (object)Phases.RoundResultBox(x)).ToList();

            var uniteBox = spec.GetProperty("unites").EnumerateArray().Select(u =>
            {
                var res = FromJson(u) as Dictionary<string, object>;
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["a"] = Phases.UniteResultBox(res, "p1"),
                    ["b"] = Phases.UniteResultBox(res, null),
                };
            }).ToList();

            var battleBox = spec.GetProperty("costs").EnumerateArray()
                .Select(x => (object)Phases.BattleResultBox(FromJson(x) as Dictionary<string, object>)).ToList();
            var capsule = phases.Select(p => (object)Phases.PrepCapsuleLabel(p)).ToList();

            var order = spec.GetProperty("boards").EnumerateArray()
                .Select(b => (object)UPDoubles(Phases.DeployOrder(FromJson(b) as List<object>))).ToList();

            var replay = spec.GetProperty("replay").EnumerateArray().Select(r =>
            {
                var phase = r.GetProperty("phase").ValueKind == JsonValueKind.Null ? null : r.GetProperty("phase").GetString();
                double? round = r.GetProperty("round").ValueKind == JsonValueKind.Null ? (double?)null : r.GetProperty("round").GetDouble();
                double? replayed = r.GetProperty("replayed").ValueKind == JsonValueKind.Null ? (double?)null : r.GetProperty("replayed").GetDouble();
                return (object)Phases.RoundStartReplay(phase, round, replayed,
                    r.GetProperty("ownBoard").GetBoolean(), FromJson(r.GetProperty("board")) as List<object>);
            }).ToList();

            var countdown = spec.GetProperty("counts").EnumerateArray().Select(cd =>
            {
                double? d = cd[0].ValueKind == JsonValueKind.Null ? (double?)null : cd[0].GetDouble();
                double? t = cd[2].ValueKind == JsonValueKind.Null ? (double?)null : cd[2].GetDouble();
                return (object)Phases.CountdownState(d, cd[1].GetDouble(), t, cd[3].GetDouble());
            }).ToList();

            var total = spec.GetProperty("pubCases").EnumerateArray()
                .Select(p => Phases.PhaseTotalSeconds(FromJson(p) as Dictionary<string, object>, config, "p1") is double d ? (object)d : null)
                .ToList();
            var bossSeconds = spec.GetProperty("bossCases").EnumerateArray()
                .Select(p => Phases.BossLevelSeconds(FromJson(p) as Dictionary<string, object>, config) is double d ? (object)d : null)
                .ToList();
            var sp = spec.GetProperty("spCases").EnumerateArray()
                .Select(x => UPSpOut(Draft.NormalizeSp(FromJson(x), players)))
                .ToList();
            var draft = spec.GetProperty("draftCases").EnumerateArray().Select(x =>
            {
                var r = Draft.NormalizeDraft(FromJson(x), players);
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["order"] = r.order.Select(x => (object)x).ToList(),
                    ["turnPid"] = r.turnPid,
                    ["picks"] = r.picks.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    ["skipsLeft"] = r.skipsLeft.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    ["done"] = r.done,
                };
            }).ToList();

            var personal = spec.GetProperty("personalCases").EnumerateArray().Select(x =>
            {
                var ppub = x.GetProperty("pub").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x.GetProperty("pub"));
                var ppriv = x.GetProperty("priv").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x.GetProperty("priv"));
                var s = Draft.NormalizePersonalChoice(ppub, ppriv, x.GetProperty("myId").GetString());
                if (s == null) return (object)null;
                var rec = (Dictionary<string, object>)UPSpOut(s);
                rec["id"] = s.id;
                return (object)rec;
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modes"] = modes, ["combat"] = combat, ["dead"] = dead, ["boss"] = boss,
                ["banners"] = banners, ["bannerViewer"] = viewer,
                ["resultMs"] = Phases.RESULT_BOX_MS,
                ["loss"] = loss, ["sfx"] = sfx, ["box"] = boxes, ["uniteBox"] = uniteBox,
                ["battleBox"] = battleBox, ["capsule"] = capsule,
                ["order"] = order, ["replay"] = replay, ["countdown"] = countdown,
                ["total"] = total, ["bossSeconds"] = bossSeconds, ["sp"] = sp, ["draft"] = draft,
                ["personal"] = personal,
            };
            CheckStr("uiphases", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui phases pure: " + n + " 项");
        return n;
    }
}
