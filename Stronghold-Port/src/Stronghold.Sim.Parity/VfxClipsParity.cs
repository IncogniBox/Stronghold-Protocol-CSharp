// Stronghold.Sim.Parity / VfxClipsParity.cs
//
// public/js/render/vfx/clips.js 的对拍：曲线归组 / 剪辑时间 / 逐 target 求值输出 / 四元数 → 欧拉角。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class RecordSink : IClipSink
    {
        public readonly List<object> calls = new List<object>();

        static List<object> Arr(double[] a) => a == null ? null : new List<object>(Array.ConvertAll(a, x => (object)x));

        public void Transform(object node, double[] pos, double[] rot, double[] scale, double[] euler)
            => calls.Add(new List<object> { "transform", node, Arr(pos), Arr(rot), Arr(scale), Arr(euler) });

        public void Active(object node, bool on) => calls.Add(new List<object> { "active", node, on });

        public void Material(object node, string type, string prop, int comp, double v)
            => calls.Add(new List<object> { "material", node, type, prop, (double)comp, v });

        public void Renderer(object node, string type, string path, double v)
            => calls.Add(new List<object> { "renderer", node, type, path, v });

        public void System(object node, string path, double v)
            => calls.Add(new List<object> { "system", node, path, v });
    }

    static Dictionary<string, object> ClipOut(Dictionary<string, object> clip, List<double> times)
    {
        var c = VfxClips.CompileClip(clip);
        var meta = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = c.name, ["length"] = c.length, ["loop"] = c.loop, ["pingPong"] = c.pingPong,
            ["legacy"] = c.legacy, ["nodes"] = (double)c.nodes.Count, ["active"] = (double)c.active.Count,
            ["material"] = (double)c.material.Count, ["renderer"] = (double)c.renderer.Count,
            ["system"] = (double)c.system.Count,
        };
        var frames = new List<object>();
        foreach (var t in times)
        {
            var sink = new RecordSink();
            VfxClips.SampleClip(c, t, sink);
            frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = t, ["ct"] = VfxClips.ClipTime(c, t), ["calls"] = sink.calls,
            });
        }
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["meta"] = meta, ["frames"] = frames };
    }

    static void CompareVfxClips(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxclips.run") { Fail("vfxclips: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var times = new List<double>();
            foreach (var t in spec.GetProperty("times").EnumerateArray()) times.Add(t.GetDouble());

            var clips = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("clips").EnumerateObject())
                clips[p.Name] = ClipOut((Dictionary<string, object>)FromJson(p.Value), times);

            var eulers = new List<object>();
            foreach (var q in spec.GetProperty("quats").EnumerateArray())
            {
                var qa = new double[4];
                int i = 0;
                foreach (var x in q.EnumerateArray()) qa[i++] = x.GetDouble();
                eulers.Add(new List<object>(Array.ConvertAll(VfxClips.QuatToEuler(qa, new double[3]), x => (object)x)));
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["clips"] = clips, ["eulers"] = eulers };
            CheckStr("vfxclips " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx clips: " + n + " 项");
    }
}
