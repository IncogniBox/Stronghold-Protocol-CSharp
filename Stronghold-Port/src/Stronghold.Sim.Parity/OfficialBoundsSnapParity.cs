// Stronghold.Sim.Parity / OfficialBoundsSnapParity.cs
//
// shared/plugins/officialBounds.js 的快照出入口：forget / export / installOfficialBounds / applyContentBounds。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareOfficialBoundsSnap(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                string name = cs.GetProperty("name").GetString();
                string op = cs.GetProperty("op").GetString();
                OfficialBounds.Forget();
                object snap = cs.TryGetProperty("snap", out var sn) ? FromJson(sn) : null;
                switch (op)
                {
                    case "install": OfficialBounds.InstallFromObject(snap); break;
                    case "apply": OfficialBounds.ApplyContentBounds(FromJson(cs.GetProperty("set"))); break;
                    case "install-forget":
                        OfficialBounds.InstallFromObject(snap);
                        OfficialBounds.Forget();
                        break;
                }

                Dictionary<string, object> exported = null;
                if (op == "export") exported = OfficialBounds.Export(SnapshotOf(cs.TryGetProperty("snap", out var s2) ? s2 : default));

                var probe = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ready"] = OfficialBounds.Ready,
                    ["bbAtk"] = OfficialBounds.BbMax("atk"),
                    ["bbBad"] = OfficialBounds.BbMax("bad"),
                    ["bbMissing"] = OfficialBounds.BbMax("nope"),
                    ["field"] = OfficialBounds.FieldMax("range"),
                    ["posMin"] = OfficialBounds.PositiveMin("atk"),
                    ["range"] = OfficialBounds.OfficialBbRange("atk"),
                    ["rangeTime"] = OfficialBounds.OfficialBbRange("attackInterval"),
                };
                _ = name;
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["probe"] = probe, ["exported"] = exported,
                });
            }
            OfficialBounds.Forget();
            CheckStr("officialboundssnap", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("officialboundssnap 对拍 " + n + " 项");
        return n;
    }

    /// <summary>把 JSON 快照转成内部 Snapshot（与 `mapOf` 的过滤一致）。</summary>
    static OfficialBounds.Snapshot SnapshotOf(JsonElement snap)
    {
        var s = new OfficialBounds.Snapshot();
        if (snap.ValueKind != JsonValueKind.Object) return s;
        Fill(s.bb, snap, "bb");
        Fill(s.fields, snap, "fields");
        Fill(s.bbMin, snap, "bbMin");
        Fill(s.fieldMin, snap, "fieldMin");
        Fill(s.text, snap, "text");
        return s;
    }

    static void Fill(Dictionary<string, double> map, JsonElement snap, string key)
    {
        if (!snap.TryGetProperty(key, out var obj) || obj.ValueKind != JsonValueKind.Object) return;
        foreach (var prop in obj.EnumerateObject())
            if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.GetDouble() >= 0)
                map[prop.Name] = prop.Value.GetDouble();
    }
}
