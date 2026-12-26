// Stronghold.Sim.Parity / FxCameraParity.cs
//
// public/js/render/fx/camera.js 的对拍：SHOT_HEIGHT、bodyZ（两档射击高度 × 多个相机/视野）、feetZ、camKey。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareFxCamera(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxcamera.heights") { Fail("fxcamera: 未知场景 " + name); continue; }
            // 与 dump 相同的相机序列（null / 默认 / 两组自定义取景）。
            var cams = new List<ProjCamera>
            {
                null,
                new ProjCamera(),
                new ProjCamera(new Dictionary<string, object>
                {
                    ["tx"] = 5.0, ["ty"] = 10.0, ["tz"] = 0.0, ["tilt"] = 30.0,
                    ["dist"] = 16.0, ["scale"] = 64.0, ["cx"] = 0.0, ["cy"] = 0.0,
                }).Update(),
                new ProjCamera(new Dictionary<string, object>
                {
                    ["tx"] = 9.0, ["ty"] = 12.0, ["tz"] = 0.5, ["tilt"] = 42.0,
                    ["dist"] = 22.0, ["scale"] = 48.0, ["cx"] = 120.0, ["cy"] = -40.0,
                }).Update(),
            };
            var cases = new List<object>();
            var views = new List<FxView>();
            foreach (var vd in c.GetProperty("spec").GetProperty("views").EnumerateArray())
            {
                double? Opt(string k) => vd.GetProperty(k).ValueKind == JsonValueKind.Null ? (double?)null : vd.GetProperty(k).GetDouble();
                var v = new FxView { x = vd.GetProperty("x").GetDouble(), y = vd.GetProperty("y").GetDouble() };
                v.z = Opt("z") ?? 0;
                v.hover = Opt("hover") ?? 0;
                v.headTiles = Opt("headTiles");
                views.Add(v);
            }
            int idx = 0;
            for (int ci = 0; ci < cams.Count; ci++)
            {
                for (int vi = 0; vi < views.Count; vi++)
                {
                    var v = views[vi];
                    cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["launch"] = FxCamera.BodyZ(cams[ci], v, FxCamera.SHOT_HEIGHT["launch"]),
                        ["aim"] = FxCamera.BodyZ(cams[ci], v, FxCamera.SHOT_HEIGHT["aim"]),
                        ["feet"] = FxCamera.FeetZ(v),
                    });
                    idx++;
                }
            }
            var keys = new List<object>();
            foreach (var cm in cams) keys.Add(FxCamera.CamKey(cm));
            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["SHOT_HEIGHT"] = FxCamera.SHOT_HEIGHT.ToDictionary(k => k.Key, k => (object)k.Value),
                ["cases"] = cases,
                ["keys"] = keys,
            };
            CheckStr("fxcamera " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx camera: " + n + " 项");
    }
}
