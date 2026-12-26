// Stronghold.Sim / UiModStore.cs
//
// 逐行移植自 public/js/mods/store.js 的可移植那半：键规则与内存后端（OPFS / IndexedDB 只是同一接口的另外两个实现）。
// 键布局与服务器路由共用：`mods/<包 id>/<包内路径>`。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class UiModStore
    {
        /// <summary>每个工坊文件的键前缀。</summary>
        public const string MOD_PREFIX = "mods/";

        /// <summary>`mods/<包 id>/<路径>`。</summary>
        public static string ModKey(string packId, string path) => MOD_PREFIX + packId + "/" + path;

        /// <summary>
        /// 这个键收不收：非空、≤ 1024、没有 NUL / 反斜杠、不以 `/` 开头，且没有空段 / `.` / `..`。
        /// 与服务器对包内路径的规则同一条（否则 `list` / `remove` 会谎报它碰了什么）。
        /// </summary>
        public static bool SafeModKey(object key)
        {
            if (!(key is string k) || k.Length == 0 || k.Length > 1024) return false;
            if (k.IndexOf('\0') >= 0 || k.IndexOf('\\') >= 0 || k[0] == '/') return false;
            return !k.Split('/').Any(seg => seg.Length == 0 || seg == ".." || seg == ".");
        }

        /// <summary>把后端的返回值看成字节视图：null → 空、字符串 → UTF-8、字节 → 原样。</summary>
        public static byte[] AsBytes(object value)
        {
            if (value == null) return Array.Empty<byte>();
            if (value is string s) return Encoding.UTF8.GetBytes(s);
            if (value is byte[] b) return b;
            return Array.Empty<byte>();
        }

        /// <summary>一个值的字节数（`usage` 不该为了量大小把字节读出来）。</summary>
        public static double SizeOf(object value) => value == null ? 0 : AsBytes(value).Length;

        /// <summary>
        /// 内存后端：一个 Map，没有别的。它是最外层的 fallback，也是所有 Node 用例注入的那一个 ——
        /// 读写都按字节复制（读出来的数组改不动里面的值）。
        /// </summary>
        public sealed class MemoryBackend
        {
            readonly Dictionary<string, byte[]> _map = new Dictionary<string, byte[]>(StringComparer.Ordinal);

            public string Name => "memory";

            public bool Has(string key) => _map.ContainsKey(key);

            public byte[] Read(string key)
                => _map.TryGetValue(key, out var v) ? (byte[])v.Clone() : null;

            public void Write(string key, object bytes) => _map[key] = (byte[])AsBytes(bytes).Clone();

            public void Remove(string key) => _map.Remove(key);

            public List<object> List(string prefix = "")
                => _map.Keys.Where(k => k.StartsWith(prefix ?? "", StringComparison.Ordinal))
                    .OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList();

            public Dictionary<string, object> Usage()
            {
                long bytes = 0;
                foreach (var v in _map.Values) bytes += v.Length;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bytes"] = (double)bytes, ["files"] = (double)_map.Count,
                };
            }
        }
    }
}
