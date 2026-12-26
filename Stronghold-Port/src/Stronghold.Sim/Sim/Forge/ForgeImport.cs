// Stronghold.Sim / Forge/ForgeImport.cs
//
// 逐行移植自原工程 server/plugins/forgeImport.js 的**输入层与纯工具层**（第 667 批，forge 第一批）：
//   * `ForgeImportError` / `stableJson` / `forgeIdToPluginId` / `rangeOk` / `fit` / `fitPrefix` / `allocateIds`；
//   * 名字与大小规则：`unsafeZipName` / `noteCase` / `assertNoPrefixClash` / `assertNameSet` / `assertSafeNames`；
//   * zip：`findEocd` / `readZipEntries` / `inflateCapped` / `readUntrustedZip` / `stripWrapper`；
//   * JSON：`assertSafeKeys` / `readJsonBuf`；
//   * 素材与文本：`lookup` / `destOf` / `takeMedia` / `setAt` / `textOf` / `sliceChars` / `scrubNotice` /
//     `noticeDoc` / `touchNotice` / `acceptNotice` / `announcementFrom` / `creditsFrom` / `themeDrop`；
//   * 其余纯函数：`semverOf` / `slug` / `namespaced` / `loadTableFile` / `asMap` / `sameJson` /
//     `containsOversizedNumber` / `leafOps` / `finiteStats` / `numbersPastBound` / `skillBody` / `mergeOnto` /
//     `oneDefaultSkill` / `skillDiffText` / `alignChessSkills` / `gridOf` / `formRank` / `formOrder`。
// `planForgeImport`（报告主体）与 `importForge`（写盘）在后续批次；目录读取（fs 走查）留在 Server 侧。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`new ForgeImportError(code, detail)`（原工程同名类）。</summary>
    public sealed class ForgeImportError : Exception
    {
        public readonly string Code;
        public readonly string Detail;
        public ForgeImportError(string code, string detail) : base(detail)
        {
            Code = code;
            Detail = detail;
        }
    }

    /// <summary>有序的文件表（JS 的 `Map&lt;string, Buffer&gt;`；顺序就是插入顺序）。</summary>
    public sealed class ForgeFiles
    {
        readonly List<string> _order = new List<string>();
        readonly Dictionary<string, byte[]> _map = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public int Count => _order.Count;
        public bool Has(string name) => name != null && _map.ContainsKey(name);
        public byte[] Get(string name) => name != null && _map.TryGetValue(name, out var v) ? v : null;
        public IEnumerable<string> Keys() => _order;
        public IEnumerable<KeyValuePair<string, byte[]>> Entries()
        {
            foreach (var k in _order) yield return new KeyValuePair<string, byte[]>(k, _map[k]);
        }
        public bool Set(string name, byte[] data)
        {
            if (_map.ContainsKey(name)) { _map[name] = data; return false; }
            _order.Add(name); _map[name] = data; return true;
        }
        public bool Delete(string name)
        {
            if (!_map.Remove(name)) return false;
            _order.Remove(name);
            return true;
        }
    }

    public static partial class ForgeImport
    {
        static readonly HashSet<string> DANGER_KEYS = new HashSet<string>(StringComparer.Ordinal)
        { "__proto__", "constructor", "prototype" };
        static readonly HashSet<string> INDEX_MERGE_ARRAYS = new HashSet<string>(StringComparer.Ordinal)
        { "talents", "talentsBase" };
        static readonly string[] STAT_KEYS =
        {
            "maxHp", "atk", "def", "res", "cost", "blockCnt", "bat", "aspd", "respawnTime", "spRecovery",
            "hpRecoveryPerSec", "moveSpeed", "tauntLevel", "massLevel", "deployLimit", "deckStack",
        };
        static readonly HashSet<string> IMAGE_EXT = new HashSet<string>(StringComparer.Ordinal) { ".png", ".jpg", ".webp" };
        static readonly HashSet<string> AUDIO_EXT = new HashSet<string>(StringComparer.Ordinal) { ".mp3", ".ogg" };
        static readonly Regex RANGE_TOKEN = new Regex(
            "^(\\*|x|(\\^|~|>=|<=|>|<|=)?v?\\d+(\\.(\\d+|[xX*]))?(\\.(\\d+|[xX*]))?)$",
            RegexOptions.CultureInvariant);
        static readonly Regex SEMVER = new Regex(
            "^(0|[1-9]\\d*)\\.(0|[1-9]\\d*)\\.(0|[1-9]\\d*)(-[0-9A-Za-z-]+(\\.[0-9A-Za-z-]+)*)?$",
            RegexOptions.CultureInvariant);
        static readonly Regex FORM_RANK_INT = new Regex("^-?\\d+$", RegexOptions.CultureInvariant);
        static readonly Regex UNSAFE_DRIVE = new Regex("^[A-Za-z]:", RegexOptions.CultureInvariant);
        static readonly Regex CONTROL_RE = new Regex("[\\u0000-\\u0008\\u000B\\u000C\\u000E-\\u001F\\u007F]",
            RegexOptions.CultureInvariant);
        static readonly Regex NOTICE_NEWLINES = new Regex("[\\r\\n]+", RegexOptions.CultureInvariant);
        static readonly Regex NOTICE_SPACES = new Regex("[ \\t]+", RegexOptions.CultureInvariant);

        /// <summary>[ASSUMED] 原始 zip 字节（含头）的上限：解压上限 + 64 KiB 的中央目录余量。</summary>
        static double ZipRawMax => Manifests.PLUGIN_MAX_BYTES + 64 * 1024;

        static double Limit(string key) => Num(Manifests.PLUGIN_LIMITS[key]);
        static double Num(object v) => v is double d ? d : v is int i ? i : 0;

        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Has(Dictionary<string, object> o, string k) => o != null && o.ContainsKey(k);
        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static bool Truthy(object v) => Json.Truthy(v);

        static ForgeImportError Fail(string code, string detail) => new ForgeImportError(code, detail);

        static string JsStr(object v, int max = -1)
        {
            string s = v is string str ? str
                : v is double d ? GameLogicShared.JsNum(d)
                : v is bool b ? (b ? "true" : "false")
                : v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
            return max >= 0 && s.Length > max ? s.Substring(0, max) : s;
        }

        static string Slice80(string s) => s == null ? "" : s.Length > 80 ? s.Substring(0, 80) : s;
        static string TrimTrailingDashes(string s)
        {
            int i = s.Length;
            while (i > 0 && s[i - 1] == '-') i--;
            return s.Substring(0, i);
        }

        // ---- 纯工具 ---------------------------------------------------------------------------------

        /// <summary>`stableJson(value)`：对象键递归排序（数组保持顺序），只为字节稳定。</summary>
        public static object StableJson(object value)
        {
            if (value is List<object> list) return list.Select(StableJson).ToList();
            if (!IsObj(value)) return value;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in ((Dictionary<string, object>)value).Keys.OrderBy(x => x, StringComparer.Ordinal))
                outp[k] = StableJson(((Dictionary<string, object>)value)[k]);
            return outp;
        }

        /// <summary>`forgeIdToPluginId(raw)`：小写、`_`→`-`、其它串→一个 `-`，再按插件 id 规则裁决。</summary>
        public static string ForgeIdToPluginId(object raw)
        {
            string s = (JsStr(raw)).Trim().ToLowerInvariant();
            s = s.Replace('_', '-');
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-') sb.Append(ch);
                else sb.Append('-');
            }
            s = Regex.Replace(sb.ToString(), "-+", "-");
            s = TrimTrailingDashes(s.TrimStart('-'));
            return Manifests.IsPluginId(s) ? s : null;
        }

        /// <summary>`rangeOk(v)`：`*` 或空格分隔的版本记号，每个不超过 60 字。</summary>
        public static bool RangeOk(object v)
        {
            if (Equals(v, "*")) return true;
            if (!(v is string s) || s.Trim().Length == 0 || s.Length > 60) return false;
            return s.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .All(t => RANGE_TOKEN.IsMatch(t));
        }

        static string Fit(string baseId, string suffix)
        {
            int room = 32 - suffix.Length;
            if (room < 2) return null;
            string stem = TrimTrailingDashes(baseId.Length > room ? baseId.Substring(0, room) : baseId);
            if (stem.Length < 2) return null;
            string id = stem + suffix;
            return Manifests.IsPluginId(id) ? id : null;
        }

        static string FitPrefix(string prefix, string baseId)
        {
            string joined = prefix + baseId;
            string id = TrimTrailingDashes(joined.Length > 32 ? joined.Substring(0, 32) : joined);
            return id.Length > prefix.Length && Manifests.IsPluginId(id) ? id : null;
        }

        public sealed class AllocateResult
        {
            public string error;
            public Dictionary<string, string> ids;
            public string primary;
        }

        /// <summary>`allocateIds(base, roles, primaryName)`。</summary>
        public static AllocateResult AllocateIds(string baseId, IList<string> roles, string primaryName)
        {
            string primary = roles.Contains("content") ? "content" : roles.Contains("cosmetic") ? "cosmetic" : roles[0];
            if (!string.IsNullOrEmpty(primaryName) && !Manifests.IsPluginId(primaryName))
                return new AllocateResult { error = "\"" + primaryName + "\" is not a plugin id" };
            var used = new HashSet<string>(StringComparer.Ordinal);
            string Take(string want)
            {
                string id = want;
                int n = 2;
                while (string.IsNullOrEmpty(id) || !Manifests.IsPluginId(id) || used.Contains(id))
                {
                    string tail = "-" + n++;
                    string basis = string.IsNullOrEmpty(want) ? baseId : want;
                    int room = 32 - tail.Length;
                    string stem = TrimTrailingDashes(basis.Length > room ? basis.Substring(0, room) : basis);
                    id = stem + tail;
                    if (n > 80) return null;
                }
                used.Add(id);
                return id;
            }
            var ids = new Dictionary<string, string>(StringComparer.Ordinal);
            ids[primary] = Take(string.IsNullOrEmpty(primaryName) ? baseId : primaryName);
            foreach (var role in roles)
            {
                if (ids.ContainsKey(role)) continue;
                if (role == "script")
                {
                    string stem = string.IsNullOrEmpty(primaryName) ? baseId : primaryName;
                    string id = null;
                    foreach (var prefix in new[] { "kits-", "forge-kits-", "kits2-" })
                    {
                        var candidates = new[] { FitPrefix(prefix, stem), FitPrefix(prefix, baseId) };
                        foreach (var want in candidates)
                            if (!string.IsNullOrEmpty(want) && !used.Contains(want)
                                && !ids.Values.Any(other => DataUtils.NamespaceCollides(other, want)))
                            { id = want; break; }
                        if (id != null) break;
                    }
                    if (id == null) return new AllocateResult { error = "no plugin id left for " + role };
                    used.Add(id);
                    ids[role] = id;
                    continue;
                }
                string suffix = "-x";
                if (role == "cosmetic") suffix = "-look";
                else if (role.StartsWith("ui:", StringComparison.Ordinal)) suffix = "-" + role.Substring(3).Replace('.', '-');
                else if (role.StartsWith("lang:", StringComparison.Ordinal)) suffix = "-" + role.Substring(5).ToLowerInvariant();
                string basisName = string.IsNullOrEmpty(primaryName) ? baseId : primaryName;
                string made = Take(Fit(basisName, suffix) ?? Fit(baseId, suffix));
                if (made == null) return new AllocateResult { error = "no plugin id left for " + role };
                ids[role] = made;
            }
            return new AllocateResult { ids = ids, primary = primary };
        }

        /// <summary>`unsafeZipName(name)`：绝对路径 / 穿越 / 反斜杠 / 空名 / NUL → 原因；否则 null。</summary>
        public static string UnsafeZipName(object nameRaw)
        {
            if (!(nameRaw is string name) || name.Length == 0 || name.Contains('\0')) return "empty name or NUL";
            if (name.StartsWith("/", StringComparison.Ordinal) || name.StartsWith("\\", StringComparison.Ordinal)
                || UNSAFE_DRIVE.IsMatch(name)) return "absolute path";
            var parts = name.Split('/', '\\');
            if (parts.Any(p => p == ".." || p == ".")) return "path escapes the pack";
            if (name.Contains('\\')) return "backslash in the name";
            return null;
        }

        /// <summary>大小写折叠重名（`art/` 与 `art/x.png` 不同；`Art.png` 与 `art.png` 相同）。</summary>
        public static void NoteCase(Dictionary<string, string> seen, string name)
        {
            string bare = name.TrimEnd('/');
            string key = bare.ToLowerInvariant();
            if (key.Length == 0) return;
            if (seen.TryGetValue(key, out var prev) && prev != bare)
                throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": another entry differs only by case");
            seen[key] = bare;
        }

        public static void AssertNoPrefixClash(IEnumerable<string> names)
        {
            var list = names.Select(n => n.TrimEnd('/')).Where(n => n.Length > 0)
                .OrderBy(n => n, StringComparer.Ordinal).ToList();
            for (int i = 1; i < list.Count; i++)
                if (list[i].StartsWith(list[i - 1] + "/", StringComparison.Ordinal))
                    throw Fail("PLUGIN_FORGE_ZIP", list[i - 1] + ": a file path is a prefix of " + list[i]);
        }

        public static void AssertNameSet(IEnumerable<string> fileNames, IEnumerable<string> dirNames)
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var n in dirNames.Concat(fileNames)) NoteCase(seen, n);
            AssertNoPrefixClash(fileNames);
        }

        /// <summary>`assertSafeNames(files)`：调用方已读好的文件表，规则与 zip 相同。</summary>
        public static void AssertSafeNames(ForgeFiles files)
        {
            if (files == null) throw Fail("PLUGIN_FORGE_INPUT", "files are not a map");
            if (files.Count > Limit("files")) throw Fail("PLUGIN_FORGE_ZIP", "more than " + JsStr(Limit("files")) + " files");
            double total = 0;
            var names = new List<string>();
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in files.Entries())
            {
                string why = UnsafeZipName(kv.Key);
                if (why != null) throw Fail("PLUGIN_FORGE_ZIP", Slice80(kv.Key) + ": " + why);
                if (kv.Value == null) throw Fail("PLUGIN_FORGE_INPUT", Slice80(kv.Key) + ": not bytes");
                NoteCase(seen, kv.Key);
                names.Add(kv.Key);
                total += kv.Value.Length;
                if (kv.Value.Length > Manifests.PLUGIN_MAX_BYTES || total > Manifests.PLUGIN_MAX_BYTES)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(kv.Key) + ": larger than " + JsStr(Manifests.PLUGIN_MAX_BYTES) + " bytes");
            }
            AssertNoPrefixClash(names);
        }

        // ---- zip -------------------------------------------------------------------------------------

        static uint U16(byte[] b, long at)
        {
            if (at < 0 || at + 2 > b.Length) throw new IndexOutOfRangeException();
            return (uint)(b[at] | (b[at + 1] << 8));
        }

        static uint U32(byte[] b, long at)
        {
            if (at < 0 || at + 4 > b.Length) throw new IndexOutOfRangeException();
            return (uint)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24));
        }

        static readonly uint[] CRC_TABLE = BuildCrcTable();
        static uint[] BuildCrcTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        /// <summary>ZIP / PNG 的 CRC-32。</summary>
        public static uint Crc32(byte[] data)
        {
            uint c = 0xffffffffu;
            foreach (var b in data) c = CRC_TABLE[(c ^ b) & 0xff] ^ (c >> 8);
            return c ^ 0xffffffffu;
        }

        /// <summary>`findEocd(zip)`：注释长度正好落在文件末尾的那个 EOCD；不是就 -1。</summary>
        static long FindEocd(byte[] zip)
        {
            long maxBack = Math.Min(zip.Length, 22 + 0xffff);
            long start = zip.Length - maxBack;
            for (long i = zip.Length - 22; i >= start; i--)
            {
                if (U32(zip, i) != 0x06054b50) continue;
                uint commentLen = U16(zip, i + 20);
                if (i + 22 + commentLen == zip.Length) return i;
            }
            return -1;
        }

        static byte[] InflateCapped(byte[] raw, double cap)
        {
            try
            {
                using var input = new MemoryStream(raw, false);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                using var outp = new MemoryStream();
                var buf = new byte[81920];
                long total = 0;
                int read;
                while ((read = deflate.Read(buf, 0, buf.Length)) > 0)
                {
                    total += read;
                    if (total > cap)
                        throw Fail("PLUGIN_FORGE_ZIP", "uncompressed size exceeds " + JsStr(cap) + " bytes");
                    outp.Write(buf, 0, read);
                }
                return outp.ToArray();
            }
            catch (ForgeImportError) { throw; }
            catch (Exception e)
            {
                // 原版的 deflate 错误文本来自 zlib；这里保留「deflate: 」前缀，正文是 .NET 的消息（已知文案差异）。
                throw Fail("PLUGIN_FORGE_ZIP", "deflate: " + e.Message);
            }
        }

        public static ForgeFiles StripWrapper(ForgeFiles files)
        {
            if (files.Has("pack.json")) return files;
            var tops = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in files.Keys()) tops.Add(n.Split('/')[0]);
            if (tops.Count != 1) return files;
            string top = tops.First();
            if (!files.Has(top + "/pack.json")) return files;
            var outp = new ForgeFiles();
            foreach (var kv in files.Entries())
                if (kv.Key.Length > top.Length + 1) outp.Set(kv.Key.Substring(top.Length + 1), kv.Value);
            AssertNoPrefixClash(outp.Keys());
            return outp;
        }

        /// <summary>`readUntrustedZip(zip)`：中央目录名称、无链接、无穿越、大小上限，去掉单层包装目录。</summary>
        public static ForgeFiles ReadUntrustedZip(byte[] zip)
        {
            try { return ReadZipEntries(zip); }
            catch (ForgeImportError) { throw; }
            catch (Exception) { throw Fail("PLUGIN_FORGE_ZIP", "the pack could not be read"); }
        }

        static ForgeFiles ReadZipEntries(byte[] zip)
        {
            if (zip == null || zip.Length < 22) throw Fail("PLUGIN_FORGE_ZIP", "not a zip archive");
            if (zip.Length > ZipRawMax) throw Fail("PLUGIN_FORGE_ZIP", "larger than " + JsStr(ZipRawMax) + " bytes");
            long endAt = FindEocd(zip);
            if (endAt < 0) throw Fail("PLUGIN_FORGE_ZIP", "not a zip archive");
            if (endAt >= 20 && U32(zip, endAt - 20) == 0x07064b50) throw Fail("PLUGIN_FORGE_ZIP", "ZIP64 is not accepted");
            long count = U16(zip, endAt + 10);
            long cdSize = U32(zip, endAt + 12);
            long cdOff = U32(zip, endAt + 16);
            if (count == 0xffff || cdOff == 0xffffffff || cdSize == 0xffffffff)
                throw Fail("PLUGIN_FORGE_ZIP", "ZIP64 is not accepted");
            if (count > Limit("files")) throw Fail("PLUGIN_FORGE_ZIP", "more than " + JsStr(Limit("files")) + " files");
            if (cdOff > zip.Length || cdSize > zip.Length - cdOff)
                throw Fail("PLUGIN_FORGE_ZIP", "central directory is outside the file");
            var files = new ForgeFiles();
            var dirNames = new List<string>();
            long p = cdOff;
            double total = 0;
            for (long i = 0; i < count; i++)
            {
                if (p + 46 > cdOff + cdSize || U32(zip, p) != 0x02014b50)
                    throw Fail("PLUGIN_FORGE_ZIP", "broken central directory");
                uint flags = U16(zip, p + 8);
                uint method = U16(zip, p + 10);
                uint crc = U32(zip, p + 16);
                uint compSize = U32(zip, p + 20);
                uint rawSize = U32(zip, p + 24);
                int nameLen = (int)U16(zip, p + 28);
                int extraLen = (int)U16(zip, p + 30);
                int commentLen = (int)U16(zip, p + 32);
                uint external = U32(zip, p + 38);
                uint local = U32(zip, p + 42);
                if (p + 46 + nameLen + extraLen + commentLen > cdOff + cdSize)
                    throw Fail("PLUGIN_FORGE_ZIP", "broken central directory");
                string name = Encoding.UTF8.GetString(zip, (int)(p + 46), nameLen);
                long extraAt = p + 46 + nameLen;
                p += 46 + nameLen + extraLen + commentLen;
                if (extraLen > 0)
                {
                    for (long e = extraAt; e + 4 <= extraAt + extraLen;)
                    {
                        uint id = U16(zip, e);
                        uint sz = U16(zip, e + 2);
                        if (e + 4 + sz > extraAt + extraLen)
                            throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": broken extra field");
                        if (id == 0x0001) throw Fail("PLUGIN_FORGE_ZIP", "ZIP64 is not accepted");
                        e += 4 + sz;
                    }
                }
                string why = UnsafeZipName(name);
                if (why != null) throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": " + why);
                if (name.EndsWith("/", StringComparison.Ordinal)) { dirNames.Add(name); continue; }
                uint mode = (external >> 16) & 0xF000u;
                if (mode == 0xA000u) throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": symbolic link");
                if ((flags & 0x1) != 0) throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": encrypted");
                if ((flags & 0x8) != 0)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": data descriptor (size not in the header)");
                if (rawSize > Manifests.PLUGIN_MAX_BYTES || compSize > Manifests.PLUGIN_MAX_BYTES)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": larger than " + JsStr(Manifests.PLUGIN_MAX_BYTES) + " bytes");
                if (total + rawSize > Manifests.PLUGIN_MAX_BYTES)
                    throw Fail("PLUGIN_FORGE_ZIP", "more than " + JsStr(Manifests.PLUGIN_MAX_BYTES) + " bytes uncompressed");
                if (local + 30 > zip.Length || U32(zip, local) != 0x04034b50)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": broken local header");
                uint lMethod = U16(zip, local + 8);
                uint lCrc = U32(zip, local + 14);
                uint lComp = U32(zip, local + 18);
                uint lRaw = U32(zip, local + 22);
                int lName = (int)U16(zip, local + 26);
                int lExtra = (int)U16(zip, local + 28);
                long start = local + 30 + lName + lExtra;
                if (start + compSize > zip.Length)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": truncated");
                if (local + 30 + lName > zip.Length)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": broken local header");
                string lNameStr = Encoding.UTF8.GetString(zip, (int)(local + 30), lName);
                if (lNameStr != name || lMethod != method || lCrc != crc || lComp != compSize || lRaw != rawSize)
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": local header does not match the central directory");
                var stored = new byte[compSize];
                Array.Copy(zip, start, stored, 0, compSize);
                byte[] data;
                if (method == 0)
                {
                    if (stored.Length != rawSize)
                        throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": stored size does not match");
                    data = stored;
                }
                else if (method == 8)
                {
                    data = InflateCapped(stored, rawSize);
                    if (data.Length != rawSize)
                        throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": uncompressed size does not match");
                }
                else throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": compression method " + method + " is not supported");
                if (Crc32(data) != crc) throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": CRC mismatch");
                if (!files.Set(name, data))
                    throw Fail("PLUGIN_FORGE_ZIP", Slice80(name) + ": duplicate name");
                total += data.Length;
            }
            if (p != cdOff + cdSize) throw Fail("PLUGIN_FORGE_ZIP", "central directory size does not match");
            AssertNameSet(files.Keys(), dirNames);
            return StripWrapper(files);
        }

        // ---- JSON ------------------------------------------------------------------------------------

        static void AssertSafeKeys(object value, string label, int depth = 0)
        {
            if (depth > Limit("jsonDepth") || value == null || !(value is Dictionary<string, object> || value is List<object>))
                return;
            if (value is List<object> list)
            {
                foreach (var item in list)
                    if (item is Dictionary<string, object> || item is List<object>) AssertSafeKeys(item, label, depth + 1);
                return;
            }
            var d = (Dictionary<string, object>)value;
            foreach (var k in d.Keys)
            {
                if (DANGER_KEYS.Contains(k)) throw Fail("PLUGIN_FORGE_JSON", label + ": key \"" + k + "\" is not allowed");
                var child = d[k];
                if (child is Dictionary<string, object> || child is List<object>) AssertSafeKeys(child, label, depth + 1);
            }
        }

        /// <summary>`readJsonBuf(buf, label)`：大小上限、JSON 解析、±1e9（安全整数）窗口、危险键。</summary>
        public static object ReadJsonBuf(byte[] buf, string label)
        {
            if (buf.Length > Limit("jsonBytes"))
                throw Fail("PLUGIN_FORGE_JSON", label + ": larger than " + JsStr(Limit("jsonBytes")) + " bytes");
            object value;
            try { value = Json.Parse(Encoding.UTF8.GetString(buf)); }
            catch (Exception e)
            {
                // V8 的 SyntaxError 文案不可复制：正文是 .NET 的解析消息（已知文案差异）。
                throw Fail("PLUGIN_FORGE_JSON", label + ": " + e.Message);
            }
            string bad = Manifests.CheckJsonLimits(value, "safe");
            if (bad != null) throw Fail("PLUGIN_FORGE_JSON", label + ": " + bad);
            AssertSafeKeys(value, label);
            return value;
        }

        static string Lookup(ForgeFiles files, object rel)
        {
            string norm = (JsStr(rel)).Replace('\\', '/');
            if (norm.StartsWith("./", StringComparison.Ordinal)) norm = norm.Substring(2);
            if (norm.Length == 0 || UnsafeZipName(norm) != null) return null;
            if (files.Has(norm)) return norm;
            if (files.Has("assets/" + norm)) return "assets/" + norm;
            return null;
        }

        static string DestOf(string rel)
        {
            var parts = rel.Split('/').Where(s => s.Length > 0 && s != "." && s != "..");
            string clean = string.Join("/", parts);
            if (clean.Length == 0) return null;
            // 永远多一层 files/ 前缀（源码已带 files/ 也一样），所以 a.png 与 files/a.png 不同。
            string under = "files/" + clean;
            return Manifests.IsPackPath(under) ? under : null;
        }

        sealed class Media
        {
            public string error;
            public string src;
            public string dest;
            public byte[] data;
        }

        static Media TakeMedia(ForgeFiles files, HashSet<string> used, object rel, string kind)
        {
            if (!(rel is string)) return null;
            string found = Lookup(files, rel);
            if (found == null) return null;
            string ext = Manifests.ExtOf(found);
            bool ok = kind == "image" ? IMAGE_EXT.Contains(ext)
                : kind == "audio" ? AUDIO_EXT.Contains(ext)
                : kind == "spine" ? (ext == ".skel" || ext == ".atlas" || IMAGE_EXT.Contains(ext))
                : false;
            if (!ok) return new Media { error = string.IsNullOrEmpty(ext) ? "no extension" : ext };
            string dest = DestOf(found);
            if (dest == null) return new Media { error = "path" };
            used.Add(found);
            return new Media { src = found, dest = dest, data = files.Get(found) };
        }

        static void SetAt(Dictionary<string, object> root, IList<object> keys, object value)
        {
            if (keys.Count == 0 || keys.Any(k => !(k is string) || DANGER_KEYS.Contains((string)k)))
                throw Fail("PLUGIN_FORGE_INPUT", "a key is not an own property name");
            var n = root;
            for (int i = 0; i < keys.Count - 1; i++)
            {
                string k = (string)keys[i];
                if (!Has(n, k) || !IsObj(n[k])) n[k] = new Dictionary<string, object>(StringComparer.Ordinal);
                n = (Dictionary<string, object>)n[k];
            }
            n[(string)keys[keys.Count - 1]] = value;
        }

        static string TextOf(object v, int depth = 0)
        {
            if (depth > 8) return "";
            if (v is string s) return s.Trim();
            if (v is List<object> list)
                return string.Join("\n", list.Select(x => TextOf(x, depth + 1)).Where(x => x.Length > 0));
            if (!IsObj(v)) return "";
            var d = (Dictionary<string, object>)v;
            var preferred = new[] { "title", "text", "body", "name", "credit", "credits", "content" };
            var parts = new List<string>();
            foreach (var k in preferred)
                if (d.TryGetValue(k, out var pv) && pv is string ps) parts.Add(ps.Trim());
            if (parts.Count == 0)
                foreach (var x in d.Values)
                {
                    string t = TextOf(x, depth + 1);
                    if (t.Length > 0) parts.Add(t);
                }
            return string.Join("\n", parts);
        }

        /// <summary>按码点切（JS 用扩展字符：[...s]），标题切片仍符合公告语法。</summary>
        static string SliceChars(object s, double n)
        {
            string src = JsStr(s);
            int take = (int)n;
            if (take < 0) take = 0;
            int count = 0;
            for (int i = 0; i < src.Length; i++)
            {
                if (count == take) return src.Substring(0, i);
                if (char.IsHighSurrogate(src[i]) && i + 1 < src.Length && char.IsLowSurrogate(src[i + 1])) i++;
                count++;
            }
            return src;
        }

        static string ScrubNotice(object s, bool title = false)
        {
            string t = CONTROL_RE.Replace(JsStr(s), "");
            if (title)
            {
                t = NOTICE_NEWLINES.Replace(t, " ");
                t = NOTICE_SPACES.Replace(t, " ").Trim();
            }
            return t;
        }

        sealed class NoticeDoc
        {
            public object json;
            public string text;
            public bool missing;
        }

        static NoticeDoc ReadNoticeDoc(ForgeFiles files, HashSet<string> used, object value)
        {
            if (value is string s)
            {
                string found = Lookup(files, s);
                if (found == null) return new NoticeDoc { json = null, text = s.Trim(), missing = true };
                used.Add(found);
                var buf = files.Get(found);
                if (Manifests.ExtOf(found) != ".json") return new NoticeDoc { json = null, text = Encoding.UTF8.GetString(buf) };
                var json = ReadJsonBuf(buf, found);
                return new NoticeDoc { json = json, text = TextOf(json) };
            }
            return new NoticeDoc { json = value, text = TextOf(value) };
        }

        static void TouchNotice(ForgeFiles files, HashSet<string> used, object value)
        {
            if (!(value is string s)) return;
            string found = Lookup(files, s);
            if (found != null) used.Add(found);
        }

        /// <summary>`acceptNotice(item)`：语法接受的那一条，或 null。</summary>
        static Dictionary<string, object> AcceptNotice(object item)
        {
            var read = Stronghold.Sim.Notices.ReadNotices(new List<object> { item });
            var notices = Get(read, "notices") as List<object>;
            return notices != null && notices.Count == 1 ? notices[0] as Dictionary<string, object> : null;
        }

        /// <summary>`announcementFrom(doc)`：Forge 公告 → 一条纯文本公告。</summary>
        public static Dictionary<string, object> AnnouncementFrom(object doc)
        {
            double bodyMax = Limit("body");
            double titleMax = Limit("title");
            object src = doc is List<object> list ? list.FirstOrDefault(x => IsObj(x)) : doc;
            if (doc is string || src is string)
            {
                string bodyText = SliceChars(ScrubNotice(doc is string ? doc : src).Trim(), bodyMax);
                if (bodyText.Trim().Length == 0) return null;
                return AcceptNotice(KitShared.M("id", "announcement", "title", "公告", "body", bodyText));
            }
            if (!IsObj(src)) return null;
            var srcObj = (Dictionary<string, object>)src;
            string version = Get(srcObj, "version") is string vs ? ScrubNotice(vs, true) : "";
            string date = Get(srcObj, "date") is string ds && Stronghold.Sim.Notices.IsNoticeDate(ds.Trim()) ? ds.Trim() : "";
            string summary = Get(srcObj, "summary") is string ss ? ScrubNotice(ss, true) : "";
            string title = SliceChars(string.Join(" · ", new[] { version, date, summary }.Where(x => x.Length > 0)), titleMax);
            if (title.Length == 0) title = "公告";
            var lines = new List<string>();
            var sections = Get(srcObj, "sections") as List<object> ?? new List<object>();
            foreach (var secRaw in sections)
            {
                if (!IsObj(secRaw)) continue;
                var sec = (Dictionary<string, object>)secRaw;
                string name = Get(sec, "name") is string ns ? ScrubNotice(ns, true) : "";
                if (name.Length > 0) lines.Add(name);
                foreach (var itemRaw in Get(sec, "items") as List<object> ?? new List<object>())
                {
                    string line = ScrubNotice(itemRaw is string istr ? istr : TextOf(itemRaw)).Trim();
                    if (line.Length > 0) lines.Add(line);
                }
            }
            string body = string.Join("\n", lines).Trim();
            if (body.Length == 0) body = summary;
            body = SliceChars(body, bodyMax).Trim();
            if (body.Length == 0) return null;
            var item = KitShared.M("id", "announcement", "title", title, "body", body);
            if (date.Length > 0) item["date"] = date;
            return AcceptNotice(item);
        }

        /// <summary>`creditsFrom(doc)`：Forge 鸣谢 → 一条纯文本公告（标题翻译，正文各语言相同）。</summary>
        public static Dictionary<string, object> CreditsFrom(object doc)
        {
            var rows = doc is List<object> rl ? rl
                : doc is string ? new List<object> { doc }
                : IsObj(doc) ? new List<object> { doc }
                : new List<object>();
            var lines = new List<string>();
            foreach (var row in rows)
            {
                if (row is string str)
                {
                    string t = ScrubNotice(str).Trim();
                    if (t.Length > 0) lines.Add(t);
                    continue;
                }
                if (!IsObj(row)) continue;
                var o = (Dictionary<string, object>)row;
                string name = Get(o, "name") is string n ? ScrubNotice(n, true) : "";
                string note = Get(o, "note") is string nt ? ScrubNotice(nt, true) : "";
                string url = Get(o, "url") is string u ? ScrubNotice(u, true) : "";
                string line = name;
                if (note.Length > 0) line = line.Length > 0 ? line + " — " + note : note;
                if (url.Length > 0) line = line.Length > 0 ? line + "\n" + url : url;
                if (line.Trim().Length > 0) lines.Add(line.Trim());
            }
            string body = SliceChars(string.Join("\n", lines).Trim(), Limit("body"));
            if (body.Trim().Length == 0) return null;
            return AcceptNotice(KitShared.M(
                "id", "credits", "title", "鸣谢", "body", body,
                "i18n", KitShared.M(
                    "en", KitShared.M("title", "Credits", "body", body),
                    "ja", KitShared.M("title", "クレジット", "body", body),
                    "ko", KitShared.M("title", "크레딧", "body", body),
                    "zh-TW", KitShared.M("title", "鳴謝", "body", body))));
        }

        /// <summary>`themeDrop(code, name)`：主题变量没保住的原因（中英）。</summary>
        public static string[] ThemeDrop(string code, string name)
        {
            if (code == "PLUGIN_THEME_URL") return new[] { "主题变量写了网址，没有导入。", "A theme variable names a URL, so it was not imported." };
            if (code == "PLUGIN_THEME_NAME") return new[] { "主题变量「" + name + "」不是本安装的设计变量，没有导入。", "Theme variable \"" + name + "\" is not a design token of this installation, so it was not imported." };
            if (code == "PLUGIN_THEME_VALUE") return new[] { "主题变量「" + name + "」的值不符合这种变量，没有导入。", "Theme variable \"" + name + "\" has a value this token does not allow, so it was not imported." };
            if (code == "PLUGIN_THEME_LIMIT") return new[] { "主题变量「" + name + "」超过 64 个的上限，没有导入。", "Theme variable \"" + name + "\" is past the limit of 64, so it was not imported." };
            return new[] { "主题变量写不进清单，没有导入。", "A theme variable does not fit the manifest, so it was not imported." };
        }

        /// <summary>`semverOf(v)`：是语义化版本就返回 trim 后的串，否则 null。</summary>
        public static string SemverOf(object v)
        {
            if (!(v is string s)) return null;
            string t = s.Trim();
            return SEMVER.IsMatch(t) ? t : null;
        }

        static string Slug(object s)
        {
            string t = (JsStr(s)).ToLowerInvariant();
            var sb = new StringBuilder(t.Length);
            foreach (var ch in t)
                sb.Append((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') ? ch : '_');
            t = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
            if (t.Length > 20) t = t.Substring(0, 20);
            return t.Length > 0 ? t : "x";
        }

        static string Namespaced(string prefix, string pluginId, object hint, HashSet<string> seen)
        {
            string baseId = prefix + "_" + DataUtils.Namespace(pluginId) + "_" + Slug(hint);
            string id = baseId;
            int n = 2;
            while (seen.Contains(id)) id = baseId + "_" + n++;
            seen.Add(id);
            if (id.Length <= 64) return id;
            return id.Substring(0, 64).TrimEnd('_');
        }

        static object LoadTableFile(ForgeFiles files, HashSet<string> used, string name)
        {
            foreach (var rel in new[] { name + ".json", "data/" + name + ".json", "content/" + name + ".json" })
            {
                if (!files.Has(rel)) continue;
                used.Add(rel);
                return ReadJsonBuf(files.Get(rel), rel);
            }
            return null;
        }

        static Dictionary<string, object> AsMap(object doc, string idField)
        {
            if (doc is List<object> list)
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var r in list)
                {
                    if (!IsObj(r)) continue;
                    var o = (Dictionary<string, object>)r;
                    object id = Get(o, idField) ?? Get(o, "id") ?? Get(o, "key");
                    if (id is string s && s.Length > 0) outp[s] = r;
                }
                return outp;
            }
            return IsObj(doc) ? (Dictionary<string, object>)doc : new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>`sameJson(a, b)`：`JSON.stringify` 相等（键序敏感）。</summary>
        public static bool SameJson(object a, object b) => JsJson.Stringify(a) == JsJson.Stringify(b);

        static bool ContainsOversizedNumber(object value)
        {
            var stack = new Stack<object>();
            stack.Push(value);
            while (stack.Count > 0)
            {
                var cur = stack.Pop();
                if (cur is double d)
                {
                    if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) > Limit("number")) return true;
                    continue;
                }
                if (cur is List<object> list)
                {
                    foreach (var x in list) stack.Push(x);
                }
                else if (cur is Dictionary<string, object> dict)
                {
                    foreach (var kv in dict)
                    {
                        if (DANGER_KEYS.Contains(kv.Key)) continue;
                        stack.Push(kv.Value);
                    }
                }
            }
            return false;
        }

        public sealed class LeafOp
        {
            public List<string> path;
            public object value;
        }

        /// <summary>`leafOps(vanilla, partial, path, out, notes, unsupported)`：补丁只写叶子；数组整块替换。</summary>
        static void LeafOps(object vanilla, object partial, IList<object> path, List<LeafOp> outp,
            List<string> notes, List<string> unsupported)
        {
            if (outp.Count > 2000) return;
            string PathText(IEnumerable<object> parts) => string.Join(".", parts);
            if (partial is List<object> plist)
            {
                if (!(vanilla is List<object>)) { notes.Add(PathText(path).Length > 0 ? PathText(path) : "(root)"); return; }
                string key = path.Count > 0 ? JsStr(path[path.Count - 1]) : "";
                if (INDEX_MERGE_ARRAYS.Contains(key))
                {
                    unsupported.Add(PathText(path).Length > 0 ? PathText(path) : key);
                    return;
                }
                if (ContainsOversizedNumber(partial)) { notes.Add(PathText(path).Length > 0 ? PathText(path) : "(root)"); return; }
                if (path.Count > 0 && !SameJson(partial, vanilla))
                    outp.Add(new LeafOp { path = path.Select(x => JsStr(x)).ToList(), value = partial });
                return;
            }
            if (partial is Dictionary<string, object> pdict)
            {
                if (!IsObj(vanilla)) { notes.Add(PathText(path).Length > 0 ? PathText(path) : "(root)"); return; }
                var vdict = (Dictionary<string, object>)vanilla;
                foreach (var kv in pdict)
                {
                    if (DANGER_KEYS.Contains(kv.Key)) continue;
                    if (!Has(vdict, kv.Key)) { notes.Add(PathText(path.Concat(new object[] { kv.Key }))); continue; }
                    var next = new List<object>(path) { kv.Key };
                    LeafOps(vdict[kv.Key], kv.Value, next, outp, notes, unsupported);
                }
                return;
            }
            bool sameType = (partial is double && vanilla is double) || (partial is string && vanilla is string)
                || (partial is bool && vanilla is bool);
            if (!sameType) { if (path.Count > 0) notes.Add(PathText(path)); return; }
            if (partial is double pn && (double.IsNaN(pn) || double.IsInfinity(pn) || Math.Abs(pn) > Limit("number")))
            {
                notes.Add(PathText(path));
                return;
            }
            if (!JsEquals(partial, vanilla) && path.Count > 0)
                outp.Add(new LeafOp { path = path.Select(x => JsStr(x)).ToList(), value = partial });
        }

        static bool JsEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            return a.Equals(b);
        }

        static Dictionary<string, object> FiniteStats(object src, object baseStats)
        {
            if (!IsObj(src)) return null;
            var s = (Dictionary<string, object>)src;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var bs = baseStats as Dictionary<string, object>;
            foreach (var k in STAT_KEYS)
            {
                if (!Has(s, k)) continue;
                var v = s[k];
                // 超过 ±1e9 的数值不进紧凑记录：整块形态丢掉（原版同样的注释与行为）。
                if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) > Limit("number")) return null;
                if (!(v is double sd) || double.IsNaN(sd) || double.IsInfinity(sd)) continue;
                if (bs != null && bs.TryGetValue(k, out var bv) && !(bv is double)) continue;
                outp[k] = v;
            }
            return outp.Count > 0 ? outp : null;
        }

        static List<string> NumbersPastBound(object value, string at = "$")
        {
            var outp = new List<string>();
            var stack = new Stack<(object v, string at)>();
            stack.Push((value, at));
            while (stack.Count > 0 && outp.Count < 32)
            {
                var (v, p) = stack.Pop();
                if (v is double d)
                {
                    if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) > Limit("number"))
                        outp.Add(p + ": " + GameLogicShared.JsNum(d));
                    continue;
                }
                if (v is List<object> list)
                {
                    for (int i = list.Count - 1; i >= 0; i--) stack.Push((list[i], p + "[" + i + "]"));
                }
                else if (v is Dictionary<string, object> dict)
                {
                    var keys = dict.Keys.ToList();
                    for (int i = keys.Count - 1; i >= 0; i--)
                    {
                        string k = keys[i];
                        if (DANGER_KEYS.Contains(k)) continue;
                        stack.Push((dict[k], p + "." + k));
                    }
                }
            }
            return outp;
        }

        /// <summary>`skillBody(entry)`：去掉 `isDefault` 的 skill 对象。</summary>
        static Dictionary<string, object> SkillBody(object entry)
        {
            if (!IsObj(entry)) return null;
            var rest = new Dictionary<string, object>((Dictionary<string, object>)entry, StringComparer.Ordinal);
            rest.Remove("isDefault");
            return rest;
        }

        /// <summary>`mergeOnto(base, over)`：普通对象合并，数组与标量替换；`isDefault` 与危险键跳过。</summary>
        static Dictionary<string, object> MergeOnto(object baseRaw, object overRaw)
        {
            var outp = IsObj(baseRaw)
                ? new Dictionary<string, object>((Dictionary<string, object>)baseRaw, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(overRaw)) return outp;
            foreach (var kv in (Dictionary<string, object>)overRaw)
            {
                if (kv.Key == "isDefault" || DANGER_KEYS.Contains(kv.Key)) continue;
                if (IsObj(kv.Value) && IsObj(Get(outp, kv.Key))) outp[kv.Key] = MergeOnto(outp[kv.Key], kv.Value);
                else outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        static Dictionary<string, object> OneDefaultSkill(object skills)
        {
            if (!(skills is List<object> list)) return null;
            var marked = list.Where(s => IsObj(s) && Equals(Get(s, "isDefault"), true)).ToList();
            return marked.Count == 1 ? marked[0] as Dictionary<string, object> : null;
        }

        static string SkillDiffText(object skill, object body)
        {
            var ak = IsObj(skill) ? ((Dictionary<string, object>)skill).Keys.ToList() : new List<string>();
            var bk = IsObj(body) ? ((Dictionary<string, object>)body).Keys.ToList() : new List<string>();
            var onlySkill = ak.Where(k => !bk.Contains(k)).ToList();
            var onlyEntry = bk.Where(k => !ak.Contains(k)).ToList();
            var differ = ak.Where(k => bk.Contains(k)
                && Identity.CanonicalJson(Get(skill, k)) != Identity.CanonicalJson(Get(body, k))).ToList();
            var parts = new List<string>();
            if (onlySkill.Count > 0) parts.Add("only on skill: " + string.Join(", ", onlySkill.Take(6)));
            if (onlyEntry.Count > 0) parts.Add("only on the default skills[] entry: " + string.Join(", ", onlyEntry.Take(6)));
            if (differ.Count > 0) parts.Add("differ: " + string.Join(", ", differ.Take(6)));
            string text = string.Join("; ", parts);
            return text.Length > 0 ? text : "values differ";
        }

        public sealed class AlignResult
        {
            public Dictionary<string, object> rest;
            public List<LeafOp> ops;
            public bool drop;
            public string zh;
            public string en;
        }

        /// <summary>`alignChessSkills(vanillaRec, partial)`：棋子的 `skill` 与 `skills[]` 的 isDefault 是同一条对象。</summary>
        public static AlignResult AlignChessSkills(Dictionary<string, object> vanillaRec, Dictionary<string, object> partial)
        {
            object partialSkill = Get(partial, "skill");
            bool hasSkill = IsObj(partialSkill);
            bool hasSkills = Get(partial, "skills") is List<object>;
            var rest = new Dictionary<string, object>(partial, StringComparer.Ordinal);
            rest.Remove("skill");
            rest.Remove("skills");
            if (hasSkills)
            {
                var def = OneDefaultSkill(Get(partial, "skills"));
                if (def == null) return new AlignResult
                {
                    drop = true,
                    zh = "skills[] 没有恰好一条 isDefault，写不出和 skill 相同的默认技能，这条记录没有导入。",
                    en = "skills[] does not mark exactly one isDefault, so skill cannot equal the default entry and this record was not imported.",
                };
                var body = SkillBody(def);
                if (hasSkill && Identity.CanonicalJson(body) != Identity.CanonicalJson(partialSkill))
                {
                    string diff = SkillDiffText(partialSkill, body);
                    return new AlignResult
                    {
                        drop = true,
                        zh = "skill 和默认 skills[] 条目不一致（" + diff + "），这条记录没有导入。",
                        en = "skill differs from the default skills[] entry (" + diff + "), so this record was not imported.",
                    };
                }
                var ops = new List<LeafOp>();
                if (!SameJson(Get(partial, "skills"), Get(vanillaRec, "skills")))
                    ops.Add(new LeafOp { path = new List<string> { "skills" }, value = Get(partial, "skills") });
                if (!SameJson(body, Get(vanillaRec, "skill")))
                    ops.Add(new LeafOp { path = new List<string> { "skill" }, value = body });
                return new AlignResult { rest = rest, ops = ops };
            }
            var vanillaDef = OneDefaultSkill(Get(vanillaRec, "skills"));
            if (vanillaDef == null || !IsObj(Get(vanillaRec, "skill"))) return new AlignResult
            {
                drop = true,
                zh = "官方记录没有恰好一条默认技能，包里的 skill 对不齐，这条记录没有导入。",
                en = "The official record has no single default skill, so the pack skill cannot be aligned and this record was not imported.",
            };
            var merged = MergeOnto(SkillBody(Get(vanillaRec, "skill")), SkillBody(partialSkill));
            var next = ((List<object>)Get(vanillaRec, "skills"))
                .Select(s => IsObj(s) && Equals(Get(s, "isDefault"), true)
                    ? new Dictionary<string, object>(merged, StringComparer.Ordinal) { ["isDefault"] = true }
                    : s).ToList();
            var nextOps = new List<LeafOp>();
            if (!SameJson(next, Get(vanillaRec, "skills")))
                nextOps.Add(new LeafOp { path = new List<string> { "skills" }, value = next });
            if (!SameJson(merged, Get(vanillaRec, "skill")))
                nextOps.Add(new LeafOp { path = new List<string> { "skill" }, value = merged });
            return new AlignResult { rest = rest, ops = nextOps };
        }

        /// <summary>`gridOf(v)`：`[[int,int]…]`，最多 1024 格，坐标 ±64。</summary>
        static List<object> GridOf(object v)
        {
            if (!(v is List<object> list) || list.Count == 0 || list.Count > 1024) return null;
            var outp = new List<object>();
            foreach (var cellRaw in list)
            {
                if (!(cellRaw is List<object> cell) || cell.Count < 2
                    || !(cell[0] is double r) || r != Math.Floor(r) || double.IsNaN(r) || double.IsInfinity(r)
                    || !(cell[1] is double c) || c != Math.Floor(c) || double.IsNaN(c) || double.IsInfinity(c))
                    return null;
                if (Math.Abs(r) > 64 || Math.Abs(c) > 64) return null;
                outp.Add(new List<object> { r, c });
            }
            return outp;
        }

        /// <summary>`formRank(key)`：`phase/level/skillLevel/equipLevel` 或一个整数；否则 null。</summary>
        static List<double> FormRank(object key)
        {
            var parts = JsStr(key).Split('/');
            if (parts.Length == 4 && parts.All(p => FORM_RANK_INT.IsMatch(p)))
                return parts.Select(p => double.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            if (parts.Length == 1 && FORM_RANK_INT.IsMatch(parts[0]))
                return new List<double> { double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), 0, 0, 0 };
            return null;
        }

        /// <summary>`formOrder(keys)`：能解析成 rank 的按四元组排，否则按字符串序。</summary>
        static List<string> FormOrder(IEnumerable<string> keys)
        {
            var list = keys.ToList();
            list.Sort((a, b) =>
            {
                var ra = FormRank(a);
                var rb = FormRank(b);
                if (ra != null && rb != null)
                {
                    for (int i = 0; i < 4; i++)
                        if (ra[i] != rb[i]) return ra[i] < rb[i] ? -1 : 1;
                    return 0;
                }
                return string.CompareOrdinal(a, b);
            });
            return list;
        }
    }
}
