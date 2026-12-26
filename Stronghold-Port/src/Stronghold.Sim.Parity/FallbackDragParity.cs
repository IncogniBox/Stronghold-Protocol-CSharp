// Stronghold.Sim.Parity / FallbackDragParity.cs
//
// ui/fallbackField.js 的拖拽落点纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static FallbackField.DropElement FallbackElement(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var el = new FallbackField.DropElement
        {
            inRoot = !e.TryGetProperty("inRoot", out var r) || r.ValueKind == JsonValueKind.True,
            drop = e.TryGetProperty("drop", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null,
        };
        if (e.TryGetProperty("row", out var row)) el.row = FromJson(row);
        if (e.TryGetProperty("col", out var col)) el.col = FromJson(col);
        if (e.TryGetProperty("idx", out var idx)) el.idx = FromJson(idx);
        if (e.TryGetProperty("pieceUid", out var uid)) el.pieceUid = FromJson(uid);
        return el;
    }

    static int CompareFallbackDrag(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var targets = spec.GetProperty("targets").EnumerateArray()
                .Select(list => (object)FallbackField.TargetAt(
                    list.EnumerateArray().Select(FallbackElement).ToList(), 100, 200)).ToList();

            var drops = spec.GetProperty("drops").EnumerateArray().Select(d =>
            {
                string kind = d[3].GetString();
                Func<object, object, bool> canPlace = kind == "ok" ? (u, t) => true
                    : kind == "no" ? (u, t) => false
                    : kind == "throw" ? (u, t) => throw new Exception("x")
                    : (Func<object, object, bool>)null;
                return (object)FallbackField.DropState(d[0].GetBoolean(), FromJson(d[1]), FromJson(d[2]), canPlace);
            }).ToList();

            var holds = spec.GetProperty("holds").EnumerateArray()
                .Select(h => (object)FallbackField.HoldTarget(FromJson(h))).ToList();

            var dirs = spec.GetProperty("dirs").EnumerateArray()
                .Select(d => (object)FallbackField.NormalizePieceDir(FromJson(d))).ToList();

            var releases = spec.GetProperty("releases").EnumerateArray()
                .Select(r => (object)FallbackField.ReleaseEvent(r[0].GetBoolean(), FromJson(r[1]))).ToList();

            var cancels = new List<object> { FallbackField.CancelEvent(true), FallbackField.CancelEvent(false) };

            var pieces = spec.GetProperty("hits").EnumerateArray().Select(h =>
                FallbackField.PieceAtPoint(
                    h.GetProperty("destroyed").GetBoolean(), h.GetProperty("mode").GetString(),
                    h.GetProperty("camera").GetString(), h.GetProperty("hasDrag").GetBoolean(),
                    FromJson(h.GetProperty("clientX")), FromJson(h.GetProperty("clientY")),
                    FallbackElement(h.GetProperty("hit")))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["targets"] = targets, ["drops"] = drops, ["holds"] = holds, ["dirs"] = dirs,
                ["releases"] = releases, ["cancels"] = cancels, ["pieces"] = pieces,
            };
            CheckStr("fallbackdrag", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fallbackdrag 对拍 " + n + " 项");
        return n;
    }
}
