// Stronghold.Sim.Parity / VfxMountsParity.cs
//
// public/js/render/vfx/mounts.js 的对拍：种类映射、Graphic 旋转、皮肤偏移（含缓存与 index 版本）、挂点查找、
// 单位挂点位置与挂点世界旋转（骨骼跟随点用同样的读数桩）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FxMountBoneView : IFxBoneView
    {
        public Dictionary<string, object> bone;
        public FxBoneOut BoneOffset(List<string> bones, FxBoneOut outp, bool strike)
        {
            if (bone.TryGetValue("on", out var on) && on is bool b && !b) return null;
            outp.x = NumOf(bone, "x"); outp.up = NumOf(bone, "up"); outp.angle = NumOf(bone, "angle");
            outp.flip = bone.TryGetValue("flip", out var f) && f is double fd ? fd : 1;
            return outp;
        }
        static double NumOf(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is double x ? x : 0;
    }

    static Dictionary<string, object> MountUnitOf(JsonElement e)
    {
        var u = FromJson(e) as Dictionary<string, object>;
        if (u != null && u.TryGetValue("bone", out var bone) && bone is Dictionary<string, object> bd)
            u["view"] = new FxMountBoneView { bone = bd };
        return u;
    }

    static int CompareVfxMounts(string path)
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
                case "vfxmounts.consts":
                {
                    var names = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in VfxMounts.POINT_NAMES) names[kv.Key] = new List<object>(kv.Value.Select(x => (object)x));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["skeletonTilt"] = VfxMounts.SKELETON_TILT, ["pointNames"] = names,
                    };
                    break;
                }
                case "vfxmounts.kinds":
                {
                    var spawns = spec.GetProperty("spawns").EnumerateArray().Select(x => x.GetDouble()).ToList();
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["spawn"] = spawns.Select(x => (object)VfxMounts.SpawnKind(x)).ToList(),
                        ["rot"] = spawns.Select(x => (object)VfxMounts.SpawnRotation(x)).ToList(),
                        ["rotKind"] = spawns.Select(x => (object)VfxMounts.SpawnRotationKind(x)).ToList(),
                        ["mount"] = Enumerable.Range(0, 31).Select(i => (object)VfxMounts.MountKind(i)).ToList(),
                    };
                    break;
                }
                case "vfxmounts.graphic":
                {
                    var skins = spec.GetProperty("skins");
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["skin"] = FxMountsArr(VfxMounts.GraphicRotation(FromJson(skins.GetProperty("skin")) as Dictionary<string, object>)),
                        ["defaulted"] = FxMountsArr(VfxMounts.GraphicRotation(FromJson(skins.GetProperty("defaults")) as Dictionary<string, object>)),
                        ["bad"] = FxMountsArr(VfxMounts.GraphicRotation(FromJson(skins.GetProperty("bad")) as Dictionary<string, object>)),
                    };
                    break;
                }
                case "vfxmounts.shift":
                {
                    var cases = spec.GetProperty("cases").EnumerateArray().ToList();
                    var list = new List<object>();
                    VfxMounts.SetIndexVersion(1);
                    foreach (var cs in cases)
                    {
                        var skin = FromJson(cs.GetProperty("skin")) as Dictionary<string, object>;
                        var a = VfxMounts.SkinShift(skin);
                        var b = VfxMounts.SkinShift(skin);
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(), ["version"] = 1.0,
                            ["a"] = FxMountsArr(a), ["b"] = FxMountsArr(b),
                        });
                    }
                    VfxMounts.SetIndexVersion(2);
                    foreach (var cs in cases)
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(), ["version"] = 2.0,
                            ["a"] = null, ["b"] = null,
                        });
                    VfxMounts.SetIndexVersion(1);
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vfxmounts.points":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var skin = FromJson(cs.GetProperty("skin")) as Dictionary<string, object>;
                        string kind = cs.GetProperty("kind").GetString();
                        bool back = cs.GetProperty("back").GetBoolean();
                        var p = VfxMounts.SkinPoint(skin, kind, back);
                        var o = VfxMounts.PointOffset(skin, kind, back);
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(), ["point"] = p, ["offset"] = FxMountsArr(o),
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vfxmounts.unit":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var skin = FromJson(cs.GetProperty("skin")) as Dictionary<string, object>;
                        string kind = cs.GetProperty("kind").ValueKind == JsonValueKind.Null ? null : cs.GetProperty("kind").GetString();
                        var unit = MountUnitOf(cs.GetProperty("unit"));
                        int type = kind == "hit" ? 1 : kind == "muzzle" ? 2 : kind == "head" ? 3 : kind == "s2" ? 8 : 0;
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(),
                            ["point"] = FxMountsArr(VfxMounts.MountPoint(skin, type, unit)),
                            ["raw"] = FxMountsArr(VfxMounts.UnitPoint(skin, kind, unit)),
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vfxmounts.rotation":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var skin = FromJson(cs.GetProperty("skin")) as Dictionary<string, object>;
                        string kind = cs.GetProperty("kind").ValueKind == JsonValueKind.Null ? null : cs.GetProperty("kind").GetString();
                        var unit = MountUnitOf(cs.GetProperty("unit"));
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(),
                            ["out"] = FxMountsArr(VfxMounts.MountRotation(skin, kind, unit)),
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                default:
                    Fail("vfxmounts: 未知场景 " + name);
                    continue;
            }
            CheckStr("vfxmounts " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx mounts: " + n + " 项");
        return n;
    }

    static List<object> FxMountsArr(double[] a) => a == null ? null : new List<object>(a.Select(x => (object)x));
}
