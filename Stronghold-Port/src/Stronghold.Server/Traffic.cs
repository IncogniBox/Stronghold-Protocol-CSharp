using System;
using System.Collections.Generic;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/traffic.js`：这台服务器自启动以来送出 / 收到的量。
    ///   * HTTP：按 `shared/assetPaths.js trafficCategory` 分类（assets / audio / code / data / other）记响应数与
    ///     **真正写出的体字节**（压缩之后；头不计）与 304 数；
    ///   * WebSocket：连接数、两个方向的字节、消息数与压缩前的载荷字节。
    /// `snapshot()` 就是 `GET /healthz?traffic=1` 的 `traffic` 对象。
    ///
    /// 端口差异（如实记）：ASP.NET 的 WebSocket 不暴露 socket 级字节计数，所以 `wireOut` / `wireIn` 用**载荷字节**
    /// 顶上（本端口不实现 permessage-deflate，帧头不计）—— 其余字段与 JS 同形同名。
    /// </summary>
    internal sealed class Traffic
    {
        sealed class Cat
        {
            public long Requests;
            public long Bytes;
            public long NotModified;
        }

        readonly object _gate = new object();
        readonly long _startedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        readonly Dictionary<string, Cat> _http = new Dictionary<string, Cat>(StringComparer.Ordinal);
        long _connections, _wireOut, _wireIn, _payloadOut, _payloadIn, _messagesOut, _messagesIn;
        int _open;

        public Traffic()
        {
            foreach (var c in AssetPaths.TRAFFIC_CATEGORIES) _http[c] = new Cat();
        }

        /// <summary>一条完成的 HTTP 响应（`meter` 的 close 回调）。</summary>
        public void Record(string path, int status, long bytes)
        {
            string cat = AssetPaths.TrafficCategory(path);
            lock (_gate)
            {
                if (!_http.TryGetValue(cat, out var c)) c = _http["other"];
                c.Requests++;
                c.Bytes += bytes;
                if (status == 304) c.NotModified++;
            }
        }

        public void WsOpen()
        {
            lock (_gate) { _connections++; _open++; }
        }

        public void WsClose()
        {
            lock (_gate) { if (_open > 0) _open--; }
        }

        /// <summary>`ws.send` 的一帧（压缩前的载荷字节）。</summary>
        public void WsSent(long bytes)
        {
            lock (_gate) { _messagesOut++; _payloadOut += bytes; _wireOut += bytes; }
        }

        /// <summary>收到的一条消息（解压后的载荷字节）。</summary>
        public void WsReceived(long bytes)
        {
            lock (_gate) { _messagesIn++; _payloadIn += bytes; _wireIn += bytes; }
        }

        /// <summary>`traffic.snapshot()`：纯 JSON 的计数快照。</summary>
        public Dictionary<string, object> Snapshot()
        {
            lock (_gate)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var http = new Dictionary<string, object>(StringComparer.Ordinal);
                long totalRequests = 0, totalBytes = 0;
                foreach (var kv in _http)
                {
                    http[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["requests"] = (double)kv.Value.Requests,
                        ["bytes"] = (double)kv.Value.Bytes,
                        ["notModified"] = (double)kv.Value.NotModified,
                    };
                    totalRequests += kv.Value.Requests;
                    totalBytes += kv.Value.Bytes;
                }
                http["total"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["requests"] = (double)totalRequests,
                    ["bytes"] = (double)totalBytes,
                };
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["since"] = DateTimeOffset.FromUnixTimeMilliseconds(_startedAt).UtcDateTime
                        .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
                    ["seconds"] = (double)Math.Max(0, Math.Round((now - _startedAt) / 1000.0)),
                    ["http"] = http,
                    ["ws"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["connections"] = (double)_connections,
                        ["wireOut"] = (double)_wireOut,
                        ["wireIn"] = (double)_wireIn,
                        ["payloadOut"] = (double)_payloadOut,
                        ["payloadIn"] = (double)_payloadIn,
                        ["messagesOut"] = (double)_messagesOut,
                        ["messagesIn"] = (double)_messagesIn,
                        ["open"] = (double)_open,
                    },
                };
            }
        }
    }

    /// <summary>只做字节计数的响应体包装（`meter` 把 `res.write` / `res.end` 的体字节加起来）。</summary>
    internal sealed class CountingStream : System.IO.Stream
    {
        readonly System.IO.Stream _inner;
        public long Bytes { get; private set; }

        public CountingStream(System.IO.Stream inner) { _inner = inner; }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => _inner.Flush();
        public override System.Threading.Tasks.Task FlushAsync(System.Threading.CancellationToken ct) => _inner.FlushAsync(ct);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, System.IO.SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            Bytes += count;
            _inner.Write(buffer, offset, count);
        }

        public override async System.Threading.Tasks.Task WriteAsync(byte[] buffer, int offset, int count,
            System.Threading.CancellationToken ct)
        {
            Bytes += count;
            await _inner.WriteAsync(buffer, offset, count, ct);
        }

        public override System.Threading.Tasks.ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
            System.Threading.CancellationToken ct = default)
        {
            Bytes += buffer.Length;
            return _inner.WriteAsync(buffer, ct);
        }
    }
}
