// Stronghold.Sim.Parity / VfxYuwallParity.cs
//
// public/js/render/vfx/yuwall.js 纯逻辑的对拍：控制器识别、有限战场矩形、逐格排布。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxYuwall(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object outp = null;
            switch (name)
            {
                case "vfxwall.consts":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["source"] = VfxYuWall.YU_WALL_SOURCE };
                    break;
                case "vfxwall.source": {
                    var list = new List<object>();
                    foreach (var k in spec.GetProperty("keys").EnumerateArray())
                        list.Add(VfxYuWall.IsYuWallSource(k.ValueKind == JsonValueKind.String ? k.GetString() : (object)null));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vfxwall.rect": {
                    var list = new List<object>();
                    foreach (var r in spec.GetProperty("rects").EnumerateArray())
                        list.Add(VfxYuWall.WallRect(r.ValueKind == JsonValueKind.Null ? null : FromJson(r) as Dictionary<string, object>));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vfxwall.layout": {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var v = FromJson(cs.GetProperty("v")) as Dictionary<string, object>;
                        var rectEl = cs.GetProperty("rect");
                        var rect = rectEl.ValueKind == JsonValueKind.Null ? null : FromJson(rectEl) as Dictionary<string, object>;
                        var cfg = FromJson(cs.GetProperty("cfg")) as Dictionary<string, object>;
                        double cameraX = cs.GetProperty("cameraX").GetDouble();
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(),
                            ["out"] = VfxYuWall.YuWallLayout(v, rect, cfg, cameraX),
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                default:
                    Fail("vfxwall: 未知场景 " + name);
                    continue;
            }
            CheckStr("vfxwall " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx yuwall: " + n + " 项");
        return n;
    }
}
