using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/bindTickets.js` 的移植：每个 `welcome` 签一张 120 秒、一票一用的绑定票据，
    /// 供工坊包的旁路账号服务把玩家绑到游戏核认的 `playerId` 上。
    ///
    /// 串形状：`v1.&lt;base64url(载荷)&gt;.&lt;base64url(HMAC-SHA256(secret, "v1." + 载荷))&gt;`，
    /// 载荷 = `{ v: 1, pid, iat, exp, jti }`。密钥默认每进程随机（重启即作废）；`SP_BIND_TICKET_SECRET`
    /// 可注入固定密钥（仅测试 / 需要跨进程验证时）。
    /// </summary>
    internal sealed class BindTickets
    {
        const string Prefix = "v1";
        const int JtiBytes = 16;
        const int DefaultTtlMs = 120_000;
        const int DefaultMaxConsumed = 4096;

        readonly byte[] _key;
        readonly double _ttlMs;
        readonly int _maxConsumed;
        readonly Func<double> _now;
        readonly HashSet<string> _consumed = new HashSet<string>(StringComparer.Ordinal);
        readonly Queue<string> _consumedOrder = new Queue<string>();

        public BindTickets(double ttlMs = DefaultTtlMs, int maxConsumed = DefaultMaxConsumed,
            Func<double> now = null, byte[] secret = null)
        {
            _ttlMs = ttlMs > 0 ? ttlMs : DefaultTtlMs;
            _maxConsumed = maxConsumed > 0 ? maxConsumed : DefaultMaxConsumed;
            _now = now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            if (secret != null && secret.Length > 0)
            {
                _key = secret;
            }
            else
            {
                string fromEnv = Environment.GetEnvironmentVariable("SP_BIND_TICKET_SECRET");
                _key = !string.IsNullOrEmpty(fromEnv)
                    ? Encoding.UTF8.GetBytes(fromEnv)
                    : RandomNumberGenerator.GetBytes(32);
            }
        }

        /// <summary>签一张票。`playerId` 必须是本会话的真身（调用方保证，不采信客户端自报）。</summary>
        public string Mint(string playerId)
        {
            double iat = _now();
            var payload = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["pid"] = playerId,
                ["iat"] = iat,
                ["exp"] = iat + _ttlMs,
                ["jti"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(JtiBytes)).ToLowerInvariant(),
            };
            string body = ToB64(Encoding.UTF8.GetBytes(Wire.Stringify(payload)));
            return Prefix + "." + body + "." + Sign(body);
        }

        /// <summary>
        /// 验一张票：先判形状，再判签名（长度先判），最后判过期；`consume` 为真时再走一次性消费。
        /// 失败一律返回原因，不抛。
        /// </summary>
        public (bool ok, string playerId, double expiresAt, string reason) Verify(string ticket, bool consume = false)
        {
            if (ticket == null) return (false, null, 0, "not a string");
            var parts = ticket.Split('.');
            if (parts.Length != 3 || parts[0] != Prefix || parts[1].Length == 0 || parts[2].Length == 0)
                return (false, null, 0, "bad shape");

            string expected = Sign(parts[1]);
            if (parts[2].Length != expected.Length ||
                !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(parts[2]), Encoding.ASCII.GetBytes(expected)))
                return (false, null, 0, "bad signature");

            Dictionary<string, object> payload;
            try
            {
                payload = Stronghold.Sim.Json.Parse(Encoding.UTF8.GetString(FromB64(parts[1])))
                    as Dictionary<string, object>;
            }
            catch
            {
                payload = null;
            }
            if (payload == null) return (false, null, 0, "bad payload");

            if (!payload.TryGetValue("v", out var v) || !(v is double version) || version != 1)
                return (false, null, 0, "bad payload");
            string pid = payload.TryGetValue("pid", out var pidRaw) ? pidRaw as string : null;
            string jti = payload.TryGetValue("jti", out var jtiRaw) ? jtiRaw as string : null;
            double iat = payload.TryGetValue("iat", out var iatRaw) && iatRaw is double i ? i : double.NaN;
            double exp = payload.TryGetValue("exp", out var expRaw) && expRaw is double e ? e : double.NaN;
            if (string.IsNullOrEmpty(pid) || string.IsNullOrEmpty(jti) ||
                double.IsNaN(iat) || double.IsInfinity(iat) ||
                double.IsNaN(exp) || double.IsInfinity(exp))
                return (false, null, 0, "bad payload");

            if (exp <= _now()) return (false, null, 0, "expired");

            if (consume)
            {
                if (_consumed.Contains(jti)) return (false, null, 0, "consumed");
                _consumed.Add(jti);
                _consumedOrder.Enqueue(jti);
                while (_consumed.Count > _maxConsumed && _consumedOrder.Count > 0)
                    _consumed.Remove(_consumedOrder.Dequeue());
            }
            return (true, pid, exp, null);
        }

        string Sign(string body)
        {
            using var hmac = new HMACSHA256(_key);
            return ToB64(hmac.ComputeHash(Encoding.UTF8.GetBytes(Prefix + "." + body)));
        }

        static string ToB64(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        static byte[] FromB64(string text)
        {
            string padded = text.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
            }
            return Convert.FromBase64String(padded);
        }
    }
}
