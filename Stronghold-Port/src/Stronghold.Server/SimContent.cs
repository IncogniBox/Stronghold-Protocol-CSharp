using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/identity.js` 的 **vanilla 内容集**那一半：把这台服务器真正会送出的代码与数据逐文件哈希，
    /// 再按 `shared/plugins/identity.js` 的 canonical 形式算出 `cs`。
    ///
    ///   * `simFiles`：`/sim/**.js`（不含 `nodeData.js`，不跟点文件）+ `/shared/**.js` + `/data.js` 垫片；
    ///   * `data`：`data/*.json`，去掉「只有浏览器展示读」的四张（assets / local-assets / local-fx / emotes）；
    ///   * `sim = sha256(canonical([[path, sha256]…]))`（按路径排序）；
    ///   * `cs  = sha256(canonical({ v:1, app, sim, data, plugins:[], settings:{} }))`。
    ///
    /// 与 JS 的差异（有意）：`app` 取本服务器的版本串；`/data.js` 垫片哈希的是**本服务器实际送出的文本**
    /// （`StaticSite.DataShim`），且那份文本与 JS 的 `DATA_SHIM_JS` 逐字节相同 —— 所以 `cs` 与原安装相等。
    /// </summary>
    internal sealed class SimContent
    {
        public string Cs { get; private set; }
        public string Sim { get; private set; }
        public int CodeFiles { get; private set; }
        public int DataFiles { get; private set; }
        /// <summary>`content.simFiles`：路径 → sha256（按路径排序，`/data.js` 垫片在内）。</summary>
        public SortedDictionary<string, string> SimFiles { get; private set; }
        /// <summary>`content.data`：名字 → {file, sha256, bytes}（按名字排序）。</summary>
        public SortedDictionary<string, object> Data { get; private set; }
        /// <summary>`content.app`：内容哈希用的版本键（默认版本与每版本都相同）。</summary>
        public string AppVersion { get; private set; }
        /// <summary>`contentIndexOf` 的数据 URL 前缀：默认版本 `/data/`，其它版本 `/data/versions/<slug>/`。</summary>
        public string DataUrl { get; private set; } = "/data/";
        /// <summary>官方版本 id；默认版本（vanilla）是 null。</summary>
        public string Version { get; private set; }

        static readonly string[] PresentationData = { "assets", "local-assets", "local-fx", "emotes" };

        public static SimContent Compute(string appDir, string shim, string appVersion)
        {
            var simFiles = new SortedDictionary<string, string>(StringComparer.Ordinal);
            CollectJs(Path.Combine(appDir, "server", "sim"), "sim", simFiles, "nodedata.js");
            CollectJs(Path.Combine(appDir, "shared"), "shared", simFiles, null);
            simFiles["data.js"] = Sha256Hex(Encoding.UTF8.GetBytes(shim ?? string.Empty));

            var pairs = new List<object>();
            foreach (var kv in simFiles)
                pairs.Add(new List<object> { kv.Key, kv.Value });
            string sim = Sha256Hex(Encoding.UTF8.GetBytes(Canonical(pairs)));

            var dataMap = new SortedDictionary<string, object>(StringComparer.Ordinal);
            var dataHashes = new SortedDictionary<string, object>(StringComparer.Ordinal);
            string dataDir = Path.Combine(appDir, "data");
            if (Directory.Exists(dataDir))
            {
                foreach (var file in Directory.EnumerateFiles(dataDir, "*.json", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (PresentationData.Contains(name)) continue;
                    byte[] bytes;
                    try { bytes = System.IO.File.ReadAllBytes(file); }
                    catch { continue; }
                    string sha = Sha256Hex(bytes);
                    dataMap[name] = KitShared.M("file", Path.GetFileName(file), "sha256", sha, "bytes", (double)bytes.LongLength);
                    dataHashes[name] = sha;
                }
            }

            var input = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["app"] = appVersion,
                ["sim"] = sim,
                ["data"] = dataHashes,
                ["plugins"] = new List<object>(),
                ["settings"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            return new SimContent
            {
                Sim = sim,
                Cs = Sha256Hex(Encoding.UTF8.GetBytes(Canonical(input))),
                CodeFiles = simFiles.Count,
                DataFiles = dataMap.Count,
                SimFiles = simFiles,
                Data = dataMap,
                AppVersion = appVersion,
                DataUrl = "/data/",
                Version = null,
            };
        }

        /// <summary>
        /// `versionContentOf`：官方版本的代码与默认版本相同（app / sim / simFiles），数据换成
        /// `data/versions/&lt;slug&gt;/` 的顶层 `*.json`（presentation 文件不算），`cs` 由同一套 canonical 输入算出。
        /// 目录不存在 / 没有任何数据文件时返回 null。
        /// </summary>
        public static SimContent ComputeVersion(SimContent vanilla, string versionDir, string dataUrl,
            string version, string appVersion)
        {
            if (vanilla == null || string.IsNullOrEmpty(versionDir) || !Directory.Exists(versionDir)) return null;
            var dataMap = new SortedDictionary<string, object>(StringComparer.Ordinal);
            var dataHashes = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(versionDir, "*.json", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (PresentationData.Contains(name)) continue;
                byte[] bytes;
                try { bytes = System.IO.File.ReadAllBytes(file); }
                catch { continue; }
                string sha = Sha256Hex(bytes);
                dataMap[name] = KitShared.M("file", Path.GetFileName(file), "sha256", sha, "bytes", (double)bytes.LongLength);
                dataHashes[name] = sha;
            }
            if (dataMap.Count == 0) return null;

            var input = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["app"] = appVersion,
                ["sim"] = vanilla.Sim,
                ["data"] = dataHashes,
                ["plugins"] = new List<object>(),
                ["settings"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            return new SimContent
            {
                Sim = vanilla.Sim,
                Cs = Sha256Hex(Encoding.UTF8.GetBytes(Canonical(input))),
                CodeFiles = vanilla.SimFiles.Count,
                DataFiles = dataMap.Count,
                SimFiles = vanilla.SimFiles,
                Data = dataMap,
                AppVersion = appVersion,
                DataUrl = dataUrl,
                Version = version,
            };
        }

        /// <summary>
        /// `contentIndexOf(content)`：`GET /cs/&lt;cs16&gt;/index.json` 的正文 —— 重新算出 `cs` 需要的全部输入
        /// （app / sim / 每个数据文件的 sha256）、每个代码文件的哈希、每个数据文件的 URL（`?v=` 是哈希前 8 位）。
        /// </summary>
        public Dictionary<string, object> IndexBody((string Url, string Sha256, int Bytes)? bounds = null)
        {
            var data = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in Data)
            {
                string file = (string)((Dictionary<string, object>)kv.Value)["file"];
                string sha = (string)((Dictionary<string, object>)kv.Value)["sha256"];
                double bytes = (double)((Dictionary<string, object>)kv.Value)["bytes"];
                data[kv.Key] = KitShared.M(
                    "url", DataUrl + JsEncode(file) + "?v=" + sha.Substring(0, 8),
                    "sha256", sha, "bytes", bytes);
            }
            var simFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in SimFiles) simFiles[kv.Key] = kv.Value;
            // 键序与 `contentIndexOf` 一致：v / cs / app / vanilla / [version] / sim / simFiles / data / plugins / settings / [bounds]。
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = Identity.CONTENT_HASH_VERSION,
                ["cs"] = Cs,
                ["app"] = AppVersion,
                ["vanilla"] = true,
            };
            if (Version != null) outp["version"] = Version;
            outp["sim"] = Sim;
            outp["simFiles"] = simFiles;
            outp["data"] = data;
            outp["plugins"] = new List<object>();
            outp["settings"] = new Dictionary<string, object>(StringComparer.Ordinal);
            if (bounds.HasValue)
            {
                outp["bounds"] = KitShared.M("official", KitShared.M(
                    "url", bounds.Value.Url, "sha256", bounds.Value.Sha256, "bytes", (double)bounds.Value.Bytes));
            }
            return outp;
        }

        /// <summary>`encodeURIComponent`：字母数字与 `-_.!~*'()` 之外一律百分号编码。</summary>
        static string JsEncode(string text)
        {
            const string safe = "-_.!~*'()";
            var sb = new StringBuilder();
            foreach (byte b in Encoding.UTF8.GetBytes(text))
            {
                char c = (char)b;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || safe.IndexOf(c) >= 0)
                    sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb.ToString();
        }

        static void CollectJs(string dir, string prefix, SortedDictionary<string, string> into, string deny)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                if (entry.Name.StartsWith(".", StringComparison.Ordinal)) continue;
                if (entry is DirectoryInfo) CollectJs(entry.FullName, prefix + "/" + entry.Name, into, deny);
                else if (entry is FileInfo file)
                {
                    if (!string.Equals(Path.GetExtension(file.Name), ".js", StringComparison.OrdinalIgnoreCase)) continue;
                    if (deny != null && string.Equals(file.Name, deny, StringComparison.OrdinalIgnoreCase)) continue;
                    byte[] bytes;
                    try { bytes = System.IO.File.ReadAllBytes(file.FullName); }
                    catch { continue; }
                    into[prefix + "/" + file.Name] = Sha256Hex(bytes);
                }
            }
        }

        static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        /// <summary>`shared/plugins/identity.js canonicalJson`：对象键排序、无空白、字符串按 JSON 转义。</summary>
        static string Canonical(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string text: return Wire.Stringify(text);
                case bool flag: return flag ? "true" : "false";
                case double number: return number.ToString("R", CultureInfo.InvariantCulture);
                case int integer: return integer.ToString(CultureInfo.InvariantCulture);
                case List<object> list:
                {
                    var parts = new List<string>(list.Count);
                    foreach (var item in list) parts.Add(Canonical(item));
                    return "[" + string.Join(",", parts) + "]";
                }
                case SortedDictionary<string, object> sorted:
                {
                    var parts = new List<string>(sorted.Count);
                    foreach (var kv in sorted) parts.Add(Wire.Stringify(kv.Key) + ":" + Canonical(kv.Value));
                    return "{" + string.Join(",", parts) + "}";
                }
                case Dictionary<string, object> dict:
                {
                    var parts = new List<string>(dict.Count);
                    foreach (var key in dict.Keys.OrderBy(k => k, StringComparer.Ordinal))
                        parts.Add(Wire.Stringify(key) + ":" + Canonical(dict[key]));
                    return "{" + string.Join(",", parts) + "}";
                }
                default:
                    throw new InvalidOperationException("canonicalJson: unsupported " + value.GetType().Name);
            }
        }
    }
}
