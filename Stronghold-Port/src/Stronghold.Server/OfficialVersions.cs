using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>`shared/versions.js` 的一条官方版本（服务器侧的形状；注册表本体在 `VersionRegistry`）。</summary>
    internal sealed class VersionEntry
    {
        public string Id;
        public string Season;
        public string Family;
        public string Label;
        public string[] RoomModes;
        /// <summary>相对 `data/` 的目录；默认版本是空串（`data/*.json` 本身就是它）。</summary>
        public string Dir;
    }

    /// <summary>
    /// `shared/versions.js` 的注册表：这个重制版能玩的官方版本。默认版本是代码常量，不是服务器设置 ——
    /// 没有版本的数据、房间与日志仍然指 act2autochess。
    /// </summary>
    internal static class OfficialVersions
    {
        /// <summary>`DEFAULT_VERSION`：没有版本号的一切都指第二期下半（act2autochess V2_2）。</summary>
        public const string DefaultVersion = VersionRegistry.DEFAULT_VERSION;
        /// <summary>`LOBBY_DEFAULT_VERSION`：大厅默认预选（规程·序列Ⅰ）；服务器设置可覆盖。</summary>
        public const string LobbyDefaultVersion = VersionRegistry.LOBBY_DEFAULT_VERSION;

        /// <summary>注册表本体来自 shared 层（`VersionRegistry`），这里只换成服务器侧的只读形状。</summary>
        public static readonly VersionEntry[] Versions = VersionRegistry.VERSIONS
            .Select(v => new VersionEntry
            {
                Id = v.id, Season = v.season, Family = v.family, Label = v.label,
                RoomModes = v.roomModes.ToArray(), Dir = v.dir,
            }).ToArray();

        public static VersionEntry ById(string id)
        {
            var v = VersionRegistry.VersionById(id);
            return v == null ? null : Versions.FirstOrDefault(e => e.Id == v.id);
        }

        /// <summary>`versionSlug`：目录的最后一段；默认版本就是 id。</summary>
        public static string Slug(VersionEntry entry)
        {
            if (entry == null) return null;
            if (string.IsNullOrEmpty(entry.Dir)) return entry.Id;
            var parts = entry.Dir.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[parts.Length - 1] : entry.Id;
        }

        /// <summary>`versionDataDir`：默认版本是 data 根本身，其它版本是 data/&lt;entry.dir&gt;。</summary>
        public static string VersionDataDir(string dataRoot, string id)
        {
            var entry = ById(id);
            if (entry == null) return null;
            if (string.IsNullOrEmpty(entry.Dir)) return dataRoot;
            var parts = new List<string> { dataRoot };
            parts.AddRange(entry.Dir.Split('/', StringSplitOptions.RemoveEmptyEntries));
            return Path.Combine(parts.ToArray());
        }

        /// <summary>
        /// `http/config.js versionsFrom` 的 C# 那一半：`SP_VERSIONS`（逗号分隔 / `all` / 空 = 全部，registry 顺序）
        /// 与 `SP_VERSION_DEFAULT`。未知 id 警告后丢掉；一个都不剩时保留默认版本；默认不在启用集里时退回第一个。
        /// </summary>
        public static List<string> EnabledFromEnv(out string defaultId)
        {
            string rawList = (Environment.GetEnvironmentVariable("SP_VERSIONS") ?? string.Empty).Trim();
            List<string> wanted;
            if (rawList.Length == 0 || rawList.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                wanted = Versions.Select(v => v.Id).ToList();
            }
            else
            {
                wanted = new List<string>();
                foreach (var raw in rawList.Split(','))
                {
                    string id = raw.Trim();
                    if (id.Length == 0) continue;
                    if (ById(id) == null)
                    {
                        Console.Error.WriteLine("[versions] unknown version \"" + id + "\" ignored (shared/versions.js lists "
                            + string.Join(", ", Versions.Select(v => v.Id)) + ")");
                    }
                    else if (!wanted.Contains(id))
                    {
                        wanted.Add(id);
                    }
                }
            }
            if (wanted.Count == 0)
            {
                Console.Error.WriteLine("[versions] no known version enabled, keeping " + DefaultVersion);
                wanted.Add(DefaultVersion);
            }
            var enabled = Versions.Select(v => v.Id).Where(id => wanted.Contains(id)).ToList();

            string envDefault = (Environment.GetEnvironmentVariable("SP_VERSION_DEFAULT") ?? string.Empty).Trim();
            string def = envDefault.Length > 0
                ? envDefault
                : (enabled.Contains(LobbyDefaultVersion) ? LobbyDefaultVersion
                    : enabled.Contains(DefaultVersion) ? DefaultVersion : enabled[0]);
            if (!enabled.Contains(def))
            {
                Console.Error.WriteLine("[versions] default version \"" + def + "\" is not enabled, using " + enabled[0]);
                def = enabled[0];
            }
            defaultId = def;
            return enabled;
        }
    }
}
