// unity/Port/Assets/Port/Runtime/PortScenePack.cs
//
// 逐行移植自 board3d/load.js 的官方场景包部分（`parseSceneChunks` / `sceneGroupRects` / 材料记录）：
// assets/local/scene/<stageId> 下的 scene.json + scene.bin（一个场景的烘焙网格）、lm<i>.png（lightmap 页）、
// 以及 scene/tex 里的材质贴图。scene.js 的 `_buildScene` 用这些 chunk 换掉程序化棋盘（网格与材质在
// PortBoard3D.BuildScenePack / `Port/BoardScene`）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    /// <summary>scene.bin 里的一段（load.js `parseSceneChunks` 的一项；顶点已换成 Unity 的 (列, 高, 行)）。</summary>
    public sealed class PortSceneChunk
    {
        public string material;
        public int lightmap = -1;
        public string group = "";
        /// <summary>方块包围盒 [minX, minY, minZ, maxX, maxY, maxZ]（棋盘空间，scene.json 原样）。</summary>
        public float[] bounds;
        public Vector3[] position;
        public Vector2[] uv;
        public Vector2[] uv1;
        public Vector3[] normal;
        /// <summary>三角形索引（已按 Unity 的绕序翻转）。</summary>
        public int[] index;
    }

    /// <summary>
    /// 一张 stage 的官方场景（load.js `loadScenePack` 的 pouch 部分）。没有 scene.json / scene.bin 时 `Load` 返回 null。
    /// </summary>
    public sealed class PortScenePack
    {
        /// <summary>scene.json 的网格布局版本（load.js `SCENE_VERSION`）。</summary>
        public const int SCENE_VERSION = 1;
        /// <summary>每个顶点 36 字节：position f32×3、uv f32×2、lightmap uv f32×2、normal i8×4、colour u8×4。</summary>
        public const int VERTEX_BYTES = 36;
        /// <summary>共享贴图组（load.js `SCENE_TEX_GROUP`）。</summary>
        public const string TEX_DIR = "/assets/local/scene/tex";

        public string stage;
        public Dictionary<string, object> doc;
        /// <summary>scene.json `materials`（材质名 → 记录）。</summary>
        public Dictionary<string, object> materials;
        public readonly List<PortSceneChunk> chunks = new List<PortSceneChunk>();
        /// <summary>组名 → 地面矩形 [x0, y0, x1, y1]（棋盘空间；`sceneGroupRects`）。</summary>
        public readonly Dictionary<string, Vector4> groups = new Dictionary<string, Vector4>(StringComparer.Ordinal);
        public int lightmapPages;

        static readonly Dictionary<string, PortScenePack> Cache = new Dictionary<string, PortScenePack>(StringComparer.Ordinal);

        /// <summary>`local/scene/<stageId>`（load.js `sceneGroup`）。</summary>
        public static string DirOf(string stageId) => "/assets/local/scene/" + stageId;

        /// <summary>这张 stage 有没有解出来的官方场景（清单之外的文件存在性）。</summary>
        public static bool Exists(string stageId)
            => !string.IsNullOrEmpty(stageId)
               && PortAssets.Exists(DirOf(stageId) + "/scene.json")
               && PortAssets.Exists(DirOf(stageId) + "/scene.bin");

        /// <summary>装载（按 stageId 缓存；缺失 / 坏了返回 null，调用方回落到程序化棋盘）。</summary>
        public static PortScenePack Load(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return null;
            if (Cache.TryGetValue(stageId, out var hit)) return hit;
            var pack = Parse(stageId);
            Cache[stageId] = pack;
            return pack;
        }

        /// <summary>清缓存（换资源树 / 热重载；冒烟用不到）。</summary>
        public static void Reset() => Cache.Clear();

        static PortScenePack Parse(string stageId)
        {
            if (!Exists(stageId)) return null;
            Dictionary<string, object> doc;
            try { doc = Json.Parse(File.ReadAllText(PortAssets.FileOf(DirOf(stageId) + "/scene.json"))) as Dictionary<string, object>; }
            catch { return null; }
            if (doc == null || KitShared.Num(KitShared.Get(doc, "version"), -1) != SCENE_VERSION) return null;
            byte[] buf;
            try { buf = File.ReadAllBytes(PortAssets.FileOf(DirOf(stageId) + "/scene.bin")); }
            catch { return null; }
            if (buf == null || !(KitShared.Get(doc, "chunks") is List<object> raw) || raw.Count == 0) return null;
            var pack = new PortScenePack
            {
                stage = stageId,
                doc = doc,
                materials = KitShared.Get(doc, "materials") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal),
            };
            pack.lightmapPages = Math.Max(0, Math.Min(16, (int)KitShared.Num(KitShared.Get(doc, "lightmaps"))));
            foreach (var item in raw)
            {
                var chunk = ParseChunk(item as Dictionary<string, object>, buf);
                if (chunk == null) return null;    // JS：任何一段坏了整个场景都不用
                pack.chunks.Add(chunk);
            }
            foreach (var kv in GroupRects(pack.chunks)) pack.groups[kv.Key] = kv.Value;
            return pack;
        }

        static PortSceneChunk ParseChunk(Dictionary<string, object> c, byte[] buf)
        {
            if (c == null) return null;
            int n = (int)KitShared.Num(KitShared.Get(c, "verts"));
            int m = (int)KitShared.Num(KitShared.Get(c, "tris")) * 3;
            int o = (int)KitShared.Num(KitShared.Get(c, "offset"));
            bool index32 = Json.Truthy(KitShared.Get(c, "index32"));
            string material = KitShared.Get(c, "material") as string;
            long end = (long)o + (long)n * VERTEX_BYTES + (long)m * (index32 ? 4 : 2);
            if (n <= 0 || m <= 0 || o < 0 || (o & 3) != 0 || end > buf.Length || material == null) return null;
            if (KitShared.Get(c, "lightmap") is double lm && lm != Math.Floor(lm)) return null;
            var chunk = new PortSceneChunk
            {
                material = material,
                lightmap = KitShared.Get(c, "lightmap") is double lmd && lmd >= 0 && lmd <= int.MaxValue ? (int)lmd : -1,
                group = KitShared.Get(c, "group") as string ?? "",
                position = new Vector3[n],
                uv = new Vector2[n],
                uv1 = new Vector2[n],
                normal = new Vector3[n],
                index = new int[m],
            };
            if (KitShared.Get(c, "bounds") is List<object> b && b.Count >= 6)
            {
                chunk.bounds = new float[6];
                for (int i = 0; i < 6; i++) chunk.bounds[i] = (float)KitShared.Num(b[i]);
            }
            int p = o;
            for (int i = 0; i < n; i++, p += 12)
            {
                float x = BitConverter.ToSingle(buf, p), y = BitConverter.ToSingle(buf, p + 4), z = BitConverter.ToSingle(buf, p + 8);
                // 棋盘系 (x=列, y=行, z=高) → Unity (x, 高, 行)
                chunk.position[i] = new Vector3(x, z, y);
            }
            for (int i = 0; i < n; i++, p += 8)
                chunk.uv[i] = new Vector2(BitConverter.ToSingle(buf, p), BitConverter.ToSingle(buf, p + 4));
            for (int i = 0; i < n; i++, p += 8)
                chunk.uv1[i] = new Vector2(BitConverter.ToSingle(buf, p), BitConverter.ToSingle(buf, p + 4));
            for (int i = 0; i < n; i++, p += 4)
            {
                // three 的 Int8 法线是 normalized：值 / 127；引擎侧再归一化
                var v = new Vector3((sbyte)buf[p] / 127f, (sbyte)buf[p + 2] / 127f, (sbyte)buf[p + 1] / 127f);
                chunk.normal[i] = v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.up;
            }
            p += n * 4;    // aColor（sceneMaterial 不采样它）
            for (int i = 0; i < m; i++)
                chunk.index[i] = index32 ? (int)BitConverter.ToUInt32(buf, p + i * 4) : BitConverter.ToUInt16(buf, p + i * 2);
            // 绕序：JS 的 (x=列, y=行) → Unity (x, 行) 是镜像，三角形要反过来
            for (int i = 0; i < m; i += 3)
            {
                int t = chunk.index[i];
                chunk.index[i] = chunk.index[i + 2];
                chunk.index[i + 2] = t;
            }
            for (int i = 0; i < m; i++)
                if (chunk.index[i] < 0 || chunk.index[i] >= n) return null;
            return chunk;
        }

        /// <summary>每个具名组的地面矩形 [x0, y0, x1, y1]（棋盘空间；load.js `sceneGroupRects`）。</summary>
        static Dictionary<string, Vector4> GroupRects(List<PortSceneChunk> chunks)
        {
            var outp = new Dictionary<string, Vector4>(StringComparer.Ordinal);
            foreach (var c in chunks)
            {
                if (string.IsNullOrEmpty(c.group) || c.bounds == null) continue;
                var b = c.bounds;
                if (outp.TryGetValue(c.group, out var r))
                    outp[c.group] = new Vector4(Math.Min(r.x, b[0]), Math.Min(r.y, b[1]), Math.Max(r.z, b[3]), Math.Max(r.w, b[4]));
                else
                    outp[c.group] = new Vector4(b[0], b[1], b[3], b[4]);
            }
            return outp;
        }

        /// <summary>
        /// 取景种类要建的 3D 分区（render/app/view.js `boardArea`）：`prep` / `pen` 用整块普通分区（含整备带），
        /// `normal` / `unite` 再切掉整备带（`r1 ≤ 13`，JS 的 `AREA_NO_PEN`），boss / hidden / bossPrep 用 boss 分区。
        /// 返回 (r0, r1, c0, c1)（`GroupVisible` 的入参同序）。
        /// </summary>
        public static List<Vector4> AreasFor(string viewKind)
        {
            string kind = string.IsNullOrEmpty(viewKind) ? "normal" : viewKind;
            if (kind == "hidden") kind = "boss";
            if (kind != "prep" && kind != "pen" && kind != "normal" && kind != "unite"
                && kind != "boss" && kind != "bossPrep") kind = "normal";
            List<Stronghold.Sim.Rect> rects;
            if (kind == "pen" || kind == "prep")
                rects = VfxBoardLayout.AreaFor("normal");
            else if (kind == "normal" || kind == "unite")
            {
                var all = VfxBoardLayout.AreaFor(kind);
                var keep = all.Where(a => a.r1 <= 13).ToList();
                rects = keep.Count > 0 ? keep : all;
            }
            else rects = VfxBoardLayout.AreaFor(kind);
            var outp = new List<Vector4>(rects.Count);
            foreach (var a in rects) outp.Add(new Vector4(a.r0, a.r1, a.c0, a.c1));
            return outp;
        }

        /// <summary>
        /// 这一块场景要不要画（scene.js `sceneGroupVisible`）：组的中心落在某个已建区域里才画。
        /// `areas` 的每项是 (r0, r1, c0, c1)；没有矩形（组不在表里）时按 JS 的读法当作可见。
        /// </summary>
        public static bool GroupVisible(Vector4? ground, IEnumerable<Vector4> areas)
        {
            if (ground == null || areas == null) return true;
            float cx = (ground.Value.x + ground.Value.z) * 0.5f;   // 列
            float cy = (ground.Value.y + ground.Value.w) * 0.5f;   // 行
            foreach (var a in areas)
                if (cx >= a.z - 0.5f && cx <= a.w + 0.5f && cy >= a.x - 0.5f && cy <= a.y + 0.5f) return true;
            return false;
        }

        public Dictionary<string, object> InfoOf(string material)
            => materials != null && materials.TryGetValue(material, out var info) ? info as Dictionary<string, object> : null;

        static bool HasKeyword(Dictionary<string, object> info, string kw)
            => KitShared.Get(info, "keywords") is List<object> list && list.Contains(kw);

        /// <summary>`sceneBlend`：'_ALPHABLEND_ON' / '_ALPHAPREMULTIPLY_ON' → blend，'_ALPHATEST_ON' → cutout。</summary>
        public static string Blend(Dictionary<string, object> info)
        {
            if (HasKeyword(info, "_ALPHABLEND_ON") || HasKeyword(info, "_ALPHAPREMULTIPLY_ON")) return "blend";
            return HasKeyword(info, "_ALPHATEST_ON") ? "cutout" : "opaque";
        }

        /// <summary>`_EMISSION` 关键字（自发光图只在它开着时采样）。</summary>
        public static bool Emissive(Dictionary<string, object> info) => HasKeyword(info, "_EMISSION");

        /// <summary>`isSceneWater`：房间水面（StylizedWater / 名字以 _water 结尾），排除 DynamicWaterTile 平台贴花。</summary>
        public static bool IsSceneWater(Dictionary<string, object> info, string name)
        {
            if (info == null) return false;
            var shader = KitShared.Get(info, "shader") as string ?? "";
            if (shader.EndsWith("/DynamicWaterTile", StringComparison.Ordinal)) return false;
            if (shader.EndsWith("/StylizedWater", StringComparison.Ordinal)) return true;
            return name != null && name.EndsWith("_water", StringComparison.OrdinalIgnoreCase);
        }

        public static Color ColorOf(Dictionary<string, object> info, string key, Color fallback)
        {
            if (!(KitShared.Get(info, "colors") is Dictionary<string, object> colors)
                || !(KitShared.Get(colors, key) is List<object> c) || c.Count < 3) return fallback;
            return new Color((float)KitShared.Num(c[0], fallback.r), (float)KitShared.Num(c[1], fallback.g),
                (float)KitShared.Num(c[2], fallback.b), c.Count > 3 ? (float)KitShared.Num(c[3], fallback.a) : fallback.a);
        }

        public static float FloatOf(Dictionary<string, object> info, string key, float fallback)
            => KitShared.Get(info, "floats") is Dictionary<string, object> f
               ? (float)KitShared.Num(KitShared.Get(f, key), fallback) : fallback;

        /// <summary>
        /// 这张场景的水面记录（load.js `sceneWaterInfo`）：`doc.waterMaterial` 指到的、或第一个 StylizedWater 材质，
        /// 再不然任何名字 / 着色器像水面的记录。没有返回 null。
        /// </summary>
        public static Dictionary<string, object> WaterInfo(Dictionary<string, object> doc)
        {
            if (!(KitShared.Get(doc, "materials") is Dictionary<string, object> mats)) return null;
            var named = KitShared.Get(doc, "waterMaterial") as string;
            if (named != null && mats.TryGetValue(named, out var nv)
                && IsSceneWater(nv as Dictionary<string, object>, named)) return nv as Dictionary<string, object>;
            Dictionary<string, object> fallback = null;
            foreach (var kv in mats)
            {
                var info = kv.Value as Dictionary<string, object>;
                if (!IsSceneWater(info, kv.Key)) continue;
                var shader = KitShared.Get(info, "shader") as string ?? "";
                if (shader.EndsWith("/StylizedWater", StringComparison.Ordinal)) return info;
                if (fallback == null) fallback = info;
            }
            return fallback;
        }

        /// <summary>
        /// scene.json `light.dir`（棋盘系）→ Unity 的 (x, 高, 行) 并归一化。没有 light / dir 时返回 false
        /// （调用方保留自己的默认主光）。scene.js 用它给场景材质和装置材质定主光方向。
        /// </summary>
        public static bool LightDirOf(Dictionary<string, object> doc, out Vector3 dir)
        {
            dir = new Vector3(-5.2f, 10f, -3.4f).normalized;
            if (!(KitShared.Get(doc, "light") is Dictionary<string, object> light)
                || !(KitShared.Get(light, "dir") is List<object> d) || d.Count < 3) return false;
            var v = new Vector3((float)KitShared.Num(d[0]), (float)KitShared.Num(d[2]), (float)KitShared.Num(d[1]));
            if (v.sqrMagnitude <= 1e-8f) return false;
            dir = v.normalized;
            return true;
        }
    }
}
