// Stronghold.Sim.Parity / VfxPsysParity.cs
//
// public/js/render/vfx/psys.js 的对拍：编译粒子系统，逐帧推进，比较每颗粒子的全部字段（Float32Array 语义）、
// trail 缓冲、孤立 trail 与发射状态。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double[] Lib16(JsonElement e)
    {
        var a = new double[16];
        int i = 0;
        foreach (var x in e.EnumerateArray()) a[i++] = x.GetDouble();
        return a;
    }

    static double[] Lib3(JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToArray();

    static PsFrame ParsePsFrame(JsonElement e)
        => new PsFrame { m = Lib16(e.GetProperty("m")), scale = Lib3(e.GetProperty("scale")) };

    static List<object> LibFloats(float[] a, int n)
        => new List<object>(Enumerable.Range(0, n).Select(i => (object)(double)a[i]));

    static List<object> LibU16(ushort[] a, int n)
        => new List<object>(Enumerable.Range(0, n).Select(i => (object)(double)a[i]));

    static List<object> LibU32(uint[] a, int n)
        => new List<object>(Enumerable.Range(0, n).Select(i => (object)(double)a[i]));

    static Dictionary<string, object> SnapshotPsys(PSys ps)
    {
        int n = ps.count;
        const int P = PSys.TRAIL_POINTS * 4;
        var trail = new List<object>();
        if (ps.trailBuf != null) for (int i = 0; i < n * P; i++) trail.Add((double)ps.trailBuf[i]);
        var orphans = new List<object>();
        foreach (var o in ps.orphans)
        {
            var pts = new List<object>();
            foreach (var x in o.pts) pts.Add((double)x);
            orphans.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["n"] = (double)o.n, ["t"] = o.t, ["life"] = o.life, ["seed"] = (double)o.seed, ["sx"] = o.sx,
                ["r"] = o.r, ["g"] = o.g, ["b"] = o.b, ["a"] = o.a, ["ageAtDeath"] = o.ageAtDeath, ["plife"] = o.plife,
                ["pts"] = pts,
            });
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["count"] = (double)n, ["playing"] = ps.playing, ["emitting"] = ps.emitting, ["time"] = ps.time,
            ["delay"] = ps.delay, ["loops"] = (double)ps.loops, ["acc"] = ps.acc, ["accDist"] = ps.accDist,
            ["burstNext"] = new List<object>(ps.burstNext.Select(x => (object)(double)x)),
            ["deaths"] = (double)ps.deaths, ["started"] = ps.started,
            ["orphans"] = (double)ps.orphans.Count, ["pending"] = (double)ps.pending.Count,
            ["px"] = LibFloats(ps.px, n), ["py"] = LibFloats(ps.py, n), ["pz"] = LibFloats(ps.pz, n),
            ["vx"] = LibFloats(ps.vx, n), ["vy"] = LibFloats(ps.vy, n), ["vz"] = LibFloats(ps.vz, n),
            ["tvx"] = LibFloats(ps.tvx, n), ["tvy"] = LibFloats(ps.tvy, n), ["tvz"] = LibFloats(ps.tvz, n),
            ["age"] = LibFloats(ps.age, n), ["life"] = LibFloats(ps.life, n),
            ["sx"] = LibFloats(ps.sxArr, n), ["sy"] = LibFloats(ps.syArr, n), ["sz"] = LibFloats(ps.szArr, n),
            ["rx"] = LibFloats(ps.rx, n), ["ry"] = LibFloats(ps.ry, n), ["rz"] = LibFloats(ps.rz, n),
            ["cr"] = LibFloats(ps.cr, n), ["cg"] = LibFloats(ps.cg, n), ["cb"] = LibFloats(ps.cb, n),
            ["ca"] = LibFloats(ps.ca, n), ["subAcc"] = LibFloats(ps.subAcc, n),
            ["seed"] = LibU32(ps.seed, n),
            ["trailHead"] = ps.trailHead != null ? LibU16(ps.trailHead, n) : new List<object>(),
            ["trailLen"] = ps.trailLen != null ? LibU16(ps.trailLen, n) : new List<object>(),
            ["trailBuf"] = trail,
            ["orphansData"] = orphans,
        };
    }

    static void CompareVfxPsys(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxpsys.run") { Fail("vfxpsys: 未知场景 " + name); continue; }
            var outp = new List<object>();
            foreach (var sc in c.GetProperty("spec").GetProperty("scenarios").EnumerateArray())
            {
                var psRaw = sc.GetProperty("ps").ValueKind == JsonValueKind.Object
                    ? (Dictionary<string, object>)FromJson(sc.GetProperty("ps")) : null;
                var psrRaw = sc.GetProperty("psr").ValueKind == JsonValueKind.Object
                    ? (Dictionary<string, object>)FromJson(sc.GetProperty("psr")) : null;
                var def = PSys.CompileSystem(psRaw, psrRaw, null);
                var sys = new PSys(def, (uint)sc.GetProperty("seed").GetDouble(), sc.GetProperty("emission").GetDouble());
                foreach (var ov in sc.GetProperty("overrides").EnumerateArray())
                    sys.OverrideField(ov[0].GetString(), FromJson(ov[1]));
                var frames = sc.GetProperty("frames").EnumerateArray().Select(ParsePsFrame).ToList();
                var dts = sc.GetProperty("dts").EnumerateArray().Select(x => x.GetDouble()).ToList();
                var trigger = sc.GetProperty("trigger");
                bool hasTrigger = trigger.ValueKind == JsonValueKind.Object;
                int trigStep = hasTrigger ? trigger.GetProperty("step").GetInt32() : -1;

                sys.Play(frames[0]);
                var snaps = new List<object> { SnapshotPsys(sys) };
                for (int i = 1; i < frames.Count; i++)
                {
                    if (hasTrigger && trigStep == i - 1)
                        sys.Trigger(trigger.GetProperty("x").GetDouble(), trigger.GetProperty("y").GetDouble(),
                            trigger.GetProperty("z").GetDouble(), null);
                    sys.Update(dts[i - 1], frames[i]);
                    snaps.Add(SnapshotPsys(sys));
                }
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = sc.GetProperty("name").GetString(), ["snaps"] = snaps,
                });
            }
            CheckStr("vfxpsys " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx psys: " + n + " 项");
    }
}
