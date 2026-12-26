// Stronghold.Sim.Parity / FxNumbersParity.cs
//
// public/js/render/fx/numbers.js 的排版对拍：合并 running total、每单位上限、车道堆叠、拥挤寿命、
// 上下限、淡出、官方红字抖动、浮动标签。场景数据来自 dump 的 spec（同一份脚本两边执行）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object FxNumFrame(FxNumbers fx)
    {
        var nums = new List<object>();
        foreach (var t in fx.Nums)
            nums.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = t.value, ["st"] = t.style, ["life"] = t.life, ["end"] = t.end, ["pop"] = t.pop,
                ["big"] = t.big, ["fading"] = t.fading,
                ["x"] = t.X, ["y"] = t.Y, ["w"] = t.W, ["h"] = t.H, ["sc"] = t.Sc,
                ["ox"] = t.ox, ["oy"] = t.oy, ["rp"] = t.risePx,
                ["tx"] = t.text, ["a"] = t.alpha, ["sx"] = t.scale,
            });
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["time"] = fx.Time, ["nums"] = nums };
    }

    static void CompareFxNumbers(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxnumbers.layout") { Fail("fxnumbers: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var cd = spec.GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });
            var units = new List<FxView>();
            foreach (var ud in spec.GetProperty("units").EnumerateArray())
            {
                units.Add(new FxView
                {
                    id = units.Count + 1,
                    x = ud.GetProperty("x").GetDouble(), y = ud.GetProperty("y").GetDouble(),
                    z = ud.GetProperty("z").GetDouble(), hover = ud.GetProperty("hover").GetDouble(),
                    headTiles = ud.GetProperty("headTiles").GetDouble(), maxHp = 1000,
                });
            }

            var results = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                string caseName = cs.GetProperty("name").GetString();
                int load = cs.GetProperty("load").GetInt32();
                double dt = cs.GetProperty("dt").GetDouble();
                int frames = cs.GetProperty("frames").GetInt32();
                var actions = cs.GetProperty("actions");
                var fx = new FxNumbers { Load = load };
                var frameList = new List<object>();
                var actionList = new List<List<Dictionary<string, object>>>();
                foreach (var fa in actions.EnumerateArray())
                {
                    var per = new List<Dictionary<string, object>>();
                    foreach (var a in fa.EnumerateArray())
                    {
                        per.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["t"] = a.GetProperty("t").GetString(),
                            ["u"] = (double)a.GetProperty("u").GetInt32(),
                            ["a"] = a.GetProperty("a").GetDouble(),
                            ["s"] = a.GetProperty("s").GetString(),
                            ["b"] = a.TryGetProperty("b", out var bv) && bv.GetBoolean(),
                        });
                    }
                    actionList.Add(per);
                }
                for (int f = 0; f < frames; f++)
                {
                    if (f < actionList.Count)
                        foreach (var a in actionList[f])
                        {
                            var v = units[(int)(double)a["u"]];
                            if ((string)a["t"] == "hit") fx.Number(v, (double)a["a"], (string)a["s"], (bool)a["b"], cam);
                            else fx.OfficialNumber(v, (double)a["a"], (string)a["s"], cam, 0.42, 0.42);
                        }
                    fx.Time += dt;
                    fx.Update(dt, cam);
                    frameList.Add(FxNumFrame(fx));
                }
                int labelsBefore = fx.Labels.Count;
                fx.NumberAt(100, 200, "!", 0xffc600, 0.5);
                fx.NumberAt(140, 260, "+10", 0xffffff, 0.5);
                var labelFrames = new List<object>();
                for (int f = 0; f < 12; f++)
                {
                    fx.UpdateLabels(0.05);
                    var labels = new List<object>();
                    foreach (var l in fx.Labels)
                        labels.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["tx"] = l.text, ["y"] = l.positionY, ["a"] = l.alpha, ["sx"] = l.scale, ["life"] = l.life,
                            ["tint"] = l.tint,
                        });
                    labelFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["labels"] = labels });
                }
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = caseName, ["frames"] = frameList,
                    ["labelsBefore"] = (double)labelsBefore, ["labelFrames"] = labelFrames,
                });
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["results"] = results };
            CheckStr("fxnumbers " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx numbers: " + n + " 项");
    }
}
