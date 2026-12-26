// Stronghold.Sim.Parity / UiDiyParity.cs
//
// public/js/ui/gameLogic/diy.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiDiy(string path)
    {
        var root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(path))));
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chessData = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, spec.GetProperty("chessPath").GetString())));
            var backups = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, spec.GetProperty("backupsPath").GetString())));
            var data = new Dictionary<string, object>(StringComparer.Ordinal) { ["chess"] = chessData, ["backups"] = backups };
            var privs = (Dictionary<string, object>)FromJson(spec.GetProperty("privs"));
            Func<object, object> getChess = id => id is string s && chessData.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> ChessOf(object id) => id is string s && chessData.TryGetValue(s, out var v)
                ? v as Dictionary<string, object> : null;
            Dictionary<string, object> PrivOf(object v) => v is string s && privs.TryGetValue(s, out var p)
                ? p as Dictionary<string, object> : null;

            var slotId = spec.GetProperty("slotId").GetString();
            var goldenSlotId = spec.GetProperty("goldenSlotId").GetString();
            var pick = (Dictionary<string, object>)FromJson(spec.GetProperty("pick"));
            var pickWithPot = (Dictionary<string, object>)FromJson(spec.GetProperty("pickWithPot"));

            var ownPick = new List<object>();
            foreach (var pc in spec.GetProperty("ownPickCases").EnumerateArray())
                ownPick.Add(UiDiy.OwnDiyPick(PrivOf(FromJson(pc[0])), ChessOf(FromJson(pc[1]))));

            var record = new List<object>();
            foreach (var rc in spec.GetProperty("recordCases").EnumerateArray())
            {
                var id = rc.GetProperty("id").GetString();
                var p = (Dictionary<string, object>)FromJson(rc.GetProperty("pick"));
                var d = rc.GetProperty("data").GetBoolean() ? data : null;
                var rec = UiDiy.DiyRecordFor(ChessOf(id), p, d);
                record.Add(rec);
            }
            var composed = UiDiy.DiyRecordFor(ChessOf(slotId), pick, data);
            var composedSame = ReferenceEquals(UiDiy.DiyRecordFor(composed, pick, data), composed);
            var composedPotential = UiDiy.DiyRecordFor(ChessOf(slotId), pickWithPot, data);

            var ownRecord = new List<object>();
            foreach (var pc in spec.GetProperty("ownPickCases").EnumerateArray())
                ownRecord.Add(UiDiy.OwnDiyRecord(ChessOf(FromJson(pc[1])), PrivOf(FromJson(pc[0])), data));

            var card = new List<object>();
            foreach (var cc in spec.GetProperty("cardCases").EnumerateArray())
                card.Add(UiDiy.CardDiy(ChessOf(cc.GetProperty("id").GetString()),
                    cc.GetProperty("priv").ValueKind == JsonValueKind.Null ? null : PrivOf(FromJson(cc.GetProperty("priv"))),
                    FromJson(cc.GetProperty("unit")) as Dictionary<string, object>,
                    data));

            var unitPick = spec.GetProperty("unitPickCases").EnumerateArray()
                .Select(u => (object)UiDiy.UnitPick(FromJson(u) as Dictionary<string, object>)).ToList();

            var diyGet = UiDiy.DiyGetter(getChess, PrivOf("base"), data);
            var pickGet = UiDiy.PickGetter(getChess, pick, data);
            var getter = spec.GetProperty("getterIds").EnumerateArray()
                .Select(id => diyGet(FromJson(id))).ToList();
            var pickGetter = spec.GetProperty("getterIds").EnumerateArray()
                .Select(id => pickGet(FromJson(id))).ToList();

            var isRecord = new List<object>
            {
                UiDiy.IsDiyRecord(composed), UiDiy.IsDiyRecord(ChessOf(slotId)), UiDiy.IsDiyRecord(null),
                UiDiy.IsDiyRecord(new Dictionary<string, object>(StringComparer.Ordinal)),
            };

            var banned = new List<object>();
            foreach (var bp in spec.GetProperty("bannedPrivs").EnumerateArray())
                banned.Add(UiDiy.DiyBannedPieces(PrivOf(FromJson(bp)), getChess, data)
                    .Select(x => (object)x).ToList());

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["slotId"] = slotId, ["pick"] = pick, ["goldenSlotId"] = goldenSlotId,
                ["ownPick"] = ownPick, ["record"] = record, ["composedSame"] = composedSame,
                ["composedPotential"] = composedPotential, ["ownRecord"] = ownRecord, ["card"] = card,
                ["unitPick"] = unitPick, ["getter"] = getter, ["pickGetter"] = pickGetter,
                ["isRecord"] = isRecord, ["banned"] = banned,
            };
            var full = Canon(outs);
            CheckStr("uidiy", full, c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui diy pure: " + n + " 项");
        return n;
    }
}
