using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>`accounts.mjs` 的边界常量（与包内 `LIMITS` 逐字对齐）。</summary>
    internal static class AccountLimits
    {
        public const int NicknameMax = 12;
        public const int PasswordMin = 6;
        public const int PasswordMax = 64;
        public const int AvatarMax = 48 * 1024;          // data URL 字符串长度上限
        public const int SessionsPerAccount = 10;
        public const double BindTtlMs = 6 * 3600 * 1000; // 绑定的有效期（参考文档 §4：6 小时）
        public const int BindsPerAccount = 6;
        public const int PrefsMaxBytes = 128 * 1024;
        public const int PrefsMaxDepth = 8;
        public const int FrameMax = 262144;

        // 限流（每分钟额度，按「操作 + 主体」计）
        public const int RegisterPerIpPerHour = 20;
        public const int LoginFailPerIpPer10Min = 10;
        public const int LoginFailPerAccountPer10Min = 6;
        public const int NamePerHour = 6;
        public const int AvatarPerHour = 6;
        public const int PrefsPerMinute = 60;

        public static readonly string[] PrefsCategories =
            { "settings", "loadout", "ownership", "diy", "conflict", "appearance", "lang" };

        /// <summary>名片背景：`nc00` … `nc33`（34 个官方主题，顺序与 `shared/namecards.js` 相同）。</summary>
        public static readonly string[] Namecards =
            Enumerable.Range(0, 34).Select(i => "nc" + i.ToString("00")).ToArray();

        /// <summary>默认词表（保守的起步表，24 条；运营方在管理后台里改）。</summary>
        public static readonly string[] DefaultRules =
        {
            "官方", "客服", "管理员", "管理组", "维护组", "系统公告", "系统消息", "运营",
            "gm", "admin", "administrator", "moderator", "official", "support", "root", "sysop",
            "卫戍协议官方", "卫戍协议运营", "开发者", "策划", "充值", "代充", "外挂", "脚本狗",
        };

        public const int ScryptN = 32768; // 2^15
        public const int ScryptR = 8;
        public const int ScryptP = 1;
        public const int KeyLen = 32;
        public const int SaltLen = 16;
        public const string DbFile = "accounts.json";
        public const string AdminFile = "admin.json";
        public const double DbVersion = 1;
        public const int TrophyLedgerMax = 4000;
    }

    /// <summary>JS 值形状的小工具（`isPlain` / `Number()` / `truthy` 这几条口径与引擎一致）。</summary>
    internal static class AccountUtil
    {
        public static readonly Regex IllegalNameChars =
            new Regex("[\u0000-\u001f\u007f-\u009f\u200b-\u200f\u2028-\u202e\u2060-\u2064\ufeff]", RegexOptions.Compiled);
        public static readonly Regex QqPattern = new Regex("^[1-9][0-9]{4,11}$", RegexOptions.Compiled);
        public static readonly Regex PasswordControl = new Regex("[\u0000-\u001f\u007f]", RegexOptions.Compiled);
        public static readonly Regex ZeroWidth = new Regex("[\u200b-\u200f\u2060-\u2064\ufeff]", RegexOptions.Compiled);
        public static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);
        public static readonly Regex ModerationStrip = new Regex(@"[\s\p{P}\p{S}]", RegexOptions.Compiled);
        public static readonly Regex AvatarData = new Regex("^data:image/(png|jpeg|webp);base64,[A-Za-z0-9+/=]+$", RegexOptions.Compiled);
        public static readonly Regex NonDigit = new Regex(@"\D", RegexOptions.Compiled);

        /// <summary>`#` 的三种写法：ASCII、全角 `＃`、小号 `﹟`。</summary>
        public static readonly char[] Hashes = { '#', '\uff03', '\ufe5f' };

        public static Dictionary<string, object> D(object v) => v as Dictionary<string, object>;
        public static List<object> A(object v) => v as List<object>;
        public static bool Plain(object v) => v is Dictionary<string, object>;

        public static string S(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v as string : null;

        public static bool IsTrue(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) && v is bool b && b;

        public static double Num(object v) => v switch
        {
            double d => d,
            int i => i,
            long l => l,
            _ => double.NaN,
        };

        public static double Num(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? Num(v) : double.NaN;

        public static double Floor(double v) => v >= 0 ? Math.Floor(v) : -Math.Floor(-v);

        public static string Norm(string s, NormalizationForm form)
        {
            if (string.IsNullOrEmpty(s)) return s ?? string.Empty;
            try { return s.Normalize(form); }
            catch (ArgumentException) { return s; }
        }

        public static string NameKey(string name) => Norm(name ?? string.Empty, NormalizationForm.FormC).ToLowerInvariant();

        public static string ModerationKey(string name)
            => ModerationStrip.Replace(Norm(name ?? string.Empty, NormalizationForm.FormKC).ToLowerInvariant(), string.Empty);

        /// <summary>登录名归一：NFKC + 去零宽 + 收空白（界面提示写的是「昵称#编号」，中文输入法输出全角 `＃`）。</summary>
        public static string NormalizeLogin(string value)
        {
            string text = Norm(value ?? string.Empty, NormalizationForm.FormKC);
            text = ZeroWidth.Replace(text, string.Empty);
            text = Whitespace.Replace(text, " ");
            return text.Trim();
        }

        public static bool IsHex(string value, int length)
            => value != null && value.Length == length && value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        public static bool ValidNickname(string name)
            => name != null && name.Length >= 1 && name.Length <= AccountLimits.NicknameMax
               && !name.Contains('#') && !IllegalNameChars.IsMatch(name);

        public static bool ValidQq(string qq) => qq != null && QqPattern.IsMatch(qq);

        public static bool ValidPassword(string password)
            => password != null && password.Length >= AccountLimits.PasswordMin
               && password.Length <= AccountLimits.PasswordMax && !PasswordControl.IsMatch(password);

        public static string ValidPrefsValue(object value, int depth, int maxDepth)
        {
            if (depth > maxDepth) return "too deep";
            if (value == null) return null;
            if (value is string || value is bool) return null;
            if (value is double d) return double.IsFinite(d) ? null : "not a finite number";
            if (value is List<object> list)
            {
                foreach (var item in list)
                {
                    string bad = ValidPrefsValue(item, depth + 1, maxDepth);
                    if (bad != null) return bad;
                }
                return null;
            }
            if (value is Dictionary<string, object> dict)
            {
                foreach (var kv in dict)
                {
                    if (kv.Key == "__proto__" || kv.Key == "constructor" || kv.Key == "prototype")
                        return $"dangerous key \"{kv.Key}\"";
                    string bad = ValidPrefsValue(kv.Value, depth + 1, maxDepth);
                    if (bad != null) return bad;
                }
                return null;
            }
            return "unsupported type " + value.GetType().Name;
        }

        public static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// 账号库：**纯数据**，不认识 socket。落盘格式与包内 `accounts.json` 同形（`{ v, nextTag, accounts, sessions,
    /// bindings, friends, moderation, prefs }`），坏库一律抛（fail closed）。
    /// </summary>
    internal sealed class AccountDb
    {
        readonly string _dir;
        readonly string _file;
        public Dictionary<string, object> Data;
        public readonly Dictionary<string, Dictionary<string, object>> ByKey = new(StringComparer.Ordinal);

        public AccountDb(string dir)
        {
            _dir = dir;
            _file = Path.Combine(dir, AccountLimits.DbFile);
            Data = NewData();
        }

        public string Dir => _dir;

        static Dictionary<string, object> NewModeration() => new(StringComparer.Ordinal)
        {
            ["rules"] = AccountLimits.DefaultRules.Cast<object>().ToList(),
            ["pending"] = new List<object>(),
            ["banned"] = new List<object>(),
            ["allow"] = new List<object>(),
            ["observations"] = new List<object>(),
        };

        static Dictionary<string, object> NewData() => new(StringComparer.Ordinal)
        {
            ["v"] = AccountLimits.DbVersion,
            ["nextTag"] = 1001.0,
            ["accounts"] = new List<object>(),
            ["sessions"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["bindings"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["friends"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["moderation"] = NewModeration(),
            ["prefs"] = new Dictionary<string, object>(StringComparer.Ordinal),
        };

        public AccountDb Load()
        {
            if (System.IO.File.Exists(_file))
            {
                string raw = System.IO.File.ReadAllText(_file);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    Dictionary<string, object> parsed;
                    try { parsed = Stronghold.Sim.Json.Parse(raw) as Dictionary<string, object>; }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException("account database is not readable JSON: " + e.Message);
                    }
                    double version = AccountUtil.Num(parsed, "v");
                    if (parsed == null || !(version == AccountLimits.DbVersion)
                        || !(parsed.TryGetValue("accounts", out var accounts) && accounts is List<object>))
                        throw new InvalidOperationException("invalid account database");
                    Data = parsed;
                    EnsureSection("sessions");
                    EnsureSection("bindings");
                    EnsureSection("friends");
                    EnsureSection("prefs");
                    if (!(Data.TryGetValue("moderation", out var mod) && mod is Dictionary<string, object>))
                        Data["moderation"] = NewModeration();
                    double nextTag = AccountUtil.Num(Data, "nextTag");
                    if (!double.IsFinite(nextTag) || nextTag != Math.Floor(nextTag) || nextTag < 1001) Data["nextTag"] = 1001.0;
                }
            }
            Reindex();
            return this;
        }

        void EnsureSection(string key)
        {
            if (!(Data.TryGetValue(key, out var value) && value is Dictionary<string, object>))
                Data[key] = new Dictionary<string, object>(StringComparer.Ordinal);
        }

        public Dictionary<string, object> Section(string key)
        {
            if (!Data.TryGetValue(key, out var value) || value is not Dictionary<string, object> dict)
            {
                dict = new Dictionary<string, object>(StringComparer.Ordinal);
                Data[key] = dict;
            }
            return dict;
        }

        public List<object> Accounts()
        {
            if (!Data.TryGetValue("accounts", out var value) || value is not List<object> list)
            {
                list = new List<object>();
                Data["accounts"] = list;
            }
            return list;
        }

        public AccountDb Reindex()
        {
            ByKey.Clear();
            foreach (var item in Accounts())
            {
                var row = AccountUtil.D(item);
                if (row == null) continue;
                ByKey[AccountUtil.NameKey(AccountUtil.S(row, "name"))] = row;
            }
            return this;
        }

        /// <summary>原子替换落盘：同目录临时文件（独占创建）→ 覆盖改名。</summary>
        public void Save()
        {
            Directory.CreateDirectory(_dir);
            string temporary = _file + "." + Environment.ProcessId + "."
                + AccountUtil.Hex(RandomNumberGenerator.GetBytes(4)) + ".tmp";
            string text = Wire.Stringify(Data) + "\n";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            }
            System.IO.File.Move(temporary, _file, true);
        }

        /// <summary>分配一个没用过的四位编号。</summary>
        public double? AllocateTag()
        {
            var used = new HashSet<double>();
            foreach (var item in Accounts())
            {
                var row = AccountUtil.D(item);
                if (row != null) used.Add(AccountUtil.Num(row, "tag"));
            }
            double tag = AccountUtil.Num(Data, "nextTag");
            if (!double.IsFinite(tag)) tag = 1001;
            for (int i = 0; i < 10000; i++)
            {
                if (!used.Contains(tag))
                {
                    Data["nextTag"] = tag < 9999 ? tag + 1 : 1001.0;
                    return tag;
                }
                tag = tag < 9999 ? tag + 1 : 1001;
            }
            return null;
        }

        public Dictionary<string, object> AccountByKey(string key)
            => key != null && ByKey.TryGetValue(key, out var row) ? row : null;

        public Dictionary<string, object> AccountById(string id)
        {
            if (id == null) return null;
            foreach (var item in Accounts())
            {
                var row = AccountUtil.D(item);
                if (row != null && AccountUtil.S(row, "id") == id) return row;
            }
            return null;
        }

        /// <summary>去掉一切内部字段（salt/hash）之后的对外形状。</summary>
        public Dictionary<string, object> PublicAccount(Dictionary<string, object> row)
        {
            bool banned = AccountUtil.IsTrue(row, "nameBanned");
            double trophies = Math.Max(0, AccountUtil.Floor(AccountUtil.Num(row, "trophies")));
            if (!double.IsFinite(trophies)) trophies = 0;
            var view = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = AccountUtil.S(row, "id"),
                ["name"] = banned ? (AccountUtil.S(row, "originalName") ?? "已停用") : AccountUtil.S(row, "name"),
                ["tag"] = AccountUtil.Num(row, "tag"),
                ["qq"] = AccountUtil.S(row, "qq"),
                ["avatar"] = AccountUtil.S(row, "avatar"),
                ["pending"] = AccountUtil.IsTrue(row, "pending"),
                ["rejected"] = AccountUtil.IsTrue(row, "rejected"),
                ["uploadBanned"] = AccountUtil.IsTrue(row, "uploadBanned"),
                ["nameBanned"] = banned,
                ["namecard"] = NamecardOf(row),
                ["trophies"] = trophies,
                ["admin"] = AccountUtil.IsTrue(row, "admin"),
            };
            if (banned && AccountUtil.S(row, "originalName") != null) view["originalName"] = AccountUtil.S(row, "originalName");
            return view;
        }

        public static string NamecardOf(Dictionary<string, object> row)
        {
            string card = AccountUtil.S(row, "namecard");
            return card != null && AccountLimits.Namecards.Contains(card) ? card : null;
        }
    }

    /// <summary>
    /// 账号服务：**一条 lane、一个 JSON 信封**（`{id, op, ...}` → `{id, ok, ...}` / `{id, ok:false, error}`）。
    /// 除 scrypt 派生外全部串行（与 JS 单事件循环同一条行为）。
    /// </summary>
    internal sealed class AccountService
    {
        sealed class Bucket
        {
            public double Tokens;
            public double At;
        }

        readonly AccountDb _db;
        readonly Func<string, (bool ok, string playerId, string reason)> _verifyTicket;
        readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        readonly Dictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);
        readonly object _bucketGate = new object();

        public string AdminToken = string.Empty;

        public AccountService(AccountDb db, Func<string, (bool ok, string playerId, string reason)> verifyTicket)
        {
            _db = db;
            _verifyTicket = verifyTicket;
        }

        public AccountDb Db => _db;

        static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>简单令牌桶（按「操作 + 主体」的键）。返回 true = 放行。</summary>
        bool Allow(string key, double perMs, double burst, double now)
        {
            lock (_bucketGate)
            {
                if (!_buckets.TryGetValue(key, out var bucket))
                {
                    bucket = new Bucket { Tokens = burst, At = now };
                    _buckets[key] = bucket;
                }
                bucket.Tokens = Math.Min(burst, bucket.Tokens + (now - bucket.At) * perMs);
                bucket.At = now;
                if (bucket.Tokens < 1) return false;
                bucket.Tokens -= 1;
                return true;
            }
        }

        /// <summary>每条连接的消息限流（20 条/秒，突发 60）。</summary>
        public bool AllowMessage(string peer) => Allow("msg:" + peer, 20 / 1000.0, 60, Now());

        // ---- 口令 ---------------------------------------------------------------------------------

        static Task<byte[]> Derive(string password, byte[] salt)
            => Task.Run(() => Scrypt.HashUtf8(password, salt, AccountLimits.ScryptN, AccountLimits.ScryptR,
                AccountLimits.ScryptP, AccountLimits.KeyLen));

        static bool CheckPassword(Dictionary<string, object> row, string password)
        {
            if (password == null) return false;
            byte[] salt = Convert.FromHexString(AccountUtil.S(row, "salt") ?? string.Empty);
            byte[] stored = Convert.FromHexString(AccountUtil.S(row, "hash") ?? string.Empty);
            byte[] derived = Scrypt.HashUtf8(password, salt, AccountLimits.ScryptN, AccountLimits.ScryptR,
                AccountLimits.ScryptP, AccountLimits.KeyLen);
            return derived.Length == stored.Length && CryptographicOperations.FixedTimeEquals(derived, stored);
        }

        // ---- 审核 ---------------------------------------------------------------------------------

        /// <summary>命中判定：人工 ban 优先；人工 allow 放行；否则看词表。返回 null（干净）或拒绝码。</summary>
        string AssessName(string name)
        {
            string key = AccountUtil.ModerationKey(name);
            var mod = _db.Section("moderation");
            foreach (var item in AccountUtil.A(mod.TryGetValue("banned", out var bannedList) ? bannedList : null) ?? new List<object>())
            {
                var row = AccountUtil.D(item);
                if (row != null && AccountUtil.ModerationKey(AccountUtil.S(row, "name")) == key) return "NAME_BANNED";
            }
            foreach (var item in AccountUtil.A(mod.TryGetValue("allow", out var allowList) ? allowList : null) ?? new List<object>())
            {
                var row = AccountUtil.D(item);
                if (row != null && AccountUtil.ModerationKey(AccountUtil.S(row, "name")) == key) return null;
            }
            foreach (var item in AccountUtil.A(mod.TryGetValue("rules", out var rules) ? rules : null) ?? new List<object>())
            {
                string needle = AccountUtil.ModerationKey(item as string);
                if (needle.Length > 0 && key.Contains(needle, StringComparison.Ordinal)) return "NAME_BLOCKED_BY_RULE";
            }
            return null;
        }

        // ---- 会话 ---------------------------------------------------------------------------------

        static string TokenHash(string token)
            => AccountUtil.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));

        string IssueSession(Dictionary<string, object> row)
        {
            string token = AccountUtil.Hex(RandomNumberGenerator.GetBytes(32));
            var sessions = _db.Section("sessions");
            sessions[TokenHash(token)] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["accountId"] = AccountUtil.S(row, "id"),
                ["at"] = Now(),
            };
            string id = AccountUtil.S(row, "id");
            var mine = sessions
                .Where(kv => AccountUtil.S(AccountUtil.D(kv.Value), "accountId") == id)
                .OrderBy(kv => AccountUtil.Num(AccountUtil.D(kv.Value), "at"))
                .Select(kv => kv.Key)
                .ToList();
            int drop = Math.Max(0, mine.Count - AccountLimits.SessionsPerAccount);
            for (int i = 0; i < drop; i++) sessions.Remove(mine[i]);
            return token;
        }

        Dictionary<string, object> SessionAccount(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            var sessions = _db.Section("sessions");
            string hash = TokenHash(token);
            if (!sessions.TryGetValue(hash, out var value)) return null;
            var rec = AccountUtil.D(value);
            var row = _db.AccountById(AccountUtil.S(rec, "accountId"));
            if (row == null)
            {
                sessions.Remove(hash);
                return null;
            }
            return row;
        }

        void RevokeOthers(Dictionary<string, object> row, string keepToken)
        {
            var sessions = _db.Section("sessions");
            string keep = TokenHash(keepToken);
            string id = AccountUtil.S(row, "id");
            foreach (var key in sessions.Keys.ToList())
            {
                if (key == keep) continue;
                if (AccountUtil.S(AccountUtil.D(sessions[key]), "accountId") == id) sessions.Remove(key);
            }
        }

        // ---- 操作 ---------------------------------------------------------------------------------

        static Dictionary<string, object> Error(string code, string message)
            => new(StringComparer.Ordinal) { ["error"] = code, ["message"] = message };

        public async Task<Dictionary<string, object>> Register(string nickname, string qq, string password, string peer)
        {
            if (!Allow("register:" + peer, AccountLimits.RegisterPerIpPerHour / 3600000.0, AccountLimits.RegisterPerIpPerHour, Now()))
                return Error("RATE_LIMIT", $"注册过于频繁：这条规则是「每 IP 每小时 {AccountLimits.RegisterPerIpPerHour} 次」；重启服务器会把计数清零");
            if (!AccountUtil.ValidNickname(nickname)) return Error("BAD_NAME", "昵称需 1～12 个字，且不含「#」或控制字符");
            if (!AccountUtil.ValidQq(qq)) return Error("BAD_QQ", "QQ 需为 5～12 位数字且首位不为 0");
            if (!AccountUtil.ValidPassword(password)) return Error("WEAK_PASSWORD", $"口令需 {AccountLimits.PasswordMin}～{AccountLimits.PasswordMax} 个字符");
            string blocked = AssessName(nickname);
            if (blocked != null) return Error(blocked, "这个昵称不可用，请换一个");
            if (_db.AccountByKey(AccountUtil.NameKey(nickname)) != null) return Error("NAME_TAKEN", "这个昵称已经被占用");
            if (_db.Accounts().Any(item => AccountUtil.S(AccountUtil.D(item), "qq") == qq)) return Error("QQ_TAKEN", "这个 QQ 已经注册过账号");

            byte[] salt = RandomNumberGenerator.GetBytes(AccountLimits.SaltLen);
            byte[] hash = await Derive(password, salt);
            if (_db.AccountByKey(AccountUtil.NameKey(nickname)) != null) return Error("NAME_TAKEN", "这个昵称已经被占用");
            double? tag = _db.AllocateTag();
            if (tag == null) return Error("NO_TAG", "编号已用尽");

            var row = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = AccountUtil.Hex(RandomNumberGenerator.GetBytes(12)),
                ["name"] = nickname,
                ["tag"] = tag.Value,
                ["qq"] = qq,
                ["salt"] = Convert.ToHexString(salt).ToLowerInvariant(),
                ["hash"] = Convert.ToHexString(hash).ToLowerInvariant(),
                ["avatar"] = null,
                ["pending"] = false,
                ["rejected"] = false,
                ["uploadBanned"] = false,
                ["nameBanned"] = false,
                ["originalName"] = null,
                ["namecard"] = AccountLimits.Namecards[(int)(tag.Value % AccountLimits.Namecards.Length)],
                ["trophies"] = 0.0,
                ["trophyIds"] = new List<object>(),
                ["createdAt"] = Now(),
            };
            _db.Accounts().Add(row);
            _db.Reindex();
            string token = IssueSession(row);
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["account"] = _db.PublicAccount(row),
                ["token"] = token,
            };
        }

        public Dictionary<string, object> Login(string login, string password, string peer)
        {
            string raw = login ?? string.Empty;
            string text = AccountUtil.NormalizeLogin(raw);
            int hashAt = -1;
            foreach (char h in AccountUtil.Hashes) hashAt = Math.Max(hashAt, raw.LastIndexOf(h));

            Dictionary<string, object> row = null;
            if (hashAt >= 0)
            {
                string rawName = raw.Substring(0, hashAt).Trim();
                string name = AccountUtil.NormalizeLogin(rawName);
                string tagText = AccountUtil.NonDigit.Replace(AccountUtil.NormalizeLogin(raw.Substring(hashAt + 1)), string.Empty);
                double tag = double.TryParse(tagText, out var parsedTag) ? parsedTag : double.NaN;
                var byName = _db.AccountByKey(AccountUtil.NameKey(name)) ?? _db.AccountByKey(AccountUtil.NameKey(rawName));
                if (byName != null && AccountUtil.Num(byName, "tag") == tag) row = byName;
            }
            else if (AccountUtil.QqPattern.IsMatch(text))
            {
                foreach (var item in _db.Accounts())
                {
                    var candidate = AccountUtil.D(item);
                    if (candidate != null && AccountUtil.S(candidate, "qq") == text) { row = candidate; break; }
                }
            }
            else
            {
                row = _db.AccountByKey(AccountUtil.NameKey(text)) ?? _db.AccountByKey(AccountUtil.NameKey(raw.Trim()));
            }

            bool ok = row != null && CheckPassword(row, password);
            if (!ok)
            {
                double now = Now();
                bool ipOk = Allow("loginfail-ip:" + peer, AccountLimits.LoginFailPerIpPer10Min / 600000.0,
                    AccountLimits.LoginFailPerIpPer10Min, now);
                bool acctOk = row == null || Allow("loginfail-account:" + AccountUtil.S(row, "id"),
                    AccountLimits.LoginFailPerAccountPer10Min / 600000.0, AccountLimits.LoginFailPerAccountPer10Min, now);
                if (!ipOk || !acctOk)
                    return Error("RATE_LIMIT", "失败次数过多：本账号 10 分钟内最多 6 次失败，请过几分钟再试（重新登录不受影响：口令对了立刻放行）");
                return Error("BAD_CREDENTIALS", "登录名或口令不对。登录名可以填：QQ、昵称#编号，或昵称本身");
            }

            string token = IssueSession(row);
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["account"] = _db.PublicAccount(row),
                ["token"] = token,
            };
        }

        public Dictionary<string, object> Rename(Dictionary<string, object> row, string name)
        {
            if (!AccountUtil.ValidNickname(name)) return Error("BAD_NAME", "昵称需 1～12 个字，且不含「#」或控制字符");
            if (!Allow("name:" + AccountUtil.S(row, "id"), AccountLimits.NamePerHour / 3600000.0, AccountLimits.NamePerHour, Now()))
                return Error("RATE_LIMIT", "改名过于频繁，请稍后再试");
            string blocked = AssessName(name);
            if (blocked != null) return Error(blocked, "这个昵称不可用，请换一个");
            var taken = _db.AccountByKey(AccountUtil.NameKey(name));
            if (taken != null && AccountUtil.S(taken, "id") != AccountUtil.S(row, "id")) return Error("NAME_TAKEN", "这个昵称已经被占用");
            _db.ByKey.Remove(AccountUtil.NameKey(AccountUtil.S(row, "name")));
            if (AccountUtil.IsTrue(row, "nameBanned"))
            {
                if (AccountUtil.S(row, "originalName") == null) row["originalName"] = AccountUtil.S(row, "name");
                row["nameBanned"] = false;
            }
            row["name"] = name;
            _db.Reindex();
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["account"] = _db.PublicAccount(row) };
        }

        public async Task<Dictionary<string, object>> ChangePassword(Dictionary<string, object> row, string current, string next, string keepToken)
        {
            if (!CheckPassword(row, current)) return Error("BAD_CREDENTIALS", "当前口令不对");
            if (!AccountUtil.ValidPassword(next)) return Error("WEAK_PASSWORD", $"口令需 {AccountLimits.PasswordMin}～{AccountLimits.PasswordMax} 个字符");
            byte[] salt = RandomNumberGenerator.GetBytes(AccountLimits.SaltLen);
            byte[] hash = await Derive(next, salt);
            row["salt"] = Convert.ToHexString(salt).ToLowerInvariant();
            row["hash"] = Convert.ToHexString(hash).ToLowerInvariant();
            RevokeOthers(row, keepToken);
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = new Dictionary<string, object>() };
        }

        /// <summary>头像：只收 PNG/JPEG/WebP 的 data URL，写进「待审核」；审核前对别人不公开。</summary>
        public Dictionary<string, object> SetAvatar(Dictionary<string, object> row, string data)
        {
            if (!Allow("avatar:" + AccountUtil.S(row, "id"), AccountLimits.AvatarPerHour / 3600000.0, AccountLimits.AvatarPerHour, Now()))
                return Error("RATE_LIMIT", "上传过于频繁，请稍后再试");
            if (AccountUtil.IsTrue(row, "uploadBanned")) return Error("UPLOAD_BANNED", "本账号已被禁止上传头像");
            if (data == null || !AccountUtil.AvatarData.IsMatch(data)) return Error("BAD_AVATAR", "头像需为 PNG / JPEG / WebP 图片");
            if (data.Length > AccountLimits.AvatarMax) return Error("AVATAR_TOO_BIG", "头像过大（建议 256×256 以内）");
            row["avatar"] = data;
            row["pending"] = true;
            row["rejected"] = false;
            row["avatarAt"] = Now();
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["account"] = _db.PublicAccount(row) };
        }

        // ---- 头像审核（管理后台） -------------------------------------------------------------------

        public Dictionary<string, object> AdminAvatars(string status)
        {
            status = status ?? "pending";
            double now = Now();
            var rows = new List<object>();
            foreach (var item in _db.Accounts())
            {
                var row = AccountUtil.D(item);
                if (row == null) continue;
                bool keep = status switch
                {
                    "pending" => AccountUtil.IsTrue(row, "pending"),
                    "rejected" => AccountUtil.IsTrue(row, "rejected"),
                    "banned" => AccountUtil.IsTrue(row, "uploadBanned"),
                    _ => AccountUtil.S(row, "avatar") != null || AccountUtil.IsTrue(row, "pending")
                         || AccountUtil.IsTrue(row, "rejected") || AccountUtil.IsTrue(row, "uploadBanned"),
                };
                if (!keep) continue;
                double at = AccountUtil.Num(row, "avatarAt");
                bool hasAt = double.IsFinite(at);
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accountId"] = AccountUtil.S(row, "id"),
                    ["name"] = AccountUtil.S(row, "name"),
                    ["tag"] = AccountUtil.Num(row, "tag"),
                    ["avatar"] = AccountUtil.S(row, "avatar"),
                    ["pending"] = AccountUtil.IsTrue(row, "pending"),
                    ["rejected"] = AccountUtil.IsTrue(row, "rejected"),
                    ["uploadBanned"] = AccountUtil.IsTrue(row, "uploadBanned"),
                    ["at"] = hasAt ? at : 0.0,
                    ["ageMs"] = hasAt ? Math.Max(0, now - at) : 0.0,
                });
            }
            rows = rows.OrderByDescending(item => AccountUtil.Num(AccountUtil.D(item), "at")).ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows, ["status"] = status };
        }

        public Dictionary<string, object> AdminAvatarReview(string token, string accountId, string action, string note)
        {
            if (!AdminGuard(token)) return Error("ADMIN_DENIED", "管理口令不对");
            var row = _db.AccountById(accountId ?? string.Empty);
            if (row == null) return Error("ADMIN_BAD_INPUT", "没有这个账号");
            if (action != "approve" && action != "reject" && action != "ban" && action != "unban")
                return Error("ADMIN_BAD_INPUT", "动作只支持 approve / reject / ban / unban");
            if (action == "approve") { row["pending"] = false; row["rejected"] = false; }
            if (action == "reject") { row["pending"] = false; row["rejected"] = true; }
            if (action == "ban") { row["uploadBanned"] = true; row["pending"] = false; }
            if (action == "unban") row["uploadBanned"] = false;
            row["avatarNote"] = note ?? string.Empty;
            row["avatarReviewedAt"] = Now();
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rows"] = AdminAvatars("pending")["rows"],
                ["reviewed"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accountId"] = AccountUtil.S(row, "id"),
                    ["action"] = action,
                },
            };
        }

        // ---- 身份绑定 -----------------------------------------------------------------------------

        public Dictionary<string, object> Bind(Dictionary<string, object> row, string ticket)
        {
            if (_verifyTicket == null)
                return Error("TICKETS_UNAVAILABLE", "这台服务器没有装票据验证面（server.modules 的 uses 里缺 \"tickets\"）");
            (bool ok, string playerId, string reason) verdict;
            try { verdict = _verifyTicket(ticket); }
            catch (Exception e) { return Error("BAD_TICKET", "票据验证抛错：" + e.Message); }
            if (!verdict.ok || string.IsNullOrEmpty(verdict.playerId))
                return Error("BAD_TICKET", "票据无效或已过期" + (verdict.reason != null ? $"（{verdict.reason}）" : string.Empty));

            double now = Now();
            var bindings = _db.Section("bindings");
            string id = AccountUtil.S(row, "id");
            var mine = bindings
                .Where(kv => AccountUtil.S(AccountUtil.D(kv.Value), "accountId") == id)
                .OrderBy(kv => AccountUtil.Num(AccountUtil.D(kv.Value), "at"))
                .Select(kv => kv.Key)
                .ToList();
            int drop = Math.Max(0, mine.Count - AccountLimits.BindsPerAccount + 1);
            for (int i = 0; i < drop; i++) bindings.Remove(mine[i]);
            bindings[verdict.playerId] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["accountId"] = id,
                ["at"] = now,
                ["exp"] = now + AccountLimits.BindTtlMs,
            };
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = verdict.playerId,
                ["expiresAt"] = now + AccountLimits.BindTtlMs,
                ["bound"] = true,
            };
        }

        /// <summary>绑定的展示面：`ids` 是 game 的 playerId（游客也能读，但必须限流）。</summary>
        public Dictionary<string, object> LookupPlayer(List<object> ids)
        {
            double now = Now();
            var bindings = _db.Section("bindings");
            var outRows = new List<object>();
            foreach (var item in ids)
            {
                string playerId = item as string;
                if (playerId == null || !bindings.TryGetValue(playerId, out var value)) continue;
                var binding = AccountUtil.D(value);
                if (!(AccountUtil.Num(binding, "exp") > now))
                {
                    bindings.Remove(playerId);
                    continue;
                }
                var row = _db.AccountById(AccountUtil.S(binding, "accountId"));
                if (row == null) continue;
                var view = _db.PublicAccount(row);
                bool hideAvatar = AccountUtil.IsTrue(row, "pending") || AccountUtil.IsTrue(row, "rejected");
                outRows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = playerId,
                    ["accountId"] = AccountUtil.S(row, "id"),
                    ["name"] = view["name"],
                    ["tag"] = view["tag"],
                    ["avatar"] = hideAvatar ? null : AccountUtil.S(row, "avatar"),
                    ["namecard"] = view["namecard"],
                    ["trophies"] = view["trophies"],
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["players"] = outRows };
        }

        public Dictionary<string, object> PrefsGet(Dictionary<string, object> row)
        {
            var prefs = _db.Section("prefs");
            prefs.TryGetValue(AccountUtil.S(row, "id") ?? string.Empty, out var value);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["prefs"] = AccountUtil.Plain(value) ? value : new Dictionary<string, object>(StringComparer.Ordinal),
            };
        }

        public Dictionary<string, object> PrefsPut(Dictionary<string, object> row, object patch)
        {
            if (!Allow("prefs:" + AccountUtil.S(row, "id"), AccountLimits.PrefsPerMinute / 60000.0, AccountLimits.PrefsPerMinute, Now()))
                return Error("RATE_LIMIT", "同步过于频繁，请稍后再试");
            var patchDict = AccountUtil.D(patch);
            if (patchDict == null) return Error("BAD_PREFS", "配置补丁需为一个对象");
            var clean = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in patchDict)
            {
                if (!AccountLimits.PrefsCategories.Contains(kv.Key))
                    return Error("BAD_PREFS_CATEGORY", $"未知的配置类别「{kv.Key}」");
                string bad = AccountUtil.ValidPrefsValue(kv.Value, 0, AccountLimits.PrefsMaxDepth);
                if (bad != null) return Error("BAD_PREFS_VALUE", $"配置「{kv.Key}」不合法：{bad}");
                clean[kv.Key] = kv.Value;
            }
            var prefs = _db.Section("prefs");
            string id = AccountUtil.S(row, "id") ?? string.Empty;
            prefs.TryGetValue(id, out var currentRaw);
            var current = AccountUtil.D(currentRaw);
            var next = new Dictionary<string, object>(StringComparer.Ordinal);
            if (current != null) foreach (var kv in current) next[kv.Key] = kv.Value;
            foreach (var kv in clean) next[kv.Key] = kv.Value;
            if (Encoding.UTF8.GetByteCount(Wire.Stringify(next)) > AccountLimits.PrefsMaxBytes)
                return Error("PREFS_TOO_BIG", "云配置超过上限（128 KiB）");
            prefs[id] = next;
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["prefs"] = next };
        }

        // ---- 名片 / 好友 / 成就 ---------------------------------------------------------------------

        public Dictionary<string, object> ProfileOf(Dictionary<string, object> row)
            => new(StringComparer.Ordinal) { ["profile"] = _db.PublicAccount(row) };

        public Dictionary<string, object> SetNamecard(Dictionary<string, object> row, string namecard)
        {
            string id = namecard ?? string.Empty;
            if (!AccountLimits.Namecards.Contains(id)) return Error("BAD_NAMECARD", "未知的名片背景");
            row["namecard"] = id;
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["profile"] = _db.PublicAccount(row) };
        }

        List<string> FriendIds(Dictionary<string, object> row)
        {
            var friends = _db.Section("friends");
            friends.TryGetValue(AccountUtil.S(row, "id") ?? string.Empty, out var value);
            var list = AccountUtil.A(value);
            return list == null ? new List<string>() : list.OfType<string>().ToList();
        }

        /// <summary>在线 = 这个账号还有一个活着的登录会话。</summary>
        HashSet<string> OnlineAccountIds()
        {
            var online = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in _db.Section("sessions").Values)
            {
                string id = AccountUtil.S(AccountUtil.D(value), "accountId");
                if (id != null) online.Add(id);
            }
            return online;
        }

        public Dictionary<string, object> FriendView(Dictionary<string, object> row)
        {
            var online = OnlineAccountIds();
            var friends = new List<object>();
            foreach (var id in FriendIds(row))
            {
                var account = _db.AccountById(id);
                if (account == null) continue;
                var view = _db.PublicAccount(account);
                string accountId = AccountUtil.S(view, "id");
                friends.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = accountId,
                    ["name"] = view["name"],
                    ["tag"] = view["tag"],
                    ["avatar"] = view["avatar"],
                    ["namecard"] = view["namecard"],
                    ["online"] = online.Contains(accountId),
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["friends"] = friends };
        }

        public Dictionary<string, object> FriendAdd(Dictionary<string, object> row, string login)
        {
            if (string.IsNullOrWhiteSpace(login)) return Error("BAD_LOGIN", "请填写好友的昵称或 昵称#编号");
            string text = login.Trim();
            int hashAt = text.LastIndexOf('#');
            string name = hashAt >= 0 ? text.Substring(0, hashAt).Trim() : text;
            double tag = double.NaN;
            if (hashAt >= 0)
            {
                string tagText = AccountUtil.NonDigit.Replace(text.Substring(hashAt + 1), string.Empty);
                if (double.TryParse(tagText, out var parsed)) tag = parsed;
            }
            var target = _db.AccountByKey(AccountUtil.NameKey(name));
            if (target == null && AccountUtil.QqPattern.IsMatch(text))
            {
                foreach (var item in _db.Accounts())
                {
                    var candidate = AccountUtil.D(item);
                    if (candidate != null && AccountUtil.S(candidate, "qq") == text) { target = candidate; break; }
                }
            }
            if (target == null || (double.IsFinite(tag) && AccountUtil.Num(target, "tag") != tag))
                return Error("NOT_FOUND", "没有这个账号");
            string selfId = AccountUtil.S(row, "id");
            string targetId = AccountUtil.S(target, "id");
            if (targetId == selfId) return Error("SELF", "不能加自己");

            void Add(string a, string b)
            {
                var friends = _db.Section("friends");
                if (!friends.TryGetValue(a, out var value) || value is not List<object> list)
                {
                    list = new List<object>();
                    friends[a] = list;
                }
                if (!list.OfType<string>().Contains(b)) list.Add(b);
            }
            Add(selfId, targetId);
            Add(targetId, selfId);
            _db.Save();
            return FriendView(row);
        }

        public Dictionary<string, object> FriendRemove(Dictionary<string, object> row, string id)
        {
            void Drop(string a, string b)
            {
                var friends = _db.Section("friends");
                if (!friends.TryGetValue(a, out var value) || value is not List<object> list) return;
                friends[a] = list.Where(item => (item as string) != b).ToList();
            }
            if (!string.IsNullOrEmpty(id))
            {
                string selfId = AccountUtil.S(row, "id");
                Drop(selfId, id);
                Drop(id, selfId);
                _db.Save();
            }
            return FriendView(row);
        }

        public Dictionary<string, object> TrophyView(Dictionary<string, object> row)
        {
            double trophies = Math.Max(0, AccountUtil.Floor(AccountUtil.Num(row, "trophies")));
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["trophies"] = double.IsFinite(trophies) ? trophies : 0.0 };
        }

        /// <summary>跨设备累计奖杯：按对局 id 去重后累加。</summary>
        public Dictionary<string, object> SyncTrophies(Dictionary<string, object> row, object records)
        {
            var list = AccountUtil.A(records);
            if (list != null && list.Count > 5000) list = list.Take(5000).ToList();
            list ??= new List<object>();
            var ids = AccountUtil.A(row.TryGetValue("trophyIds", out var raw) ? raw : null)?.OfType<string>().ToList() ?? new List<string>();
            var known = new HashSet<string>(ids, StringComparer.Ordinal);
            double added = 0;
            foreach (var item in list)
            {
                var record = AccountUtil.D(item);
                if (record == null) continue;
                string id = AccountUtil.S(record, "id");
                if (id != null && id.Length > 64) id = id.Substring(0, 64);
                if (string.IsNullOrEmpty(id) || known.Contains(id)) continue;
                double n = AccountUtil.Floor(AccountUtil.Num(record, "trophies"));
                if (!double.IsFinite(n) || n < 0 || n > 1e6) continue;
                known.Add(id);
                ids.Add(id);
                added += n;
            }
            if (added > 0)
            {
                row["trophies"] = Math.Max(0, AccountUtil.Floor(AccountUtil.Num(row, "trophies")) + added);
                row["trophyIds"] = ids.Skip(Math.Max(0, ids.Count - AccountLimits.TrophyLedgerMax)).Cast<object>().ToList();
                _db.Save();
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["trophies"] = Math.Max(0, AccountUtil.Floor(AccountUtil.Num(row, "trophies"))),
                ["added"] = added,
            };
        }

        /// <summary>账号侧成就：全部由这台服务器已有的账号数据推出来。</summary>
        public Dictionary<string, object> AchievementsOf(Dictionary<string, object> row)
        {
            int friends = FriendIds(row).Count;
            string id = AccountUtil.S(row, "id");
            int binds = _db.Section("bindings").Values
                .Count(value => AccountUtil.S(AccountUtil.D(value), "accountId") == id);
            double createdAt = AccountUtil.Num(row, "createdAt");
            if (!double.IsFinite(createdAt)) createdAt = Now();
            double ageDays = Math.Max(0, AccountUtil.Floor((Now() - createdAt) / 86400000.0));
            bool approved = AccountUtil.S(row, "avatar") != null
                && !AccountUtil.IsTrue(row, "pending") && !AccountUtil.IsTrue(row, "rejected");
            var achievements = new List<object>
            {
                Achievement("account", 1, 1),
                Achievement("avatar", approved ? 1 : 0, 1),
                Achievement("namecard", AccountUtil.S(row, "namecard") != null ? 1 : 0, 1),
                Achievement("bind", binds > 0 ? 1 : 0, 1),
                Achievement("friends", Math.Min(3, friends), 3),
                Achievement("veteran", (int)Math.Min(30, ageDays), 30),
            };
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["achievements"] = achievements };
        }

        static Dictionary<string, object> Achievement(string id, int progress, int total)
            => new(StringComparer.Ordinal) { ["id"] = id, ["progress"] = (double)progress, ["total"] = (double)total };

        // ---- 管理 ---------------------------------------------------------------------------------

        /// <summary>管理鉴权：管理口令，或账号库里 `admin: true` 账号的本机会话 token。</summary>
        public bool AdminGuard(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            if (token == AdminToken) return true;
            var row = SessionAccount(token);
            return row != null && AccountUtil.IsTrue(row, "admin");
        }

        public Dictionary<string, object> AdminView(string status, string q)
        {
            var mod = _db.Section("moderation");
            string needle = AccountUtil.ModerationKey(q ?? string.Empty);
            List<object> Pick(string key)
            {
                var source = AccountUtil.A(mod.TryGetValue(key, out var value) ? value : null) ?? new List<object>();
                var rows = new List<object>();
                foreach (var item in source)
                {
                    var entry = AccountUtil.D(item);
                    if (entry == null) continue;
                    string name = AccountUtil.S(entry, "name");
                    if (needle.Length > 0 && !AccountUtil.ModerationKey(name).Contains(needle, StringComparison.Ordinal)) continue;
                    rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = name,
                        ["note"] = AccountUtil.S(entry, "note") ?? string.Empty,
                        ["at"] = AccountUtil.Num(entry, "at") is double at && double.IsFinite(at) ? at : 0.0,
                    });
                }
                return rows;
            }

            if (status == "banned") return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = Pick("banned") };
            if (status == "allow") return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = Pick("allow") };
            if (status == "accounts")
            {
                var rows = new List<object>();
                foreach (var item in _db.Accounts())
                {
                    var row = AccountUtil.D(item);
                    if (row == null) continue;
                    string name = AccountUtil.S(row, "name");
                    if (needle.Length > 0 && !AccountUtil.ModerationKey(name).Contains(needle, StringComparison.Ordinal)) continue;
                    rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = name,
                        ["tag"] = AccountUtil.Num(row, "tag"),
                        ["qq"] = AccountUtil.S(row, "qq"),
                        ["pending"] = AccountUtil.IsTrue(row, "pending"),
                        ["nameBanned"] = AccountUtil.IsTrue(row, "nameBanned"),
                    });
                }
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows };
            }

            var hit = new List<object>();
            foreach (var item in _db.Accounts())
            {
                var row = AccountUtil.D(item);
                if (row == null) continue;
                string name = AccountUtil.S(row, "name");
                if (needle.Length > 0 && !AccountUtil.ModerationKey(name).Contains(needle, StringComparison.Ordinal)) continue;
                string assessed = AssessName(name);
                if (status == "all" || assessed != null)
                    hit.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = name,
                        ["tag"] = AccountUtil.Num(row, "tag"),
                        ["source"] = assessed ?? "ok",
                    });
            }
            var result = new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = hit };
            var rules = AccountUtil.A(mod.TryGetValue("rules", out var rawRules) ? rawRules : null) ?? new List<object>();
            result["rules"] = rules.ToList();
            return result;
        }

        public Dictionary<string, object> AdminReview(string token, string name, string action, string note)
        {
            if (!AdminGuard(token)) return Error("ADMIN_DENIED", "管理口令不对");
            if (string.IsNullOrWhiteSpace(name)) return Error("ADMIN_BAD_INPUT", "要处理的名字不能为空");
            if (action != "allow" && action != "ban" && action != "unban")
                return Error("ADMIN_BAD_INPUT", "动作只支持 allow / ban / unban");
            var mod = _db.Section("moderation");
            List<object> Keep(string key)
            {
                var source = AccountUtil.A(mod.TryGetValue(key, out var value) ? value : null) ?? new List<object>();
                return source.Where(item => AccountUtil.ModerationKey(AccountUtil.S(AccountUtil.D(item), "name"))
                    != AccountUtil.ModerationKey(name)).ToList();
            }
            mod["allow"] = Keep("allow");
            mod["banned"] = Keep("banned");
            var row = _db.AccountByKey(AccountUtil.NameKey(name));
            if (action == "allow")
                AccountUtil.A(mod["allow"]).Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = name, ["note"] = note ?? string.Empty, ["at"] = Now(),
                });
            if (action == "ban")
            {
                AccountUtil.A(mod["banned"]).Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = name, ["note"] = note ?? string.Empty, ["at"] = Now(),
                });
                if (row != null && !AccountUtil.IsTrue(row, "nameBanned"))
                {
                    row["originalName"] = AccountUtil.S(row, "name");
                    row["nameBanned"] = true;
                }
            }
            if (action == "unban" && row != null && AccountUtil.IsTrue(row, "nameBanned")) row["nameBanned"] = false;
            _db.Reindex();
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = AdminView("banned", string.Empty)["rows"] };
        }

        public Dictionary<string, object> AdminRules(string token, object words)
        {
            if (!AdminGuard(token)) return Error("ADMIN_DENIED", "管理口令不对");
            var source = AccountUtil.A(words);
            if (source == null) return Error("ADMIN_BAD_INPUT", "词表需为一个数组");
            var cleaned = new List<object>();
            foreach (var word in source)
            {
                string trimmed = (word as string)?.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;
                if (!cleaned.OfType<string>().Contains(trimmed)) cleaned.Add(trimmed);
            }
            _db.Section("moderation")["rules"] = cleaned;
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["rules"] = cleaned.ToList() };
        }

        public Dictionary<string, object> AdminScan(string token)
        {
            if (!AdminGuard(token)) return Error("ADMIN_DENIED", "管理口令不对");
            double now = Now();
            var seen = new List<object>();
            foreach (var item in _db.Accounts())
            {
                var row = AccountUtil.D(item);
                if (row == null) continue;
                string name = AccountUtil.S(row, "name");
                string assessed = AssessName(name);
                if (assessed != null)
                    seen.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = name, ["source"] = assessed, ["at"] = now,
                    });
            }
            _db.Section("moderation")["observations"] = seen;
            _db.Save();
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["observations"] = seen };
        }

        // ---- lane 信封 ----------------------------------------------------------------------------

        static List<object> FilterIds(object raw)
        {
            var list = AccountUtil.A(raw);
            if (list == null) return new List<object>();
            return list.OfType<string>().Where(id => id.Length > 0).Take(64).Cast<object>().ToList();
        }

        /// <summary>一条请求 → 一条应答（`id` 由客户端给，服务端原样回；没有 id 的请求不回答）。</summary>
        public async Task<Dictionary<string, object>> Dispatch(Dictionary<string, object> msg, string peer)
        {
            double idValue = AccountUtil.Num(msg, "id");
            if (!double.IsFinite(idValue)) return null;
            double id = idValue;
            string op = AccountUtil.S(msg, "op") ?? string.Empty;
            string token = AccountUtil.S(msg, "token") ?? string.Empty;

            await _gate.WaitAsync();
            try
            {
                Dictionary<string, object> payload;
                switch (op)
                {
                    case "register":
                        payload = await Register(AccountUtil.S(msg, "nickname"), AccountUtil.S(msg, "qq"),
                            AccountUtil.S(msg, "password"), peer);
                        break;
                    case "login":
                        payload = Login(AccountUtil.S(msg, "login"), AccountUtil.S(msg, "password"), peer);
                        break;
                    case "me":
                    {
                        var row = SessionAccount(token);
                        return Wrap(id, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["account"] = row == null ? null : _db.PublicAccount(row),
                        });
                    }
                    case "logout":
                    {
                        var sessions = _db.Section("sessions");
                        string hash = TokenHash(token);
                        if (sessions.Remove(hash)) _db.Save();
                        return Wrap(id, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["ok"] = new Dictionary<string, object>(),
                        });
                    }
                    case "name":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = Rename(row, AccountUtil.S(msg, "name"));
                        break;
                    }
                    case "password":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = await ChangePassword(row, AccountUtil.S(msg, "current"), AccountUtil.S(msg, "next"), token);
                        break;
                    }
                    case "avatar":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = SetAvatar(row, AccountUtil.S(msg, "data"));
                        break;
                    }
                    case "prefsGet":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = PrefsGet(row);
                        break;
                    }
                    case "prefsPut":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = PrefsPut(row, msg.TryGetValue("patch", out var patch) ? patch : null);
                        break;
                    }
                    case "profile":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = ProfileOf(row);
                        break;
                    }
                    case "namecard":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = SetNamecard(row, AccountUtil.S(msg, "namecard"));
                        break;
                    }
                    case "friendList":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = FriendView(row);
                        break;
                    }
                    case "friendAdd":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = FriendAdd(row, AccountUtil.S(msg, "login"));
                        break;
                    }
                    case "friendRemove":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = FriendRemove(row, AccountUtil.S(msg, "id"));
                        break;
                    }
                    case "achievements":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = AchievementsOf(row);
                        break;
                    }
                    case "trophies":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = TrophyView(row);
                        break;
                    }
                    case "trophySync":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = SyncTrophies(row, msg.TryGetValue("records", out var records) ? records : null);
                        break;
                    }
                    case "bind":
                    {
                        var row = SessionAccount(token);
                        if (row == null) return Wrap(id, Error("BAD_CREDENTIALS", "需要先登录"));
                        payload = Bind(row, AccountUtil.S(msg, "ticket"));
                        break;
                    }
                    case "lookup":
                    {
                        // 游客也能读，但必须限流：这条端点按座位号查人。
                        if (!Allow("lookup:" + peer, 1 / 1000.0, 20, Now()))
                            return Wrap(id, Error("RATE_LIMIT", "查询过于频繁"));
                        payload = LookupPlayer(FilterIds(msg.TryGetValue("ids", out var ids) ? ids : null));
                        break;
                    }
                    case "admin":
                    {
                        string adminCred = AccountUtil.S(msg, "adminToken") ?? token;
                        if (!AdminGuard(adminCred)) return Wrap(id, Error("ADMIN_DENIED", "管理口令不对"));
                        string action = AccountUtil.S(msg, "action");
                        if (action == "names")
                            payload = AdminView(AccountUtil.S(msg, "status"), AccountUtil.S(msg, "q"));
                        else if (action == "avatars")
                            payload = AdminAvatars(AccountUtil.S(msg, "status"));
                        else if (action == "avatar-review")
                            payload = AdminAvatarReview(adminCred, AccountUtil.S(msg, "accountId"),
                                AccountUtil.S(msg, "reviewAction"), AccountUtil.S(msg, "note"));
                        else if (action == "scan")
                            payload = AdminScan(adminCred);
                        else if (action == "review")
                            payload = AdminReview(adminCred, AccountUtil.S(msg, "name"),
                                AccountUtil.S(msg, "reviewAction"), AccountUtil.S(msg, "note"));
                        else if (action == "rules")
                            payload = AdminRules(adminCred, msg.TryGetValue("words", out var words) ? words : null);
                        else
                            payload = Error("ADMIN_BAD_INPUT", $"未知的管理动作「{action}」");
                        break;
                    }
                    default:
                        payload = Error("UNKNOWN_OP", $"未知操作「{op}」");
                        break;
                }
                return Wrap(id, payload);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[accounts] {op} threw: {e.Message}");
                return Wrap(id, Error("INTERNAL", "服务器内部错误"));
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>`{ id, ok:true, ...载荷 }` / `{ id, ok:false, error:{code,message} }`（后展开的键覆盖前者，与 JS 一致）。</summary>
        static Dictionary<string, object> Wrap(double id, Dictionary<string, object> payload)
        {
            var error = AccountUtil.S(payload, "error");
            if (error != null)
            {
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["ok"] = false,
                    ["error"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = error,
                        ["message"] = AccountUtil.S(payload, "message") ?? error,
                    },
                };
            }
            var result = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id, ["ok"] = true };
            foreach (var kv in payload) result[kv.Key] = kv.Value;
            return result;
        }

        public (int accounts, int pendingAvatars, int sessions, int bindings) Health()
        {
            int pending = _db.Accounts().Count(item => AccountUtil.IsTrue(AccountUtil.D(item), "pending"));
            return (_db.Accounts().Count, pending, _db.Section("sessions").Count, _db.Section("bindings").Count);
        }
    }

    /// <summary>
    /// `/mod-ws/server-ext/accounts` 这条旁路 lane 的宿主：Origin 同源检查、帧上限、消息限流与停机。
    /// 语义全部在 <see cref="AccountService"/>，这里只做协议胶水（对应包内 `wsMini.mjs` + `onUpgrade`）。
    /// </summary>
    internal sealed class AccountsLane
    {
        public const string LanePath = "/mod-ws/server-ext/accounts";

        readonly AccountService _service;
        readonly ConcurrentDictionary<WebSocket, byte> _sockets = new();

        public AccountsLane(string dir, Func<string, (bool ok, string playerId, string reason)> verifyTicket)
        {
            var db = new AccountDb(dir).Load();
            _service = new AccountService(db, verifyTicket);

            // 管理口令：首次启动随机生成并写进启动日志（文件与 accounts.json 同目录）。
            string adminFile = Path.Combine(dir, AccountLimits.AdminFile);
            string stored = null;
            try { if (System.IO.File.Exists(adminFile)) stored = System.IO.File.ReadAllText(adminFile); }
            catch { stored = null; }
            string adminToken = null;
            if (!string.IsNullOrWhiteSpace(stored))
            {
                try
                {
                    var parsed = Stronghold.Sim.Json.Parse(stored) as Dictionary<string, object>;
                    string token = AccountUtil.S(parsed, "token");
                    if (token != null && token.Length >= 16) adminToken = token;
                }
                catch { /* 坏文件按首次启动处理 */ }
            }
            if (adminToken == null)
            {
                adminToken = AccountUtil.Hex(RandomNumberGenerator.GetBytes(18));
                try
                {
                    Directory.CreateDirectory(dir);
                    System.IO.File.WriteAllText(adminFile, Wire.Stringify(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["token"] = adminToken,
                        ["at"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    }));
                }
                catch (Exception e) { Console.Error.WriteLine("[accounts] admin.json write failed: " + e.Message); }
                Console.WriteLine($"[accounts] admin token generated: {adminToken} (stored in {adminFile})");
            }
            _service.AdminToken = adminToken;
            Console.WriteLine($"[accounts] lane {LanePath} ready; {db.Accounts().Count} account(s) in {dir}");
        }

        public (int accounts, int pendingAvatars, int sessions, int bindings) Health() => _service.Health();

        public void CloseAll()
        {
            foreach (var socket in _sockets.Keys.ToList()) _sockets.TryRemove(socket, out _);
        }

        public async Task AcceptAsync(HttpContext context)
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            // 同源性检查：Origin 的主机名必须等于目标主机名（X-Forwarded-Host 第一段优先，否则 Host）。
            string origin = context.Request.Headers["Origin"].ToString();
            if (!string.IsNullOrEmpty(origin))
            {
                string forwarded = context.Request.Headers["X-Forwarded-Host"].ToString();
                string targetHost = !string.IsNullOrWhiteSpace(forwarded)
                    ? forwarded.Split(',')[0].Trim()
                    : context.Request.Host.Value ?? string.Empty;
                string originName = HostNameOf(origin);
                string targetName = HostNameOf("http://" + targetHost);
                if (string.IsNullOrEmpty(originName) || string.IsNullOrEmpty(targetName) || originName != targetName)
                {
                    Console.Error.WriteLine($"[accounts] refused a cross-origin upgrade (origin {origin}, host {targetHost})");
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsync("cross-origin upgrade refused");
                    return;
                }
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            _sockets[socket] = 0;
            string peer = context.Connection.RemoteIpAddress?.ToString();
            if (string.IsNullOrEmpty(peer)) peer = "unknown";
            try
            {
                await ReceiveLoop(socket, peer);
            }
            finally
            {
                _sockets.TryRemove(socket, out _);
            }
        }

        static string HostNameOf(string url)
        {
            try { return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host.ToLowerInvariant() : null; }
            catch { return null; }
        }

        async Task ReceiveLoop(WebSocket socket, string peer)
        {
            var buffer = new byte[64 * 1024];
            using var payload = new MemoryStream();
            try
            {
                while (socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    if (result.MessageType != WebSocketMessageType.Text)
                    {
                        if (result.EndOfMessage) payload.SetLength(0);
                        continue;
                    }
                    payload.Write(buffer, 0, result.Count);
                    if (payload.Length > AccountLimits.FrameMax)
                    {
                        await Close(socket, 1009, "message too big");
                        break;
                    }
                    if (!result.EndOfMessage) continue;
                    string text = Encoding.UTF8.GetString(payload.GetBuffer(), 0, (int)payload.Length);
                    payload.SetLength(0);
                    await OnMessage(socket, text, peer);
                }
            }
            catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException || e is OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[accounts] receive failed: " + e.Message);
            }
        }

        async Task OnMessage(WebSocket socket, string text, string peer)
        {
            Dictionary<string, object> msg;
            try { msg = Wire.Parse(text); }
            catch
            {
                Console.Error.WriteLine("[accounts] dropped a non-JSON message");
                return;
            }
            if (msg == null || !double.IsFinite(AccountUtil.Num(msg, "id"))) return;

            double id = AccountUtil.Num(msg, "id");
            if (!_service.AllowMessage(peer))
            {
                await Send(socket, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id,
                    ["ok"] = false,
                    ["error"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = "RATE_LIMIT",
                        ["message"] = "请求过于频繁",
                    },
                });
                return;
            }

            var output = await _service.Dispatch(msg, peer);
            if (output == null) return;
            await Send(socket, output);
        }

        static async Task Send(WebSocket socket, Dictionary<string, object> frame)
        {
            if (socket.State != WebSocketState.Open) return;
            try
            {
                var bytes = Encoding.UTF8.GetBytes(Wire.Stringify(frame));
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException)
            {
            }
        }

        static async Task Close(WebSocket socket, int code, string why)
        {
            try
            {
                if (socket.State == WebSocketState.Open)
                    await socket.CloseOutputAsync((WebSocketCloseStatus)code, why, CancellationToken.None);
            }
            catch
            {
                // 已经没了
            }
        }
    }
}
