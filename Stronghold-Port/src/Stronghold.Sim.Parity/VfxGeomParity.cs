// Stronghold.Sim.Parity / VfxGeomParity.cs
//
// public/js/render/vfx/geom.js 的对拍：粒子四边形 / 网格实例、mesh 实例、ribbon / trail、蒙皮网格、LineRenderer 的
// 缓冲内容与返回值，以及 StreamLayout / skinStride。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double[] GdArr(JsonElement e)
        => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(x => x.GetDouble()).ToArray() : null;

    static float[] GdMat(JsonElement e)
        => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray() : null;

    static CamBasis ParseCam(JsonElement c)
        => VfxGeom.CameraBasis(c.GetProperty("tilt").GetDouble(),
            c.GetProperty("pos").EnumerateArray().Select(x => x.GetDouble()).ToArray(),
            c.GetProperty("viewportH").GetDouble(), c.GetProperty("fovY").GetDouble());

    static PsRenderer ParseRenderer(JsonElement r)
    {
        var o = new PsRenderer
        {
            mode = r.TryGetProperty("mode", out var m) ? m.GetString() : null,
            align = r.TryGetProperty("align", out var a) ? a.GetString() : null,
            sortMode = r.GetProperty("sortMode").GetInt32(),
            pivot = r.TryGetProperty("pivot", out var p) ? GdArr(p) : null,
            flip = r.TryGetProperty("flip", out var f) ? GdArr(f) : null,
            tint = r.TryGetProperty("tint", out var t) ? GdArr(t) : null,
            lengthScale = r.TryGetProperty("lengthScale", out var ls) ? ls.GetDouble() : 1,
            velocityScale = r.TryGetProperty("velocityScale", out var vs) ? vs.GetDouble() : 0,
            maxSize = r.TryGetProperty("maxSize", out var mx) ? mx.GetDouble() : 0,
            minSize = r.TryGetProperty("minSize", out var mn) ? mn.GetDouble() : 0,
            hasMeshData = r.TryGetProperty("meshData", out var md) && md.ValueKind == JsonValueKind.Object,
        };
        if (r.TryGetProperty("streams", out var streams) && streams.ValueKind == JsonValueKind.Array)
            o.streams = streams.EnumerateArray().Select(s => new PsStream
            {
                name = s.GetProperty("name").GetString(), n = s.GetProperty("n").GetInt32(),
            }).ToList();
        return o;
    }

    static PsMeshData ParseMeshData(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return new PsMeshData();
        var o = new PsMeshData();
        if (e.TryGetProperty("positions", out var p)) o.positions = GdArr(p);
        if (e.TryGetProperty("normals", out var n)) o.normals = GdArr(n);
        if (e.TryGetProperty("uv0", out var uv)) o.uv0 = GdArr(uv);
        if (e.TryGetProperty("colors", out var c)) o.colors = GdArr(c);
        if (e.TryGetProperty("boneWeights", out var bw)) o.boneWeights = GdArr(bw);
        if (e.TryGetProperty("boneIndices", out var bi)) o.boneIndices = GdArr(bi);
        if (e.TryGetProperty("bindPoses", out var bp) && bp.ValueKind == JsonValueKind.Array)
            o.bindPoses = bp.EnumerateArray().Select(GdArr).Where(x => x != null).ToList();
        if (e.TryGetProperty("submeshes", out var sm) && sm.ValueKind == JsonValueKind.Array)
        {
            o.submeshes = new List<int[]>();
            foreach (var sub in sm.EnumerateArray())
                o.submeshes.Add(sub.EnumerateArray().Select(x => x.GetInt32()).ToArray());
        }
        return o;
    }

    static List<object> GdFloats(float[] a, int n)
        => new List<object>(Enumerable.Range(0, n).Select(i => (object)(double)a[i]));

    static Dictionary<string, object> FdSnapshot(FrameData fd, object ret)
    {
        var index = new List<object>();
        for (int i = 0; i < fd.ni; i++) index.Add((double)fd.index[i]);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ret"] = ret,
            ["nq"] = (double)fd.nq, ["nm"] = (double)fd.nm, ["ns"] = (double)fd.ns, ["ni"] = (double)fd.ni,
            ["quad"] = GdFloats(fd.quad, fd.nq * FrameData.QUAD_STRIDE),
            ["mesh"] = GdFloats(fd.mesh, fd.nm * FrameData.MESH_STRIDE),
            ["strip"] = GdFloats(fd.strip, fd.ns * FrameData.STRIP_STRIDE),
            ["index"] = index,
        };
    }

    static void CompareVfxGeom(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxgeom.run") { Fail("vfxgeom: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");

            var sysBy = new Dictionary<string, PSys>(StringComparer.Ordinal);
            foreach (var s in spec.GetProperty("systems").EnumerateArray())
            {
                var psRaw = (Dictionary<string, object>)FromJson(s.GetProperty("ps"));
                var psrRaw = s.GetProperty("psr").ValueKind == JsonValueKind.Object
                    ? (Dictionary<string, object>)FromJson(s.GetProperty("psr")) : null;
                var def = PSys.CompileSystem(psRaw, psrRaw, null);
                var sys = new PSys(def, (uint)s.GetProperty("seed").GetDouble(), s.GetProperty("emission").GetDouble());
                foreach (var ov in s.GetProperty("overrides").EnumerateArray())
                    sys.OverrideField(ov[0].GetString(), FromJson(ov[1]));
                var frames = s.GetProperty("frames").EnumerateArray().Select(ParsePsFrame).ToList();
                var dts = s.GetProperty("dts").EnumerateArray().Select(x => x.GetDouble()).ToList();
                sys.Play(frames[0]);
                for (int i = 1; i < frames.Count; i++) sys.Update(dts[i - 1], frames[i]);
                sysBy[s.GetProperty("name").GetString()] = sys;
            }

            var cam = ParseCam(spec.GetProperty("cam"));
            var channels = new List<object>();
            foreach (var ch in spec.GetProperty("channels").EnumerateArray())
            {
                string cname = ch.GetProperty("name").GetString();
                string kind = ch.GetProperty("kind").GetString();
                var cs = ch.GetProperty("spec");
                var fd = new FrameData();
                object ret;
                switch (kind)
                {
                    case "particles":
                    {
                        var r = ParseRenderer(cs.GetProperty("r"));
                        var ps = sysBy[cs.GetProperty("sys").GetString()];
                        var res = VfxGeom.BuildParticles(ps, r, cam, fd, cs.GetProperty("frameNo").GetInt32());
                        ret = res == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["kind"] = res.kind, ["first"] = (double)res.first, ["count"] = (double)res.count,
                        };
                        break;
                    }
                    case "meshInstance":
                    {
                        var m = GdMat(cs.GetProperty("m"));
                        double[] tint = cs.TryGetProperty("tint", out var t) && t.ValueKind == JsonValueKind.Array ? GdArr(t) : null;
                        ret = (double)VfxGeom.BuildMeshInstance(m, fd, tint);
                        break;
                    }
                    case "trails":
                    {
                        var ps = sysBy[cs.GetProperty("sys").GetString()];
                        double[] tint = cs.TryGetProperty("tint", out var t) && t.ValueKind == JsonValueKind.Array ? GdArr(t) : null;
                        var res = VfxGeom.BuildParticleTrails(ps, cam, fd, tint);
                        ret = res == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["first"] = (double)res.first, ["count"] = (double)res.count,
                        };
                        break;
                    }
                    case "skinned":
                    {
                        var md = ParseMeshData(cs.GetProperty("meshData"));
                        var bones = new List<float[]>();
                        foreach (var b in cs.GetProperty("bones").EnumerateArray())
                            bones.Add(b.ValueKind == JsonValueKind.Array ? GdMat(b) : null);
                        double[] tint = cs.TryGetProperty("tint", out var t) && t.ValueKind == JsonValueKind.Array ? GdArr(t) : null;
                        var res = VfxGeom.BuildSkinned(md, bones, cs.GetProperty("submesh").GetInt32(), fd, tint);
                        ret = res == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["first"] = (double)res.first, ["count"] = (double)res.count,
                        };
                        break;
                    }
                    case "lines":
                    {
                        var pts = cs.GetProperty("points").EnumerateArray()
                            .Select(p => p.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToList();
                        bool world = cs.GetProperty("world").GetBoolean();
                        bool loop = cs.GetProperty("loop").GetBoolean();
                        var m = GdMat(cs.GetProperty("m"));
                        int total = pts.Count + (loop && pts.Count > 2 ? 1 : 0);
                        var outp = new float[total * 3];
                        int got = VfxGeom.LinePoints(pts, world, m, loop, outp);
                        var list = new List<object>();
                        foreach (var x in outp) list.Add((double)x);
                        ret = new Dictionary<string, object>(StringComparer.Ordinal) { ["n"] = (double)got, ["pts"] = list };
                        break;
                    }
                    default:
                        Fail("vfxgeom: 未知 kind " + kind);
                        ret = null;
                        break;
                }
                channels.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = cname, ["out"] = FdSnapshot(fd, ret) });
            }

            var strides = new List<object>();
            foreach (var s in spec.GetProperty("strides").EnumerateArray()) strides.Add((double)VfxGeom.SkinStride(ParseMeshData(s)));

            var layouts = new List<object>();
            foreach (var l in spec.GetProperty("layouts").EnumerateArray())
            {
                var dict = l.ValueKind == JsonValueKind.Object ? (Dictionary<string, object>)FromJson(l) : null;
                var lay = VfxGeom.StreamLayout(dict);
                if (lay == null) { layouts.Add(null); continue; }
                layouts.Add(lay.Select(s => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = s.name, ["n"] = (double)s.n,
                }).ToList());
            }

            var outpAll = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["channels"] = channels, ["strides"] = strides, ["layouts"] = layouts,
            };
            CheckStr("vfxgeom " + name, Canon(outpAll), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx geom: " + n + " 项");
    }
}
