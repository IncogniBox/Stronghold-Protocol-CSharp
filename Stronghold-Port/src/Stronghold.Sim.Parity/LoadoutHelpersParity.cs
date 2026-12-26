// Stronghold.Sim.Parity / LoadoutHelpersParity.cs
//
// screens/loadout.js（0.4）的纯助手对拍：missingGameData / importRefusal / loadoutOpsImportRefusal /
// shouldAutoClose / badgeCount。0.3.1 的 codexItems / notSold 在 0.4 已删，不再对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLoadoutHelpers(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            Func<JsonElement, Func<string, string>> StatusOf = el =>
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                if (el.ValueKind == JsonValueKind.Object)
                    foreach (var p in el.EnumerateObject()) map[p.Name] = p.Value.GetString();
                return name => map.TryGetValue(name, out var v) ? v : "ready";
            };

            var missing = spec.GetProperty("statusCases").EnumerateArray()
                .Select(s => (object)LoadoutHelpers.MissingGameData(s.GetProperty("tab").GetString(),
                    StatusOf(s.GetProperty("status")))).ToList();

            var refusal = spec.GetProperty("refusals").EnumerateArray()
                .Select(r => (object)LoadoutHelpers.ImportRefusal(r.GetProperty("kind").GetString(),
                    r.GetProperty("ready").GetBoolean(), StatusOf(r.GetProperty("status")))).ToList();

            var opsRefusal = spec.GetProperty("opsRefusals").EnumerateArray()
                .Select(r => (object)LoadoutHelpers.LoadoutOpsImportRefusal(FromJson(r.GetProperty("ops")),
                    r.GetProperty("ready").GetBoolean(), StatusOf(r.GetProperty("status")))).ToList();

            var autoClose = spec.GetProperty("autoClose").EnumerateArray()
                .Select(a => (object)LoadoutHelpers.ShouldAutoClose(
                    FromJson(a.GetProperty("st")) as Dictionary<string, object>,
                    a.GetProperty("phase").ValueKind == JsonValueKind.Null ? null : a.GetProperty("phase").GetString(),
                    a.GetProperty("inMatch").GetBoolean(), a.GetProperty("wasInMatch").GetBoolean(),
                    a.TryGetProperty("ready", out var rd) && rd.GetBoolean())).ToList();

            var badge = new List<object>();
            foreach (var b in spec.GetProperty("badges").EnumerateArray())
            {
                bool hasChess = b.GetProperty("getChess").GetBoolean();
                object entries = FromJson(b.GetProperty("entries"));
                object ops = FromJson(b.GetProperty("ops"));
                var roster = hasChess && entries != null
                    ? new List<object> { KitShared.M("charId", "a", "chessId", "a") }
                    : null;
                badge.Add(LoadoutHelpers.BadgeCount(entries,
                    hasChess ? new Func<string, Dictionary<string, object>>(id =>
                        id == "a" ? KitShared.M("chessId", "a") : null) : null,
                    ops, roster, _ => true));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["missing"] = missing, ["refusal"] = refusal, ["opsRefusal"] = opsRefusal,
                ["autoClose"] = autoClose, ["badge"] = badge,
            };
            CheckStr("loadouthelpers", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("loadouthelpers 对拍 " + n + " 项");
        return n;
    }
}
