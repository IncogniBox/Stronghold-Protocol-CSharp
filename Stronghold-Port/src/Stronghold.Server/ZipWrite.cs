using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/zip.js zipFiles` + `pack.js zipPlugin`：把插件文件夹打成可下载的 zip。
    ///
    /// 确定性：条目按名字排序、固定 1980-01-01 时间戳、无额外字段；图片 / 音频 / 字体 / zip 原样存放，
    /// 其余走 raw deflate（`CompressionLevel.SmallestSize`），压缩后反而更大就改存放。
    /// **已知差异**：.NET 与 Node 的 zlib 在同等级下输出的压缩字节不同，所以本实现产出的 zip 与 Node **不逐字节相同**
    /// （内容、条目名、顺序、CRC 相同；解压后可逐字节对比）。
    /// </summary>
    internal static class ZipWrite
    {
        static readonly HashSet<string> Stored = new(StringComparer.Ordinal)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".mp3", ".ogg", ".woff2", ".zip",
        };
        static readonly Regex ExtRe = new("\\.[^./]+$", RegexOptions.CultureInvariant);
        static readonly Regex VersionRe = new("^[0-9A-Za-z.+-]{1,64}$", RegexOptions.CultureInvariant);

        internal sealed class Item
        {
            public string name;
            public byte[] data;
        }

        static byte[] Deflate(byte[] data)
        {
            using var ms = new MemoryStream();
            using (var ds = new DeflateStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
                ds.Write(data, 0, data.Length);
            return ms.ToArray();
        }

        static void U16(byte[] b, int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at), (ushort)v);
        static void U32(byte[] b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);

        /// <summary>`zipFiles(entries)`：条目已排好序再写。</summary>
        public static byte[] ZipFiles(List<Item> entries)
        {
            var list = entries.OrderBy(e => e.name, StringComparer.Ordinal).ToList();
            var locals = new List<byte[]>();
            var centrals = new List<byte[]>();
            long offset = 0;
            foreach (var e in list)
            {
                var name = Encoding.UTF8.GetBytes(e.name);
                var data = e.data;
                var ext = ExtRe.Match(e.name);
                bool deflate = data.Length > 0 && !(ext.Success && Stored.Contains(ext.Value.ToLowerInvariant()));
                var body = deflate ? Deflate(data) : data;
                int method = deflate && body.Length < data.Length ? 8 : 0;
                var stored = method == 8 ? body : data;
                uint crc = ZipRead.Crc32(data);

                var local = new byte[30];
                U32(local, 0, 0x04034b50);
                U16(local, 4, 20);          // version needed: 2.0
                U16(local, 6, 0x0800);      // UTF-8 names
                U16(local, 8, method);
                U16(local, 10, 0);          // DOS time
                U16(local, 12, (1 << 5) | 1); // DOS date: 1980-01-01
                U32(local, 14, crc);
                U32(local, 18, (uint)stored.Length);
                U32(local, 22, (uint)data.Length);
                U16(local, 26, name.Length);
                U16(local, 28, 0);
                locals.Add(local);
                locals.Add(name);
                locals.Add(stored);

                var central = new byte[46];
                U32(central, 0, 0x02014b50);
                U16(central, 4, 0x0314);    // made by: Unix, 2.0
                U16(central, 6, 20);
                U16(central, 8, 0x0800);
                U16(central, 10, method);
                U16(central, 12, 0);
                U16(central, 14, (1 << 5) | 1);
                U32(central, 16, crc);
                U32(central, 20, (uint)stored.Length);
                U32(central, 24, (uint)data.Length);
                U16(central, 28, name.Length);
                U16(central, 30, 0);
                U16(central, 32, 0);
                U16(central, 34, 0);
                U16(central, 36, 0);
                U32(central, 38, (uint)(0x81A4u << 16)); // 0100644 << 16
                U32(central, 42, (uint)offset);
                centrals.Add(central);
                centrals.Add(name);

                offset += local.Length + name.Length + stored.Length;
            }
            long centralSize = centrals.Sum(b => (long)b.Length);
            var end = new byte[22];
            U32(end, 0, 0x06054b50);
            U16(end, 8, list.Count);
            U16(end, 10, list.Count);
            U32(end, 12, (uint)centralSize);
            U32(end, 16, (uint)offset);

            var outp = new List<byte>();
            foreach (var b in locals) outp.AddRange(b);
            foreach (var b in centrals) outp.AddRange(b);
            outp.AddRange(end);
            return outp.ToArray();
        }

        /// <summary>`zipPlugin(dir)`：`{ name, body, files }`（`files` 是相对路径表）。</summary>
        public static (string name, byte[] body, List<object> files) ZipPlugin(string dir, string id)
        {
            string version = "0.0.0";
            object cls = null;
            try
            {
                var m = Json.Parse(File.ReadAllText(Path.Combine(dir, "plugin.json"))) as Dictionary<string, object>;
                if (m != null)
                {
                    if (m.TryGetValue("version", out var v) && v is string s && VersionRe.IsMatch(s)) version = s;
                    if (m.TryGetValue("class", out var c) && c is string cs) cls = cs;
                }
            }
            catch (Exception) { /* 文件夹自己的检查会说原因 */ }

            var all = PluginFileWalk.List(dir, out string truncated);
            var listed = all.OfType<Dictionary<string, object>>()
                .Where(f => !Equals(Wire.Get(f, "link"), true)).ToList();
            long bytes = (long)listed.Sum(f => Wire.Num(Wire.Get(f, "bytes")));
            double bytesLimit = Manifests.PluginByteLimit(cls);
            string over = truncated != null ? PluginFileWalk.WhereText(truncated)
                : listed.Count > PluginFileWalk.PluginFilesLimit ? "more than " + PluginFileWalk.PluginFilesLimit + " files"
                : bytes > bytesLimit
                    ? "more than " + GameLogicShared.JsNum(bytesLimit / 1048576.0) + " MB"
                    : null;
            if (over != null)
                throw new StudioError("PLUGIN_FILE_SIZE", 413,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["where"] = over },
                    id + ": " + over + " — not zipped");

            var files = new List<object>();
            var entries = new List<Item>();
            foreach (var f in listed)
            {
                string rel = Wire.Str(Wire.Get(f, "rel"));
                if (rel == null) continue;
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                files.Add(rel);
                entries.Add(new Item { name = id + "/" + rel, data = File.ReadAllBytes(abs) });
            }
            return (id + "-" + version + ".zip", ZipFiles(entries), files);
        }
    }
}
