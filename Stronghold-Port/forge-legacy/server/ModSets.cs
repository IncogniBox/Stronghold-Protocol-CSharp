using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `shared/modIdentity.js` 的集合那一半：`isModId` / `modDigest` / `modSetOf` / `modSetDrift`。
    ///
    /// 摘要只哈希 `[[id, hash], …]`（按 id 排序）—— 与内容集身份同一套 canonical 形式，因此两台装着同一批包的
    /// 服务器无论发现顺序如何都得到同一个摘要。客户端**不**自己重算包的 hash：它读 `welcome.mods` 并原样回声，
    /// 所以这里用的 hash 就是本服务器 `/mods/catalog.json` 发布的那一份（`ModCatalog` 的同一条口径）。
    /// </summary>
    internal static class ModSets
    {
        const int ModIdMax = 64;
        const int ModHashMax = 64;

        static readonly Regex IdRe = new Regex("^[A-Za-z0-9][A-Za-z0-9_-]{0,31}$", RegexOptions.Compiled);
        static readonly Regex HashRe = new Regex("^[0-9a-f]{64}$", RegexOptions.Compiled);

        /// <summary>`isModId`：包 id 的字符集与长度（目录名同一条）。</summary>
        public static bool IsModId(object value)
            => value is string text && text.Length > 0 && text.Length <= ModIdMax && IdRe.IsMatch(text);

        /// <summary>`isModEntry`：一条身份条目（`{ id, hash, layer, combat, api? }`）。</summary>
        public static bool IsModEntry(Dictionary<string, object> entry)
        {
            if (entry == null) return false;
            if (!IsModId(AccountUtil.S(entry, "id"))) return false;
            string hash = AccountUtil.S(entry, "hash");
            if (hash == null || hash.Length > ModHashMax || !HashRe.IsMatch(hash)) return false;
            string layer = AccountUtil.S(entry, "layer");
            if (layer != "A" && layer != "B" && layer != "C") return false;
            if (!(entry.TryGetValue("combat", out var combat) && combat is bool)) return false;
            if (entry.TryGetValue("api", out var api) && api != null)
            {
                if (!(api is string text) || text.Length > 60) return false;
            }
            return true;
        }

        /// <summary>
        /// `modDigest(list)`：`sha256(canonicalJson([[id, hash], …]))`，按 id 排序；不可作为身份的条目被跳过。
        /// </summary>
        public static string ModDigest(IEnumerable<Dictionary<string, object>> list)
        {
            var pairs = new List<KeyValuePair<string, string>>();
            foreach (var entry in list ?? Enumerable.Empty<Dictionary<string, object>>())
            {
                if (entry == null) continue;
                if (!IsModId(AccountUtil.S(entry, "id"))) continue;
                string hash = AccountUtil.S(entry, "hash");
                if (hash == null || !HashRe.IsMatch(hash)) continue;
                pairs.Add(new KeyValuePair<string, string>(AccountUtil.S(entry, "id"), hash));
            }
            pairs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var builder = new StringBuilder("[");
            for (int i = 0; i < pairs.Count; i++)
            {
                if (i > 0) builder.Append(',');
                builder.Append('[').Append(Wire.Stringify(pairs[i].Key)).Append(',')
                    .Append(Wire.Stringify(pairs[i].Value)).Append(']');
            }
            builder.Append(']');
            return AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
        }

        /// <summary>`modSetOf(packs)`：`{ digest, packs }`（packs 按 id 排序），没有可用条目时 `null`。</summary>
        public static Dictionary<string, object> ModSetOf(IEnumerable<Dictionary<string, object>> packs)
        {
            var list = (packs ?? Enumerable.Empty<Dictionary<string, object>>()).Where(IsModEntry).ToList();
            if (list.Count == 0) return null;
            list.Sort((a, b) => string.CompareOrdinal(AccountUtil.S(a, "id"), AccountUtil.S(b, "id")));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["digest"] = ModDigest(list),
                ["packs"] = list.Cast<object>().ToList(),
            };
        }

        /// <summary>
        /// `modSetDrift(pinned, loaded)`：房间钉住的那份 `[id, hash]` 与这台机器今天装着的包之间的漂移。
        /// 空摘要的一方不比（那不是「换了字节」，是「说不出是哪一份字节」）。
        /// </summary>
        public static (List<string> Missing, List<(string Id, string Was, string Now)> Changed) Drift(
            Dictionary<string, object> pinned, IEnumerable<Dictionary<string, object>> loaded)
        {
            var missing = new List<string>();
            var changed = new List<(string Id, string Was, string Now)>();
            var now = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in loaded ?? Enumerable.Empty<Dictionary<string, object>>())
            {
                if (pack == null) continue;
                string id = AccountUtil.S(pack, "id");
                string hash = AccountUtil.S(pack, "hash");
                if (IsModId(id) && hash != null) now[id] = hash;
            }
            foreach (var pack in AccountUtil.A(pinned != null && pinned.TryGetValue("packs", out var raw) ? raw : null) ?? new List<object>())
            {
                var entry = AccountUtil.D(pack);
                string id = AccountUtil.S(entry, "id");
                if (entry == null || !IsModId(id)) continue;
                string was = AccountUtil.S(entry, "hash") ?? string.Empty;
                if (!now.TryGetValue(id, out var isNow))
                {
                    missing.Add(id);
                    continue;
                }
                if (was.Length > 0 && isNow.Length > 0 && was != isNow) changed.Add((id, was, isNow));
            }
            missing.Sort(StringComparer.Ordinal);
            changed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return (missing, changed);
        }

        /// <summary>两份「房间声明的 id 列表」是不是同一份（`null` = 不声明）；两边都按 id 排好序。</summary>
        public static bool SameIds(List<string> a, List<string> b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
