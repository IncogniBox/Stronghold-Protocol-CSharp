// Stronghold.Sim / Render/VfxLibrary.cs
//
// 逐行移植自 public/js/render/vfx/library.js 的可搬部分：官方特效的文件表（DESIGN §35.1）——是否有特效、
// 每键 URL / has、共享表（index.json / textures.json）的取值、Unity 内置网格的生成、载入网格的顶点色归一化。
// 0.4 不再有多来源叠加（sources）与共享表深合并：文件表就是单一 list。抓取 / 解码 / 并行加载（FxLibrary 类）
// 属于 IO，留在 JS；这里只搬纯数据逻辑，数据按 JS 记录的形式用字典表示（普通对象 = Dictionary，数组 = List）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class VfxLibrary
    {
        /// <summary>JS 的 isObj：非 null、非数组的对象。</summary>
        public static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>True when a file-table group names effect prefabs（fx/prefabs 组里至少一个键）。</summary>
        public static bool HasPrefabs(Dictionary<string, object> groups)
        {
            if (groups == null) return false;
            if (!groups.TryGetValue("fx/prefabs", out var g) || !(g is Dictionary<string, object> prefabs)) return false;
            return prefabs.Count > 0;
        }

        /// <summary>init 的 groups：文件表里点名了 prefab 才保留（否则 null）；插件来源未搬，只看文件表。</summary>
        public static Dictionary<string, object> GroupsOf(object groups)
            => groups is Dictionary<string, object> g && HasPrefabs(g) ? g : null;

        /// <summary>index.json 的取值：请求体原样（缺失 / 404 → null）。</summary>
        public static Dictionary<string, object> IndexBody(object body) => body as Dictionary<string, object>;

        /// <summary>textures.json 的 textures 表（缺失 / 无该键 → 空表）。</summary>
        public static Dictionary<string, object> TexInfoBody(object body)
            => body is Dictionary<string, object> j && j.TryGetValue("textures", out var t) && IsObj(t)
                ? (Dictionary<string, object>)t
                : new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>文件表里某个条目的 URL（不是带 path 字符串的对象时为 null）。</summary>
        public static string Url(Dictionary<string, object> groups, string group, string key)
        {
            if (groups == null || !groups.TryGetValue(group, out var g) || !(g is Dictionary<string, object> entries)) return null;
            if (!entries.TryGetValue(key, out var e) || !(e is Dictionary<string, object> entry)) return null;
            return entry.TryGetValue("path", out var p) && p is string s ? s : null;
        }

        /// <summary>该键是否有 prefab（键转小写；插件部分未搬）。</summary>
        public static bool Has(Dictionary<string, object> groups, string key)
            => Url(groups, "fx/prefabs", (key ?? "").ToLowerInvariant()) != null;

        /// <summary>Unity 的内置网格（Quad / Plane / Cube / Sphere）作为 fx-mesh 记录。</summary>
        public static VfxMesh BuiltinMesh(string name)
        {
            if (name == "Quad")
            {
                return new VfxMesh
                {
                    positions = new[] { -0.5, -0.5, 0, 0.5, -0.5, 0, -0.5, 0.5, 0, 0.5, 0.5, 0 },
                    normals = new[] { 0d, 0, -1, 0, 0, -1, 0, 0, -1, 0, 0, -1 },
                    uv0 = new[] { 0d, 0, 1, 0, 0, 1, 1, 1 },
                    submeshes = new List<int[]> { new[] { 0, 3, 1, 3, 0, 2 } },
                };
            }
            if (name == "Plane")
            {
                // 10 × 10 单位（XZ 平面），朝 +Y，11 × 11 个顶点
                var P = new List<double>(); var N = new List<double>(); var U = new List<double>(); var I = new List<int>();
                for (int j = 0; j <= 10; j++)
                    for (int i = 0; i <= 10; i++)
                    {
                        P.Add(5 - i); P.Add(0); P.Add(5 - j);
                        N.Add(0); N.Add(1); N.Add(0);
                        U.Add(i / 10.0); U.Add(j / 10.0);
                    }
                for (int j = 0; j < 10; j++)
                    for (int i = 0; i < 10; i++)
                    {
                        int a = j * 11 + i;
                        I.Add(a); I.Add(a + 11); I.Add(a + 1);
                        I.Add(a + 1); I.Add(a + 11); I.Add(a + 12);
                    }
                return new VfxMesh { positions = P.ToArray(), normals = N.ToArray(), uv0 = U.ToArray(), submeshes = new List<int[]> { I.ToArray() } };
            }
            if (name == "Cube")
            {
                var P = new List<double>(); var N = new List<double>(); var U = new List<double>(); var I = new List<int>();
                var faces = new[] { new[] { 0, 0, 1 }, new[] { 0, 0, -1 }, new[] { 1, 0, 0 }, new[] { -1, 0, 0 }, new[] { 0, 1, 0 }, new[] { 0, -1, 0 } };
                foreach (var n in faces)
                {
                    var u = Math.Abs(n[1]) == 1 ? new[] { 1, 0, 0 } : new[] { 0, 1, 0 };
                    var v = new[] { n[1] * u[2] - n[2] * u[1], n[2] * u[0] - n[0] * u[2], n[0] * u[1] - n[1] * u[0] };
                    int b = P.Count / 3;
                    foreach (var ac in new[] { new[] { -1, -1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { 1, 1 } })
                    {
                        int a = ac[0], c = ac[1];
                        P.Add((n[0] + u[0] * a + v[0] * c) / 2.0);
                        P.Add((n[1] + u[1] * a + v[1] * c) / 2.0);
                        P.Add((n[2] + u[2] * a + v[2] * c) / 2.0);
                        N.Add(n[0]); N.Add(n[1]); N.Add(n[2]);
                        U.Add((a + 1) / 2.0); U.Add((c + 1) / 2.0);
                    }
                    I.Add(b); I.Add(b + 2); I.Add(b + 1);
                    I.Add(b + 1); I.Add(b + 2); I.Add(b + 3);
                }
                return new VfxMesh { positions = P.ToArray(), normals = N.ToArray(), uv0 = U.ToArray(), submeshes = new List<int[]> { I.ToArray() } };
            }
            if (name == "Sphere")
            {
                var P = new List<double>(); var N = new List<double>(); var U = new List<double>(); var I = new List<int>();
                const int R = 12, S = 24;
                for (int j = 0; j <= R; j++)
                    for (int i = 0; i <= S; i++)
                    {
                        double th = ((double)j / R) * Math.PI, ph = ((double)i / S) * Math.PI * 2;
                        // V8 的 Math.sin / Math.cos 是 fdlibm；.NET 的 Math.* 末位不同
                        double x = DetMath.Sin(th) * DetMath.Cos(ph), y = DetMath.Cos(th), z = DetMath.Sin(th) * DetMath.Sin(ph);
                        P.Add(x / 2); P.Add(y / 2); P.Add(z / 2);
                        N.Add(x); N.Add(y); N.Add(z);
                        U.Add((double)i / S); U.Add(1 - (double)j / R);
                    }
                for (int j = 0; j < R; j++)
                    for (int i = 0; i < S; i++)
                    {
                        int a = j * (S + 1) + i;
                        I.Add(a); I.Add(a + 1); I.Add(a + S + 1);
                        I.Add(a + 1); I.Add(a + S + 2); I.Add(a + S + 1);
                    }
                return new VfxMesh { positions = P.ToArray(), normals = N.ToArray(), uv0 = U.ToArray(), submeshes = new List<int[]> { I.ToArray() } };
            }
            return null;
        }

        /// <summary>
        /// 载入的网格就绪化：顶点色写成 0…1 的浮点（抽出的文件写成 0…255 的字节，两者都接受）。
        /// 原地改写（与 JS 一样返回同一个对象）。
        /// </summary>
        public static VfxMesh NormalizeMesh(VfxMesh m)
        {
            if (m == null || m.positions == null) return null;
            var c = m.colors;
            if (c != null && c.Length > 0)
            {
                double max = 0;
                for (int i = 0; i < c.Length; i++) if (c[i] > max) max = c[i];
                if (max > 1.0001)
                {
                    var scaled = new double[c.Length];
                    for (int i = 0; i < c.Length; i++) scaled[i] = c[i] / 255;
                    m.colors = scaled;
                }
            }
            return m;
        }
    }
}
