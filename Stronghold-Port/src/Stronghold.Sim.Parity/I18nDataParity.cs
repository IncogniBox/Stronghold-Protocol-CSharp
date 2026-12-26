// Stronghold.Sim.Parity / I18nDataParity.cs
//
// shared/i18nData.js 的对拍：textHash2 / 遍历 / getPath / 构建 / 应用记录与文件覆盖层。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareI18nData(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        CheckStr("i18ndata.version", Canon((double)I18nData.OVERLAY_VERSION), outs.GetProperty("OVERLAY_VERSION").GetString());
        n++;

        var hashes = new List<object>();
        foreach (var c in spec.GetProperty("hashes").EnumerateArray())
        {
            var s = FromJson(c.GetProperty("s"));
            hashes.Add(KitShared.M("s", s, "out", I18nData.TextHash2(s)));
        }
        CheckStr("i18ndata.hashes", Canon(hashes), outs.GetProperty("hashes").GetString());
        n++;

        var walk = new List<object>();
        foreach (var c in spec.GetProperty("walk").EnumerateArray())
        {
            var ov = FromJson(c.GetProperty("ov"));
            var got = new List<object>();
            I18nData.WalkOverlay(ov, (p, text) => got.Add(KitShared.L(new List<object>(p), text)));
            walk.Add(KitShared.M("ov", ov, "out", got));
        }
        CheckStr("i18ndata.walk", Canon(walk), outs.GetProperty("walk").GetString());
        n++;

        var paths = new List<object>();
        foreach (var c in spec.GetProperty("paths").EnumerateArray())
        {
            var b = FromJson(c.GetProperty("base"));
            var p = FromJson(c.GetProperty("path"));
            paths.Add(KitShared.M("base", b, "path", p, "out", I18nData.GetPath(b, p)));
        }
        CheckStr("i18ndata.paths", Canon(paths), outs.GetProperty("paths").GetString());
        n++;

        var builds = new List<object>();
        foreach (var c in spec.GetProperty("builds").EnumerateArray())
        {
            var leaves = FromJson(c.GetProperty("leaves"));
            builds.Add(KitShared.M("leaves", leaves, "out", I18nData.BuildRecordOverlay(leaves)));
        }
        CheckStr("i18ndata.builds", Canon(builds), outs.GetProperty("builds").GetString());
        n++;

        var apply = new List<object>();
        foreach (var c in spec.GetProperty("apply").EnumerateArray())
        {
            var b = FromJson(c.GetProperty("base"));
            var ov = FromJson(c.GetProperty("ov"));
            bool hasOnto = c.GetProperty("hasOnto").GetBoolean();
            var onto = hasOnto ? FromJson(c.GetProperty("onto")) : I18nData.Undefined;
            var r = I18nData.ApplyRecordOverlay(b, ov, onto);
            apply.Add(KitShared.M("name", c.GetProperty("name").GetString(), "base", b, "ov", ov,
                "onto", FromJson(c.GetProperty("onto")), "hasOnto", hasOnto,
                "applied", r["applied"], "stale", r["stale"], "value", r["value"]));
        }
        CheckStr("i18ndata.apply", Canon(apply), outs.GetProperty("apply").GetString());
        n++;

        var fileApply = new List<object>();
        foreach (var c in spec.GetProperty("fileApply").EnumerateArray())
        {
            var json = FromJson(c.GetProperty("json"));
            var ov = FromJson(c.GetProperty("ov"));
            bool hasOnto = c.GetProperty("hasOnto").GetBoolean();
            var onto = hasOnto ? FromJson(c.GetProperty("onto")) : I18nData.Undefined;
            var r = I18nData.ApplyFileOverlay(json, ov, onto);
            fileApply.Add(KitShared.M("name", c.GetProperty("name").GetString(), "json", json, "ov", ov,
                "onto", FromJson(c.GetProperty("onto")), "hasOnto", hasOnto,
                "applied", r["applied"], "stale", r["stale"], "value", r["value"]));
        }
        CheckStr("i18ndata.fileApply", Canon(fileApply), outs.GetProperty("fileApply").GetString());
        n++;

        Console.WriteLine("i18nData 对拍 " + n + " 组");
        return n;
    }
}
