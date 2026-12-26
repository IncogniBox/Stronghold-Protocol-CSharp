using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/files.js` 的压缩那一半：`acceptEncoding` 的 q 值解析、`pickEncoding` 的选择规则（br 要**至少**
    /// 和 gzip 一样高；单独的 `*` 永远不选 br）、brotli / gzip 压缩，以及那份按字节数淘汰的 LRU 缓存。
    /// 压缩后的**字节**由 zlib / brotli 实现决定，C# 与 Node 不可能逐字节相同 —— 这一层只保证协议面（选哪个编码、
    /// `-br` / `-gz` 的 ETag 后缀、`Content-Length`、阈值、Range 时压缩关闭）与原版一致。
    /// </summary>
    internal static class StaticCompression
    {
        /// <summary>`files.js GZIP_MIN_BYTES`：小于它的文件不压缩。</summary>
        public const int MinBytes = 512;
        /// <summary>`files.js GZIP_CACHE_MAX_FILE`：比它大的文件流式压缩（没有缓存、没有 Content-Length）。</summary>
        public const long CacheMaxFile = 8L << 20;
        /// <summary>`files.js GZIP_CACHE_MAX_TOTAL`：缓存上限。</summary>
        public const long CacheMaxTotal = 96L << 20;

        static readonly Regex QRe = new("^\\s*q=([0-9.]+)\\s*$", RegexOptions.Compiled);

        /// <summary>`files.js acceptedEncodings`：`{ token: q }`（小写；畸形 q 算 0）。</summary>
        static Dictionary<string, double> AcceptedEncodings(string header)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(header)) return outp;
            foreach (var part in header.Split(','))
            {
                var pieces = part.Trim().ToLowerInvariant().Split(';');
                string token = pieces[0].Trim();
                if (token.Length == 0) continue;
                double q = 1;
                for (int i = 1; i < pieces.Length; i++)
                {
                    var m = QRe.Match(pieces[i]);
                    if (!m.Success) continue;
                    q = double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
                }
                outp[token] = !double.IsNaN(q) && !double.IsInfinity(q) ? q : 0;
            }
            return outp;
        }

        /// <summary>
        /// `files.js pickEncoding`：客户端点了 brotli（q &gt; 0）且不比 gzip 低 ⇒ `br`；否则接受 gzip（或 `*`）⇒ `gzip`；
        /// 否则 null（identity）。
        /// </summary>
        public static string Pick(string header)
        {
            var acc = AcceptedEncodings(header);
            double brQ = acc.TryGetValue("br", out var b) ? b : 0;
            double gzQ = acc.TryGetValue("gzip", out var g) ? g
                : acc.TryGetValue("x-gzip", out var xg) ? xg
                : acc.TryGetValue("*", out var star) ? star
                : 0;
            if (brQ > 0 && brQ >= gzQ) return "br";
            if (gzQ > 0) return "gzip";
            return null;
        }

        /// <summary>`files.js compress`：`raw` 用 `encoding`（`br` / `gzip`）压一遍。</summary>
        public static byte[] Compress(byte[] raw, string encoding)
        {
            using var ms = new MemoryStream(raw.Length / 2 + 64);
            if (encoding == "br")
            {
                using (var br = new BrotliStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                    br.Write(raw, 0, raw.Length);
            }
            else
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                    gz.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }

        /// <summary>`files.js compressStream`：大文件用的流式压缩器。</summary>
        public static Stream StreamFor(Stream target, string encoding)
            => encoding == "br"
                ? new BrotliStream(target, CompressionLevel.Optimal, leaveOpen: true)
                : new GZipStream(target, CompressionLevel.Optimal, leaveOpen: true);
    }

    /// <summary>
    /// `files.js CompressCache`：按字节数淘汰的 LRU（每个文件 + 编码一份），同一份同时只压一次。
    /// </summary>
    internal sealed class CompressCache
    {
        sealed class Entry
        {
            public string Key;
            public byte[] Bytes;
        }

        readonly long _maxTotal;
        readonly object _lock = new();
        readonly Dictionary<string, LinkedListNode<Entry>> _map = new(StringComparer.Ordinal);
        readonly LinkedList<Entry> _order = new();
        readonly Dictionary<string, Task<byte[]>> _inflight = new(StringComparer.Ordinal);
        long _total;

        public CompressCache(long maxTotal = StaticCompression.CacheMaxTotal) { _maxTotal = maxTotal; }

        /// <summary>`CompressCache.get`：命中就把它挪到最前；没有就压一次（同一 key 的并发请求共用一次压缩）。</summary>
        public async Task<byte[]> GetAsync(string key, Func<Task<byte[]>> read, string encoding)
        {
            Task<byte[]> pending = null;
            lock (_lock)
            {
                if (_map.TryGetValue(key, out var node))
                {
                    _order.Remove(node);
                    _order.AddFirst(node);
                    return node.Value.Bytes;
                }
                if (!_inflight.TryGetValue(key, out pending))
                {
                    pending = CompressAndStore(key, read, encoding);
                    _inflight[key] = pending;
                }
            }
            try { return await pending; }
            finally { lock (_lock) _inflight.Remove(key); }
        }

        async Task<byte[]> CompressAndStore(string key, Func<Task<byte[]>> read, string encoding)
        {
            byte[] raw = await read();
            byte[] outp = StaticCompression.Compress(raw, encoding);
            lock (_lock) Store(key, outp);
            return outp;
        }

        void Store(string key, byte[] buf)
        {
            if (buf.Length > _maxTotal) return;
            _map[key] = _order.AddFirst(new Entry { Key = key, Bytes = buf });
            _total += buf.Length;
            while (_total > _maxTotal && _order.Last != null)
            {
                var last = _order.Last.Value;
                _order.RemoveLast();
                _map.Remove(last.Key);
                _total -= last.Bytes.Length;
            }
        }
    }
}
