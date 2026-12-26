// Stronghold.Sim.Parity / FxRingsParity.cs
//
// public/js/render/fx/rings.js 的对拍：地面环（普通 / in / pulse）的屏幕参数与寿命、80 个上限、
// 技能光环的淡入淡出与地面压扁尺寸、六边形旋转，以及弹药技能没有常驻光环。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object FxRingFrame(FxRings fx)
    {
        var rings = new List<object>();
        foreach (var r in fx.Rings)
            rings.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["x"] = r.px, ["y"] = r.py, ["sx"] = r.scaleX, ["sy"] = r.scaleY, ["a"] = r.alpha,
                ["vis"] = r.visible, ["t"] = r.t, ["dur"] = r.dur, ["mode"] = r.mode,
            });
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["rings"] = rings, ["count"] = (double)fx.Rings.Count,
        };
    }

    static object FxAuraState(FxRings fx, int id)
    {
        var a = fx.Auras.Find(x => x.view != null && x.view.id == id);
        if (a == null) return null;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = a.t, ["alpha"] = a.alpha, ["x"] = a.px, ["y"] = a.py,
            ["sx"] = a.scaleX, ["sy"] = a.scaleY, ["rot"] = a.hexRot, ["ha"] = a.hexAlpha, ["da"] = a.discAlpha,
        };
    }

    static void CompareFxRings(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxrings.update") { Fail("fxrings: 未知场景 " + name); continue; }
            var cd = c.GetProperty("spec").GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });

            var ringFrames = new List<object>();
            {
                var fx = new FxRings();
                fx.Ring(5, 10, 0, 0.2, 1.5, 0xff0000, 0.4, "ring", null);
                fx.Ring(6, 11, 0.2, 0.1, 1.1, 0xff00ff, 0.3, "ring", "in");
                fx.Ring(4, 9, 0, 0.4, 1.0, 0x00ff00, 0.5, "ring", "pulse");
                for (int f = 0; f < 14; f++)
                {
                    fx.UpdateRings(0.05, cam);
                    ringFrames.Add(FxRingFrame(fx));
                }
            }
            {
                var fx = new FxRings();
                for (int i = 0; i < 85; i++) fx.Ring(1, 1, 0, 0, 1, 0xffffff, 99, "ring", null);
                fx.UpdateRings(0.05, cam);
                ringFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["overflow"] = (double)fx.Rings.Count, ["maxRingCount"] = 85.0,
                });
            }

            var auraFrames = new List<object>();
            {
                var fx = new FxRings();
                var v = new FxView { id = 7, x = 5, y = 10, z = 0, hover = 0, headTiles = 1.2 };
                fx.Aura(v, true);
                for (int f = 0; f < 15; f++)
                {
                    fx.UpdateAuras(0.05, cam);
                    auraFrames.Add(FxAuraState(fx, 7));
                }
                fx.Aura(v, false);
                for (int f = 0; f < 6; f++)
                {
                    fx.UpdateAuras(0.05, cam);
                    auraFrames.Add(FxAuraState(fx, 7));
                }
                var ammo = new FxView { id = 8, x = 3, y = 3, z = 0, hover = 0, headTiles = 1.2 };
                fx.Aura(ammo, true, ammoSkill: true);
                fx.UpdateAuras(0.05, cam);
                auraFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ammoAuras"] = (double)fx.Auras.Count,
                });
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tx"] = cam.tx, ["ty"] = cam.ty, ["tz"] = cam.tz, ["tilt"] = cam.tilt,
                    ["dist"] = cam.dist, ["scale"] = cam.scale, ["cx"] = cam.cx, ["cy"] = cam.cy,
                },
                ["ringFrames"] = ringFrames,
                ["auraFrames"] = auraFrames,
            };
            CheckStr("fxrings " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx rings: " + n + " 项");
    }
}
