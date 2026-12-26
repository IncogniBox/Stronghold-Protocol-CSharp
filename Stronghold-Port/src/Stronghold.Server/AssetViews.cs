using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/assetViews.js`：**服务出去的**三张清单（`data/assets.json` / `local-assets.json` / `local-fx.json`）。
    /// 每个美术 URL 的第一段带上它文件内容哈希的前 16 位（`/assets/char/avatar/x.png` →
    /// `/assets/~0123456789abcdef/char/avatar/x.png`，音频到 `/media/~…`），所以浏览器可以把它留一年。
    ///
    ///   * 一个 Spine 模型的骨架 / 图集 / 贴图共用一个哈希（模型的哈希）：pixi-spine 按骨架名找图集、按图集找贴图，
    ///     它们的 URL 必须同在一个目录里；
    ///   * 索引没有哈希的 URL 原样留着；
    ///   * `data/*.json` 从不被写：视图是内存里的那份，索引代次 / 文件大小 / mtime 变了就重建；
    ///   * 本地干员素材（`data/local-assets.json`）在加哈希之前先并进清单（`mergeLocalChars`）。
    /// </summary>
    internal sealed class AssetViews
    {
        public static readonly string[] Manifests = { "assets.json", "local-assets.json", "local-fx.json" };

        static readonly Regex ArtUrlRe = new Regex("^/(?:assets|fonts)/.", RegexOptions.Compiled);
        static readonly Regex HashRe = new Regex("^[0-9a-f]{16}$", RegexOptions.Compiled);
        static readonly string[] HashedRoots = { "/assets/", "/fonts/", "/media/" };

        sealed class View
        {
            public string Key;
            public byte[] Body;
            public List<string[]> Models = new List<string[]>();
            public int Hashed;
            public int Plain;
        }

        readonly string _dataDir;
        readonly AssetIndex _index;
        readonly Dictionary<string, byte[]> _override;
        readonly object _gate = new object();
        readonly object _buildGate = new object();
        readonly Dictionary<string, View> _cache = new Dictionary<string, View>(StringComparer.Ordinal);

        /// <param name="overrideBodies">包合并体（文件名 → 字节，`PackData.JsonOverrides`）：一个包碰过的清单要按合并对象改写。</param>
        public AssetViews(string appDir, AssetIndex index, Dictionary<string, byte[]> overrideBodies)
        {
            _dataDir = Path.Combine(appDir, "data");
            _index = index;
            _override = overrideBodies;
        }

        /// <summary>清单名 → 服务出去的字节（`null` = 没有视图：按普通文件 / 合并体原样服务）。</summary>
        public byte[] Get(string name)
        {
            if (name == null || Array.IndexOf(Manifests, name) < 0) return null;
            string baseName = name.Substring(0, name.Length - ".json".Length);
            string key = Key(name, baseName);
            lock (_gate)
            {
                if (_cache.TryGetValue(name, out var hit) && hit.Key == key) return hit.Body;
            }
            var view = Build(name, baseName, key);
            if (view == null) return null;
            lock (_gate) { _cache[name] = view; }
            _index.SetModels(CollectModels());
            return view.Body;
        }

        List<string[]> CollectModels()
        {
            lock (_gate) return _cache.Values.SelectMany(v => v.Models).ToList();
        }

        /// <summary>`rebuildAll()`：三张视图各建一次（索引就绪 / 每次代次变化后 —— JS 的 `onChange` / `whenReady`）。</summary>
        public void RebuildAll()
        {
            // `onChange` 与 whenReady 的预热可能同时到：串起来，别把同一批清单建两遍。
            lock (_buildGate)
            {
                foreach (var name in Manifests) Get(name);
            }
        }

        /// <summary>`stats()`：`/healthz?traffic=1` 的 `assetHashes.views`（每张已建视图的字节数与 URL 计数）。</summary>
        public Dictionary<string, object> Stats()
        {
            lock (_gate)
            {
                var output = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in _cache)
                {
                    output[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["bytes"] = (double)kv.Value.Body.Length,
                        ["hashed"] = (double)kv.Value.Hashed,
                        ["plain"] = (double)kv.Value.Plain,
                    };
                }
                return output;
            }
        }

        string Key(string name, string baseName)
        {
            long overrideLength = _override != null && _override.TryGetValue(baseName, out var body) && body != null ? body.LongLength : -1;
            long size = 0;
            double mtime = 0;
            try
            {
                var info = new FileInfo(Path.Combine(_dataDir, name));
                if (info.Exists) { size = info.Length; mtime = info.LastWriteTimeUtc.Ticks; }
            }
            catch { }
            long localSize = 0;
            double localMtime = 0;
            if (name == "assets.json")
            {
                try
                {
                    var info = new FileInfo(Path.Combine(_dataDir, "local-assets.json"));
                    if (info.Exists) { localSize = info.Length; localMtime = info.LastWriteTimeUtc.Ticks; }
                }
                catch { }
            }
            return _index.Generation + "|" + (overrideLength >= 0 ? "w" + overrideLength : size + "|" + mtime) + "|" + localSize + "|" + localMtime;
        }

        View Build(string name, string baseName, string key)
        {
            bool indexed = _index.Ready && _index.Size > 0;
            bool hasLocal = name == "assets.json" && File.Exists(Path.Combine(_dataDir, "local-assets.json"));
            if (!indexed && !hasLocal) return null;

            object doc = null;
            if (_override != null && _override.TryGetValue(baseName, out var merged) && merged != null)
                doc = Parse(merged);
            if (doc == null)
            {
                try { doc = Parse(File.ReadAllBytes(Path.Combine(_dataDir, name))); }
                catch (Exception e) { Console.Error.WriteLine($"[assets] data/{name} unreadable ({e.Message}); served as it is"); return null; }
            }
            if (doc == null) return null;

            if (hasLocal)
            {
                object local = null;
                try { local = Parse(File.ReadAllBytes(Path.Combine(_dataDir, "local-assets.json"))); } catch { }
                var mergedDoc = MergeLocalChars(doc, local);
                if (!indexed && ReferenceEquals(mergedDoc, doc)) return null;
                doc = mergedDoc;
            }

            var models = new List<string[]>();
            // `hashed` / `plain`：这张视图里带哈希的 URL 数 / 保持原样的 URL 数（`stats()` 报给 /healthz）。
            var counts = new int[2];
            object rewritten;
            if (name == "local-assets.json" && doc is Dictionary<string, object> localDoc
                && localDoc.TryGetValue("groups", out var rawGroups) && rawGroups is Dictionary<string, object> groups)
            {
                rewritten = RewriteLocalAssets(localDoc, groups, indexed ? _index : null, models, counts);
            }
            else
            {
                rewritten = Walk(doc, name, indexed ? _index : null, models, counts);
            }
            var body = Encoding.UTF8.GetBytes(Wire.Stringify(rewritten));
            return new View { Key = key, Body = body, Models = models, Hashed = counts[0], Plain = counts[1] };
        }

        /// <summary>
        /// `assetViews.js rewriteManifest` 的 `local-assets.json` 分支：`spine/…` 分组按**模型**取哈希 ——
        /// 分组里每个文件与操作员记录里的骨架 / 图集 / 贴图用同一个哈希（同一个模型在 chars 与 groups 两处出现时，
        /// 两边的 URL 顺序必须一致）；其余分组按普通 `walk`。
        /// </summary>
        object RewriteLocalAssets(Dictionary<string, object> doc, Dictionary<string, object> groups, AssetIndex index, List<string[]> models, int[] counts)
        {
            var outputGroups = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in groups)
            {
                if (kv.Key.StartsWith("spine/", StringComparison.Ordinal) && kv.Value is Dictionary<string, object> entries)
                {
                    var names = entries.Where(e => e.Value is Dictionary<string, object> eo && eo.TryGetValue("path", out var p) && p is string)
                        .Select(e => e.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
                    var parts = kv.Key.Split('/');
                    string kind = parts.Length > 1 ? parts[1] : null;
                    string id = parts.Length > 2 ? parts[2] : null;
                    string face = parts.Length > 3 ? parts[3] : null;
                    Dictionary<string, object> operatorSpine = null;
                    if (kind == "char" && id != null && face != null
                        && doc.TryGetValue("chars", out var rawChars) && rawChars is Dictionary<string, object> chars
                        && chars.TryGetValue(id, out var rawChar) && rawChar is Dictionary<string, object> charRec
                        && charRec.TryGetValue("spine", out var rawSpine) && rawSpine is Dictionary<string, object> spine
                        && spine.TryGetValue(face, out var rawFace) && rawFace is Dictionary<string, object> faceRec
                        && IsSpine(faceRec))
                    {
                        operatorSpine = faceRec;
                    }
                    var urls = operatorSpine != null
                        ? SpineUrls(operatorSpine)
                        : names.Select(n => (string)((Dictionary<string, object>)entries[n])["path"]).ToList();
                    string h = urls.Count > 0 ? Model(urls, index, models, counts) : null;
                    var groupOut = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var entry in entries)
                    {
                        if (h != null && entry.Value is Dictionary<string, object> eo && eo.TryGetValue("path", out var p) && p is string)
                        {
                            var copy = new Dictionary<string, object>(eo, StringComparer.Ordinal) { ["path"] = HashedPath((string)p, h) };
                            groupOut[entry.Key] = copy;
                        }
                        else groupOut[entry.Key] = Walk(entry.Value, "local-assets.json", index, models, counts);
                    }
                    outputGroups[kv.Key] = groupOut;
                }
                else
                {
                    outputGroups[kv.Key] = Walk(kv.Value, "local-assets.json", index, models, counts);
                }
            }
            // `walk({ ...doc, groups: null })`：先按普通对象走一遍其余字段，再把 groups 挂回去。
            var shallow = new Dictionary<string, object>(doc, StringComparer.Ordinal) { ["groups"] = null };
            var walked = (Dictionary<string, object>)Walk(shallow, "local-assets.json", index, models, counts);
            walked["groups"] = outputGroups;
            return walked;
        }

        static object Parse(byte[] bytes)
        {
            try { return Stronghold.Sim.Json.Parse(Encoding.UTF8.GetString(bytes)); }
            catch { return null; }
        }

        // ---- 改写 ---------------------------------------------------------------------------------

        object Walk(object value, string name, AssetIndex index, List<string[]> models, int[] counts)
        {
            if (value is string text) return ArtUrlRe.IsMatch(text) ? Own(text, index, counts) : value;
            if (value is List<object> list) return list.Select(v => Walk(v, name, index, models, counts)).ToList();
            if (!(value is Dictionary<string, object> dict)) return value;
            if ((name == "assets.json" || name == "local-assets.json") && IsSpine(dict))
            {
                var urls = SpineUrls(dict);
                string h = Model(urls, index, models, counts);
                var output = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in dict)
                {
                    if (h != null && kv.Key == "skel") output[kv.Key] = HashedPath(kv.Value as string, h);
                    else if (h != null && kv.Key == "atlas" && kv.Value is string) output[kv.Key] = HashedPath((string)kv.Value, h);
                    else if (h != null && kv.Key == "textures" && kv.Value is List<object> textures)
                        output[kv.Key] = textures.Select(u => u is string s ? (object)HashedPath(s, h) : u).ToList();
                    else output[kv.Key] = Walk(kv.Value, name, index, models, counts);
                }
                return output;
            }
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in dict) result[kv.Key] = Walk(kv.Value, name, index, models, counts);
            return result;
        }

        /// <summary>`own(url)`：有哈希 ⇒ `hashed++`；否则 URL 认得出来（`rel`）⇒ `plain++`。</summary>
        static object Own(string url, AssetIndex index, int[] counts)
        {
            string rel = RelOf(url);
            string hash = rel != null ? index?.HashOfAny(rel) : null;
            if (hash != null) { counts[0]++; return HashedPath(url, hash); }
            if (rel != null) counts[1]++;
            return url;
        }

        /// <summary>`model(urls)`：成员全认得 ⇒ 进模型表；有模型哈希 ⇒ 每个 URL 记 hashed，否则都记 plain。</summary>
        static string Model(List<string> urls, AssetIndex index, List<string[]> models, int[] counts)
        {
            var rels = urls.Select(RelOf).ToList();
            if (rels.Any(r => r == null)) return null;
            models.Add(rels.Select(r => r).ToArray());
            string hash = index?.ModelHash(rels);
            if (hash == null) { counts[1] += urls.Count; return null; }
            counts[0] += urls.Count;
            return hash;
        }

        static string RelOf(string url)
        {
            if (url == null || !ArtUrlRe.IsMatch(url) || url.IndexOf('?') >= 0 || url.IndexOf('#') >= 0) return null;
            string decoded;
            try { decoded = Uri.UnescapeDataString(url); }
            catch { return null; }
            if (decoded.IndexOf('\0') >= 0 || decoded.IndexOf('\\') >= 0) return null;
            var segments = decoded.Substring(1).Split('/');
            if (segments.Any(s => s.Length == 0 || s == "." || s == "..")) return null;
            return string.Join("/", segments);
        }

        static bool IsSpine(Dictionary<string, object> obj)
            => obj.TryGetValue("skel", out var skel) && skel is string s && s.StartsWith("/", StringComparison.Ordinal)
               && s.EndsWith(".skel", StringComparison.Ordinal);

        static List<string> SpineUrls(Dictionary<string, object> obj)
        {
            var output = new List<string>();
            string skel = (string)obj["skel"];
            output.Add(skel);
            if (obj.TryGetValue("atlas", out var atlas) && atlas is string a && a.Length > 0) output.Add(a);
            var pages = obj.TryGetValue("textures", out var raw) && raw is List<object> list
                ? list.OfType<string>().Where(u => u.Length > 0).ToList() : new List<string>();
            if (pages.Count > 0) output.AddRange(pages);
            else output.Add(skel.EndsWith(".skel", StringComparison.Ordinal) ? skel.Substring(0, skel.Length - 5) + ".png" : skel);
            return output;
        }

        /// <summary>`shared/assetPaths.js hashedPath`：把哈希段插在根之后（已经在 `HASHED_ROOTS` 之外 / 已有段 ⇒ 原样）。</summary>
        public static string HashedPath(string path, string hash)
        {
            if (path == null || hash == null || !HashRe.IsMatch(hash)) return path;
            string root = HashedRoots.FirstOrDefault(r => path.StartsWith(r, StringComparison.Ordinal));
            if (root == null || path.Length == root.Length) return path;
            int slash = path.IndexOf('/', root.Length);
            if (slash >= 0)
            {
                string seg = path.Substring(root.Length, slash - root.Length);
                if (seg.Length == 17 && seg[0] == '~' && HashRe.IsMatch(seg.Substring(1))) return path;
            }
            return root + "~" + hash + "/" + path.Substring(root.Length);
        }

        // ---- 本地干员素材 -------------------------------------------------------------------------

        /// <summary>
        /// `server/plugins/artReferences.js mergeLocalChars`：把本地客户端的干员 / 技能素材并进清单 ——
        /// 已有条目赢（本地只是补缺），Spine 再往下一层合并；没有本地条目时返回原对象（`===`，调用方据此不建视图）。
        /// </summary>
        public static object MergeLocalChars(object baseDoc, object localDoc)
        {
            if (!(baseDoc is Dictionary<string, object> baseDict) || !(localDoc is Dictionary<string, object> localDict)) return baseDoc;
            var entries = localDict.TryGetValue("chars", out var rawChars) && rawChars is Dictionary<string, object> chars
                ? chars.Where(kv => Regex.IsMatch(kv.Key, "^char_[0-9]+_[a-z0-9]+$") && kv.Value is Dictionary<string, object>).ToList()
                : new List<KeyValuePair<string, object>>();
            var skills = localDict.TryGetValue("skills", out var rawSkills) && rawSkills is Dictionary<string, object> s ? s : null;
            var byId = localDict.TryGetValue("skillsById", out var rawById) && rawById is Dictionary<string, object> b ? b : null;
            if (entries.Count == 0 && (skills == null || skills.Count == 0)) return baseDoc;

            var output = new Dictionary<string, object>(baseDict, StringComparer.Ordinal);
            if (entries.Count > 0)
            {
                var mergedChars = baseDict.TryGetValue("chars", out var rawBaseChars) && rawBaseChars is Dictionary<string, object> c
                    ? new Dictionary<string, object>(c, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in entries)
                {
                    var art = (Dictionary<string, object>)kv.Value;
                    var existing = mergedChars.TryGetValue(kv.Key, out var rawExisting) && rawExisting is Dictionary<string, object> e
                        ? e : new Dictionary<string, object>(StringComparer.Ordinal);
                    var combined = new Dictionary<string, object>(art, StringComparer.Ordinal);
                    foreach (var ek in existing) combined[ek.Key] = ek.Value;
                    if (art.ContainsKey("spine") || existing.ContainsKey("spine"))
                    {
                        var spine = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (art.TryGetValue("spine", out var artSpine) && artSpine is Dictionary<string, object> asd)
                            foreach (var sk in asd) spine[sk.Key] = sk.Value;
                        if (existing.TryGetValue("spine", out var oldSpine) && oldSpine is Dictionary<string, object> osd)
                            foreach (var sk in osd) spine[sk.Key] = sk.Value;
                        combined["spine"] = spine;
                    }
                    mergedChars[kv.Key] = combined;
                }
                output["chars"] = mergedChars;
            }
            if (skills != null && skills.Count > 0)
            {
                var mergedSkills = new Dictionary<string, object>(skills, StringComparer.Ordinal);
                if (baseDict.TryGetValue("skills", out var rawBaseSkills) && rawBaseSkills is Dictionary<string, object> bs)
                    foreach (var kv in bs) mergedSkills[kv.Key] = kv.Value;
                output["skills"] = mergedSkills;
            }
            if (byId != null && byId.Count > 0)
            {
                var mergedById = new Dictionary<string, object>(byId, StringComparer.Ordinal);
                if (baseDict.TryGetValue("skillsById", out var rawBaseById) && rawBaseById is Dictionary<string, object> bb)
                    foreach (var kv in bb) mergedById[kv.Key] = kv.Value;
                output["skillsById"] = mergedById;
            }
            return output;
        }
    }
}
