// Stronghold.Sim.Parity / VfxPrepFieldParity.cs
//
// public/js/render/prepfield.js 的纯逻辑对拍（0.4：bossPrepField / mirrorDir / tilesToDisp /
// leaderStand / 常量；普通整备是 IDENTITY）。
using System;
using System.Collections.Generic;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> PFPair(int r, int c)
        => new List<object> { (double)r, (double)c };

    static Dictionary<string, object> PFObj(params (string k, object v)[] kv)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (k, v) in kv) d[k] = v;
        return d;
    }

    static PrepXf PFXf(string kind, string side)
        => kind == "boss" ? VfxPrepField.BossPrepField(side) : VfxPrepField.Identity;

    static int CompareVfxPrepField(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var probes = (Dictionary<string, object>)FromJson(spec.GetProperty("probes"));
            var dirs = (List<object>)FromJson(spec.GetProperty("dirs"));
            var caseSpecs = (List<object>)FromJson(spec.GetProperty("cases"));
            var cases = new List<object>();

            foreach (var cRaw in caseSpecs)
            {
                var cs = (Dictionary<string, object>)cRaw;
                var xf = PFXf((string)cs["kind"], (string)cs["side"]);
                var disp = new List<object>();
                foreach (var pRaw in (List<object>)probes["disp"])
                {
                    var p = (List<object>)pRaw;
                    var d = xf.ToDisp((int)(double)p[0], (int)(double)p[1]);
                    disp.Add(PFPair(d[0], d[1]));
                }
                var board = new List<object>();
                foreach (var pRaw in (List<object>)probes["board"])
                {
                    var p = (List<object>)pRaw;
                    var d = xf.ToBoard((int)(double)p[0], (int)(double)p[1]);
                    board.Add(d == null ? null : PFPair(d[0], d[1]));
                }
                var dirOut = new List<object>();
                foreach (var d in dirs)
                    dirOut.Add(new List<object> { xf.DirToDisp(d), xf.DirToBoard(d) });
                cases.Add(PFObj(
                    ("kind", xf.kind), ("side", xf.side), ("mirror", xf.mirror),
                    ("disp", disp), ("board", board), ("dirs", dirOut)));
            }

            var tileCases = (List<object>)FromJson(spec.GetProperty("tileCases"));
            var tilesOut = new List<object>();
            foreach (var tcRaw in tileCases)
            {
                var tc = (Dictionary<string, object>)tcRaw;
                var xf = PFXf((string)tc["kind"], (string)tc["side"]);
                tilesOut.Add(VfxPrepField.TilesToDisp(xf, tc["tiles"]));
            }

            var areas = (Dictionary<string, object>)FromJson(spec.GetProperty("areas"));
            var leaderCases = (List<object>)FromJson(spec.GetProperty("leaderCases"));
            Func<object, object> hitAreaOf = k =>
            {
                if (Equals(k, "throws")) throw new Exception("unknown enemy");
                return areas != null && k is string s && areas.TryGetValue(s, out var a) ? a : null;
            };
            Func<double, double, object, List<object>> hitTilesOf = (x, y, a) =>
            {
                var outp = new List<object>();
                foreach (var t in Pick.HitTiles(x, y, a as Dictionary<string, object>))
                    outp.Add(PFPair(t.row, t.col));
                return outp;
            };
            var leadersOut = new List<object>();
            foreach (var lcRaw in leaderCases)
            {
                var lc = (Dictionary<string, object>)lcRaw;
                var r = VfxPrepField.LeaderStand(lc["list"], hitAreaOf, hitTilesOf);
                leadersOut.Add(r == null ? null : PFObj(
                    ("entry", r.entry), ("row", (double)r.row), ("col", (double)r.col), ("tiles", r.tiles)));
            }

            var outs = PFObj(
                ("BOSS_ROW_SHIFT", (double)VfxPrepField.BOSS_ROW_SHIFT),
                ("MAX_COL", (double)VfxPrepField.MAX_COL),
                ("BOSS_DISP_MAX_ROW", (double)VfxPrepField.BOSS_DISP_MAX_ROW),
                ("IDENTITY", PFObj(
                    ("kind", VfxPrepField.Identity.kind),
                    ("side", VfxPrepField.Identity.side),
                    ("mirror", VfxPrepField.Identity.mirror))),
                ("cases", cases),
                ("tiles", tilesOut),
                ("leaders", leadersOut));
            CheckStr("vxprepfield", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx prepfield pure: " + n + " 项");
        return n;
    }
}
