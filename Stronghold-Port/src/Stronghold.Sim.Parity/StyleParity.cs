// Stronghold.Sim.Parity / StyleParity.cs
//
// public/js/render/style.js 的对拍：常量表（地形/字形/调色板/品质色/命中染色）、PROJ 投射物表现、
// 状态图标（表 + 命名空间兜底 + 折射沉默抑制）、伤害字体与类型映射、活性源石线性色、单位尺寸。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object StyleTables()
    {
        var glyph = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in Style.GLYPH)
            glyph[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["mat"] = kv.Value.mat, ["h"] = kv.Value.h,
            };
        var colors = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in Style.COLORS) colors[kv.Key] = kv.Value;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["TILE_H"] = Style.TILE_H.ToDictionary(k => k.Key, k => (object)k.Value),
            ["GLYPH"] = glyph,
            ["TILEKEY_GLYPH"] = Style.TILEKEY_GLYPH.ToDictionary(k => k.Key, k => (object)k.Value),
            ["COLORS"] = colors,
            ["TIER_COLORS"] = Style.TIER_COLORS.Select(x => (object)x).ToList(),
            ["ENEMY_FRAME"] = Style.ENEMY_FRAME.ToDictionary(k => k.Key, k => (object)k.Value),
            ["HIT_TINT"] = Style.HIT_TINT.ToDictionary(k => k.Key, k => (object)k.Value),
        };
    }

    static Dictionary<string, object> StyleProj()
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in Style.PROJ) outp[kv.Key] = new Dictionary<string, object>(kv.Value, StringComparer.Ordinal);
        return outp;
    }

    static Dictionary<string, object> StyleDmg()
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in Style.DMG_STYLE)
            outp[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["font"] = kv.Value.font, ["fill"] = kv.Value.fill, ["stroke"] = kv.Value.stroke,
            };
        return outp;
    }

    static void CompareStyle(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            switch (name)
            {
                case "style.tables":
                    got = StyleTables();
                    break;
                case "style.proj":
                    got = StyleProj();
                    break;
                case "style.status":
                {
                    var keys = new List<object>();
                    foreach (var raw in spec.GetProperty("keys").EnumerateArray())
                        keys.Add(new List<object> { raw[0].GetString(), Style.StatusIconKey(raw[0].GetString()) });
                    var suppressed = new List<object>();
                    foreach (var raw in spec.GetProperty("suppressed").EnumerateArray())
                    {
                        string key = raw[0].GetString();
                        HashSet<string> statuses = null;
                        object statusesOut = null;
                        if (raw[1].ValueKind == JsonValueKind.Array)
                        {
                            statuses = new HashSet<string>(StringComparer.Ordinal);
                            var list = new List<object>();
                            foreach (var s in raw[1].EnumerateArray())
                            {
                                statuses.Add(s.GetString());
                                list.Add(s.GetString());
                            }
                            statusesOut = list;
                        }
                        suppressed.Add(new List<object> { key, statusesOut, Style.StatusIconSuppressed(key, statuses) });
                    }
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["table"] = Style.STATUS_ICON.ToDictionary(k => k.Key, k => (object)k.Value),
                        ["keys"] = keys,
                        ["suppressed"] = suppressed,
                    };
                    break;
                }
                case "style.dmg":
                {
                    var keys = new List<object>();
                    foreach (var raw in spec.GetProperty("keys").EnumerateArray())
                        keys.Add(new List<object> { raw[0].GetString(), Style.DmgStyleKey(raw[0].GetString()) });
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["table"] = StyleDmg(),
                        ["keys"] = keys,
                    };
                    break;
                }
                case "style.originium":
                {
                    var srgb = new List<object>();
                    foreach (var v in spec.GetProperty("srgbIn").EnumerateArray()) srgb.Add(Style.LinearToSrgb255(v.GetDouble()));
                    var hex = new List<object>();
                    foreach (var k in new[] { "base", "crust", "vein", "spec" })
                        hex.Add(Style.LinearToHex((List<object>)Style.ORIGINIUM[k]));
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["table"] = Style.ORIGINIUM.ToDictionary(k => k.Key, k => k.Value),
                        ["srgb"] = srgb,
                        ["hex"] = hex,
                    };
                    break;
                }
                case "style.unit":
                    got = Style.UNIT.ToDictionary(k => k.Key, k => (object)k.Value);
                    break;
                default:
                    Fail("style: 未知场景 " + name);
                    continue;
            }
            CheckStr("style " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("style: " + n + " 项");
    }
}
