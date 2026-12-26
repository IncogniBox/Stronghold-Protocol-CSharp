using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>一个持久账号（0.4.2 全新账号中心）：登录名 / 口令散列 / 代号 / 头像 / 云存档 / 战绩。</summary>
    internal sealed class AccountEntry
    {
        public string Id;
        public string Username;
        public string UsernameKey;
        public string Name;
        public string Salt;
        public string Hash;
        public int Iterations;
        /// <summary>审核通过、对所有人公开的头像（data URL）；待审核 / 被拒绝的新头像不进这里。</summary>
        public string Avatar;
        /// <summary>头像审核状态：none | pending | approved | rejected。</summary>
        public string AvatarStatus = "none";
        public double AvatarSubmittedAt;
        public double AvatarReviewedAt;
        public string AvatarReviewer;
        /// <summary>本地持久化的管理员标记（账号表里的管理员；与 SP_ACCOUNT_ADMINS 并集生效）。</summary>
        public bool Admin;
        public double CreatedAt;
        public double UpdatedAt;
        public Dictionary<string, object> Prefs = new(StringComparer.Ordinal);
        public double PrefsAt;
        public List<Dictionary<string, object>> Records = new();

        /// <summary>账号在游戏会话里的稳定 playerId（重登 / 换设备 / 服务重启都不变）。</summary>
        public string PlayerId => "p_acct_" + Id;
    }

    /// <summary>头像审核区里的一条待审头像（<c>&lt;state&gt;/avatar-review.json</c>）。</summary>
    internal sealed class PendingAvatar
    {
        public string AccountId;
        public string Username;
        public string Name;
        public double SubmittedAt;
        public string DataUrl;
    }

    /// <summary>账号会话令牌（只存散列，不存明文）。</summary>
    internal sealed class AccountSession
    {
        public string TokenHash;
        public string AccountId;
        public double CreatedAt;
        public double LastSeenAt;
        public double ExpiresAt;
    }

    internal sealed class AccountOpResult
    {
        public string Error;
        public string Message;
        public AccountEntry Account;
        public string Token;

        public static AccountOpResult Fail(string error, string message = null)
            => new() { Error = error, Message = message ?? AccountText.Message(error) };
    }

    internal static class AccountText
    {
        static readonly Dictionary<string, string> Map = new(StringComparer.Ordinal)
        {
            ["AUTH_REQUIRED"] = "请先登录账号",
            ["BAD_CREDENTIALS"] = "账号名或密码不正确",
            ["NAME_TAKEN"] = "该用户名已被占用",
            ["WEAK_PASSWORD"] = "密码至少 8 位，且不能含控制字符",
            ["BAD_USERNAME"] = "用户名需为 3–24 位字母、数字、下划线或连字符",
            ["BAD_MSG"] = "请求格式不正确",
            ["BAD_AVATAR"] = "头像需为不超过 160 KB 的 PNG / JPEG / WebP 图片",
            ["PREFS_TOO_LARGE"] = "云存档数据超出大小限制",
            ["RATE"] = "操作过于频繁，请稍后再试",
            ["ACTIVE_REQUIRED"] = "当前密码不正确",
            ["FORBIDDEN"] = "你没有该操作的权限",
            ["NOT_FOUND"] = "接口或记录不存在",
        };

        public static string Message(string code)
            => code != null && Map.TryGetValue(code, out var s) ? s : (code ?? "操作失败");
    }

    /// <summary>
    /// 账号库：&lt;state&gt;/accounts.json（原子写）。重新设计的一层，不复用旧 Forge 的 accounts.json / 绑定票据。
    /// 口令用 .NET 内置 PBKDF2-HMAC-SHA256（随机盐、常数时间比较）；会话令牌 256 位随机数，磁盘只存 SHA-256。
    /// </summary>
    internal sealed class AccountStore
    {
        const int Pbkdf2Iterations = 210_000;
        const int SaltBytes = 16;
        const int KeyBytes = 32;
        const int TokenBytes = 32;
        const double SessionTtlMs = 180.0 * 24 * 3600 * 1000; // 令牌 180 天，滑动续期
        const int MaxRecords = 200;
        const int MaxPrefsBytes = 2 * 1024 * 1024;
        const int MaxAvatarChars = 160 * 1024;
        const int LoginFailLimit = 10;
        const double LoginFailWindowMs = 10 * 60 * 1000;
        const int RegisterLimit = 10;
        const double RegisterWindowMs = 60 * 60 * 1000;

        static readonly Regex UsernameRe = new(@"^[A-Za-z0-9_-]{3,24}$", RegexOptions.Compiled);
        static readonly Regex ControlRe = new("[\u0000-\u001f\u007f]", RegexOptions.Compiled);
        static readonly Regex PrefKeyRe = new(@"^[a-z][a-z0-9._-]{0,47}$", RegexOptions.Compiled);
        static readonly Regex AvatarRe = new(@"^data:image/(png|jpeg|webp);base64,[A-Za-z0-9+/=]+$", RegexOptions.Compiled);

        sealed class Window { public double Start; public int Count; }

        readonly object _gate = new();
        readonly string _path;
        readonly string _reviewPath;
        readonly Dictionary<string, AccountEntry> _accounts = new(StringComparer.Ordinal);
        readonly Dictionary<string, string> _byUsername = new(StringComparer.Ordinal);
        readonly Dictionary<string, AccountSession> _sessions = new(StringComparer.Ordinal);
        readonly Dictionary<string, PendingAvatar> _pendingAvatars = new(StringComparer.Ordinal);
        readonly Dictionary<string, Window> _loginFails = new(StringComparer.Ordinal);
        readonly Dictionary<string, Window> _registerCounts = new(StringComparer.Ordinal);
        /// <summary>有审核权限的账号（SP_ACCOUNT_ADMINS，逗号 / 空格分隔的用户名，小写）。</summary>
        readonly HashSet<string> _admins = new(StringComparer.Ordinal);

        public string FilePath => _path;

        public int Count { get { lock (_gate) return _accounts.Count; } }

        public AccountStore(string stateDir)
        {
            Directory.CreateDirectory(stateDir);
            _path = Path.Combine(stateDir, "accounts.json");
            _reviewPath = Path.Combine(stateDir, "avatar-review.json");
            string rawAdmins = Environment.GetEnvironmentVariable("SP_ACCOUNT_ADMINS") ?? "";
            foreach (var part in rawAdmins.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                _admins.Add(UsernameKey(part));
            Load();
            LoadReview();
            ReconcileAvatars();
            var reviewers = new SortedSet<string>(_admins, StringComparer.Ordinal);
            foreach (var a in _accounts.Values)
                if (a.Admin) reviewers.Add(a.UsernameKey);
            if (reviewers.Count > 0)
                Console.WriteLine("[accounts] avatar reviewers: " + string.Join(", ", reviewers));
        }

        /// <summary>账号是否有头像审核权限（账号表里的管理员标记，或 SP_ACCOUNT_ADMINS 指定的用户名）。</summary>
        public bool IsAdmin(AccountEntry entry)
            => entry != null && (entry.Admin || (_admins.Count > 0 && _admins.Contains(entry.UsernameKey)));

        public AccountEntry FindByUsername(string username)
        {
            string key = UsernameKey(username);
            if (key.Length == 0) return null;
            lock (_gate) return _byUsername.TryGetValue(key, out var id) && _accounts.TryGetValue(id, out var a) ? a : null;
        }

        /// <summary>账号待审头像的 data URL（没有待审时 null）。</summary>
        public string PendingAvatarData(string accountId)
        {
            if (string.IsNullOrEmpty(accountId)) return null;
            lock (_gate) return _pendingAvatars.TryGetValue(accountId, out var p) ? p.DataUrl : null;
        }

        // ---------------------------------------------------------------------------------------------
        // persistence
        // ---------------------------------------------------------------------------------------------

        static double Num(Dictionary<string, object> d, string key, double fallback = 0)
            => d != null && d.TryGetValue(key, out var v) ? Wire.Num(v, fallback) : fallback;

        static string Str(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v as string : null;

        void Load()
        {
            if (!File.Exists(_path)) return;
            try
            {
                string text = File.ReadAllText(_path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return;
                var root = Wire.Parse(text);
                if (root == null) throw new InvalidDataException("not a JSON object");
                double now = NowMs();
                if (Wire.Get(root, "accounts") is List<object> accounts)
                {
                    foreach (var raw in accounts)
                    {
                        if (!(raw is Dictionary<string, object> d)) continue;
                        string id = Str(d, "id");
                        string username = Str(d, "username");
                        string key = Str(d, "usernameKey");
                        string hash = Str(d, "hash");
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(username) || string.IsNullOrEmpty(key) || string.IsNullOrEmpty(hash))
                            continue;
                        var entry = new AccountEntry
                        {
                            Id = id,
                            Username = username,
                            UsernameKey = key,
                            Name = Str(d, "name") ?? username,
                            Salt = Str(d, "salt") ?? "",
                            Hash = hash,
                            Iterations = (int)Num(d, "iterations", Pbkdf2Iterations),
                            Avatar = Str(d, "avatar"),
                            AvatarStatus = Str(d, "avatarStatus") ?? (Str(d, "avatar") != null ? "approved" : "none"),
                            AvatarSubmittedAt = Num(d, "avatarSubmittedAt", 0),
                            AvatarReviewedAt = Num(d, "avatarReviewedAt", 0),
                            AvatarReviewer = Str(d, "avatarReviewer"),
                            Admin = Wire.Get(d, "admin") is bool adminFlag && adminFlag,
                            CreatedAt = Num(d, "createdAt", now),
                            UpdatedAt = Num(d, "updatedAt", now),
                            PrefsAt = Num(d, "prefsAt", 0),
                        };
                        if (Wire.Get(d, "prefs") is Dictionary<string, object> prefs)
                            entry.Prefs = new Dictionary<string, object>(prefs, StringComparer.Ordinal);
                        if (Wire.Get(d, "records") is List<object> records)
                        {
                            foreach (var r in records)
                                if (r is Dictionary<string, object> rec) entry.Records.Add(rec);
                        }
                        _accounts[id] = entry;
                        _byUsername[key] = id;
                    }
                }
                if (Wire.Get(root, "sessions") is List<object> sessions)
                {
                    foreach (var raw in sessions)
                    {
                        if (!(raw is Dictionary<string, object> d)) continue;
                        string th = Str(d, "tokenHash");
                        string aid = Str(d, "accountId");
                        if (string.IsNullOrEmpty(th) || string.IsNullOrEmpty(aid) || !_accounts.ContainsKey(aid)) continue;
                        double expires = Num(d, "expiresAt", now + SessionTtlMs);
                        if (expires <= now) continue;
                        _sessions[th] = new AccountSession
                        {
                            TokenHash = th, AccountId = aid,
                            CreatedAt = Num(d, "createdAt", now),
                            LastSeenAt = Num(d, "lastSeenAt", now),
                            ExpiresAt = expires,
                        };
                    }
                }
            }
            catch (Exception e)
            {
                // 坏库不阻断开服：留一份带时间戳的损坏副本，空库继续（日志里明确点名）。
                Console.Error.WriteLine("[accounts] unreadable account database (" + e.Message + "); starting with an empty store");
                try { File.Move(_path, _path + ".damaged-" + DateTimeOffset.UtcNow.ToUnixTimeSeconds(), true); }
                catch { /* ignore */ }
                _accounts.Clear();
                _byUsername.Clear();
                _sessions.Clear();
            }
        }

        void SaveLocked()
        {
            var accounts = new List<object>();
            foreach (var a in _accounts.Values)
            {
                accounts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = a.Id,
                    ["username"] = a.Username,
                    ["usernameKey"] = a.UsernameKey,
                    ["name"] = a.Name,
                    ["salt"] = a.Salt,
                    ["hash"] = a.Hash,
                    ["iterations"] = (double)a.Iterations,
                    ["avatar"] = a.Avatar,
                    ["avatarStatus"] = a.AvatarStatus ?? "none",
                    ["avatarSubmittedAt"] = a.AvatarSubmittedAt,
                    ["avatarReviewedAt"] = a.AvatarReviewedAt,
                    ["avatarReviewer"] = a.AvatarReviewer,
                    ["admin"] = a.Admin,
                    ["createdAt"] = a.CreatedAt,
                    ["updatedAt"] = a.UpdatedAt,
                    ["prefsAt"] = a.PrefsAt,
                    ["prefs"] = a.Prefs,
                    ["records"] = a.Records.Cast<object>().ToList(),
                });
            }
            var sessions = new List<object>();
            foreach (var s in _sessions.Values)
            {
                sessions.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tokenHash"] = s.TokenHash,
                    ["accountId"] = s.AccountId,
                    ["createdAt"] = s.CreatedAt,
                    ["lastSeenAt"] = s.LastSeenAt,
                    ["expiresAt"] = s.ExpiresAt,
                });
            }
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["accounts"] = accounts,
                ["sessions"] = sessions,
            };
            try
            {
                string tmp = _path + ".tmp-" + Guid.NewGuid().ToString("N");
                File.WriteAllText(tmp, Wire.Stringify(root), new UTF8Encoding(false));
                File.Move(tmp, _path, true);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[accounts] save failed: " + e.Message);
            }
        }

        /// <summary>读取头像审核区（&lt;state&gt;/avatar-review.json）；损坏则忽略并留日志。</summary>
        void LoadReview()
        {
            if (!File.Exists(_reviewPath)) return;
            try
            {
                string text = File.ReadAllText(_reviewPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return;
                var root = Wire.Parse(text);
                if (root != null && Wire.Get(root, "items") is List<object> items)
                {
                    foreach (var raw in items)
                    {
                        if (!(raw is Dictionary<string, object> d)) continue;
                        string aid = Str(d, "accountId");
                        string data = Str(d, "dataUrl");
                        if (string.IsNullOrEmpty(aid) || string.IsNullOrEmpty(data)) continue;
                        if (data.Length > MaxAvatarChars || !AvatarRe.IsMatch(data)) continue;
                        if (!_accounts.ContainsKey(aid)) continue;
                        _pendingAvatars[aid] = new PendingAvatar
                        {
                            AccountId = aid,
                            Username = Str(d, "username") ?? "",
                            Name = Str(d, "name") ?? "",
                            SubmittedAt = Num(d, "submittedAt", 0),
                            DataUrl = data,
                        };
                    }
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[accounts] unreadable avatar review queue (" + e.Message + "); starting it empty");
                _pendingAvatars.Clear();
            }
        }

        void SaveReviewLocked()
        {
            var items = new List<object>();
            foreach (var p in _pendingAvatars.Values)
            {
                items.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accountId"] = p.AccountId,
                    ["username"] = p.Username,
                    ["name"] = p.Name,
                    ["submittedAt"] = p.SubmittedAt,
                    ["dataUrl"] = p.DataUrl,
                });
            }
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = 1.0,
                ["items"] = items,
            };
            try
            {
                string tmp = _reviewPath + ".tmp-" + Guid.NewGuid().ToString("N");
                File.WriteAllText(tmp, Wire.Stringify(root), new UTF8Encoding(false));
                File.Move(tmp, _reviewPath, true);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[accounts] avatar review save failed: " + e.Message);
            }
        }

        /// <summary>载入后对齐账号上的头像状态与审核区（待审队列是 pending 的唯一来源）。</summary>
        void ReconcileAvatars()
        {
            foreach (var a in _accounts.Values)
            {
                if (_pendingAvatars.TryGetValue(a.Id, out var p))
                {
                    a.AvatarStatus = "pending";
                    if (p.SubmittedAt > 0) a.AvatarSubmittedAt = p.SubmittedAt;
                }
                else if (a.AvatarStatus == "pending")
                {
                    a.AvatarStatus = a.Avatar != null ? "approved" : "none";
                }
            }
        }

        // ---------------------------------------------------------------------------------------------
        // crypto / validation
        // ---------------------------------------------------------------------------------------------

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static string HashToken(string token)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        static string NewToken()
            => Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes)).ToLowerInvariant();

        static (string salt, string hash, int iterations) HashPassword(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Pbkdf2Iterations,
                HashAlgorithmName.SHA256, KeyBytes);
            return (Convert.ToBase64String(salt), Convert.ToBase64String(key), Pbkdf2Iterations);
        }

        static bool VerifyPassword(string password, string saltB64, string hashB64, int iterations)
        {
            try
            {
                byte[] salt = Convert.FromBase64String(saltB64 ?? "");
                byte[] expect = Convert.FromBase64String(hashB64 ?? "");
                if (expect.Length == 0) return false;
                byte[] key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt,
                    iterations > 0 ? iterations : Pbkdf2Iterations, HashAlgorithmName.SHA256, expect.Length);
                return CryptographicOperations.FixedTimeEquals(key, expect);
            }
            catch { return false; }
        }

        static string UsernameKey(string username)
        {
            string norm = (username ?? "").Trim().Normalize(NormalizationForm.FormC);
            return norm.ToLowerInvariant();
        }

        static bool ValidPassword(string password)
            => password != null && password.Length >= 8 && password.Length <= 64 && !ControlRe.IsMatch(password);

        static string ValidAvatar(object raw)
        {
            if (raw == null) return null;
            if (!(raw is string s)) return "";
            if (s.Length == 0) return null;
            if (s.Length > MaxAvatarChars || !AvatarRe.IsMatch(s)) return "";
            return s;
        }

        bool OverLimit(Dictionary<string, Window> table, string key, int limit, double windowMs, double now)
        {
            if (!table.TryGetValue(key, out var w)) return false;
            if (now - w.Start > windowMs) { table.Remove(key); return false; }
            return w.Count >= limit;
        }

        void Bump(Dictionary<string, Window> table, string key, double now, double windowMs)
        {
            if (!table.TryGetValue(key, out var w) || now - w.Start > windowMs)
                table[key] = new Window { Start = now, Count = 1 };
            else w.Count++;
            if (table.Count > 4096)
            {
                foreach (var stale in table.Where(kv => now - kv.Value.Start > windowMs).Select(kv => kv.Key).ToList())
                    table.Remove(stale);
            }
        }

        bool RegisterRateLimited(string ip, double now)
            => !string.IsNullOrEmpty(ip) && OverLimit(_registerCounts, ip, RegisterLimit, RegisterWindowMs, now);

        bool LoginRateLimited(string ip, string usernameKey, double now)
        {
            if (!string.IsNullOrEmpty(ip) && OverLimit(_loginFails, "ip:" + ip, LoginFailLimit, LoginFailWindowMs, now)) return true;
            if (!string.IsNullOrEmpty(usernameKey) && OverLimit(_loginFails, "u:" + usernameKey, 6, LoginFailWindowMs, now)) return true;
            return false;
        }

        // ---------------------------------------------------------------------------------------------
        // operations
        // ---------------------------------------------------------------------------------------------

        public AccountOpResult Register(string username, string password, string rawName, string ip)
        {
            string uname = (username ?? "").Trim().Normalize(NormalizationForm.FormC);
            string key = UsernameKey(uname);
            string name = string.IsNullOrWhiteSpace(rawName) ? null : rawName;
            double now = NowMs();
            lock (_gate)
            {
                if (RegisterRateLimited(ip, now)) return AccountOpResult.Fail("RATE");
                if (!UsernameRe.IsMatch(uname)) return AccountOpResult.Fail("BAD_USERNAME");
                if (!ValidPassword(password)) return AccountOpResult.Fail("WEAK_PASSWORD");
                if (_byUsername.ContainsKey(key)) return AccountOpResult.Fail("NAME_TAKEN");
                string display = name != null ? Lobby.SanitizeName(name) : Lobby.SanitizeName(uname);
                if (display == null) return AccountOpResult.Fail("BAD_MSG", "代号不能为空");
                var (salt, hash, iterations) = HashPassword(password);
                string id = NewAccountIdLocked();
                var entry = new AccountEntry
                {
                    Id = id, Username = uname, UsernameKey = key, Name = display,
                    Salt = salt, Hash = hash, Iterations = iterations,
                    CreatedAt = now, UpdatedAt = now,
                };
                _accounts[id] = entry;
                _byUsername[key] = id;
                Bump(_registerCounts, ip ?? "", now, RegisterWindowMs);
                string token = IssueSessionLocked(entry, now);
                SaveLocked();
                return new AccountOpResult { Account = entry, Token = token };
            }
        }

        public AccountOpResult Login(string username, string password, string ip)
        {
            string uname = (username ?? "").Trim().Normalize(NormalizationForm.FormC);
            string key = UsernameKey(uname);
            double now = NowMs();
            lock (_gate)
            {
                if (LoginRateLimited(ip, key, now)) return AccountOpResult.Fail("RATE");
                AccountEntry entry = null;
                if (key.Length > 0 && _byUsername.TryGetValue(key, out var id)) _accounts.TryGetValue(id, out entry);
                bool ok = entry != null && password != null && VerifyPassword(password, entry.Salt, entry.Hash, entry.Iterations);
                if (!ok)
                {
                    Bump(_loginFails, "ip:" + (ip ?? ""), now, LoginFailWindowMs);
                    if (key.Length > 0) Bump(_loginFails, "u:" + key, now, LoginFailWindowMs);
                    return AccountOpResult.Fail("BAD_CREDENTIALS");
                }
                _loginFails.Remove("ip:" + (ip ?? ""));
                _loginFails.Remove("u:" + key);
                string token = IssueSessionLocked(entry, now);
                SaveLocked();
                return new AccountOpResult { Account = entry, Token = token };
            }
        }

        string NewAccountIdLocked()
        {
            for (;;)
            {
                string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
                if (!_accounts.ContainsKey(id)) return id;
            }
        }

        string IssueSessionLocked(AccountEntry entry, double now)
        {
            // 每个账号最多保留 10 条会话令牌，最老的先清掉
            var own = _sessions.Values.Where(s => s.AccountId == entry.Id).OrderByDescending(s => s.CreatedAt).ToList();
            for (int i = 9; i < own.Count; i++) _sessions.Remove(own[i].TokenHash);
            string token = NewToken();
            string th = HashToken(token);
            _sessions[th] = new AccountSession
            {
                TokenHash = th, AccountId = entry.Id, CreatedAt = now, LastSeenAt = now, ExpiresAt = now + SessionTtlMs,
            };
            return token;
        }

        public void Logout(string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            string th = HashToken(token);
            lock (_gate)
            {
                if (_sessions.Remove(th)) SaveLocked();
            }
        }

        public AccountEntry ResolveToken(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length > 128) return null;
            string th = HashToken(token);
            double now = NowMs();
            lock (_gate)
            {
                if (!_sessions.TryGetValue(th, out var s)) return null;
                if (s.ExpiresAt <= now) { _sessions.Remove(th); SaveLocked(); return null; }
                if (!_accounts.TryGetValue(s.AccountId, out var entry)) { _sessions.Remove(th); SaveLocked(); return null; }
                if (now - s.LastSeenAt > 60_000)
                {
                    s.LastSeenAt = now;
                    s.ExpiresAt = now + SessionTtlMs;
                    SaveLocked();
                }
                return entry;
            }
        }

        public AccountEntry FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (_gate) return _accounts.TryGetValue(id, out var a) ? a : null;
        }

        public string UpdateProfile(string accountId, out AccountEntry account, string rawName = null, bool setAvatar = false, object avatar = null)
        {
            double now = NowMs();
            lock (_gate)
            {
                account = null;
                if (!_accounts.TryGetValue(accountId, out var entry)) return "AUTH_REQUIRED";
                string name = entry.Name;
                if (rawName != null)
                {
                    string cleaned = Lobby.SanitizeName(rawName);
                    if (cleaned == null) return "BAD_MSG";
                    name = cleaned;
                }
                bool avatarChanged = false;
                if (setAvatar)
                {
                    string checkedAvatar = ValidAvatar(avatar);
                    if (checkedAvatar == "") return "BAD_AVATAR";
                    if (checkedAvatar == null)
                    {
                        // 清除头像：已通过的和待审核的一并清掉
                        _pendingAvatars.Remove(entry.Id);
                        entry.Avatar = null;
                        entry.AvatarStatus = "none";
                        entry.AvatarSubmittedAt = 0;
                        entry.AvatarReviewedAt = 0;
                        entry.AvatarReviewer = null;
                    }
                    else
                    {
                        // 新头像先进入内部审核区：审核通过前只有本人能在账号资料里看到，旧公开头像保持不变
                        _pendingAvatars[entry.Id] = new PendingAvatar
                        {
                            AccountId = entry.Id,
                            Username = entry.Username,
                            Name = name,
                            SubmittedAt = now,
                            DataUrl = checkedAvatar,
                        };
                        entry.AvatarStatus = "pending";
                        entry.AvatarSubmittedAt = now;
                        entry.AvatarReviewedAt = 0;
                        entry.AvatarReviewer = null;
                    }
                    avatarChanged = true;
                }
                entry.Name = name;
                entry.UpdatedAt = now;
                if (_pendingAvatars.TryGetValue(entry.Id, out var pend))
                {
                    pend.Name = name;
                    avatarChanged = true;
                }
                SaveLocked();
                if (avatarChanged) SaveReviewLocked();
                account = entry;
                return null;
            }
        }

        /// <summary>审核区：待审头像列表（只给有权限的管理人员）。</summary>
        public List<Dictionary<string, object>> ListPendingAvatars()
        {
            lock (_gate)
            {
                var list = new List<Dictionary<string, object>>();
                foreach (var p in _pendingAvatars.Values.OrderBy(p => p.SubmittedAt))
                {
                    if (!_accounts.TryGetValue(p.AccountId, out var a)) continue;
                    list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["accountId"] = p.AccountId,
                        ["username"] = a.Username,
                        ["name"] = a.Name,
                        ["submittedAt"] = p.SubmittedAt,
                        ["dataUrl"] = p.DataUrl,
                        ["currentAvatar"] = a.Avatar,
                    });
                }
                return list;
            }
        }

        /// <summary>审核一条待审头像：approve 通过并公开；reject 拒绝并恢复原头像。</summary>
        public string ReviewAvatar(string reviewerAccountId, string targetAccountId, string action)
        {
            if (action != "approve" && action != "reject") return "BAD_MSG";
            double now = NowMs();
            lock (_gate)
            {
                if (!_accounts.TryGetValue(reviewerAccountId ?? "", out var reviewer)) return "AUTH_REQUIRED";
                if (!IsAdmin(reviewer)) return "FORBIDDEN";
                if (!_accounts.TryGetValue(targetAccountId ?? "", out var entry)) return "NOT_FOUND";
                if (!_pendingAvatars.TryGetValue(entry.Id, out var pending)) return "NOT_FOUND";
                if (action == "approve")
                {
                    entry.Avatar = pending.DataUrl;
                    entry.AvatarStatus = "approved";
                }
                else
                {
                    entry.AvatarStatus = "rejected";
                }
                entry.AvatarReviewedAt = now;
                entry.AvatarReviewer = reviewer.Username;
                entry.UpdatedAt = now;
                _pendingAvatars.Remove(entry.Id);
                SaveLocked();
                SaveReviewLocked();
                return null;
            }
        }

        public string ChangePassword(string accountId, string current, string next, string keepToken)
        {
            double now = NowMs();
            lock (_gate)
            {
                if (!_accounts.TryGetValue(accountId, out var entry)) return "AUTH_REQUIRED";
                if (!VerifyPassword(current ?? "", entry.Salt, entry.Hash, entry.Iterations)) return "BAD_CREDENTIALS";
                if (!ValidPassword(next)) return "WEAK_PASSWORD";
                var (salt, hash, iterations) = HashPassword(next);
                entry.Salt = salt;
                entry.Hash = hash;
                entry.Iterations = iterations;
                entry.UpdatedAt = now;
                // 改口令后吊销其它会话，只保留当前令牌
                string keep = string.IsNullOrEmpty(keepToken) ? null : HashToken(keepToken);
                foreach (var th in _sessions.Where(kv => kv.Value.AccountId == accountId && kv.Key != keep)
                             .Select(kv => kv.Key).ToList())
                    _sessions.Remove(th);
                SaveLocked();
                return null;
            }
        }

        public Dictionary<string, object> GetPrefs(string accountId)
        {
            lock (_gate)
            {
                if (!_accounts.TryGetValue(accountId, out var entry)) return null;
                return new Dictionary<string, object>(entry.Prefs, StringComparer.Ordinal);
            }
        }

        public double PrefsAt(string accountId)
        {
            lock (_gate)
                return accountId != null && _accounts.TryGetValue(accountId, out var entry) ? entry.PrefsAt : 0;
        }

        public string MergePrefs(string accountId, Dictionary<string, object> incoming)
        {
            if (incoming == null) return "BAD_MSG";
            double now = NowMs();
            lock (_gate)
            {
                if (!_accounts.TryGetValue(accountId, out var entry)) return "AUTH_REQUIRED";
                foreach (var key in incoming.Keys)
                {
                    if (key == null || !PrefKeyRe.IsMatch(key)) return "BAD_MSG";
                    string single = Wire.Stringify(incoming[key]);
                    if (Encoding.UTF8.GetByteCount(single) > MaxPrefsBytes) return "PREFS_TOO_LARGE";
                }
                var merged = new Dictionary<string, object>(entry.Prefs, StringComparer.Ordinal);
                foreach (var kv in incoming) merged[kv.Key] = kv.Value;
                if (Encoding.UTF8.GetByteCount(Wire.Stringify(merged)) > MaxPrefsBytes) return "PREFS_TOO_LARGE";
                entry.Prefs = merged;
                entry.PrefsAt = now;
                SaveLocked();
                return null;
            }
        }

        public List<Dictionary<string, object>> ListRecords(string accountId, int limit)
        {
            if (limit <= 0) limit = 50;
            if (limit > 100) limit = 100;
            lock (_gate)
            {
                if (!_accounts.TryGetValue(accountId, out var entry)) return new List<Dictionary<string, object>>();
                return entry.Records.Take(limit).ToList();
            }
        }

        public void AddRecord(string accountId, Dictionary<string, object> record)
        {
            if (string.IsNullOrEmpty(accountId) || record == null) return;
            lock (_gate)
            {
                if (!_accounts.TryGetValue(accountId, out var entry)) return;
                entry.Records.Insert(0, record);
                if (entry.Records.Count > MaxRecords) entry.Records.RemoveRange(MaxRecords, entry.Records.Count - MaxRecords);
                SaveLocked();
            }
        }
    }
}
