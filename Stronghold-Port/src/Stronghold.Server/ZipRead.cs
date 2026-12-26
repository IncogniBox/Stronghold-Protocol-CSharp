using System.IO.Compression;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/zip.js readPluginZip`：插件 zip 的安全读取（无 ZIP64、无加密 / 数据描述符 / 链接、无路径穿越、
    /// 无重名与大小写折叠冲突、上限之内），以及 CRC-32。所有拒绝都是 `InstallError('PLUGIN_INSTALL_ZIP', ...)`。
    /// </summary>
    internal static class ZipRead
    {
        const uint EOCD_SIG = 0x06054b50;
        const uint CENTRAL_SIG = 0x02014b50;
        const uint LOCAL_SIG = 0x04034b50;
        const uint ZIP64_LOCATOR = 0x07064b50;

        public sealed class Entry
        {
            public string name;
            public byte[] data;
        }

        static InstallError Reject(string message) => new InstallError("PLUGIN_INSTALL_ZIP", message);

        static uint U16(byte[] b, long at)
        {
            if (at < 0 || at + 2 > b.Length) throw Reject("broken central directory");
            return (uint)(b[at] | (b[at + 1] << 8));
        }

        static uint U32(byte[] b, long at)
        {
            if (at < 0 || at + 4 > b.Length) throw Reject("broken central directory");
            return (uint)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24));
        }

        static long LastIndexOf(byte[] b, byte[] pat)
        {
            for (long i = b.Length - pat.Length; i >= 0; i--)
            {
                bool ok = true;
                for (int k = 0; k < pat.Length; k++) if (b[i + k] != pat[k]) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        static readonly byte[] EOCD_BYTES = { 0x50, 0x4b, 0x05, 0x06 };

        // ---- CRC-32（ZIP / PNG） -------------------------------------------------------------------

        static readonly uint[] CRC_TABLE = BuildCrcTable();

        static uint[] BuildCrcTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        public static uint Crc32(byte[] buf)
        {
            uint c = 0xffffffff;
            foreach (var x in buf) c = CRC_TABLE[(c ^ x) & 0xff] ^ (c >> 8);
            return c ^ 0xffffffff;
        }

        // ---- 名字 / 额外字段 -----------------------------------------------------------------------

        static bool ZipEntryName(string name)
        {
            if (name == null || name.Length == 0 || name.Length > 200) return false;
            if (name.Contains('\\') || name.Contains('\0') || name.Contains(':')) return false;
            if (name.StartsWith("/", StringComparison.Ordinal)) return false;
            string rel = name.EndsWith("/", StringComparison.Ordinal) ? name.Substring(0, name.Length - 1) : name;
            return Manifests.IsPackPath(rel);
        }

        static bool HasZip64Extra(byte[] extra)
        {
            int i = 0;
            while (i + 4 <= extra.Length)
            {
                int id = extra[i] | (extra[i + 1] << 8);
                int n = extra[i + 2] | (extra[i + 3] << 8);
                if (id == 1) return true;
                i += 4 + n;
                if (n > extra.Length) return true;
            }
            return false;
        }

        sealed class Planned
        {
            public string name;
            public int method;
            public uint crc;
            public long compSize;
            public long uncomp;
            public long local;
        }

        /// <summary>`readPluginZip(input, {maxFiles, maxBytes})`。</summary>
        public static List<Entry> Read(byte[] zip, int maxFiles, long maxBytes)
        {
            long endAt = LastIndexOf(zip, EOCD_BYTES);
            if (endAt < 0 || endAt + 22 > zip.Length || U32(zip, endAt) != EOCD_SIG) throw Reject("not a zip archive");
            if (endAt >= 20 && U32(zip, endAt - 20) == ZIP64_LOCATOR) throw Reject("ZIP64 is not accepted");
            uint disks = U16(zip, endAt + 4);
            uint diskEntries = U16(zip, endAt + 8);
            long count = U16(zip, endAt + 10);
            long centralSize = U32(zip, endAt + 12);
            long centralOff = U32(zip, endAt + 16);
            if (disks != 0 || diskEntries == 0xffff || count == 0xffff || centralSize == 0xffffffff || centralOff == 0xffffffff)
                throw Reject("ZIP64 is not accepted");
            if (count > maxFiles) throw Reject(count + " entries, more than " + maxFiles);
            if (centralOff > zip.Length || centralSize > zip.Length || centralOff + centralSize > zip.Length)
                throw Reject("broken central directory");

            long p = centralOff;
            var planned = new List<Planned>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            // 折叠路径 → 拼写与「是不是目录」
            var folded = new Dictionary<string, (string spelling, bool dir)>(StringComparer.Ordinal);
            long total = 0;

            void ClaimFolded(string name)
            {
                bool isDir = name.EndsWith("/", StringComparison.Ordinal);
                var segments = (isDir ? name.Substring(0, name.Length - 1) : name).Split('/');
                string acc = "";
                for (int s = 0; s < segments.Length; s++)
                {
                    string original = segments[s];
                    string key = acc.Length > 0 ? acc + "/" + original.ToLowerInvariant() : original.ToLowerInvariant();
                    bool asDir = s < segments.Length - 1 || isDir;
                    if (!folded.TryGetValue(key, out var prev)) folded[key] = (original, asDir);
                    else if (prev.spelling != original) throw Reject(name + ": path differs only by case");
                    else if (prev.dir != asDir) throw Reject(name + ": path is both a file and a folder");
                    acc = key;
                }
            }

            for (long i = 0; i < count; i++)
            {
                if (p + 46 > centralOff + centralSize || U32(zip, p) != CENTRAL_SIG) throw Reject("broken central directory");
                uint flags = U16(zip, p + 8);
                int method = (int)U16(zip, p + 10);
                uint crc = U32(zip, p + 16);
                long compSize = U32(zip, p + 20);
                long uncomp = U32(zip, p + 24);
                int nameLen = (int)U16(zip, p + 28);
                int extraLen = (int)U16(zip, p + 30);
                int commentLen = (int)U16(zip, p + 32);
                uint attr = U32(zip, p + 38);
                long local = U32(zip, p + 42);
                long next = p + 46 + nameLen + extraLen + commentLen;
                if (next > centralOff + centralSize) throw Reject("broken central directory");
                string name = Encoding.UTF8.GetString(zip, (int)(p + 46), nameLen);
                var extra = new byte[extraLen];
                Array.Copy(zip, p + 46 + nameLen, extra, 0, extraLen);
                uint verNeed = U16(zip, p + 6);
                if (!ZipEntryName(name))
                    throw Reject((name.Length > 80 ? name.Substring(0, 80) : name) + ": not a plain path inside the archive");
                if ((flags & 0x1) != 0) throw Reject(name + ": encrypted entries are not accepted");
                if ((flags & 0x8) != 0) throw Reject(name + ": data descriptors are not accepted");
                if (verNeed >= 45 || compSize == 0xffffffff || uncomp == 0xffffffff || HasZip64Extra(extra))
                    throw Reject(name + ": ZIP64 is not accepted");
                uint mode = attr >> 16;
                uint type = mode & 0xF000;
                if (type == 0xA000) throw Reject(name + ": a symbolic link is not accepted");
                if (type != 0 && type != 0x8000 && type != 0x4000) throw Reject(name + ": not a plain file");
                ClaimFolded(name);
                if (!names.Add(name)) throw Reject(name + ": duplicate name");
                bool directory = name.EndsWith("/", StringComparison.Ordinal) || type == 0x4000;
                if (directory)
                {
                    if (!name.EndsWith("/", StringComparison.Ordinal) || uncomp != 0 || compSize != 0)
                        throw Reject(name + ": not a plain directory entry");
                }
                else
                {
                    if (method != 0 && method != 8) throw Reject(name + ": compression method " + method + " is not supported");
                    if (compSize > maxBytes || uncomp > maxBytes) throw Reject(name + ": uncompressed size is over the limit");
                    total += uncomp;
                    if (total > maxBytes) throw Reject("uncompressed size is over the limit");
                    planned.Add(new Planned { name = name, method = method, crc = crc, compSize = compSize, uncomp = uncomp, local = local });
                }
                p = next;
            }
            if (planned.Count > maxFiles) throw Reject(planned.Count + " files, more than " + maxFiles);

            var outp = new List<Entry>();
            foreach (var e in planned)
            {
                if (e.local + 30 > zip.Length || U32(zip, e.local) != LOCAL_SIG) throw Reject(e.name + ": broken local header");
                uint lVer = U16(zip, e.local + 4);
                uint lFlags = U16(zip, e.local + 6);
                int lMethod = (int)U16(zip, e.local + 8);
                long lComp = U32(zip, e.local + 18);
                long lUncomp = U32(zip, e.local + 22);
                int lName = (int)U16(zip, e.local + 26);
                int lExtra = (int)U16(zip, e.local + 28);
                if ((lFlags & 0x1) != 0 || (lFlags & 0x8) != 0) throw Reject(e.name + ": encrypted or data-descriptor entry");
                if (lMethod != e.method || lComp != e.compSize || lUncomp != e.uncomp)
                    throw Reject(e.name + ": local header does not match the central directory");
                long start = e.local + 30 + lName + lExtra;
                if (start < 0 || start + e.compSize > zip.Length) throw Reject(e.name + ": truncated");
                var localExtra = new byte[lExtra];
                Array.Copy(zip, e.local + 30 + lName, localExtra, 0, lExtra);
                if (lVer >= 45 || HasZip64Extra(localExtra)) throw Reject(e.name + ": ZIP64 is not accepted");
                string localName = Encoding.UTF8.GetString(zip, (int)(e.local + 30), lName);
                if (localName != e.name) throw Reject(e.name + ": local header name does not match");
                var raw = new byte[e.compSize];
                Array.Copy(zip, start, raw, 0, e.compSize);
                byte[] data;
                try
                {
                    data = e.method == 8 ? InflateRaw(raw, e.uncomp) : raw;
                }
                catch (Exception)
                {
                    throw Reject(e.name + ": could not be inflated");
                }
                if (data.Length != e.uncomp) throw Reject(e.name + ": uncompressed size does not match");
                if (Crc32(data) != e.crc) throw Reject(e.name + ": CRC mismatch");
                outp.Add(new Entry { name = e.name, data = data });
            }
            return outp;
        }

        /// <summary>raw deflate；解出的字节超过声明大小即算「无法解压」（原版 maxOutputLength 抛错）。</summary>
        static byte[] InflateRaw(byte[] raw, long limit)
        {
            using var input = new MemoryStream(raw);
            using var ds = new DeflateStream(input, CompressionMode.Decompress);
            using var outp = new MemoryStream();
            var buf = new byte[81920];
            long n = 0;
            while (true)
            {
                int r = ds.Read(buf, 0, buf.Length);
                if (r <= 0) break;
                n += r;
                if (n > limit) throw new InvalidDataException("too large");
                outp.Write(buf, 0, r);
            }
            return outp.ToArray();
        }
    }
}
