// Stronghold.Sim.Parity / VfxCurvesParity.cs
//
// public/js/render/vfx/curves.js 的对拍：AnimationCurve（Hermite / 阶梯 / weighted / 越界）、MinMaxCurve 四种模式、
// Gradient（blend / fixed）、MinMaxGradient 五种模式。输入取自 dump 的 spec。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<double[]> CurveKeys(object v)
    {
        var outp = new List<double[]>();
        if (!(v is List<object> list)) return outp;
        foreach (var row in list)
        {
            if (!(row is List<object> ro)) { outp.Add(new double[0]); continue; }
            var r = new double[ro.Count];
            for (int i = 0; i < ro.Count; i++) r[i] = ro[i] is double d ? d : double.NaN;
            outp.Add(r);
        }
        return outp;
    }

    static List<object> DList(double[] a) => a.Select(x => (object)x).ToList();

    static void CompareVfxCurves(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxcurves.run") { Fail("vfxcurves: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var ts = spec.GetProperty("ts").EnumerateArray().Select(x => x.GetDouble()).ToList();
            var rs = spec.GetProperty("rs").EnumerateArray().Select(x => x.GetDouble()).ToList();

            // ---- 曲线 ----
            var outCurves = new List<object>();
            foreach (var cc in spec.GetProperty("curves").EnumerateArray())
            {
                var keys = CurveKeys(FromJson(cc.GetProperty("keys")));
                var evals = ts.Select(t => (object)VfxCurves.EvalCurve(keys, t)).ToList();
                var bake = DList(VfxCurves.BakeCurve(keys, 16).Select(x => (double)x).ToArray());
                var lut = ts.Select(t => (object)VfxCurves.Lut(VfxCurves.BakeCurve(keys), t)).ToList();
                outCurves.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cc.GetProperty("name").GetString(), ["evals"] = evals, ["bake"] = bake, ["lut"] = lut,
                });
            }

            // ---- MinMaxCurve ----
            var outMm = new List<object>();
            foreach (var mce in spec.GetProperty("minmax").EnumerateArray())
            {
                object v = FromJson(mce.GetProperty("v"));
                double fallback = mce.TryGetProperty("fallback", out var fb) ? fb.GetDouble() : 0;
                var m = new VfxCurves.MinMax(v, fallback);
                var at = new List<object>();
                foreach (var t in ts)
                    foreach (var r in rs)
                        at.Add(new List<object> { t, r, m.At(t, r) });
                outMm.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = mce.GetProperty("name").GetString(), ["mode"] = (double)m.mode, ["peak"] = m.peak,
                    ["constant"] = m.constant, ["at"] = at,
                });
            }

            // ---- Gradient ----
            var outGrad = new List<object>();
            foreach (var ge in spec.GetProperty("gradients").EnumerateArray())
            {
                var g = VfxCurves.Gradient.Parse((Dictionary<string, object>)FromJson(ge.GetProperty("g")));
                var lut = new VfxCurves.GradientLut(g);
                var evals = ts.Select(t => (object)DList(VfxCurves.EvalGradient(g, t, new double[4]))).ToList();
                var lutOut = ts.Select(t => (object)DList(lut.At(t, new double[4]))).ToList();
                outGrad.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = ge.GetProperty("name").GetString(), ["evals"] = evals, ["lut"] = lutOut,
                });
            }

            // ---- MinMaxGradient ----
            var outMmColor = new List<object>();
            foreach (var mce in spec.GetProperty("mmcolor").EnumerateArray())
            {
                var m = new VfxCurves.MinMaxColor(FromJson(mce.GetProperty("v")));
                var at = new List<object>();
                foreach (var t in ts)
                    foreach (var r in rs)
                        at.Add(new List<object> { t, r, DList(m.At(t, r, new double[4])) });
                outMmColor.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = mce.GetProperty("name").GetString(), ["mode"] = (double)m.mode,
                    ["constant"] = m.constant, ["at"] = at,
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["curves"] = outCurves, ["minmax"] = outMm, ["gradients"] = outGrad, ["mmcolor"] = outMmColor,
            };
            CheckStr("vfxcurves " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx curves: " + n + " 项");
    }
}
