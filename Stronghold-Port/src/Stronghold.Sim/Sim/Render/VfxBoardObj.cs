// Stronghold.Sim / Sim/Render/VfxBoardObj.cs
//
// 逐行移植自 public/js/render/board3d/obj.js：极简 Wavefront OBJ 读取（v / vt / vn / f / g / o / usemtl，
// 负索引、多边形扇形展开、按 (v,vt,vn) 角点去重、顶点色与包围盒）以及 mapMesh 统一变换。纯解析，无 IO。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class ObjGroup
    {
        public string name;
        public int start, count;
    }

    /// <summary>parseObj 的结果（没有几何时返回 null）。</summary>
    public sealed class ObjMesh
    {
        public float[] position;
        public float[] normal;   // 任一角点缺法线 → null
        public float[] uv;       // 没有任何 vt → null
        public float[] color;    // 没有顶点色 → null
        public int[] index;
        public bool index32;
        public List<ObjGroup> groups = new List<ObjGroup>();
        public double[] min = new double[3], max = new double[3];
    }

    public static class VfxBoardObj
    {
        /// <summary>JS 的 `+s`（Number(s)）；缺失 → NaN。</summary>
        static double JsNum(string s)
        {
            if (s == null) return double.NaN;
            string t = s.Trim();
            if (t.Length == 0) return 0;
            if (t == "Infinity" || t == "+Infinity") return double.PositiveInfinity;
            if (t == "-Infinity") return double.NegativeInfinity;
            bool neg = false;
            string body = t;
            if (body.Length > 0 && (body[0] == '+' || body[0] == '-')) { neg = body[0] == '-'; body = body.Substring(1); }
            if (body.Length > 2 && body[0] == '0' && (body[1] == 'x' || body[1] == 'X'))
            {
                if (ulong.TryParse(body.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hx))
                    return neg ? -(double)hx : hx;
                return double.NaN;
            }
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
            return double.NaN;
        }

        /// <summary>`+s || 0`。</summary>
        static double JsNumOr0(string s)
        {
            double d = JsNum(s);
            return d == 0 || double.IsNaN(d) ? 0 : d;
        }

        /// <summary>parseInt(s, 10)：前缀解析，失败 NaN。</summary>
        static double JsParseInt(string s)
        {
            if (s == null) return double.NaN;
            string t = s.TrimStart();
            int i = 0;
            bool neg = false;
            if (i < t.Length && (t[i] == '+' || t[i] == '-')) { neg = t[i] == '-'; i++; }
            int start = i;
            long v = 0;
            while (i < t.Length && t[i] >= '0' && t[i] <= '9')
            {
                v = v * 10 + (t[i] - '0');
                if (v > long.MaxValue / 10) break;
                i++;
            }
            if (i == start) return double.NaN;
            return neg ? -(double)v : v;
        }

        static readonly Regex LineSplit = new Regex("\r?\n", RegexOptions.Compiled);
        static readonly Regex SpaceSplit = new Regex("\\s+", RegexOptions.Compiled);

        /// <summary>解析 OBJ 文本；没有三角面返回 null。</summary>
        public static ObjMesh ParseObj(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var v = new List<double>();
            var vt = new List<double>();
            var vn = new List<double>();
            var vc = new List<double?>();   // JS 的数组空洞 → null（?? 1）
            var outPos = new List<double>();
            var outNrm = new List<double>();
            var outUv = new List<double>();
            var outCol = new List<double>();
            var idx = new List<int>();
            var groups = new List<ObjGroup>();
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            var group = new ObjGroup { name = "default", start = 0, count = 0 };
            bool hasColor = false;

            int Ref(string s, int len)
            {
                if (s == null || s.Length == 0) return -1;
                double nn = JsParseInt(s);
                if (double.IsNaN(nn) || double.IsInfinity(nn) || nn == 0) return -1;
                return nn > 0 ? (int)nn - 1 : len + (int)nn;
            }

            int Corner(string tok)
            {
                var bits = tok.Split('/');
                string a = bits.Length > 0 ? bits[0] : null;
                string b = bits.Length > 1 ? bits[1] : null;
                string c = bits.Length > 2 ? bits[2] : null;
                int iv = Ref(a, v.Count / 3), it = Ref(b, vt.Count / 2), inn = Ref(c, vn.Count / 3);
                if (iv < 0 || iv * 3 + 2 >= v.Count) return -1;
                string key = iv + "/" + it + "/" + inn;
                if (map.TryGetValue(key, out var id0)) return id0;
                int id = outPos.Count / 3;
                outPos.Add(v[iv * 3]); outPos.Add(v[iv * 3 + 1]); outPos.Add(v[iv * 3 + 2]);
                outCol.Add(vc.Count > iv * 3 && vc[iv * 3].HasValue ? vc[iv * 3].Value : 1);
                outCol.Add(vc.Count > iv * 3 + 1 && vc[iv * 3 + 1].HasValue ? vc[iv * 3 + 1].Value : 1);
                outCol.Add(vc.Count > iv * 3 + 2 && vc[iv * 3 + 2].HasValue ? vc[iv * 3 + 2].Value : 1);
                if (it >= 0 && it * 2 + 1 < vt.Count) { outUv.Add(vt[it * 2]); outUv.Add(vt[it * 2 + 1]); }
                else { outUv.Add(0); outUv.Add(0); }
                if (inn >= 0 && inn * 3 + 2 < vn.Count) { outNrm.Add(vn[inn * 3]); outNrm.Add(vn[inn * 3 + 1]); outNrm.Add(vn[inn * 3 + 2]); }
                else { outNrm.Add(double.NaN); outNrm.Add(double.NaN); outNrm.Add(double.NaN); }
                map[key] = id;
                return id;
            }

            foreach (var raw in LineSplit.Split(text))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = SpaceSplit.Split(line);
                switch (parts[0])
                {
                    case "v":
                    {
                        double x = JsNum(parts.Length > 1 ? parts[1] : null);
                        double y = JsNum(parts.Length > 2 ? parts[2] : null);
                        double z = JsNum(parts.Length > 3 ? parts[3] : null);
                        v.Add(IsFinite(x) ? x : 0); v.Add(IsFinite(y) ? y : 0); v.Add(IsFinite(z) ? z : 0);
                        if (parts.Length >= 7)
                        {
                            hasColor = true;
                            while (vc.Count < v.Count) vc.Add(null);
                            vc[v.Count - 3] = JsNum(parts[4]);
                            vc[v.Count - 2] = JsNum(parts[5]);
                            vc[v.Count - 1] = JsNum(parts[6]);
                        }
                        break;
                    }
                    case "vt":
                        vt.Add(JsNumOr0(parts.Length > 1 ? parts[1] : null));
                        vt.Add(JsNumOr0(parts.Length > 2 ? parts[2] : null));
                        break;
                    case "vn":
                        vn.Add(JsNumOr0(parts.Length > 1 ? parts[1] : null));
                        vn.Add(JsNumOr0(parts.Length > 2 ? parts[2] : null));
                        vn.Add(JsNumOr0(parts.Length > 3 ? parts[3] : null));
                        break;
                    case "g":
                    case "o":
                    case "usemtl":
                    {
                        if (group.count > 0) groups.Add(group);
                        string name = parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : "";
                        group = new ObjGroup { name = name.Length > 0 ? name : "default", start = idx.Count, count = 0 };
                        break;
                    }
                    case "f":
                    {
                        var ids = new List<int>();
                        for (int i = 1; i < parts.Length; i++) ids.Add(Corner(parts[i]));
                        bool bad = false;
                        foreach (var i in ids) if (i < 0) { bad = true; break; }
                        if (bad || ids.Count < 3) break;
                        for (int k = 1; k + 1 < ids.Count; k++)
                        {
                            idx.Add(ids[0]); idx.Add(ids[k]); idx.Add(ids[k + 1]);
                            group.count += 3;
                        }
                        break;
                    }
                }
            }
            if (group.count > 0) groups.Add(group);
            if (idx.Count == 0) return null;

            var position = outPos.Select(x => (float)x).ToArray();
            var min = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            var max = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            for (int i = 0; i < position.Length; i += 3)
                for (int a = 0; a < 3; a++)
                {
                    double val = position[i + a];
                    min[a] = Math.Min(min[a], val);
                    max[a] = Math.Max(max[a], val);
                }
            bool haveNormals = true;
            foreach (var x in outNrm) if (!IsFinite(x)) { haveNormals = false; break; }
            int[] index = idx.ToArray();
            return new ObjMesh
            {
                position = position,
                normal = haveNormals ? outNrm.Select(x => (float)x).ToArray() : null,
                uv = vt.Count > 0 ? outUv.Select(x => (float)x).ToArray() : null,
                color = hasColor ? outCol.Select(x => (float)x).ToArray() : null,
                index = index,
                index32 = position.Length / 3 > 65535,
                groups = groups,
                min = min, max = max,
            };
        }

        static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>统一变换：位置用 `fn`，法线用 `nfn`（可选；没有法线或没给 nfn 时保持原值）。</summary>
        public static ObjMesh MapMesh(ObjMesh mesh, Func<double, double, double, double[]> fn,
            Func<double, double, double, double[]> nfn = null)
        {
            var p = mesh.position;
            var pos = new float[p.Length];
            for (int i = 0; i < p.Length; i += 3)
            {
                var q = fn(p[i], p[i + 1], p[i + 2]);
                pos[i] = (float)q[0]; pos[i + 1] = (float)q[1]; pos[i + 2] = (float)q[2];
            }
            float[] normal = mesh.normal;
            if (normal != null && nfn != null)
            {
                var n = mesh.normal;
                normal = new float[n.Length];
                for (int i = 0; i < n.Length; i += 3)
                {
                    var q = nfn(n[i], n[i + 1], n[i + 2]);
                    normal[i] = (float)q[0]; normal[i + 1] = (float)q[1]; normal[i + 2] = (float)q[2];
                }
            }
            return new ObjMesh
            {
                position = pos, normal = normal, uv = mesh.uv, color = mesh.color,
                index = mesh.index, index32 = mesh.index32, groups = mesh.groups, min = mesh.min, max = mesh.max,
            };
        }
    }
}
