using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/accounts.js` 移植（`SP_ACCOUNTS=1`，docs/RECORDS.md §2）：**账号名 → 稳定 playerId** 的持久映射、
    /// 口令的 scrypt 派生、以及原子落盘。它不认识 HTTP、不认识 WebSocket —— `hello` 那一侧的接线在
    /// <see cref="Lobby"/>，战绩那一侧的接线在 `/api/records/account/&lt;NAME&gt;`（只借一个 playerId）。
    ///
    /// 口令存储：每个账号 16 字节随机盐 + scrypt 派生 32 字节键（`N=2^15, r=8, p=1`）；文件里只有
    /// `salt` / `hash` 的十六进制，**永不明文、永不回显**。比较一律定长常量时间。
    ///
    /// 落盘走「同目录临时文件（独占创建）+ rename」—— 原子替换，读的人要么看到旧库要么看到新库，看不到半个。
    /// 失败会抛：调用方负责把内存里的值放回去（<see cref="Authenticate"/> 就是这么做的），**绝不吞**。
    ///
    /// 开关语义（业主裁令）：显式 `SP_ACCOUNTS=1`，不是「某个文件恰好存在」—— 账号文件存在与否**不许**悄悄改掉
    /// 握手语义。关掉时这个类根本不构造，`hello` 与从前逐字节相同。
    /// </summary>
    internal sealed class AccountStore
    {
        internal sealed class Account
        {
            public string Name;
            public string PlayerId;
            /// <summary>16 字节盐的十六进制（32 个小写 hex）。</summary>
            public string Salt;
            /// <summary>scrypt 派生键的十六进制（64 个小写 hex）。</summary>
            public string Hash;
        }

        // `accounts.js` 的 PARAMS：一次派生约 32 MiB 内存、单核几十毫秒。
        const int KeyLength = 32;
        const int SaltBytes = 16;
        const int ScryptN = 1 << 15;
        const int ScryptR = 8;
        const int ScryptP = 1;

        static readonly Regex Hex32 = new Regex("^[0-9a-f]{32}$", RegexOptions.Compiled);
        static readonly Regex Hex64 = new Regex("^[0-9a-f]{64}$", RegexOptions.Compiled);
        static readonly Regex TruthyValue = new Regex("^(1|true|yes)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ControlChars = new Regex("[\u0000-\u001f\u007f]", RegexOptions.Compiled);

        readonly string _file;
        readonly Dictionary<string, Account> _byName = new Dictionary<string, Account>(StringComparer.Ordinal);
        /// <summary>插入序（`[...this.byName.values()]` 的落盘顺序）：装载顺序 + 新注册的顺序。</summary>
        readonly List<Account> _rows = new List<Account>();

        public string File => _file;

        /// <summary>`accounts.js` 的 `size`：库里现在有多少条（不含任何口令材料）。</summary>
        public int Size => _byName.Count;

        /// <summary>`accountConfig.js accountsEnabledFromEnv`：`1` / `true` / `yes`，大小写不敏感；其余都是关。</summary>
        public static bool EnabledFromEnv(string raw)
            => !string.IsNullOrEmpty(raw) && TruthyValue.IsMatch(raw);

        public AccountStore(string file)
        {
            _file = file;
            string text;
            try { text = System.IO.File.ReadAllText(file); }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            // 存在但坏掉 ⇒ 抛（**fail closed**，绝不「当空的用」）。
            var rows = Wire.Parse(text);
            object version = Wire.Get(rows, "version");
            if (rows == null || !(version is double v && v == 1) || Wire.Get(rows, "accounts") is not List<object> list)
                throw new InvalidOperationException("invalid account database");
            foreach (var item in list)
            {
                var row = item as Dictionary<string, object>;
                string name = Wire.Str(Wire.Get(row, "name"));
                string playerId = Wire.Str(Wire.Get(row, "playerId"));
                string salt = Wire.Str(Wire.Get(row, "salt"));
                string hash = Wire.Str(Wire.Get(row, "hash"));
                if (row == null || name == null || playerId == null || salt == null || hash == null
                    || !Hex32.IsMatch(salt) || !Hex64.IsMatch(hash) || _byName.ContainsKey(AccountKey(name)))
                    throw new InvalidOperationException("invalid account database entry");
                var account = new Account { Name = name, PlayerId = playerId, Salt = salt, Hash = hash };
                _byName[AccountKey(name)] = account;
                _rows.Add(account);
            }
        }

        /// <summary>口令门槛：长度 + 无控制字符。**不是**强度评分（那会变成一张要维护的规则表）。</summary>
        public static bool ValidPassword(string password)
            => password != null && password.Length >= 8 && password.Length <= 128 && !ControlChars.IsMatch(password);

        /// <summary>账号名的键：NFC 归一 + 小写（`Alice` 与 `alice` 是同一个账号）。</summary>
        public static string AccountKey(string name)
        {
            string normalized;
            // 非法 UTF-16（孤立代理项）在 JS 里只是「匹配不上」，不该让请求变成 500。
            try { normalized = name.Normalize(NormalizationForm.FormC); }
            catch (ArgumentException) { normalized = name; }
            return normalized.ToLowerInvariant();
        }

        /// <summary>`get(name)`：按同一套键做精确匹配；不是字符串就是 null。</summary>
        public Account Get(string name)
            => name == null ? null : (_byName.TryGetValue(AccountKey(name), out var account) ? account : null);

        /// <summary>
        /// `hello` 的认证。`mode` = `login`（必须是已有账号且口令对上）或 `register`（必须没有同名账号）。
        /// 注册时口令不满足门槛 ⇒ `WEAK_PASSWORD`（换个口令，不是「你打错了」）；登录时账号不存在与口令不对
        /// **都**回 `BAD_CREDENTIALS`（分开就是账号枚举）。
        /// </summary>
        public (Account account, string error) Authenticate(string name, string password, string mode)
        {
            if (!ValidPassword(password)) return (null, "WEAK_PASSWORD");
            string key = AccountKey(name);
            _byName.TryGetValue(key, out var existing);
            if (mode == "login")
            {
                if (existing == null) return (null, "BAD_CREDENTIALS");
                byte[] derived = Derive(password, Convert.FromHexString(existing.Salt));
                bool ok = CryptographicOperations.FixedTimeEquals(derived, Convert.FromHexString(existing.Hash));
                return ok ? (existing, null) : (null, "BAD_CREDENTIALS");
            }
            if (mode != "register") return (null, "AUTH_REQUIRED");
            if (existing != null) return (null, "NAME_TAKEN");
            byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
            byte[] hash = Derive(password, salt);
            // 派生是阻塞的：这中间库可能已经被另一条路改过（同一进程内）。再查一次，避免后写覆盖先写。
            if (_byName.ContainsKey(key)) return (null, "NAME_TAKEN");
            var account = new Account
            {
                Name = name,
                PlayerId = "p_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(10)).ToLowerInvariant(),
                Salt = Convert.ToHexString(salt).ToLowerInvariant(),
                Hash = Convert.ToHexString(hash).ToLowerInvariant(),
            };
            _byName[key] = account;
            _rows.Add(account);
            try { Save(); }
            catch
            {
                // 落盘失败 ⇒ 内存回到落盘前的样子，两边不分叉。
                _byName.Remove(key);
                _rows.Remove(account);
                throw;
            }
            return (account, null);
        }

        static byte[] Derive(string password, byte[] salt)
            => Scrypt.HashUtf8(password, salt, ScryptN, ScryptR, ScryptP, KeyLength);

        /// <summary>
        /// 原子替换落盘：同目录临时文件（独占创建，防两个进程撞同一个名字）→ rename 覆盖。
        /// 目录不存在就建；在 Unix 上把权限收到 0600（口令库默认只有属主可读）。
        /// </summary>
        void Save()
        {
            string dir = Path.GetDirectoryName(_file);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var accounts = new List<object>();
            foreach (var row in _rows)
            {
                accounts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = row.Name,
                    ["playerId"] = row.PlayerId,
                    ["salt"] = row.Salt,
                    ["hash"] = row.Hash,
                });
            }
            string payload = Wire.Stringify(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["version"] = 1,
                ["accounts"] = accounts,
            }) + "\n";
            string temporary = _file + "." + Environment.ProcessId + "."
                + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant() + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(payload);
                writer.Flush();
                stream.Flush(true);
            }
            try
            {
                if (!OperatingSystem.IsWindows())
                    System.IO.File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch { /* 权限收紧失败不影响正确性 */ }
            try
            {
                System.IO.File.Move(temporary, _file, overwrite: true);
            }
            catch
            {
                try { System.IO.File.Delete(temporary); } catch { /* 临时文件清不掉不影响正确性 */ }
                throw;
            }
        }
    }
}
