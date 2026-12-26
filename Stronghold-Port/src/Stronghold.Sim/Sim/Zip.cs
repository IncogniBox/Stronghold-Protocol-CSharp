// Stronghold.Sim / Zip.cs
//
// 逐行移植自 shared/zip.js：零依赖的 ZIP 读写（工坊包的导入 / 导出）。
// 写侧：条目按名字排序、固定 DOS 时间戳、deflate 只在真的更小时才用（否则 store），同样的输入永远同样的字节。
// 读侧：每个长度 / 偏移都当敌意数据，先边界检查再读；解压前用声明大小兜住压缩炸弹。
// deflate / inflate 由调用方注入（与 zlib 的字节流不同，对齐的是结构）。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Stronghold.Sim
{
    public static class Zip
    {
        // ---- 上限 ----
        public const int ZIP_MAX_ENTRIES = 4096;
        public const int ZIP_MAX_TOTAL_BYTES = 64 * 1024 * 1024;
        public const int ZIP_MAX_FILE_BYTES = 32 * 1024 * 1024;
        public const int ZIP_MAX_NAME_BYTES = 255;

        public static readonly Dictionary<string, object> ZIP_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["maxEntries"] = (double)ZIP_MAX_ENTRIES,
            ["maxTotalBytes"] = (double)ZIP_MAX_TOTAL_BYTES,
            ["maxFileBytes"] = (double)ZIP_MAX_FILE_BYTES,
        };

        // ---- 常量 ----
        const uint LOCAL_SIG = 0x04034b50;
        const uint CENTRAL_SIG = 0x02014b50;
        const uint EOCD_SIG = 0x06054b50;
        const int EOCD_MIN = 22;
        const int EOCD_MAX = EOCD_MIN + 0xffff;

        const int METHOD_STORE = 0;
        const int METHOD_DEFLATE = 8;

        /// <summary>固定的 DOS 时间戳：1980-01-01 00:00:00。</summary>
        const ushort DOS_DATE = 0x0021;
        const ushort DOS_TIME = 0x0000;

        /// <summary>General-purpose bit 11：这个文件名是 UTF-8。</summary>
        const ushort UTF8_FLAG = 0x0800;
        /// <summary>Info-ZIP Unicode Path extra field（0x7075）。</summary>
        const ushort UNICODE_PATH_ID = 0x7075;

        // ---- CRC-32 ----
        static readonly uint[] CRC_TABLE = BuildCrcTable();

        static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }
            return table;
        }

        public static uint Crc32(byte[] buf)
        {
            uint c = 0xffffffffu;
            if (buf != null)
                for (int i = 0; i < buf.Length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >> 8);
            return c ^ 0xffffffffu;
        }

        // ---- 小端读写 ----
        static uint ReadU32(byte[] b, int at)
            => (uint)(b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24);

        static ushort ReadU16(byte[] b, int at) => (ushort)(b[at] | b[at + 1] << 8);

        static bool Has(byte[] buf, long at, long n) => at >= 0 && n >= 0 && at + n <= buf.Length;

        // ---- 写 ----

        static byte[] DefaultDeflate(byte[] raw)
        {
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true)) ds.Write(raw, 0, raw.Length);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// `zipWrite(entries)`：entries 是 `{ name, data }` 的列表（data 为 byte[]，null = 空）。
        /// `deflate` 传 null 用 .NET 的 DeflateStream；对拍时注入 zlib 的输出以比较整份归档的字节。
        /// </summary>
        public static byte[] ZipWrite(List<object> entries, Func<byte[], byte[]> deflate = null)
        {
            if (entries == null) throw new ArgumentException("zipWrite: entries must be an array of { name, data }");
            deflate ??= DefaultDeflate;

            var sorted = new List<Dictionary<string, object>>();
            foreach (var e in entries) sorted.Add(e as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
            // JS 的 sort 比较器：`a.name < b.name ? -1 : a.name > b.name ? 1 : 0`，按 UTF-16 码元的序比较。
            sorted.Sort((a, b) =>
            {
                string an = a.TryGetValue("name", out var av) ? av as string : null;
                string bn = b.TryGetValue("name", out var bv) ? bv as string : null;
                int c = string.CompareOrdinal(an ?? "", bn ?? "");
                return c < 0 ? -1 : c > 0 ? 1 : 0;
            });

            var prepared = new List<Prepared>();
            foreach (var entry in sorted)
            {
                byte[] raw = entry.TryGetValue("data", out var dv) ? dv as byte[] : null;
                if (raw == null) raw = Array.Empty<byte>();
                var named = NameFor(entry.TryGetValue("name", out var nv) ? nv as string : null);
                byte[] deflated = deflate(raw);
                bool useDeflate = deflated.Length < raw.Length;
                prepared.Add(new Prepared
                {
                    Name = named.bytes,
                    Utf8 = named.utf8,
                    Method = useDeflate ? METHOD_DEFLATE : METHOD_STORE,
                    Crc = Crc32(raw),
                    CompSize = useDeflate ? deflated.Length : raw.Length,
                    RawSize = raw.Length,
                    Payload = useDeflate ? deflated : raw,
                    Offset = 0,
                });
            }

            long localSize = 0;
            foreach (var e in prepared)
            {
                e.Offset = localSize;
                localSize += 30 + e.Name.Length + e.CompSize;
            }
            long centralSize = 0;
            foreach (var e in prepared) centralSize += 46 + e.Name.Length;

            var outBytes = new byte[localSize + centralSize + EOCD_MIN];
            int at = 0;

            foreach (var e in prepared)
            {
                WriteU32(outBytes, at, LOCAL_SIG);
                WriteU16(outBytes, at + 4, 20);
                WriteU16(outBytes, at + 6, e.Utf8 ? UTF8_FLAG : (ushort)0);
                WriteU16(outBytes, at + 8, (ushort)e.Method);
                WriteU16(outBytes, at + 10, DOS_TIME);
                WriteU16(outBytes, at + 12, DOS_DATE);
                WriteU32(outBytes, at + 14, e.Crc);
                WriteU32(outBytes, at + 18, (uint)e.CompSize);
                WriteU32(outBytes, at + 22, (uint)e.RawSize);
                WriteU16(outBytes, at + 26, (ushort)e.Name.Length);
                WriteU16(outBytes, at + 28, 0);
                Buffer.BlockCopy(e.Name, 0, outBytes, at + 30, e.Name.Length);
                Buffer.BlockCopy(e.Payload, 0, outBytes, at + 30 + e.Name.Length, e.Payload.Length);
                at += 30 + e.Name.Length + e.CompSize;
            }

            int centralStart = at;
            foreach (var e in prepared)
            {
                WriteU32(outBytes, at, CENTRAL_SIG);
                WriteU16(outBytes, at + 4, 20);
                WriteU16(outBytes, at + 6, 20);
                WriteU16(outBytes, at + 8, e.Utf8 ? UTF8_FLAG : (ushort)0);
                WriteU16(outBytes, at + 10, (ushort)e.Method);
                WriteU16(outBytes, at + 12, DOS_TIME);
                WriteU16(outBytes, at + 14, DOS_DATE);
                WriteU32(outBytes, at + 16, e.Crc);
                WriteU32(outBytes, at + 20, (uint)e.CompSize);
                WriteU32(outBytes, at + 24, (uint)e.RawSize);
                WriteU16(outBytes, at + 28, (ushort)e.Name.Length);
                WriteU16(outBytes, at + 30, 0);
                WriteU16(outBytes, at + 32, 0);
                WriteU16(outBytes, at + 34, 0);
                WriteU16(outBytes, at + 36, 0);
                WriteU32(outBytes, at + 38, 0);
                WriteU32(outBytes, at + 42, (uint)e.Offset);
                Buffer.BlockCopy(e.Name, 0, outBytes, at + 46, e.Name.Length);
                at += 46 + e.Name.Length;
            }
            int centralActual = at - centralStart;

            WriteU32(outBytes, at, EOCD_SIG);
            WriteU16(outBytes, at + 4, 0);
            WriteU16(outBytes, at + 6, 0);
            WriteU16(outBytes, at + 8, (ushort)prepared.Count);
            WriteU16(outBytes, at + 10, (ushort)prepared.Count);
            WriteU32(outBytes, at + 12, (uint)centralActual);
            WriteU32(outBytes, at + 16, (uint)centralStart);
            WriteU16(outBytes, at + 20, 0);
            return outBytes;
        }

        static void WriteU16(byte[] b, int at, ushort v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
        }

        static void WriteU32(byte[] b, int at, uint v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
            b[at + 2] = (byte)(v >> 16);
            b[at + 3] = (byte)(v >> 24);
        }

        sealed class Prepared
        {
            public byte[] Name;
            public bool Utf8;
            public int Method;
            public uint Crc;
            public int CompSize;
            public int RawSize;
            public byte[] Payload;
            public long Offset;
        }

        static (byte[] bytes, bool utf8) NameFor(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("zipWrite: every entry needs a non-empty string name");
            var bytes = Encoding.UTF8.GetBytes(name);
            if (bytes.Length > ZIP_MAX_NAME_BYTES)
                throw new ArgumentException($"zipWrite: name is longer than {ZIP_MAX_NAME_BYTES} bytes: {name.Substring(0, Math.Min(40, name.Length))}…");
            bool utf8 = false;
            foreach (char ch in name) if (ch < 0x20 || ch > 0x7e) { utf8 = true; break; }
            return (bytes, utf8);
        }

        // ---- 读 ----

        static Dictionary<string, object> Refusal(string code, string detail) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ok"] = false, ["error"] = code, ["detail"] = detail,
        };

        static Dictionary<string, object> Truncated(string detail) => Refusal("ZIP_TRUNCATED", detail);

        static Func<byte[], string> _strictUtf8 = null;
        static bool _strictUtf8Tried;

        static string StrictUtf8(byte[] raw)
        {
            if (!_strictUtf8Tried)
            {
                _strictUtf8 = new UTF8Encoding(false, true).GetString;
                _strictUtf8Tried = true;
            }
            return _strictUtf8(raw);
        }

        static bool _codePagesTried;

        /// <summary>
        /// .NET（Core）默认只带有限的编码：GBK 需要 CodePages 提供者。本程序集是 netstandard2.1（Unity 本地包），
        /// 不能直接引用那个类型，所以按名字取它的 Instance 注册一次；取不到就算了（那一档解码不存在）。
        /// </summary>
        static void EnsureCodePages()
        {
            if (_codePagesTried) return;
            _codePagesTried = true;
            try
            {
                var t = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages");
                var inst = t?.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null);
                if (inst is EncodingProvider p) Encoding.RegisterProvider(p);
            }
            catch { /* 没有这个提供者：GBK 那一档不可用 */ }
        }

        static string Gbk(byte[] raw)
        {
            EnsureCodePages();
            try
            {
                // JS 用的是 `TextDecoder('gbk', { fatal: true })`：解不出来的字节必须抛，不能替换成 U+FFFD。
                return Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(raw);
            }
            catch { return null; }
        }

        /// <summary>
        /// 解出一个条目的名字：bit 11 承诺 UTF-8；否则先看 0x7075 extra field；再按严格 UTF-8、GBK 依次试。
        /// 返回 `{ ok:true, name }` 或 `{ ok:false, detail }`。
        /// </summary>
        public static Dictionary<string, object> DecodeEntryName(byte[] nameBuf, byte[] extraBuf = null, int flags = 0,
            Func<byte[], string> gbk = null)
        {
            var raw = nameBuf ?? Array.Empty<byte>();
            var extra = extraBuf != null && extraBuf.Length > 0 ? extraBuf : null;
            gbk ??= Gbk;

            if ((flags & UTF8_FLAG) != 0)
            {
                try { return OkName(StrictUtf8(raw)); }
                catch
                {
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ok"] = false,
                        ["detail"] = "the entry sets the UTF-8 flag (bit 11) but its bytes are not valid UTF-8 — a broken archive, not a codepage difference",
                    };
                }
            }
            if (extra != null)
            {
                for (int q = 0; q + 4 <= extra.Length;)
                {
                    int id = ReadU16(extra, q);
                    int len = ReadU16(extra, q + 2);
                    if (q + 4 + len > extra.Length) break;
                    if (id == UNICODE_PATH_ID && len >= 5 && extra[q + 4] == 1 && Crc32(raw) == ReadU32(extra, q + 5))
                        return OkName(Encoding.UTF8.GetString(extra, q + 9, q + 4 + len - (q + 9)));
                    q += 4 + len;
                }
            }
            try { return OkName(StrictUtf8(raw)); } catch { /* 不是 UTF-8：往下试本地码页 */ }
            try
            {
                string name = gbk(raw);
                if (name != null) return OkName(name);
            }
            catch { /* 也不是 GBK */ }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = false,
                ["detail"] = "its bytes are not valid UTF-8 and not valid GBK either (the two encodings we can read without guessing) — re-zip it with a tool that writes UTF-8 names",
            };
        }

        static Dictionary<string, object> OkName(string name) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ok"] = true, ["name"] = name,
        };

        static byte[] DefaultInflate(byte[] raw, int maxOutputLength)
        {
            using (var ms = new MemoryStream(raw))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                var outp = new MemoryStream();
                var buf = new byte[81920];
                int n;
                while ((n = ds.Read(buf, 0, buf.Length)) > 0)
                {
                    outp.Write(buf, 0, n);
                    if (outp.Length > maxOutputLength) throw new InvalidOperationException("maxOutputLength");
                }
                return outp.ToArray();
            }
        }

        /// <summary>`zipRead(buffer, limits)`。</summary>
        public static Dictionary<string, object> ZipRead(byte[] buffer, Dictionary<string, object> limits = null,
            Func<byte[], int, byte[]> inflate = null)
        {
            limits ??= new Dictionary<string, object>(StringComparer.Ordinal);
            inflate ??= DefaultInflate;
            int maxEntries = LimitOf(limits, "maxEntries", ZIP_MAX_ENTRIES);
            int maxTotalBytes = LimitOf(limits, "maxTotalBytes", ZIP_MAX_TOTAL_BYTES);
            int maxFileBytes = LimitOf(limits, "maxFileBytes", ZIP_MAX_FILE_BYTES);
            var buf = buffer ?? Array.Empty<byte>();

            if (buf.Length < EOCD_MIN) return Truncated($"only {buf.Length} byte(s) — too short to be a zip archive");
            if (buf.Length > maxTotalBytes)
                return Refusal("ZIP_TOO_LARGE", $"the archive itself is {buf.Length} bytes, over the {maxTotalBytes} byte cap");

            // ---- EOCD：从尾部往前找 ----
            int eocd = -1;
            int from = Math.Max(0, buf.Length - EOCD_MAX);
            for (int i = buf.Length - EOCD_MIN; i >= from; i--)
            {
                if (ReadU32(buf, i) == EOCD_SIG) { eocd = i; break; }
            }
            if (eocd < 0) return Refusal("ZIP_BAD_EOCD", "no end-of-central-directory record found (not a zip archive, or truncated)");
            int commentLen = ReadU16(buf, eocd + 20);
            if (eocd + EOCD_MIN + commentLen != buf.Length)
                return Refusal("ZIP_BAD_EOCD", "the end-of-central-directory record does not end at the end of the file");
            int entryCount = ReadU16(buf, eocd + 10);
            uint centralSize = ReadU32(buf, eocd + 12);
            uint centralOffset = ReadU32(buf, eocd + 16);
            if (entryCount == 0xffff || centralSize == 0xffffffff || centralOffset == 0xffffffff || ReadU16(buf, eocd + 8) == 0xffff)
                return Refusal("ZIP64_UNSUPPORTED", "a ZIP64 archive (only zip64 for a >4 GB pack, which is not a thing here)");
            if (ReadU16(buf, eocd + 4) != 0 || ReadU16(buf, eocd + 6) != 0 || ReadU16(buf, eocd + 8) != entryCount)
                return Refusal("ZIP_MULTI_DISK", "a multi-disk archive (or an inconsistent entry count)");
            if (!Has(buf, centralOffset, centralSize)) return Truncated("the central directory lies outside the file");
            if (entryCount > maxEntries)
                return Refusal("ZIP_TOO_MANY_ENTRIES", $"{entryCount} entries, over the {maxEntries} entry cap");

            var entries = new List<object>();
            var skippedDirs = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            long totalBytes = 0;
            long totalCompressed = 0;
            long at = centralOffset;

            for (int i = 0; i < entryCount; i++)
            {
                if (!Has(buf, at, 46)) return Truncated($"central directory entry {i} runs past the end of the file");
                if (ReadU32(buf, (int)at) != CENTRAL_SIG)
                    return Refusal("ZIP_BAD_CENTRAL", $"central directory entry {i} has a bad signature");
                int flags = ReadU16(buf, (int)at + 8);
                int method = ReadU16(buf, (int)at + 10);
                uint crc = ReadU32(buf, (int)at + 16);
                uint compSize = ReadU32(buf, (int)at + 20);
                uint rawSize = ReadU32(buf, (int)at + 24);
                int nameLen = ReadU16(buf, (int)at + 28);
                int extraLen = ReadU16(buf, (int)at + 30);
                int commentAt = ReadU16(buf, (int)at + 32);
                int diskStart = ReadU16(buf, (int)at + 34);
                uint localOffset = ReadU32(buf, (int)at + 42);

                if ((flags & 0x0001) != 0) return Refusal("ZIP_ENCRYPTED", $"entry {i} is encrypted");
                if (method != METHOD_STORE && method != METHOD_DEFLATE)
                    return Refusal("ZIP_BAD_METHOD", $"entry {i} uses compression method {method} (only 0 = store and 8 = deflate are read)");
                if (diskStart != 0) return Refusal("ZIP_MULTI_DISK", $"entry {i} starts on disk {diskStart}");
                if (compSize == 0xffffffff || rawSize == 0xffffffff || localOffset == 0xffffffff)
                    return Refusal("ZIP64_UNSUPPORTED", $"entry {i} needs ZIP64");
                if (!Has(buf, at, 46 + (long)nameLen + extraLen + commentAt))
                    return Truncated($"entry {i}'s name/extra/comment field runs past the end of the file");

                if (nameLen == 0) return Refusal("ZIP_BAD_NAME", $"entry {i} has an empty name");
                if (nameLen > ZIP_MAX_NAME_BYTES)
                    return Refusal("ZIP_BAD_NAME", $"entry {i}'s name is {nameLen} bytes, over the {ZIP_MAX_NAME_BYTES} byte cap");
                var nameBuf = Slice(buf, (int)at + 46, nameLen);
                var extraBuf = Slice(buf, (int)at + 46 + nameLen, extraLen);
                var decoded = DecodeEntryName(nameBuf, extraBuf, flags);
                if (!(decoded["ok"] is bool ok && ok))
                    return Refusal("ZIP_BAD_NAME", $"entry {i}'s name: {decoded["detail"]}");
                string name = (string)decoded["name"];
                if (name.EndsWith("/", StringComparison.Ordinal))
                {
                    string badDir = NameProblem(name.Substring(0, name.Length - 1));
                    if (badDir != null) return Refusal("ZIP_BAD_NAME", $"entry {i} directory \"{name}\": {badDir}");
                    skippedDirs.Add(name);
                    at += 46 + (long)nameLen + extraLen + commentAt;
                    continue;
                }
                string bad = NameProblem(name);
                if (bad != null) return Refusal("ZIP_BAD_NAME", $"entry {i} \"{name}\": {bad}");
                if (seen.Contains(name)) return Refusal("ZIP_DUPLICATE_NAME", $"\"{name}\" appears twice — the second would silently win");
                seen.Add(name);

                if (rawSize > (uint)maxFileBytes)
                    return Refusal("ZIP_ENTRY_TOO_LARGE", $"\"{name}\" declares {rawSize} bytes, over the {maxFileBytes} byte per-file cap");
                if (totalBytes + rawSize > (long)maxTotalBytes)
                    return Refusal("ZIP_TOTAL_TOO_LARGE", $"\"{name}\" would take the archive past the {maxTotalBytes} byte total cap");

                var data = ReadEntry(buf, localOffset, method, compSize, rawSize, name, inflate);
                if (!(data["ok"] is bool dok && dok)) return data;
                var bytes = (byte[])data["data"];
                if (bytes.Length != rawSize)
                    return Truncated($"\"{name}\" decoded to {bytes.Length} byte(s) but declares {rawSize}");
                if (Crc32(bytes) != crc)
                    return Refusal("ZIP_CRC_MISMATCH", $"\"{name}\" does not match its CRC-32 record (corrupted or tampered with)");
                totalBytes += bytes.Length;
                totalCompressed += compSize;
                if (totalBytes > maxTotalBytes)
                    return Refusal("ZIP_TOTAL_TOO_LARGE", $"the archive expands past the {maxTotalBytes} byte total cap");
                entries.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = name, ["data"] = bytes });
                at += 46 + (long)nameLen + extraLen + commentAt;
            }
            if (at != (long)centralOffset + centralSize)
                return Refusal("ZIP_BAD_CENTRAL", "the central directory is not the size its end record declares");
            if (totalCompressed > maxTotalBytes)
                return Refusal("ZIP_TOO_LARGE", $"the entries occupy {totalCompressed} bytes, over the {maxTotalBytes} byte cap");
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true, ["entries"] = entries, ["skippedDirs"] = skippedDirs,
            };
        }

        static int LimitOf(Dictionary<string, object> limits, string key, int dflt)
        {
            if (limits != null && limits.TryGetValue(key, out var v) && v is double d && !double.IsNaN(d)) return (int)d;
            return dflt;
        }

        static byte[] Slice(byte[] buf, int at, int len)
        {
            var outp = new byte[len];
            Buffer.BlockCopy(buf, at, outp, 0, len);
            return outp;
        }

        /// <summary>Why a name may not be extracted, or null when it is acceptable.</summary>
        static string NameProblem(string name)
        {
            if (string.IsNullOrEmpty(name)) return "empty name";
            if (name[0] == '/') return "absolute path";
            if (name.IndexOf('\\') >= 0) return "backslash separator";
            if (name.Length >= 2 && ((name[0] >= 'A' && name[0] <= 'Z') || (name[0] >= 'a' && name[0] <= 'z')) && name[1] == ':')
                return "drive-letter path";
            var segs = name.Split('/');
            foreach (var seg in segs)
                if (seg == "." || seg == ".." || seg.Length == 0) return "a \".\" or \"..\" path segment (or an empty one)";
            return null;
        }

        static Dictionary<string, object> ReadEntry(byte[] buf, uint localOffset, int method, uint compSize, uint rawSize,
            string expectedName, Func<byte[], int, byte[]> inflate)
        {
            long lo = localOffset;
            if (!Has(buf, lo, 30)) return Truncated($"a local header at offset {localOffset} lies outside the file");
            if (ReadU32(buf, (int)lo) != LOCAL_SIG) return Refusal("ZIP_BAD_LOCAL", $"no local file header at offset {localOffset}");
            int localFlags = ReadU16(buf, (int)lo + 6);
            if ((localFlags & 0x0001) != 0) return Refusal("ZIP_ENCRYPTED", "a local header is marked encrypted");
            int nameLen = ReadU16(buf, (int)lo + 26);
            int extraLen = ReadU16(buf, (int)lo + 28);
            if (!Has(buf, lo + 30, nameLen)) return Truncated("a local header's name runs past the end of the file");
            var localName = DecodeEntryName(
                Slice(buf, (int)lo + 30, nameLen),
                Slice(buf, (int)lo + 30 + nameLen, extraLen),
                localFlags);
            bool localOk = localName["ok"] is bool lok && lok;
            if (!localOk || !string.Equals((string)localName["name"], expectedName, StringComparison.Ordinal))
                return Refusal("ZIP_NAME_MISMATCH", $"the local header for \"{expectedName}\" carries a different name");
            long dataStart = lo + 30 + nameLen + extraLen;
            if (!Has(buf, dataStart, compSize)) return Truncated("an entry's compressed data runs past the end of the file");
            var raw = Slice(buf, (int)dataStart, (int)compSize);
            if (method == METHOD_STORE)
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["data"] = raw };
            try
            {
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["data"] = inflate(raw, (int)rawSize) };
            }
            catch (Exception e)
            {
                return Refusal("ZIP_INFLATE_FAILED", $"an entry could not be inflated: {e.Message}");
            }
        }
    }
}
