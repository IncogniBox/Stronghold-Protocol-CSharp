// Stronghold.Sim.Parity / ViewBridgeParity.cs
//
// public/js/ui/facingWheel.js 的视图桥对拍：setPieceDir / syncPieceDirs / showRange。
// 视图用 FieldView 的委托面重建（raw.setPieceDir / debug.views.get / view.highlightTiles），
// 观察点是委托收到的调用序列与函数返回值。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareViewBridge(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var obs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                switch (name)
                {
                    case "setpiecedir": obs.Add(DirCase(cs)); break;
                    case "syncpiecedirs": obs.Add(SyncCase(cs, spec)); break;
                    case "showrange": obs.Add(RangeCase(cs, spec)); break;
                }
            }
            CheckStr(name, Canon(obs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("view bridge 对拍 " + n + " 项");
        return n;
    }

    static object NumOrNull(JsonElement e)
        => e.ValueKind == JsonValueKind.Null ? null
            : e.ValueKind == JsonValueKind.String ? (object)e.GetString()
            : e.ValueKind == JsonValueKind.Number ? e.GetDouble()
            : null;

    static object DirCase(JsonElement cs)
    {
        var calls = new List<object>();
        string view = cs.GetProperty("view").GetString();
        object uid = NumOrNull(cs.GetProperty("uid"));
        object dir = NumOrNull(cs.GetProperty("dir"));
        var fv = new FacingWheel.FieldView();
        switch (view)
        {
            case "rec":
            case "wrapped":
                fv.setPieceDir = (id, d) => calls.Add(new List<object> { id, d });
                break;
            case "throw":
                fv.setPieceDir = (id, d) => throw new Exception("x");
                break;
            case "views":
                fv.viewOf = id => new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["setDir"] = (Action<object>)(d =>
                        calls.Add(new List<object> { "p:" + id.ToString("R", CultureInfo.InvariantCulture), d })),
                };
                break;
            case "viewNoDir":
                fv.viewOf = id => new Dictionary<string, object>(StringComparer.Ordinal);
                break;
            case "viewsUndef":
                fv.viewOf = id => null;
                break;
            case "null":
                fv = null;
                break;
        }
        FacingWheel.SetPieceDir(fv, uid, dir);
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["calls"] = calls, ["ret"] = null };
    }

    static object SyncCase(JsonElement cs, JsonElement spec)
    {
        var calls = new List<object>();
        string view = cs.GetProperty("view").GetString();
        string privName = cs.GetProperty("priv").GetString();
        var priv = spec.GetProperty("privs").TryGetProperty(privName ?? "", out var pj)
            ? FromJson(pj) as Dictionary<string, object>
            : null;
        object skip = NumOrNull(cs.GetProperty("skip"));
        FacingWheel.FieldView fv = null;
        if (view != "null")
            fv = new FacingWheel.FieldView
            {
                setPieceDir = (id, d) => calls.Add(new List<object> { id, d }),
            };
        FacingWheel.SyncPieceDirs(fv, priv, skip);
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["calls"] = calls };
    }

    static object RangeCase(JsonElement cs, JsonElement spec)
    {
        var calls = new List<object>();
        string view = cs.GetProperty("view").GetString();
        object grid = cs.GetProperty("grid").ValueKind == JsonValueKind.Null ? null : FromJson(spec.GetProperty("grid"));
        object dir = NumOrNull(cs.GetProperty("dir"));
        double row = cs.GetProperty("row").GetDouble(), col = cs.GetProperty("col").GetDouble();
        var fv = new FacingWheel.FieldView();
        if (view == "rec" || view == "throw")
            fv.highlightTiles = (tiles, style) => calls.Add(new List<object> { tiles, style });
        if (view == "throw")
            fv.highlightTiles = (tiles, style) => throw new Exception("x");
        if (view == "null") fv = null;
        var ret = FacingWheel.ShowRange(fv, grid, row, col, dir);
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["calls"] = calls, ["ret"] = ret };
    }
}
