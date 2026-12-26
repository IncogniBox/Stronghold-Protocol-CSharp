// Stronghold.Sim / VersionRegistry.cs
//
// 逐行移植自上游 0.4 `shared/versions.js`：官方版本注册表与纯函数
//   * VERSIONS / DEFAULT_VERSION / LOBBY_DEFAULT_VERSION；
//   * versionById / versionSlug / versionOfData；
//   * officialModeId（config.modes 的官方模式解析，含规程的分级天梯）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`OfficialVersion`：一个官方版本（`@<versionInfoDict id>` 的子版本单独一条）。</summary>
    public sealed class OfficialVersion
    {
        public string id;
        public string season;
        /// <summary>'covenant'（盟约）或 'regulation'（规程）。</summary>
        public string family;
        /// <summary>i18n msgid（维护者按时期的命名，如「第二期下半」）。</summary>
        public string label;
        public IReadOnlyList<string> roomModes;
        public string dir;
    }

    public static class VersionRegistry
    {
        /// <summary>没有版本号的记录一律指这个版本（第二期下半：act2autochess V2_2）。</summary>
        public const string DEFAULT_VERSION = "act2autochess";
        /// <summary>服务器在大厅预选的版本（第三期下半）；不是 DEFAULT_VERSION。</summary>
        public const string LOBBY_DEFAULT_VERSION = "act3autochess@V3_1_1";

        public static readonly IReadOnlyList<OfficialVersion> VERSIONS = new List<OfficialVersion>
        {
            V("act2autochess", "act2autochess", "covenant", "第二期下半", ""),
            V("act2autochess@V2_1", "act2autochess", "covenant", "第二期上半", "versions/act2autochess-v2_1/"),
            V("act1autochess", "act1autochess", "covenant", "第一期下半", "versions/act1autochess/"),
            V("act1autochess@V1_1", "act1autochess", "covenant", "第一期上半", "versions/act1autochess-v1_1/"),
            V("act3autochess@V3_1", "act3autochess", "regulation", "第三期上半", "versions/act3autochess-v3_1/"),
            V("act3autochess@V3_1_1", "act3autochess", "regulation", "第三期下半", "versions/act3autochess-v3_1_1/"),
            V("act3autochess@V3_1_stardust", "act3autochess", "regulation", "规程·序列Ⅰ（重返星尘）", "versions/stardust-1/"),
        };

        static OfficialVersion V(string id, string season, string family, string label, string dir)
            => new OfficialVersion
            {
                id = id, season = season, family = family, label = label,
                roomModes = new List<string> { "solo", "coop" }, dir = dir,
            };

        /// <summary>`versionById(id)`：注册表里的那一项；不是已知 id 时 null。</summary>
        public static OfficialVersion VersionById(object id)
        {
            if (!(id is string s)) return null;
            return VERSIONS.FirstOrDefault(v => v.id == s);
        }

        /// <summary>`versionSlug(entry)`：目录的最后一段，默认版本用 id。</summary>
        public static string VersionSlug(OfficialVersion entry)
        {
            if (entry == null) return null;
            if (string.IsNullOrEmpty(entry.dir)) return entry.id;
            var parts = entry.dir.Split('/').Where(p => p.Length > 0).ToList();
            return parts.Count > 0 ? parts[parts.Count - 1] : entry.id;
        }

        /// <summary>`versionOfData(data)`：`config.version.id`（非默认构建）否则默认版本。</summary>
        public static string VersionOfData(Dictionary<string, object> data)
        {
            var conf = KitShared.Get(data, "config") as Dictionary<string, object>;
            var ver = KitShared.Get(conf, "version") as Dictionary<string, object>;
            var id = KitShared.Get(ver, "id");
            return id is string s ? s : DEFAULT_VERSION;
        }

        /// <summary>
        /// `officialModeId(config, roomMode, difficultyOrId)`：config.modes 里的官方模式；有同 id 同类型的就直接用，
        /// 规程这类一个难度多个模式（天梯）时返回第一个同难度的模式，否则按 `mode_<type>_<difficulty>`。
        /// </summary>
        public static string OfficialModeId(Dictionary<string, object> config, string roomMode, object difficultyOrId)
        {
            var modes = KitShared.Get(config, "modes") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string type = roomMode == "solo" ? "SINGLE" : "MULTI";
            string key = difficultyOrId is string s ? s : (difficultyOrId == null ? "null" : Convert.ToString(
                difficultyOrId, System.Globalization.CultureInfo.InvariantCulture));
            var direct = modes.TryGetValue(key, out var dv) ? dv as Dictionary<string, object> : null;
            if (direct != null && Equals(KitShared.Get(direct, "type"), type)) return key;
            string plain = LobbyInfo.ModeIdFor(roomMode, key);
            var list = modes
                .Where(kv => kv.Value is Dictionary<string, object> m && Equals(KitShared.Get(m, "type"), type))
                .Select(kv => (id: kv.Key, m: (Dictionary<string, object>)kv.Value))
                .OrderBy(x => KitShared.Num(KitShared.Get(x.m, "sortId"), 0))
                .ThenBy(x => x.id, StringComparer.Ordinal)
                .ToList();
            bool laddered = list.Any(x => x.id != LobbyInfo.ModeIdFor(roomMode, KitShared.Get(x.m, "difficulty") as string));
            if (!laddered && modes.TryGetValue(plain, out var pv) && pv is Dictionary<string, object> pm
                && Equals(KitShared.Get(pm, "type"), type))
                return plain;
            string upper = key.ToUpperInvariant();
            var hit = list.FirstOrDefault(x => Equals(KitShared.Get(x.m, "difficulty"), upper));
            return hit.m != null ? hit.id : null;
        }
    }
}
