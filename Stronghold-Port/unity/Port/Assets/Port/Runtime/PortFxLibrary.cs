// unity/Port/Assets/Port/Runtime/PortFxLibrary.cs
//
// 官方特效文件表（StreamingAssets/stronghold-data/local-fx.json）的 Unity 装载器：
// 给已移植的纯逻辑 `OfficialFx` 提供 `IFxSystemLib` —— 按 key 读 prefab JSON、编译成 `FxEffectDef`（缓存），
// 以及 fx/mesh 的 `PsMeshData`。解码/渲染留在调用方（见 PortFxOfficialView）。
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortFxLibrary : IFxSystemLib
    {
        readonly Dictionary<string, object> _groups;
        readonly Dictionary<string, FxEffectDef> _defs = new Dictionary<string, FxEffectDef>(StringComparer.Ordinal);
        readonly Dictionary<string, PsMeshData> _meshes = new Dictionary<string, PsMeshData>(StringComparer.Ordinal);
        readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>原始 prefab 描述（wiring 的 `lib.def(key)` 读 `desc` / `spawn` / `follow` / `pause` 等字段）。</summary>
        readonly Dictionary<string, Dictionary<string, object>> _raw = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);

        public PortFxLibrary(Dictionary<string, object> tables)
        {
            if (tables != null && tables.TryGetValue("local-fx", out var raw)
                && raw is Dictionary<string, object> fx
                && fx.TryGetValue("groups", out var g) && g is Dictionary<string, object> groups)
                _groups = groups;
        }

        public bool Available => _groups != null && VfxLibrary.HasPrefabs(_groups);

        public bool Has(string key) => Url("fx/prefabs", key) != null;

        /// <summary>表里已知有这一条（解析失败也算「已知缺失」，避免每帧重试）。</summary>
        public bool Contains(string key)
        {
            string k = (key ?? "").ToLowerInvariant();
            if (_defs.ContainsKey(k)) return true;
            if (_missing.Contains(k)) return false;
            return Url("fx/prefabs", k) != null;
        }

        /// <summary>取/编译一份 prefab 描述；读不到或解析失败返回 null（记入 missing）。</summary>
        public FxEffectDef Def(string key)
        {
            string k = (key ?? "").ToLowerInvariant();
            if (_defs.TryGetValue(k, out var hit)) return hit;
            if (_missing.Contains(k)) return null;
            var def = Compile(k);
            if (def == null) _missing.Add(k); else _defs[k] = def;
            return def;
        }

        public void Load(string key, Action<FxEffectDef> done)
        {
            var def = Def(key);
            if (def != null) done(def);
        }

        /// <summary>fx/mesh 的网格数据（`PsMeshData`）；没有返回 null。注意网格键是**大小写敏感**的（`Cone002-f7f55aed`）。</summary>
        public PsMeshData Mesh(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_meshes.TryGetValue(key, out var hit)) return hit;
            var mesh = LoadMesh(key);
            _meshes[key] = mesh;
            return mesh;
        }

        public void DropImages() { }

        /// <summary>fx/tex 里某张纹理的 URL（原始是 `.webp`；`PortAssets.Texture` 会改读同名 png）。</summary>
        public string TextureUrl(string key) => Url("fx/tex", key);

        FxEffectDef Compile(string key)
        {
            var desc = RawDef(key);
            if (desc == null) return null;
            try
            {
                return FxEffect.CompileEffect(desc, Mesh);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[fx] prefab " + key + ": " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// prefab 的原始描述（解析后的 JSON；wiring 的 `lib.def` 直接读字典）。同一份实例跨调用复用
        /// （wiring 用引用比较判断「换了一份 def」）。
        /// </summary>
        public Dictionary<string, object> RawDef(string key)
        {
            string k = (key ?? "").ToLowerInvariant();
            if (_raw.TryGetValue(k, out var hit)) return hit;
            var url = Url("fx/prefabs", k);
            Dictionary<string, object> desc = null;
            if (url != null)
            {
                var file = PortAssets.FileOf(url);
                if (file != null && File.Exists(file))
                {
                    try { desc = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>; }
                    catch (Exception e) { Debug.LogWarning("[fx] prefab " + k + ": " + e.Message); }
                }
            }
            _raw[k] = desc;
            return desc;
        }

        /// <summary>已经解析过的 prefab 键（wiring 的 `lib.defs`：预载时跳过已有的）。</summary>
        public HashSet<string> DefKeys
        {
            get
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in _raw) if (kv.Value != null) set.Add(kv.Key);
                return set;
            }
        }

        PsMeshData LoadMesh(string key)
        {
            var url = Url("fx/mesh", key);
            if (url == null) return null;
            var file = PortAssets.FileOf(url);
            if (file == null || !File.Exists(file)) return null;
            try
            {
                var d = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
                if (d == null) return null;
                var data = new PsMeshData
                {
                    positions = Floats(d, "positions"),
                    normals = Floats(d, "normals"),
                    uv0 = Floats(d, "uv0"),
                    colors = Floats(d, "colors"),
                    submeshes = new List<int[]>(),
                };
                if (d.TryGetValue("submeshes", out var sm) && sm is List<object> subs)
                    foreach (var raw in subs)
                        if (raw is List<object> one)
                        {
                            var idx = new int[one.Count];
                            for (int i = 0; i < one.Count; i++) idx[i] = Convert.ToInt32(KitShared.Num(one[i], 0));
                            data.submeshes.Add(idx);
                        }
                NormalizeColors(data);
                return data.positions != null && data.positions.Length > 0 ? data : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[fx] mesh " + key + ": " + e.Message);
                return null;
            }
        }

        /// <summary>网格顶点色归一化（抽取值是 0…255，运行时按 0…1；与 JS 的 normalizeMesh 一致）。</summary>
        static void NormalizeColors(PsMeshData data)
        {
            var c = data.colors;
            if (c == null || c.Length == 0) return;
            double max = 0;
            for (int i = 0; i < c.Length; i++) if (c[i] > max) max = c[i];
            if (max <= 1.0001) return;
            var scaled = new double[c.Length];
            for (int i = 0; i < c.Length; i++) scaled[i] = c[i] / 255;
            data.colors = scaled;
        }

        static double[] Floats(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out var raw) || !(raw is List<object> list) || list.Count == 0) return null;
            var outp = new double[list.Count];
            for (int i = 0; i < list.Count; i++) outp[i] = KitShared.Num(list[i], 0);
            return outp;
        }

        string Url(string group, string key)
        {
            if (_groups == null || string.IsNullOrEmpty(key)) return null;
            return VfxLibrary.Url(_groups, group, key);
        }
    }
}
