// Stronghold.Sim.Parity / HoldPieceParity.cs
//
// public/js/ui/facingWheel.js 的 holdPiece 对拍：raw.holdPiece 直通 / 钉位表 + 一帧 pinLoop（HostHoldStep）。
// 视图用可变字典重建，观察点是 hook 收到的调用、实际跑过的帧数与视图快照。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareHoldPiece(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var obs = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
                obs.Add(HoldCase(cs));
            CheckStr("holdpiece", Canon(obs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("hold piece 对拍 " + n + " 项");
        return n;
    }

    static object HoldCase(JsonElement cs)
    {
        var calls = new List<object>();
        var view = cs.TryGetProperty("view", out var vj) && vj.ValueKind != JsonValueKind.Null
            ? FromJson(vj) as Dictionary<string, object>
            : null;
        bool noViews = cs.TryGetProperty("noViews", out var nv) && nv.ValueKind == JsonValueKind.True;
        bool noHeight = cs.TryGetProperty("noHeight", out var nh) && nh.ValueKind == JsonValueKind.True;
        string hook = cs.TryGetProperty("hook", out var hj) ? hj.GetString() : null;

        var fv = new FacingWheel.FieldView();
        if (hook == "rec") fv.holdPiece = (id, tile) => calls.Add(new List<object> { id, tile });
        if (hook == "throw") fv.holdPiece = (id, tile) => throw new Exception("x");
        if (!noViews) fv.viewOf = id => view;
        if (!noHeight) fv.heightAt = (r, cc) => r + cc;

        int frames = 0;
        foreach (var op in cs.GetProperty("ops").EnumerateArray())
        {
            if (op.GetProperty("op").GetString() == "hold")
            {
                object uid = NumOrNull(op.GetProperty("uid"));
                var tj = op.GetProperty("tile");
                var tile = tj.ValueKind == JsonValueKind.Null ? null : FromJson(tj) as Dictionary<string, object>;
                FacingWheel.HoldPiece(fv, uid, tile);
            }
            else if (FacingWheel.HoldStep(fv)) frames++;
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["calls"] = calls, ["frames"] = (double)frames, ["view"] = noViews ? null : view,
        };
    }
}
