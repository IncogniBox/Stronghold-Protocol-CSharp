using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/versions.js` 的本批子集：这台服务器启用的官方版本、每版本自己的 `cs`，以及
    /// `/data/versions/&lt;slug&gt;/` 与 `/cs/&lt;cs16&gt;/` 的服务面。房间/大厅的版本逻辑（room.version、
    /// welcome.versions、版本投票、版本 match host）留到 P1b。
    /// </summary>
    internal sealed class VersionSets
    {
        internal readonly struct ServedFile
        {
            public readonly byte[] Body;
            public readonly string Sha;
            public readonly string Type;
            public ServedFile(byte[] body, string sha, string type) { Body = body; Sha = sha; Type = type; }
        }

        const string JsonType = "application/json; charset=utf-8";

        /// <summary>`VERSION_DATA_FILES`：`DATA_FILES` 去掉 assets —— 版本目录必须齐的 15 个文件。</summary>
        static readonly string[] RequiredDataFiles =
        {
            "config", "chess", "bonds", "garrisons", "items", "bands", "effects", "choices",
            "enemies", "factions", "waves", "stages", "bosses", "tokens", "backups",
        };
        static readonly HashSet<string> PresentationData = new HashSet<string>(StringComparer.Ordinal)
        {
            "assets", "local-assets", "local-fx", "emotes",
        };

        /// <summary>`modeInfoOf` 的一条：一个官方模式（`SINGLE` / `MULTI`），按 sortId 排序。</summary>
        internal sealed class VersionMode
        {
            public string Id;
            public string Type;
            public string Difficulty;
            public string Name;
            public string Code;
            public double SortId;
        }

        sealed class Other
        {
            public VersionEntry Entry;
            public string Dir;
            public string Slug;
            public string DataUrl;
            public SimContent Content;
            public HashSet<string> Modes;
            public List<VersionMode> ModeInfo;
            public bool Failed;
            public Dictionary<string, object> Data;
            public byte[] BoundsBytes;
            public byte[] IndexBytes;
        }

        readonly SimContent _vanilla;
        readonly Dictionary<string, object> _defaultData;
        readonly Dictionary<string, Other> _others = new(StringComparer.Ordinal);
        readonly Dictionary<string, string> _byCs = new(StringComparer.Ordinal);
        readonly List<string> _ids;
        readonly string _defaultId;

        public VersionSets(string appDir, SimContent vanilla, Dictionary<string, object> defaultData,
            List<string> enabled, string defaultId)
        {
            _vanilla = vanilla;
            _defaultData = defaultData;
            string dataRoot = Path.Combine(appDir, "data");
            foreach (var id in enabled)
            {
                if (id == OfficialVersions.DefaultVersion) continue;
                var entry = OfficialVersions.ById(id);
                if (entry == null) continue;
                string dir = OfficialVersions.VersionDataDir(dataRoot, id);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    Console.Error.WriteLine("[versions] " + id + " disabled: no data directory " + dir);
                    continue;
                }
                Dictionary<string, object> config;
                try
                {
                    config = Stronghold.Sim.Json.Parse(File.ReadAllText(Path.Combine(dir, "config.json"))) as Dictionary<string, object>;
                    if (config == null) throw new InvalidDataException("config.json is not an object");
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine("[versions] " + id + " disabled: cannot read "
                        + Path.Combine(dir, "config.json") + " (" + e.Message + ")");
                    continue;
                }
                var configModes = ConfigModes(config);
                var modeInfo = ModeInfoOf(config);
                string slug = OfficialVersions.Slug(entry);
                string dataUrl = "/data/versions/" + slug + "/";
                var content = SimContent.ComputeVersion(vanilla, dir, dataUrl, id, vanilla.AppVersion);
                if (content == null)
                {
                    Console.Error.WriteLine("[versions] " + id + " disabled: no data file in " + dir);
                    continue;
                }
                var missing = RequiredDataFiles.Where(f => !File.Exists(Path.Combine(dir, f + ".json"))).ToList();
                if (missing.Count > 0)
                {
                    Console.Error.WriteLine("[versions] " + id + " disabled: "
                        + string.Join(", ", missing.Select(f => f + ".json")) + " missing in " + dir);
                    continue;
                }
                _others[id] = new Other
                {
                    Entry = entry,
                    Dir = dir,
                    Slug = slug,
                    DataUrl = dataUrl,
                    Content = content,
                    Modes = configModes,
                    ModeInfo = modeInfo,
                };
            }

            _ids = enabled.Where(id => id == OfficialVersions.DefaultVersion || _others.ContainsKey(id)).ToList();
            if (_ids.Count == 0) _ids.Add(OfficialVersions.DefaultVersion);
            _defaultId = _ids.Contains(defaultId) ? defaultId : _ids[0];
            if (_defaultId != defaultId)
                Console.Error.WriteLine("[versions] default version \"" + defaultId + "\" is not available, using " + _defaultId);
            foreach (var kv in _others) _byCs[kv.Value.Content.Cs] = kv.Key;
        }

        public IReadOnlyList<string> Ids => _ids;
        public string DefaultId => _defaultId;
        public List<string> NonDefault => _ids.Where(id => id != OfficialVersions.DefaultVersion).ToList();
        public bool IsEnabled(string id) => id != null && _ids.Contains(id);

        /// <summary>启用且可玩：默认版本恒可玩；其它版本的数据能加载（加载失败会记住）。</summary>
        public bool Available(string id)
        {
            if (!IsEnabled(id)) return false;
            return id == OfficialVersions.DefaultVersion || LoadData(_others[id]) != null;
        }

        public string CsOf(string id)
        {
            if (!IsEnabled(id)) return null;
            return id == OfficialVersions.DefaultVersion ? _vanilla.Cs : _others[id].Content.Cs;
        }

        public string IdOfCs(string cs)
        {
            if (string.IsNullOrEmpty(cs)) return null;
            if (cs == _vanilla.Cs && _ids.Contains(OfficialVersions.DefaultVersion)) return OfficialVersions.DefaultVersion;
            return _byCs.TryGetValue(cs, out var id) ? id : null;
        }

        /// <summary>一个版本的数据：默认版本是服务器自己的那一份，其它版本懒加载（失败记住并返回 null）。</summary>
        public Dictionary<string, object> Data(string id)
        {
            if (!IsEnabled(id)) return null;
            return id == OfficialVersions.DefaultVersion ? _defaultData : LoadData(_others[id]);
        }

        /// <summary>
        /// `welcome.versions`：启用的版本 `{ id, cs, family, label, roomModes, default? }`；只有默认 act2 时返回 null
        /// （welcome 不带这一格）。加载失败的版本不列。
        /// </summary>
        public List<object> Welcome()
        {
            var live = _ids.Where(id =>
            {
                if (id == OfficialVersions.DefaultVersion) return true;
                return !(_others.TryGetValue(id, out var other) && other.Failed);
            }).ToList();
            if (live.Count == 1 && live[0] == OfficialVersions.DefaultVersion) return null;
            string shownDef = live.Contains(_defaultId) ? _defaultId
                : live.Contains(OfficialVersions.DefaultVersion) ? OfficialVersions.DefaultVersion : live[0];
            var rows = new List<object>();
            foreach (var id in live)
            {
                var entry = OfficialVersions.ById(id);
                var row = KitShared.M(
                    "id", id,
                    "cs", CsOf(id),
                    "family", entry.Family,
                    "label", entry.Label,
                    "roomModes", entry.RoomModes.Cast<object>().ToList());
                if (id == shownDef) row["default"] = true;
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// `versions.offered`：这个版本对一种房间形态提供的难度（`DIFFICULTIES` 顺序）。默认版本 = 全部；
        /// 其它版本按 config.modes 的官方模式判，laddered（规程 solo）按“至少有一个该难度的模式”判。
        /// </summary>
        public List<string> Offered(string id, string roomMode)
        {
            if (!IsEnabled(id)) return new List<string>();
            if (id == OfficialVersions.DefaultVersion) return new List<string>(ProtocolC2S.DIFFICULTIES);
            var entry = OfficialVersions.ById(id);
            if (entry == null || !entry.RoomModes.Contains(roomMode)) return new List<string>();
            var modes = ModesOf(id, roomMode);
            if (modes.Count == 0) return new List<string>();
            if (Laddered(id, roomMode))
                return ProtocolC2S.DIFFICULTIES.Where(d => modes.Any(m => m.Difficulty == d)).ToList();
            var ids = _others[id].Modes;
            return ProtocolC2S.DIFFICULTIES.Where(d => ids.Contains(LobbyInfo.ModeIdFor(roomMode, d))).ToList();
        }

        /// <summary>`versions.modesOf`：这个版本对一种房间形态的官方模式（sortId 顺序）。</summary>
        public List<VersionMode> ModesOf(string id, string roomMode)
        {
            if (!IsEnabled(id)) return new List<VersionMode>();
            string type = roomMode == "solo" ? "SINGLE" : roomMode == "coop" ? "MULTI" : null;
            if (type == null) return new List<VersionMode>();
            List<VersionMode> all;
            if (id == OfficialVersions.DefaultVersion)
            {
                all = ModeInfoOf(_defaultData);
            }
            else
            {
                var entry = OfficialVersions.ById(id);
                if (entry == null || !entry.RoomModes.Contains(roomMode)) return new List<VersionMode>();
                all = _others[id].ModeInfo;
            }
            return all.Where(m => m.Type == type).ToList();
        }

        /// <summary>
        /// `versions.laddered`：这种房间形态的模式比“每个难度一个”更多（规程 solo 的 1–20 与极速模拟）；
        /// 这样的房间保留自己的官方模式 id。
        /// </summary>
        public bool Laddered(string id, string roomMode)
            => ModesOf(id, roomMode).Any(m => m.Id != LobbyInfo.ModeIdFor(roomMode, m.Difficulty ?? string.Empty));

        /// <summary>`versions.content`：非默认版本的房间内容基座；默认版本返回 null（房间帧保持原样）。</summary>
        public Dictionary<string, object> Content(string id)
        {
            if (!IsEnabled(id) || id == OfficialVersions.DefaultVersion) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cs"] = CsOf(id),
                ["vanilla"] = true,
                ["version"] = id,
                ["plugins"] = new List<object>(),
            };
        }

        /// <summary>`versions.contentIndex(id)`：版本基座的 index 体（含 bounds 覆盖），供内容集构建器做版本基座。</summary>
        public Dictionary<string, object> IndexBodyOf(string id)
        {
            if (id == OfficialVersions.DefaultVersion || !_others.TryGetValue(id, out var other)) return null;
            var bytes = IndexOf(other);
            if (bytes == null) return null;
            return Stronghold.Sim.Json.Parse(Encoding.UTF8.GetString(bytes)) as Dictionary<string, object>;
        }

        /// <summary>启用版本的数据目录（内容集构建器按版本组合时读它）；默认版本 / 未知 = null。</summary>
        public string DataDirOf(string id)
            => id != OfficialVersions.DefaultVersion && _others.TryGetValue(id, out var other) ? other.Dir : null;

        /// <summary>启用版本的数据 URL 前缀（`/data/versions/&lt;slug&gt;/`）；默认版本 / 未知 = null。</summary>
        public string DataUrlOf(string id)
            => id != OfficialVersions.DefaultVersion && _others.TryGetValue(id, out var other) ? other.DataUrl : null;

        /// <summary>`versions.file`：启用版本的 `/cs/&lt;cs16&gt;/index.json` 与 `bounds/official.json`，否则 null。</summary>
        public ServedFile? VersionFile(string cs16, string rel)
        {
            var other = _others.Values.FirstOrDefault(v => Identity.CsUrlPart(v.Content.Cs) == cs16);
            if (other == null) return null;
            if (rel == "index.json")
            {
                var body = IndexOf(other);
                return body == null ? (ServedFile?)null : new ServedFile(body, Sha256Hex(body), JsonType);
            }
            if (rel == "bounds/official.json")
            {
                if (!BoundsOf(other)) return null;
                return new ServedFile(other.BoundsBytes, Sha256Hex(other.BoundsBytes), JsonType);
            }
            return null;
        }

        /// <summary>启用版本的绝对数据目录（`static.js` 的 `versions.servedDirs()`）。</summary>
        public List<string> ServedDirs() => _others.Values.Select(v => Path.GetFullPath(v.Dir)).ToList();

        /// <summary>`/data/versions/` 下的这个绝对路径是否属于一个启用版本的目录。</summary>
        public bool ServesFile(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath)) return false;
            string full;
            try { full = Path.GetFullPath(absolutePath); }
            catch { return false; }
            return _others.Values.Any(v => IsUnder(v.Dir, full));
        }

        public Dictionary<string, object> Stats() => new(StringComparer.Ordinal)
        {
            ["enabled"] = _ids.Cast<object>().ToList(),
            ["default"] = _defaultId,
            ["loaded"] = (double)_others.Values.Count(v => v.Data != null),
        };

        Dictionary<string, object> LoadData(Other other)
        {
            if (other.Failed) return null;
            if (other.Data != null) return other.Data;
            var data = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(other.Dir, "*.json", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (PresentationData.Contains(name)) continue;
                try { data[name] = Stronghold.Sim.Json.Parse(File.ReadAllText(file)); }
                catch (Exception e)
                {
                    Console.Error.WriteLine("[versions] " + other.Entry.Id + " skipping " + Path.GetFileName(file)
                        + ": " + e.Message);
                }
            }
            var missing = RequiredDataFiles.Where(f => !data.ContainsKey(f)).ToList();
            if (missing.Count > 0)
            {
                other.Failed = true;
                Console.Error.WriteLine("[versions] " + other.Entry.Id + " data failed to load from " + other.Dir
                    + " — unavailable until the server restarts (" + string.Join(", ", missing) + ")");
                return null;
            }
            other.Data = data;
            Console.WriteLine("[versions] " + other.Entry.Id + " data loaded (" + data.Count + " files)");
            return data;
        }

        bool BoundsOf(Other other)
        {
            if (other.BoundsBytes != null) return true;
            var data = LoadData(other);
            if (data == null) return false;
            var snapshot = OfficialBounds.Remember(data);
            other.BoundsBytes = Encoding.UTF8.GetBytes(Identity.CanonicalJson(OfficialBounds.Export(snapshot)));
            return true;
        }

        byte[] IndexOf(Other other)
        {
            if (other.IndexBytes != null) return other.IndexBytes;
            if (!BoundsOf(other)) return null;
            string cs16 = Identity.CsUrlPart(other.Content.Cs);
            var body = other.Content.IndexBody((
                "/cs/" + cs16 + "/bounds/official.json",
                Sha256Hex(other.BoundsBytes),
                other.BoundsBytes.Length));
            other.IndexBytes = Encoding.UTF8.GetBytes(Wire.Stringify(body));
            return other.IndexBytes;
        }

        static HashSet<string> ConfigModes(Dictionary<string, object> config)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (config != null && config.TryGetValue("modes", out var raw) && raw is Dictionary<string, object> modes)
                foreach (var key in modes.Keys) set.Add(key);
            return set;
        }

        /// <summary>`server/versions.js modeInfoOf`：`SINGLE` / `MULTI` 模式，按 sortId 再按 id 排序。</summary>
        static List<VersionMode> ModeInfoOf(Dictionary<string, object> config)
        {
            var list = new List<VersionMode>();
            var modes = config != null && config.TryGetValue("modes", out var raw)
                ? raw as Dictionary<string, object> : null;
            if (modes == null) return list;
            foreach (var kv in modes)
            {
                var mode = kv.Value as Dictionary<string, object>;
                if (mode == null) continue;
                string type = Wire.Str(Wire.Get(mode, "type"));
                if (type != "SINGLE" && type != "MULTI") continue;
                list.Add(new VersionMode
                {
                    Id = kv.Key,
                    Type = type,
                    Difficulty = Wire.Str(Wire.Get(mode, "difficulty")) ?? string.Empty,
                    Name = Wire.Str(Wire.Get(mode, "name")),
                    Code = Wire.Str(Wire.Get(mode, "code")) ?? string.Empty,
                    SortId = Wire.Get(mode, "sortId") is double sortId ? sortId : 0,
                });
            }
            list.Sort((a, b) =>
            {
                int bySort = a.SortId.CompareTo(b.SortId);
                return bySort != 0 ? bySort : string.CompareOrdinal(a.Id, b.Id);
            });
            return list;
        }

        static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        static bool IsUnder(string root, string path)
        {
            string r = Path.GetFullPath(root);
            string p = Path.GetFullPath(path);
            return p.Equals(r, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
