using System.IO.Compression;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/mediaValidation.js`：工坊上传的 PNG（皮肤槽位、`PUT files/*`、fx 表单）。PNG 头、块顺序、CRC、
    /// 解压后的扫描行与每行过滤器都要合法；fx 纹理另有 8-bit / RGB(A) / 2048 的尺寸规矩。
    /// </summary>
    internal static class StudioMedia
    {
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        const long PngRawBytes = 256L * 1024 * 1024;

        static readonly Dictionary<int, int[]> Depths = new()
        {
            [0] = new[] { 1, 2, 4, 8, 16 },
            [2] = new[] { 8, 16 },
            [3] = new[] { 1, 2, 4, 8 },
            [4] = new[] { 8, 16 },
            [6] = new[] { 8, 16 },
        };
        static readonly Dictionary<int, int> Channels = new() { [0] = 1, [2] = 3, [3] = 1, [4] = 2, [6] = 4 };
        static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        static readonly byte[] IHDR = { 0x49, 0x48, 0x44, 0x52 };
        static readonly byte[] PLTE = { 0x50, 0x4c, 0x54, 0x45 };
        static readonly byte[] IDAT = { 0x49, 0x44, 0x41, 0x54 };
        static readonly byte[] IEND = { 0x49, 0x45, 0x4e, 0x44 };

        static readonly uint[] CrcTable = BuildCrcTable();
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

        /// <summary>`crc32(buf)`（ZIP / PNG 那一个）。</summary>
        public static uint Crc32(byte[] buf, int start, int length)
        {
            uint c = 0xffffffff;
            for (int i = start; i < start + length; i++) c = CrcTable[(c ^ buf[i]) & 0xff] ^ (c >> 8);
            return c ^ 0xffffffff;
        }

        static bool Segment(byte[] bytes, int at, byte[] what)
        {
            if (at < 0 || at + what.Length > bytes.Length) return false;
            for (int i = 0; i < what.Length; i++) if (bytes[at + i] != what[i]) return false;
            return true;
        }

        static long Be32(byte[] b, int at)
            => ((long)b[at] << 24) | ((long)b[at + 1] << 16) | ((long)b[at + 2] << 8) | b[at + 3];

        /// <summary>`validatePng(bytes, rel, { fx })`：不合法一律 `PLUGIN_PART_SHAPE`（params 带 where / detail）。</summary>
        public static void ValidatePng(byte[] bytes, string rel, bool fx)
        {
            void Fail(string why) => throw new StudioError("PLUGIN_PART_SHAPE", 400,
                M("where", rel, "detail", rel + ": " + why));
            if (bytes.Length < 33 || !Segment(bytes, 0, Signature) || !Segment(bytes, 12, IHDR))
                Fail("image must be PNG");
            long w = Be32(bytes, 16), h = Be32(bytes, 20);
            int depth = bytes[24], color = bytes[25];
            if (w == 0 || h == 0 || w > 0x7fffffff || h > 0x7fffffff
                || !Depths.TryGetValue(color, out var depths) || Array.IndexOf(depths, depth) < 0
                || bytes[26] != 0 || bytes[27] != 0 || bytes[28] > 1)
                Fail("invalid PNG header");
            if (fx && (w > 2048 || h > 2048 || depth != 8 || (color != 2 && color != 6) || bytes[28] != 0))
                Fail("effect texture: 8-bit non-interlaced RGB/RGBA PNG, at most 2048 square");
            int interlace = bytes[28];
            var passesSpec = interlace != 0
                ? new[] { new[] { 0, 0, 8, 8 }, new[] { 4, 0, 8, 8 }, new[] { 0, 4, 4, 8 }, new[] { 2, 0, 4, 4 },
                          new[] { 0, 2, 2, 4 }, new[] { 1, 0, 2, 2 }, new[] { 0, 1, 1, 2 } }
                : new[] { new[] { 0, 0, 1, 1 } };
            var passes = new List<(long Width, long Height, long Stride)>();
            long size = 0;
            foreach (var p in passesSpec)
            {
                long pw = Math.Max(0, (w - p[0] + p[2] - 1) / p[2]);
                long ph = Math.Max(0, (h - p[1] + p[3] - 1) / p[3]);
                if (pw == 0 || ph == 0) continue;
                long stride = (pw * depth * Channels[color] + 7) / 8 + 1;
                passes.Add((pw, ph, stride));
                size += stride * ph;
            }
            if (size < 0 || size > PngRawBytes) Fail("decoded PNG exceeds 256 MiB");

            bool end = false, palette = false, dataEnded = false;
            var chunks = new List<byte[]>();
            for (long off = 8; off < bytes.Length;)
            {
                if (off + 12 > bytes.Length) Fail("truncated PNG chunk");
                long n = Be32(bytes, (int)off);
                int typeAt = (int)off + 4;
                if (n > 0x7fffffff || off + 12 + n > bytes.Length) Fail("truncated PNG chunk");
                for (int i = 0; i < 4; i++)
                {
                    byte b = bytes[typeAt + i];
                    if (!((b >= 0x41 && b <= 0x5a) || (b >= 0x61 && b <= 0x7a))) Fail("invalid PNG chunk type");
                }
                if (bytes[typeAt + 2] > 0x5a) Fail("invalid PNG chunk type");
                byte[] type = { bytes[typeAt], bytes[typeAt + 1], bytes[typeAt + 2], bytes[typeAt + 3] };
                if (type.SequenceEqual(IHDR) && (off != 8 || n != 13)) Fail("invalid PNG header");
                if (type[0] <= 0x5a && !type.SequenceEqual(IHDR) && !type.SequenceEqual(PLTE)
                    && !type.SequenceEqual(IDAT) && !type.SequenceEqual(IEND)) Fail("unsupported PNG chunk");
                uint crc = Crc32(bytes, typeAt, 4 + (int)n);
                if (crc != (uint)Be32(bytes, (int)(off + 8 + n))) Fail("PNG checksum mismatch");
                if (type.SequenceEqual(PLTE))
                {
                    if (palette || chunks.Count > 0 || n == 0 || n % 3 != 0 || n > 768
                        || color == 0 || color == 4 || (color == 3 && n / 3 > Math.Pow(2, depth)))
                        Fail("invalid PNG palette");
                    palette = true;
                }
                if (type.SequenceEqual(IDAT))
                {
                    if (dataEnded || (color == 3 && !palette)) Fail("invalid PNG data order");
                    var chunk = new byte[n];
                    Array.Copy(bytes, (int)off + 8, chunk, 0, (int)n);
                    chunks.Add(chunk);
                }
                else if (chunks.Count > 0) dataEnded = true;
                off += 12 + n;
                if (type.SequenceEqual(IEND))
                {
                    end = true;
                    if (n != 0 || off != bytes.Length) Fail("invalid PNG end");
                    break;
                }
            }
            if (!end || chunks.Count == 0) Fail("incomplete PNG");

            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                foreach (var c in chunks) ms.Write(c, 0, c.Length);
                compressed = ms.ToArray();
            }
            byte[] raw;
            try
            {
                using var input = new MemoryStream(compressed);
                using var z = new ZLibStream(input, CompressionMode.Decompress);
                using var outp = new MemoryStream();
                var buf = new byte[81920];
                long total = 0;
                int read;
                while ((read = z.Read(buf, 0, buf.Length)) > 0)
                {
                    total += read;
                    if (total > size) throw new InvalidDataException("over the limit");
                    outp.Write(buf, 0, read);
                }
                raw = outp.ToArray();
            }
            catch (Exception) { Fail("invalid PNG encoding"); return; }
            if (raw.LongLength != size) Fail("invalid PNG pixel data");
            long offset = 0;
            foreach (var p in passes)
                for (long y = 0; y < p.Height; y++, offset += p.Stride)
                    if (raw[offset] > 4) Fail("invalid PNG filter");
        }

        /// <summary>`effectImages(files, id)`：覆盖层里 fx 翻页图与效果索引点名的 PNG。</summary>
        public static HashSet<string> EffectImages(StudioFiles files, string id)
        {
            var images = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var manifest = Json.Parse(File.ReadAllText(files.Stat(id, "plugin.json"))) as Dictionary<string, object>;
                object overlayRaw = Get(manifest, "assets");
                if (overlayRaw is string rel)
                    overlayRaw = Json.Parse(File.ReadAllText(files.Stat(id, rel)));
                var overlay = overlayRaw as Dictionary<string, object>;
                var fx = Get(overlay, "fx") as Dictionary<string, object>;
                if (Get(fx, "flipbooks") is Dictionary<string, object> flipbooks)
                    foreach (var bRaw in flipbooks.Values)
                        if (bRaw is Dictionary<string, object> b && Get(b, "image") is string image) images.Add(image);
                if (Get(fx, "index") is string indexRel)
                {
                    var index = Json.Parse(File.ReadAllText(files.Stat(id, indexRel))) as Dictionary<string, object>;
                    if (Get(index, "textures") is Dictionary<string, object> textures)
                        foreach (var tRaw in textures.Values)
                            if (tRaw is Dictionary<string, object> t && Get(t, "file") is string file) images.Add(file);
                }
            }
            catch (StudioError e) { if (e.Code == "PLUGIN_STUDIO_PATH") throw; }
            catch (Exception) { /* 文件夹检查会报坏文档 */ }
            return images;
        }

        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
    }
}
