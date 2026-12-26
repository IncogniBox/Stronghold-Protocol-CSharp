// Stronghold.Sim.Parity / UiDiyModelParity.cs
//
// public/js/ui/diyModel.js（自选编队页纯逻辑）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiDiyModel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var data = FromJson(spec.GetProperty("data")) as Dictionary<string, object>;
            var dataNoDiy = FromJson(spec.GetProperty("dataNoDiy")) as Dictionary<string, object>;
            var pickOwned = FromJson(spec.GetProperty("pickOwned")) as Dictionary<string, object>;
            var pickProto = FromJson(spec.GetProperty("pickProto")) as Dictionary<string, object>;
            var pickProto5 = FromJson(spec.GetProperty("pickProto5")) as Dictionary<string, object>;
            var cleanSpec = spec.GetProperty("clean").EnumerateArray().ToList();

            List<string> Kit(JsonElement e) => e.ValueKind == JsonValueKind.Null
                ? null : e.EnumerateArray().Select(x => x.GetString()).ToList();

            var clean = cleanSpec.Select(x => (object)UiDiyModel.CleanPicks(FromJson(x))).ToList();
            var parseStored = spec.GetProperty("stored").EnumerateArray()
                .Select(x => (object)UiDiyModel.ParseStoredDiy(FromJson(x))).ToList();
            var toStored = new List<object>
            {
                UiDiyModel.ToStoredDiy(new Dictionary<string, object>(StringComparer.Ordinal) { ["chess_5a"] = pickOwned }),
                UiDiyModel.ToStoredDiy(null),
                UiDiyModel.ToStoredDiy(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bad id"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = "x" },
                }),
            };
            var count = new List<object>
            {
                UiDiyModel.DiyCount(new Dictionary<string, object>(StringComparer.Ordinal) { ["chess_5a"] = pickOwned }),
                UiDiyModel.DiyCount(null),
                UiDiyModel.DiyCount(FromJson(cleanSpec[12])),
            };
            var sanitize = new List<object>();
            foreach (var s in spec.GetProperty("sanitize").EnumerateArray())
                sanitize.Add(UiDiyModel.SanitizeDiyPicks(FromJson(s.GetProperty("picks")), data, Kit(s.GetProperty("kitted"))));
            var sanitizeNoData = new List<object>
            {
                UiDiyModel.SanitizeDiyPicks(new Dictionary<string, object>(StringComparer.Ordinal) { ["chess_5a"] = pickOwned }, null, null),
                UiDiyModel.SanitizeDiyPicks(null, data, null),
            };
            var slotList = new List<object>
            {
                UiDiyModel.DiySlotList(data), UiDiyModel.DiySlotList(dataNoDiy), UiDiyModel.DiySlotList(null),
            };
            var charSlots = spec.GetProperty("charSlots").EnumerateArray()
                .Select(x => (c: x[0].GetString(), s: x[1].GetString())).ToList();
            var choices = charSlots.Select(p => (object)UiDiyModel.PickChoices(p.c, p.s, data)).ToList();
            choices.Add(UiDiyModel.PickChoices("owned1", "chess_5a", null));
            var defaults = charSlots.Select(p => (object)UiDiyModel.DefaultPick(p.c, p.s, data)).ToList();
            var options = new List<object>();
            foreach (var o in spec.GetProperty("options").EnumerateArray())
                options.Add(UiDiyModel.PickOptions(o.GetProperty("slotId").GetString(), FromJson(o.GetProperty("picks")),
                    data, Kit(o.GetProperty("kitted"))));
            var records = new List<object>();
            foreach (var r in spec.GetProperty("records").EnumerateArray())
                records.Add(UiDiyModel.SlotRecord(r.GetProperty("slotId").GetString(), FromJson(r.GetProperty("pick")), data,
                    r.GetProperty("elite").GetBoolean(),
                    r.GetProperty("potential").ValueKind == JsonValueKind.Null ? (double?)null : r.GetProperty("potential").GetDouble()));
            var sets = new List<object>();
            foreach (var s in spec.GetProperty("sets").EnumerateArray())
                sets.Add(UiDiyModel.SetPick(FromJson(s.GetProperty("picks")), s.GetProperty("slotId").GetString(),
                    FromJson(s.GetProperty("pick"))));
            var exports = new List<object>();
            foreach (var e in spec.GetProperty("exports").EnumerateArray())
                exports.Add(UiDiyModel.ExportDiy(FromJson(e.GetProperty("picks")), e.GetProperty("now").GetDouble()));
            var serialize = new List<object>
            {
                UiDiyModel.SerializeDiy(new Dictionary<string, object>(StringComparer.Ordinal) { ["chess_5a"] = pickOwned }, 0),
                UiDiyModel.SerializeDiy(null, 0),
            };
            var imports = spec.GetProperty("imports").EnumerateArray()
                .Select(x => (object)UiDiyModel.ParseDiyImport(FromJson(x))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = UiDiyModel.DIY_PREF, ["version"] = UiDiyModel.DIY_VERSION,
                ["kind"] = UiDiyModel.DIY_EXPORT_KIND, ["maxBytes"] = UiDiyModel.DIY_IMPORT_MAX_BYTES,
                ["clean"] = clean, ["parseStored"] = parseStored, ["toStored"] = toStored, ["count"] = count,
                ["sanitize"] = sanitize, ["sanitizeNoData"] = sanitizeNoData, ["slotList"] = slotList,
                ["choices"] = choices, ["defaults"] = defaults, ["options"] = options, ["records"] = records,
                ["sets"] = sets, ["exports"] = exports, ["serialize"] = serialize, ["imports"] = imports,
            };
            CheckStr("uidiymodel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui diymodel pure: " + n + " 项");
        return n;
    }
}
