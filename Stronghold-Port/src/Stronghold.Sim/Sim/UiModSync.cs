// Stronghold.Sim / UiModSync.cs
//
// 逐行移植自 public/js/mods/sync.js 的纯判据那半：文件 URL、目录展开、缺哪些文件、"我真的有这些包"的重算哈希。
// 真正的下载 / 落盘由调用方注入（`read` / `has` / `hashBytes`），这一层只决定答案。
using System;
using System.Collections.Generic;
using System.Text;

namespace Stronghold.Sim
{
    public static class UiModSync
    {
        /// <summary>目录 URL（server/http/mods.js MODS_CATALOG_URL 的同一个字符串）。</summary>
        public const string CATALOG_URL = "/mods/catalog.json";
        public const int DEFAULT_CONCURRENCY = 4;
        public const int DEFAULT_RETRIES = 2;
        public const int FILE_TIMEOUT_MS = 30000;

        public const string MOD_PREFIX = "mods/";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>一个目录文件的 key：`mods/<包 id>/<路径>`。</summary>
        public static string ModKey(string packId, string path) => MOD_PREFIX + packId + "/" + path;

        /// <summary>JS 的 encodeURIComponent（保留 A-Z a-z 0-9 - _ . ! ~ * ' ( )）。</summary>
        static string EncodeUriComponent(string s)
        {
            var sb = new StringBuilder();
            foreach (byte b in Encoding.UTF8.GetBytes(s ?? ""))
            {
                char c = (char)b;
                bool keep = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
                    || c == '-' || c == '_' || c == '.' || c == '!' || c == '~' || c == '*' || c == '\'' || c == '(' || c == ')';
                if (keep) sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>`/mods/file/<包>/<路径>`：逐段 percent-encode（分隔符不能被编码）。</summary>
        public static string FileUrl(string packId, object path, string prefix = "/mods/file/")
        {
            var segs = new List<string> { EncodeUriComponent(packId) };
            foreach (var seg in DataUtils.JsString(path).Split('/')) segs.Add(EncodeUriComponent(seg));
            return prefix + string.Join("/", segs);
        }

        /// <summary>目录里一个包的文件，摊平成带 `packId` 的条目（保留原有字段）。</summary>
        public static List<object> FilesOfPack(object pack, string packId)
        {
            var outp = new List<object>();
            if (!(Get(pack as Dictionary<string, object>, "files") is List<object> files)) return outp;
            foreach (var f in files)
            {
                if (!(f is Dictionary<string, object> file) || !(Get(file, "path") is string)) continue;
                var copy = new Dictionary<string, object>(file, StringComparer.Ordinal) { ["packId"] = packId };
                outp.Add(copy);
            }
            return outp;
        }

        /// <summary>
        /// `missing(catalog, packIds, store)`：本地还没有的文件（**只看存在性**），按目录顺序、带槽位保序。
        /// `has` 就是 `store.has(key)`。
        /// </summary>
        public static List<object> Missing(object catalog, IEnumerable<string> packIds, Func<string, bool> has)
        {
            HashSet<string> wanted = packIds == null ? null : new HashSet<string>(packIds, StringComparer.Ordinal);
            var files = new List<object>();
            if (Get(catalog as Dictionary<string, object>, "packs") is List<object> packs)
            {
                foreach (var p in packs)
                {
                    if (!(p is Dictionary<string, object> pack) || !(Get(pack, "id") is string packId)) continue;
                    if (wanted != null && !wanted.Contains(packId)) continue;
                    foreach (var file in FilesOfPack(pack, packId))
                    {
                        if (!(((Dictionary<string, object>)file).TryGetValue("sha256", out var sh) && sh is string)) continue;
                        files.Add(file);
                    }
                }
            }
            var outp = new List<object>();
            foreach (var f in files)
            {
                var file = (Dictionary<string, object>)f;
                if (!has(ModKey((string)file["packId"], (string)file["path"]))) outp.Add(file);
            }
            return outp;
        }

        /// <summary>
        /// 用**本地持有的字节**重算一个包的哈希（服务端同一个 `modManifestDigest`）：缺文件 / 缺 contribution /
        /// `verifyBytes` 下字节对不上 → null（不完整的包不是这个包的某个版本）。
        /// </summary>
        public static string LocalPackHash(string packId, Func<string, byte[]> read, object catalog = null,
            bool verifyBytes = false, Func<byte[], string> hashBytes = null)
        {
            hashBytes ??= ModIdentity.Sha256Hex;
            Dictionary<string, object> pack = null;
            if (Get(catalog as Dictionary<string, object>, "packs") is List<object> packs)
                foreach (var p in packs)
                    if (p is Dictionary<string, object> pd && Equals(Get(pd, "id"), packId)) { pack = pd; break; }
            if (pack == null) return null;
            var files = FilesOfPack(pack, packId);
            var pairs = new List<object>();
            foreach (var fObj in files)
            {
                var file = (Dictionary<string, object>)fObj;
                if (!(Get(file, "canonical") is string canonical)) return null;
                var stored = read(ModKey(packId, (string)Get(file, "path")));
                if (stored == null) return null;
                if (verifyBytes && (!(Get(file, "sha256") is string sha) || !string.Equals(hashBytes(stored), sha, StringComparison.Ordinal)))
                    return null;
                pairs.Add(M("path", Get(file, "path"), "hash", canonical));
            }
            return ModIdentity.ModManifestDigest(pairs);
        }

        /// <summary>`localSetDigest(entries, store, catalog)`：整组本地包的摘要；任何一个不完整 → null。</summary>
        public static Dictionary<string, object> LocalSetDigest(object entries, Func<string, byte[]> read,
            object catalog = null, Func<byte[], string> hashBytes = null)
        {
            var list = entries as List<object>;
            if (list == null || list.Count == 0) return null;
            var verified = new List<Dictionary<string, object>>();
            foreach (var e in list)
            {
                if (!(e is Dictionary<string, object> entry) || !(Get(entry, "id") is string id)) return null;
                var hash = LocalPackHash(id, read, catalog, false, hashBytes);
                if (hash == null) return null;
                verified.Add(M("id", id, "hash", hash));
            }
            verified.Sort((a, b) => string.CompareOrdinal((string)a["id"], (string)b["id"]));
            var sorted = verified.ConvertAll(x => (object)x);
            return M("digest", ModIdentity.ModDigest(sorted), "packs", sorted);
        }
    }
}
