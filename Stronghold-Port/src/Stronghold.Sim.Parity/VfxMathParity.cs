// Stronghold.Sim.Parity / VfxMathParity.cs
//
// public/js/render/vfx/math.js 的对拍：坐标系换算 / 四元数 / 列主序 4×4 矩阵 / 向量。
// 输入取自 dump 的 spec，C# 用同一份输入复算。矩阵按 Float32Array 语义（写入舍入到 32 位）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double[] DArr(JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToArray();

    static List<object> LArr(double[] a) => a.Select(x => (object)x).ToList();

    static float[] FArr(JsonElement e) => e.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();

    static void CompareVfxMath(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxmath.run") { Fail("vfxmath: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");

            // ---- 输入 ----
            var convs = spec.GetProperty("convs").EnumerateArray()
                .Select(e => DArr(e)).ToList();
            var qs = spec.GetProperty("quat");
            var q1 = DArr(qs.GetProperty("a"));
            var q2 = DArr(qs.GetProperty("b"));
            var q3 = DArr(qs.GetProperty("axis"));
            var v1 = DArr(qs.GetProperty("v1"));
            var v2 = DArr(qs.GetProperty("v2"));
            var p1 = DArr(qs.GetProperty("p1"));
            var s1 = DArr(qs.GetProperty("s1"));
            var m0 = FArr(spec.GetProperty("mats").GetProperty("m"));

            // ---- 复算 ----
            var outConvs = new List<object>();
            foreach (var cv in convs)
                outConvs.Add(new List<object>
                {
                    LArr(VfxMath.UnityToBoard(cv[0], cv[1], cv[2])),
                    LArr(VfxMath.BoardToUnity(cv[0], cv[1], cv[2])),
                });

            var eulers = new List<object>();
            foreach (var e in new[] { new[] { 0.0, 0, 0 }, new[] { 90.0, 0, 0 }, new[] { 0.0, 90, 0 },
                         new[] { 0.0, 0, 90 }, new[] { 45.0, -30, 60 }, new[] { 17.5, -62.25, 133.75 },
                         new[] { -120.0, 75, -15 } })
                eulers.Add(LArr(VfxMath.QuatEuler(e[0], e[1], e[2])));

            var rotates = new List<object>
            {
                LArr(VfxMath.QuatRotate(q2, v1)),
                LArr(VfxMath.QuatRotate(q3, v2)),
                LArr(VfxMath.QuatRotate(VfxMath.QuatNormalize(new[] { 1.0, 2, 3, 4 }), new[] { 5.0, -6, 7 })),
            };

            var mats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["identity"] = LArr(ToD(VfxMath.Mat4())),
                ["trs"] = LArr(ToD(VfxMath.Mat4Trs(p1, q2, s1))),
                ["mul"] = LArr(ToD(VfxMath.Mat4Mul(
                    VfxMath.Mat4Trs(p1, q1, s1),
                    VfxMath.Mat4Trs(v1, q3, new double[] { 1, 2, 3 })))),
                ["mulAlias"] = LArr(ToD(AliasMul(q2))),
                ["inv"] = LArr(ToD(VfxMath.Mat4InvertAffine(VfxMath.Mat4Trs(p1, q2, s1)))),
                ["invSingular"] = LArr(ToD(VfxMath.Mat4InvertAffine(VfxMath.Mat4Trs(p1, q2, new double[] { 0, 1, 1 })))),
                ["scale"] = LArr(VfxMath.Mat4Scale(VfxMath.Mat4Trs(p1, q2, s1))),
                ["scaleMirror"] = LArr(VfxMath.Mat4Scale(VfxMath.Mat4Trs(p1, q2, new double[] { -2, 1, 1 }))),
                ["rot"] = LArr(VfxMath.Mat4Rotation(VfxMath.Mat4Trs(p1, q2, s1))),
                ["point"] = LArr(VfxMath.Mat4Point(m0, 0.75, -1.25, 2.5, new double[3])),
                ["dir"] = LArr(VfxMath.Mat4Dir(m0, 0.75, -1.25, 2.5, new double[3])),
            };

            var outv = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["convs"] = outConvs,
                ["quat"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["mul"] = LArr(VfxMath.QuatMul(q1, q2)),
                    ["mulRev"] = LArr(VfxMath.QuatMul(q2, q1)),
                    ["norm"] = LArr(VfxMath.QuatNormalize(new double[] { 2, -3, 4, -5 })),
                    ["normZero"] = LArr(VfxMath.QuatNormalize(new double[] { 0, 0, 0, 0 })),
                    ["eulers"] = eulers,
                    ["axis"] = LArr(VfxMath.QuatAxis(0, -1, 0, -2.75)),
                    ["rotate"] = rotates,
                },
                ["mats"] = mats,
                ["vec"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["vlen"] = new List<object> { VfxMath.VLen(3, -4, 12), VfxMath.VLen(0.1, 0.2, 0.3) },
                    ["norm"] = new List<object>
                    {
                        LArr(VfxMath.Normalize3(new double[] { 3, -4, 12 })),
                        LArr(VfxMath.Normalize3(new double[] { 0, 0, 0 })),
                    },
                    ["cross"] = new List<object>
                    {
                        LArr(VfxMath.Cross3(1, 2, 3, -4, 5, 6, new double[3])),
                        LArr(VfxMath.Cross3(0.5, 0, -1, 2, 3, 0.25, new double[3])),
                    },
                },
            };
            CheckStr("vfxmath " + name, Canon(outv), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx math: " + n + " 项");
    }

    static double[] ToD(float[] a) => a.Select(x => (double)x).ToArray();

    /// <summary>mat4Mul 的别名用例（out === a），与 JS 同样的逐列读写顺序。</summary>
    static float[] AliasMul(double[] q2)
    {
        var a = VfxMath.Mat4Trs(new double[] { 1, 2, 3 }, new double[] { 0.1, -0.2, 0.3, 0.9273618495495703 }, new double[] { 1, 1, 1 });
        var b = VfxMath.Mat4Trs(new double[] { -2, 0.5, 4 }, q2, new double[] { 0.5, 1, 2 });
        return VfxMath.Mat4Mul(a, b, a);
    }
}
