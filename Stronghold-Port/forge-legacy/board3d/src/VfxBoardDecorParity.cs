// Stronghold.Sim.Parity / VfxBoardDecorParity.cs
//
// public/js/render/board3d/decor.js 的纯几何对拍（buildDecor / blockHeight / DECOR_KINDS）。
// 网格缓冲按 Float32/索引字节 SHA-256 比较。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object BDMeshOut(BoardMesh m)
    {
        if (m == null) return null;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["vc"] = (double)m.vertexCount,
            ["tc"] = (double)m.triangleCount,
            ["i32"] = m.index32,
            ["hasUv"] = m.uv != null,
            ["dpos"] = BLSha(BLFloatBytes(m.position)),
            ["dnrm"] = BLSha(BLFloatBytes(m.normal)),
            ["duv"] = m.uv == null ? null : BLSha(BLFloatBytes(m.uv)),
            ["dcol"] = BLSha(BLFloatBytes(m.color)),
            ["didx"] = BLSha(BLIndexBytes(m.index, m.index32)),
        };
    }

    static object BDBuildOut(DecorBuild b)
        => b == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["board"] = BDMeshOut(b.board), ["wood"] = BDMeshOut(b.wood),
            ["glow"] = BDMeshOut(b.glow), ["mark"] = BDMeshOut(b.mark),
        };

    static int CompareVfxBoardDecor(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stage = (Dictionary<string, object>)FromJson(spec.GetProperty("stage"));
            var propMesh = VfxBoardObj.ParseObj(spec.GetProperty("propText").GetString());
            var props = new Dictionary<string, ObjMesh>(StringComparer.Ordinal) { ["p1"] = propMesh };

            var grid = VfxBoardLayout.ClassifyStage(stage);
            var uv = VfxBoardAtlas.ResolveUvTable(null);
            var noDecor = (Dictionary<string, object>)FromJson(spec.GetProperty("stage"));
            noDecor.Remove("decor");

            var builds = new List<object>
            {
                BDBuildOut(VfxBoardDecor.BuildDecor(stage, grid, uv, props)),
                BDBuildOut(VfxBoardDecor.BuildDecor(stage, null, uv, props)),
                BDBuildOut(VfxBoardDecor.BuildDecor(stage, grid, null, props)),
                BDBuildOut(VfxBoardDecor.BuildDecor(noDecor, grid, uv, props)),
            };

            var minis = FromJson(spec.GetProperty("minis")) as List<object>;
            var heights = new List<object>();
            foreach (var rv in minis)
            {
                var row = new List<object>();
                foreach (var cv in minis) row.Add(VfxBoardDecor.BlockHeight((int)(double)rv, (int)(double)cv));
                heights.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["DECOR_KINDS"] = VfxBoardDecor.DECOR_KINDS.Cast<object>().ToList(),
                ["heights"] = heights,
                ["builds"] = builds,
            };
            CheckStr("vxboarddecor", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx board decor pure: " + n + " 项");
        return n;
    }
}
