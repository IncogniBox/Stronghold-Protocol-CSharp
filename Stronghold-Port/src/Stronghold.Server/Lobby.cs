using System.Net.WebSockets;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// Minimal lobby + match host for the original web client (fsm mirror of server/lobby.js where it matters):
    /// hello/welcome, room.create/addBot/ready/start/leave, room.state, the pre-match room settings and the
    /// in-match `g.*`/`b.*` routing into the ported <see cref="MatchSession"/>.
    /// </summary>
    internal sealed class Lobby
    {
        internal sealed class SessionInfo
        {
            public string PlayerId;
            /// <summary>`net.js session.token`：`_sessions` 的键（账号按 playerId 找回来时要还原它）。</summary>
            public string Token;
            public string Name;
            /// <summary>`net.js session.claimAt`：本会话上一次 `hello` 报的领取时刻（`noReplace` / 顶号仲裁用）。</summary>
            public double? ClaimAt;
            /// <summary>
            /// `net.js session.notice`：断线期间被移出房间的理由（`timeout` / `kicked` / 房间关闭的原因）。
            /// 下一次 resume（`hello` 带旧 token）且已不在任何房间时，作为 `room.closed {reason}` 补发。
            /// </summary>
            public string Notice;
            /// <summary>
            /// `net.js session.pendingResult`：`room.closed` 之后还要补发的结果回放（先 `m.public` 再本人的
            /// `m.result`，`lobby.js replayFor` 在移出**之前**取的那一份快照）。
            /// </summary>
            public List<Dictionary<string, object>> PendingResult;
            /// <summary>`net.js session.connected`：这条会话当前是否挂在一条活连接上。</summary>
            public bool Connected = true;
            /// <summary>`net.js session.disconnectedAt`：socket 丢失的时刻（毫秒）；连上时是 null。</summary>
            public double? DisconnectedAt;
            /// <summary>
            /// `net.js session.resumeWindowMs`：`lobby.js onDisconnect` 给单人局会话延长的重连窗口（24 小时；
            /// 其它会话是 null，用注册表的 10 分钟）。只有比注册表窗口**更长**时才生效。
            /// </summary>
            public int? ResumeWindowMs;
            /// <summary>`net.js session.addr` / `session.limitKey`：最近一次 hello 的对端地址与每网络限流键（null = 不限）。</summary>
            public string Address;
            public string LimitKey;
            // 局外设置（`lobby.js humanSeat` 从会话带上座位）：在大厅先选好、再进房也生效；断线重连也还在。
            public object Loadout;
            public object Ops;
            public object NotOwned;
            public object Diy;
            public object Skins;
            public string Card;
            /// <summary>`lobby.js session.loadoutCs / notOwnedCs / diyCs`：这份设置是为哪一份内容核对的。</summary>
            public string LoadoutCs;
            public string NotOwnedCs;
            public string DiyCs;
            /// <summary>账号会话的账号 id（匿名会话为 null）；会话名取账号资料里的代号。</summary>
            public string AccountId;
        }

        readonly Dictionary<string, object> _data;
        readonly AccountStore _accounts;
        readonly object _gate = new object();
        readonly Dictionary<string, SessionInfo> _sessions = new(StringComparer.Ordinal);
        /// <summary>`net.js registry.byId`：会话按 playerId 索引（断线的会话也还在，通知靠它落点）。</summary>
        readonly Dictionary<string, SessionInfo> _sessionById = new(StringComparer.Ordinal);
        readonly Dictionary<string, Peer> _peersByToken = new(StringComparer.Ordinal);
        readonly Dictionary<string, Peer> _peersById = new(StringComparer.Ordinal);
        /// <summary>每一条打开的 socket（含还没 hello 的）：`network.close()` 要逐条发关闭帧。</summary>
        readonly HashSet<Peer> _allPeers = new();
        readonly Dictionary<string, Room> _rooms = new(StringComparer.Ordinal);
        /// <summary>`aiTakeover.js pending`（WeakMap&lt;room, Map&lt;id, vote&gt;&gt;）：每间房在飞的接管投票。</summary>
        readonly Dictionary<Room, Dictionary<string, AiTakeoverVote>> _aiVotes = new();
        /// <summary>`lobby.js peerRelay`：coop 公开快照的 WebRTC 星形转发（默认关闭）。</summary>
        readonly PeerRelay _peerRelay;
        /// <summary>`net.js connsPerKey`：每个网络键当前打开的 socket 数（只给做了限流键的地址计数）。</summary>
        readonly Dictionary<string, int> _connsByKey = new(StringComparer.Ordinal);
        /// <summary>`lobby.js limitLog`：每网络限流的拒绝对日志最多每 10 秒一行（其余只计数）。</summary>
        double _limitLogAt = double.NegativeInfinity;
        int _limitLogSuppressed;
        readonly Dictionary<string, Timer> _grace = new(StringComparer.Ordinal);
        /// <summary>`net.js sweepTimer`：断线会话的周期清扫（见构造函数）。</summary>
        readonly Timer _sessionSweep;
        readonly Pump _pump = new Pump();
        static readonly int GraceMs = ReadGraceMs();
        /// <summary>`net.js NET_DEFAULTS.reconnectWindowMs`：断线会话还能 resume 的窗口（默认 10 分钟）。</summary>
        static readonly int ReconnectWindowMs = ReadIntEnv("SP_RECONNECT_WINDOW_MS", 10 * 60 * 1000, 100, int.MaxValue);
        /// <summary>`net.js NET_DEFAULTS.maxSessions`：会话表上限，满了先逐出最老的「离线且不在房间」的会话。</summary>
        static readonly int MaxSessions = ReadIntEnv("SP_MAX_SESSIONS", 20_000, 1, int.MaxValue);
        /// <summary>`lobby.js SOLO_RECONNECT_FALLBACK_SEC`（官方 `singleReconnectTime`）：单人局掉线保留 24 小时。</summary>
        const int SoloResumeWindowMs = 86_400 * 1000;
        /// <summary>`lobby.js LOBBY_DEFAULTS.maxRooms`：进程里最多同时存在的房间数。</summary>
        static readonly int MaxRooms = ReadIntEnv("SP_MAX_ROOMS", 1000, 1, int.MaxValue);
        /// <summary>`SP_MAX_SPECTATORS`：合作房观战席 1–8；0 / 越界 / 垃圾值保留默认 2（0 不等于关闭观战）。</summary>
        static readonly int SpectatorSeats = ReadIntEnv("SP_MAX_SPECTATORS", Room.DefaultSpectators, 1, 8);
        /// <summary>`LOBBY_DEFAULTS.maxRoomsPerAddr`：一个网络键最多同时拥有的房间（0 = 不限）。</summary>
        static readonly int MaxRoomsPerAddr = ReadIntEnv("SP_MAX_ROOMS_PER_ADDR", 16, 0, int.MaxValue);
        /// <summary>`LOBBY_DEFAULTS.maxMatchesPerAddr`：一个网络键最多同时跑的对局（0 = 不限）。</summary>
        static readonly int MaxMatchesPerAddr = ReadIntEnv("SP_MAX_MATCHES_PER_ADDR", 8, 0, int.MaxValue);
        /// <summary>`net.js NET_DEFAULTS.maxConnections`：同时打开的 WebSocket 上限。</summary>
        static readonly int MaxConnections = ReadIntEnv("SP_MAX_CONNECTIONS", 2000, 1, int.MaxValue);
        /// <summary>`NET_DEFAULTS.maxConnectionsPerAddr`：一个网络键同时打开的连接（0 = 不限）。</summary>
        static readonly int MaxConnectionsPerAddr = ReadIntEnv("SP_MAX_CONNECTIONS_PER_ADDR", 64, 0, int.MaxValue);
        /// <summary>`NET_DEFAULTS.trustProxy`：`auto`（默认，仅信任本地反代）/ 总是 / 从不。</summary>
        static readonly bool? TrustProxy = ReadTrustProxy();

        // `server/testMode.js` 的启动提示文案（与 JS 逐字相同）。
        const string TestModePublicHint =
            "测试模式 1 未开启：监听地址是公网，或这台机器有公网地址。仅本机请用 --host 127.0.0.1；局域网请用 --host <局域网IP>；要在公网监听上开启请用 --test-mode force（或 SP_TEST_MODE=force）。";
        const string TestModeUnknownHint = "未识别的 SP_TEST_MODE，测试房间保持关闭。可用的值：off、1、force。";
        const string TestModeForceHint =
            "测试模式 force 已在公网或通配监听上开启测试房间（--test-mode force 或 SP_TEST_MODE=force）。环回地址前面的反向代理仍然是公网部署。";

        static bool? ReadTrustProxy()
        {
            // `http/config.js parseTrustProxy`：JS 读的是 `TRUST_PROXY`（auto / 1 / 0）。本端口早先只认
            // `SP_TRUST_PROXY`，这里两个都读（`TRUST_PROXY` 优先），值集合也按 JS：1/true/yes/on/always 与
            // 0/false/no/off/never，其余（含未设置）⇒ auto（null）。
            string v = Environment.GetEnvironmentVariable("TRUST_PROXY");
            if (string.IsNullOrWhiteSpace(v)) v = Environment.GetEnvironmentVariable("SP_TRUST_PROXY");
            if (string.IsNullOrEmpty(v)) return null;
            v = v.Trim().ToLowerInvariant();
            if (v == "1" || v == "true" || v == "yes" || v == "on" || v == "always") return true;
            if (v == "0" || v == "false" || v == "no" || v == "off" || v == "never") return false;
            return null;
        }

        static readonly HashSet<string> TestModeLocalWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "1", "true", "yes", "on", "local",
        };
        static readonly HashSet<string> TestModeSilentOffWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "", "0", "off", "false", "no",
        };

        /// <summary>`server/testMode.js parseTestModeEnv`：`off` / `local` / `force`。</summary>
        static string ParseTestModeEnv(string raw)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s == "force") return "force";
            return TestModeLocalWords.Contains(s) ? "local" : "off";
        }

        /// <summary>`server/testMode.js unrecognizedTestMode`：不认识也不是静默关闭时返回提示文案。</summary>
        static string UnrecognizedTestMode(string raw)
        {
            if (raw == null) return null;
            string s = raw.Trim().ToLowerInvariant();
            if (TestModeSilentOffWords.Contains(s) || s == "force" || TestModeLocalWords.Contains(s)) return null;
            return TestModeUnknownHint;
        }

        static bool IsUnspecifiedAddress(string host)
            => host == "0.0.0.0" || host == "::" || host == "[::]";

        /// <summary>`testMode.js interfacesArePrivate`：这台机器的非内部地址全部是本地 / 私网。</summary>
        static bool InterfacesArePrivate()
        {
            try
            {
                foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                    {
                        string ip = NormalizeIpText(addr.Address.ToString());
                        if (ip.Length == 0 || IsLocalIp(ip)) continue;
                        return false;
                    }
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>`server/testMode.js testModeGate`：`local` 只认本地/私网监听，`force` 公网也开（带提示）。</summary>
        static (bool enabled, string warn) TestModeGate(string mode, string host)
        {
            if (mode != "local" && mode != "force") return (false, null);
            if (!System.Net.IPAddress.TryParse(host, out _)) return (false, null);
            bool local = IsLocalIp(host);
            if (!local && IsUnspecifiedAddress(host)) local = InterfacesArePrivate();
            if (mode == "local" && !local) return (false, TestModePublicHint);
            if (mode == "force" && !local) return (true, TestModeForceHint);
            return (true, null);
        }
        static readonly int HelloTimeoutMs = ReadIntEnv("SP_HELLO_TIMEOUT_MS", 30_000, 200, int.MaxValue);
        /// <summary>net.js `HEAVY_TYPES`：这些请求的回复是大状态重发，另走 2/s 的小桶。</summary>
        static readonly HashSet<string> HeavyTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "g.watch", "room.loadout", "room.ownership", "room.diy", "room.spectate", "room.setPlugins",
            "plugins.preview", "room.skins", "room.card", "room.rerollSetup", "room.proposeVersion", "state.resync",
        };
        /// <summary>`shared/constants.js PROTOCOL_VERSION`（`welcome.version` 与 hello 的版本闸）。</summary>
        const double ProtocolVersion = 1;
        /// <summary>`net.js MAX_RID`：回复里允许回显的 rid 上限。</summary>
        const double MaxRid = 2147483648;

        // `net.js sanitizeName` 的三条正则：孤立代理对 / JS 的 `\s` / 控制与不可见字符（含零宽与双向控制）。
        static readonly System.Text.RegularExpressions.Regex LoneSurrogateRe =
            new System.Text.RegularExpressions.Regex("[\ud800-\udbff](?![\udc00-\udfff])|(?<![\ud800-\udbff])[\udc00-\udfff]",
                System.Text.RegularExpressions.RegexOptions.Compiled);
        static readonly System.Text.RegularExpressions.Regex JsWhitespaceRe =
            new System.Text.RegularExpressions.Regex("[\f\n\r\t\v\u0020\u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff]+",
                System.Text.RegularExpressions.RegexOptions.Compiled);
        static readonly System.Text.RegularExpressions.Regex NameStripRe =
            new System.Text.RegularExpressions.Regex("[\u0000-\u001f\u007f-\u009f\u00ad\u200b-\u200f\u2028-\u202e\u2060-\u206f\ufeff]",
                System.Text.RegularExpressions.RegexOptions.Compiled);
        static readonly System.Text.RegularExpressions.Regex DoubleSpaceRe =
            new System.Text.RegularExpressions.Regex(" {2,}", System.Text.RegularExpressions.RegexOptions.Compiled);
        /// <summary>`shared/constants.js NAME_MAX_LEN`。</summary>
        const int NameMaxLen = 12;
        /// <summary>`shared/constants.js DIFFICULTIES`：`room.setDifficulty` 的闭枚举。</summary>
        static readonly HashSet<string> Difficulties = new HashSet<string>(StringComparer.Ordinal)
        {
            "FUNNY", "NORMAL", "HARD", "ABYSS",
        };

        // 0.4 没有房内文字聊天 / 快捷短语（只有表情气泡），CHAT_LIMITS / QUICK_MSG_LIMITS / DEFAULT_QUICK_PHRASES 与
        // room.chat / room.quickMsg / chat.history 一并退场。

        /// <summary>
        /// `net.js sanitizeName`：NFC 归一 → 去孤立代理对 → 空白折叠 → 去控制 / 零宽 / 双向控制 → 截断
        /// `NAME_MAX_LEN` **个码点**（代理对算一个）→ 再 trim；什么都不剩时返回 null（调用方答 BAD_MSG）。
        /// </summary>
        internal static string SanitizeName(object raw)
        {
            if (!(raw is string text)) return null;
            string s = text.Normalize(System.Text.NormalizationForm.FormC);
            s = LoneSurrogateRe.Replace(s, "");
            s = JsWhitespaceRe.Replace(s, " ");
            s = NameStripRe.Replace(s, "");
            s = DoubleSpaceRe.Replace(s, " ");
            s = s.Trim();
            var sb = new System.Text.StringBuilder(s.Length);
            int points = 0;
            for (int i = 0; i < s.Length && points < NameMaxLen;)
            {
                int len = char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
                sb.Append(s, i, len);
                i += len;
                points++;
            }
            string trimmed = sb.ToString().Trim();
            return trimmed.Length > 0 ? trimmed : null;
        }

        static int ReadIntEnv(string name, int fallback, int min, int max)
        {
            return int.TryParse(Environment.GetEnvironmentVariable(name), out var value)
                ? Math.Clamp(value, min, max)
                : fallback;
        }

        /// <summary>`lobby.js LOBBY_DEFAULTS.lobbyGraceMs`（60 秒）：只在**大厅**里掉线的座位保留这么久；
        /// 对局中的座位由对局自己保到结束（单人局另按 24 小时的重连窗口）。</summary>
        static int ReadGraceMs()
        {
            return int.TryParse(Environment.GetEnvironmentVariable("SP_GRACE_MS"), out var ms)
                ? Math.Max(200, ms)
                : 60_000;
        }

        /// <summary>
        /// `net.js isLocalIp`：回环或私网（RFC 1918 / link-local / CGNAT / IPv6 ULA 与 link-local）。
        /// 重构模拟等本地面板功能只认这一格。
        /// </summary>
        public static bool IsLocalIp(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return false;
            if (System.Net.IPAddress.TryParse(ip, out var address))
            {
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                byte[] bytes = address.GetAddressBytes();
                if (bytes.Length == 4)
                {
                    int a = bytes[0], b = bytes[1];
                    return a == 127 || a == 10 || (a == 172 && b >= 16 && b <= 31) || (a == 192 && b == 168)
                        || (a == 169 && b == 254) || (a == 100 && b >= 64 && b <= 127) || a == 0;
                }
                if (bytes.Length == 16)
                {
                    bool loopback = true;
                    for (int i = 0; i < 15; i++) if (bytes[i] != 0) { loopback = false; break; }
                    if (loopback && bytes[15] <= 1) return true;
                    return (bytes[0] & 0xfe) == 0xfc || (bytes[0] == 0xfe && (bytes[1] & 0xc0) == 0x80);
                }
            }
            return false;
        }

        /// <summary>`server/testMode.js`：这台进程能不能开测试房间（判据用**监听地址**，不是 HTTP 对端）。</summary>
        bool _testEnabled;
        /// <summary>`welcome.testMode` / `room.create.test` 用的开关（本进程只读一次）。</summary>
        public bool TestEnabled => _testEnabled;

        /// <summary>`server/http/traffic.js` 的计数器（`/healthz?traffic=1`）；没有时不计。</summary>
        readonly Traffic _traffic;
        /// <summary>`net.js authBuckets`：按客户端网络键的认证限流（0.1/s、突发 8；换 socket 不清额）。</summary>
        readonly Dictionary<string, TokenBucket> _authBuckets = new Dictionary<string, TokenBucket>(StringComparer.Ordinal);

        public Lobby(string appDir, SimContent content = null, Dictionary<string, object> data = null,
            string host = null, Traffic traffic = null, PackIndex plugins = null,
            ContentSets contents = null, PluginPolicy policy = null, VersionSets versions = null,
            AccountStore accounts = null)
        {
            _accounts = accounts;
            _versions = versions;
            _traffic = traffic;
            _plugins = plugins;
            _contents = contents;
            _policy = policy;
            _peerRelay = new PeerRelay(NowMs);
            // `lobby.js` 的测试模式闸：`SP_TEST_MODE`（off / 1 / force）+ 监听地址。
            string rawTestMode = Environment.GetEnvironmentVariable("SP_TEST_MODE");
            var gate = TestModeGate(ParseTestModeEnv(rawTestMode), host ?? "127.0.0.1");
            _testEnabled = gate.enabled;
            string unknown = UnrecognizedTestMode(rawTestMode);
            if (unknown != null) Console.Error.WriteLine("[test-mode] " + unknown);
            else if (gate.warn != null) Console.Error.WriteLine("[test-mode] " + gate.warn);

            _data = data ?? LoadData(appDir);
            _content = content;
            // `lobby.js` 的 `offStale` / `offContentStale`：房间持有的集合里，插件的文件在磁盘上变了 ⇒ 提醒它的房主
            // 「重新应用」。扫描发生在别的线程上（`PackIndex` 的锁里），所以投进大厅的泵队列，不跨锁调用。
            _plugins?.OnVisualStale((vs, ids) => _pump.Post(() => PluginsChanged(vs, ids, "visual")));
            _contents?.OnStale((cs, ids) => _pump.Post(() => PluginsChanged(cs, ids, "content")));
            // `net.js` 的会话清扫定时器：周期 max(20, min(15 s, 窗口/4))，把断线超过窗口的会话逐出并通知大厅。
            int sweepMs = Math.Max(20, Math.Min(15_000, ReconnectWindowMs / 4));
            _sessionSweep = new Timer(_ => SweepSessions(), null, sweepMs, sweepMs);
            Console.WriteLine("[server] data loaded: " + string.Join(", ", _data.Keys.OrderBy(k => k, StringComparer.Ordinal)));
        }

        readonly SimContent _content;
        /// <summary>`server/plugins/registry.js`：房间的视觉集（cosmetic 插件）从它的 `resolve` 来；没有时房间恒为 vanilla。</summary>
        readonly PackIndex _plugins;
        /// <summary>
        /// `lobby.js autoApplyPlugins`：工坊第一次被用到时装上（`studio/index.js activate`）—— 这间房的插件变化
        /// 要不要当场按磁盘上的样子重新应用（工坊作者的房，或只有房主一人的房）。
        /// </summary>
        public Func<Dictionary<string, object>, bool> AutoApplyPlugins;

        /// <summary>`net.js registry.byToken(tok)`：这个 token 对应、且仍在重连窗口里的会话的 playerId；否则 null。</summary>
        public string PlayerIdForToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            lock (_gate)
            {
                if (!_sessions.TryGetValue(token, out var info)) return null;
                return SessionExpired(info, NowMs()) ? null : info.PlayerId;
            }
        }

        /// <summary>`studio/index.js refreshRoomsOf`：这些玩家当房主的房间，插件集按磁盘上的样子重新应用一次。</summary>
        public void RefreshRoomsOfHosts(ICollection<string> playerIds)
        {
            if (playerIds == null || playerIds.Count == 0) return;
            lock (_gate)
            {
                foreach (var room in _rooms.Values.ToList())
                {
                    if (room.Disposed || room.Content == null || !playerIds.Contains(room.HostId)) continue;
                    try { RefreshPluginsLocked(room); }
                    catch (Exception e)
                    {
                        Console.Error.WriteLine("[studio] applying the plugins of " + room.Code
                            + " again failed: " + e.Message);
                    }
                }
            }
        }

        /// <summary>`lobby.js room.activeHumans().length`：真人座位（走了的人不算）。</summary>
        static int ActiveHumanCount(Room room)
            => room.Seats.Count(s => s != null && !s.IsBot && !s.Left);

        /// <summary>`studio/index.js roomsUsing(id)`：开着、且插件集里点名这个插件的房间（`{code, match}`）。</summary>
        public List<Dictionary<string, object>> RoomsUsingPlugin(string id)
        {
            lock (_gate)
            {
                var outp = new List<Dictionary<string, object>>();
                foreach (var room in _rooms.Values)
                {
                    if (room.Disposed || room.Content == null) continue;
                    if (!(Wire.Get(room.Content, "plugins") is List<object> plugins)) continue;
                    if (plugins.OfType<Dictionary<string, object>>().Any(p => Equals(Wire.Get(p, "id"), id)))
                        outp.Add(KitShared.M("code", room.Code ?? "", "match", room.Match != null));
                }
                return outp;
            }
        }

        /// <summary>`server/plugins/contentSets.js`：有玩法插件的内容集（`room.setPlugins` 的另一半）。</summary>
        readonly ContentSets _contents;
        /// <summary>`server/plugins/policy.js`：服主对房间可用插件的策略（rooms / allow / classes / maxSets）。</summary>
        readonly PluginPolicy _policy;
        /// <summary>`server/versions.js`：官方版本（房间的 `version` / welcome.versions / 版本数据）。</summary>
        readonly VersionSets _versions;
        readonly HashSet<string> _policyWarned = new(StringComparer.Ordinal);
        public int RoomCount
        {
            get { lock (_gate) return _rooms.Count; }
        }

        /// <summary>`/healthz.sockets`：当前打开的 WebSocket 数（`net.js network.connectionCount`）。</summary>
        public int SocketCount => System.Threading.Volatile.Read(ref _socketCount);
        int _socketCount;

        /// <summary>`/healthz.sessions`：已 hello 的会话数（`net.js registry.size`）。</summary>
        public int SessionCount
        {
            // `net.js registry.size`：包含断线但还在重连窗口里的会话（不只是当前挂着的连接）。
            get { lock (_gate) return _sessions.Count; }
        }

        /// <summary>`lobby.js stats()`：`/healthz` 的那几格计数器（房间 / 对局 / 真人 / AI / 观战 / 野排队列 / 模组集合）。</summary>
        public Dictionary<string, object> Stats()
        {
            lock (_gate)
            {
                int matches = 0, humans = 0, bots = 0, spectators = 0;
                foreach (var room in _rooms.Values)
                {
                    if (room.Match != null) matches++;
                    foreach (var seat in room.Seats)
                    {
                        if (seat == null || seat.Left) continue;
                        if (seat.IsBot) bots++; else humans++;
                    }
                    spectators += room.Spectators.Count;
                }
                var stats = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rooms"] = (double)_rooms.Count,
                    ["matches"] = (double)matches,
                    ["humans"] = (double)humans,
                    ["bots"] = (double)bots,
                    ["spectators"] = (double)spectators,
                };
                return stats;
            }
        }

        // ---------------------------------------------------------------------------------------------
        // shutdown
        // ---------------------------------------------------------------------------------------------

        /// <summary>
        /// `lobby.js shutdown(reason)`：停掉全部房间（成员 / 观战者收 `room.closed {reason}`，断线的记在会话上）、
        /// 野排队列与大厅的定时器。与 JS 同一条顺序，房间对局在锁外销毁。
        /// </summary>
        public void Shutdown(string reason = "shutdown")
        {
            var after = new List<Action>();
            lock (_gate)
            {
                foreach (var room in _rooms.Values.ToList())
                {
                    var action = DisposeRoomLocked(room, reason, null);
                    if (action != null) after.Add(action);
                }
                foreach (var timer in _grace.Values) timer.Dispose();
                _grace.Clear();
                _sessionSweep.Dispose();
            }
            foreach (var action in after)
            {
                try { action(); } catch { /* 一件关不掉不拖住停机 */ }
            }
        }

        /// <summary>`net.js network.close()`：每条 socket 发 1001 关闭帧，1 秒后 terminate（不等对端握手）。</summary>
        public void CloseAllSockets(int code = 1001, string reason = "server shutdown")
        {
            List<Peer> peers;
            lock (_gate) peers = _allPeers.ToList();
            foreach (var peer in peers)
            {
                _ = peer.CloseAsync(code, reason);
                var target = peer;
                _ = System.Threading.Tasks.Task.Delay(1000).ContinueWith(_ => target.Abort());
            }
        }

        // ---------------------------------------------------------------------------------------------
        // connection lifecycle
        // ---------------------------------------------------------------------------------------------

        /// <summary>
        /// `net.js clientAddress`：解析对端的地址与每网络限流键（IPv4 或 IPv6 /64）。`auto` 时只信任
        /// 回环 / 私网反代转发来的地址（CF-Connecting-IP / X-Real-IP / 最右一条 X-Forwarded-For）；
        /// 本地端没有转发头 ⇒ key 为 null（从不按网络限流）。
        /// </summary>
        public static (string ip, string key) ResolveClient(string peerIp, string cfConnectingIp, string xRealIp, string xForwardedFor)
        {
            string peer = NormalizeIpText(peerIp);
            bool local = peer.Length == 0 || IsLocalIp(peer);
            bool trust = TrustProxy == true || (TrustProxy != false && local);
            if (trust)
            {
                string fwd = ForwardedIp(cfConnectingIp, xRealIp, xForwardedFor);
                if (fwd.Length > 0)
                    return (fwd, IsLocalIp(fwd) ? null : LimitKeyOf(fwd));
            }
            if (local) return (peer.Length > 0 ? peer : "?", null);
            return (peer, LimitKeyOf(peer));
        }

        /// <summary>`net.js normalizeIp`：小写、去端口 / 方括号 / `%zone`，IPv4-mapped IPv6 折回 IPv4；非法 ⇒ ""。</summary>
        public static string NormalizeIpText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim().ToLowerInvariant();
            var withPort = System.Text.RegularExpressions.Regex.Match(s, @"^\[([^\]]+)\](?::\d+)?$");
            if (!withPort.Success) withPort = System.Text.RegularExpressions.Regex.Match(s, @"^(\d{1,3}(?:\.\d{1,3}){3}):\d+$");
            if (withPort.Success) s = withPort.Groups[1].Value;
            int pct = s.IndexOf('%');
            if (pct >= 0) s = s.Substring(0, pct);
            if (System.Net.IPAddress.TryParse(s, out var parsed) && parsed.IsIPv4MappedToIPv6)
                s = parsed.MapToIPv4().ToString();
            return System.Net.IPAddress.TryParse(s, out _) ? s : "";
        }

        /// <summary>`net.js forwardedAddress`：CF-Connecting-IP → X-Real-IP → 最右一条 X-Forwarded-For。</summary>
        static string ForwardedIp(string cfConnectingIp, string xRealIp, string xForwardedFor)
        {
            string ip = NormalizeIpText(cfConnectingIp);
            if (ip.Length > 0) return ip;
            ip = NormalizeIpText(xRealIp);
            if (ip.Length > 0) return ip;
            if (!string.IsNullOrEmpty(xForwardedFor))
            {
                string[] parts = xForwardedFor.Split(',');
                ip = NormalizeIpText(parts[parts.Length - 1]);
                if (ip.Length > 0) return ip;
            }
            return "";
        }

        /// <summary>`net.js limitKeyOf`：IPv4 原样；IPv6 取 /64 前缀。</summary>
        internal static string LimitKeyOf(string ip)
        {
            if (!System.Net.IPAddress.TryParse(ip, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
                return ip;
            byte[] b = address.GetAddressBytes();
            var groups = new string[4];
            for (int i = 0; i < 4; i++) groups[i] = ((b[i * 2] << 8) | b[i * 2 + 1]).ToString("x");
            return string.Join(":", groups) + "::/64";
        }

        /// <summary>
        /// `net.js Network.admission`：null = 放行（**并已计入**连接数）；`"per-address"` = 该网络键满了；
        /// `"full"` = 进程连接数满了。拒绝时 HTTP 面回 429 / 503（`server/http/websocket.js`）。
        /// </summary>
        public string TryAdmit(string key)
        {
            lock (_gate)
            {
                if (_socketCount >= MaxConnections) return "full";
                int used = key != null && _connsByKey.TryGetValue(key, out var n) ? n : 0;
                if (key != null && MaxConnectionsPerAddr > 0 && used >= MaxConnectionsPerAddr) return "per-address";
                _socketCount++;
                if (key != null) _connsByKey[key] = used + 1;
                return null;
            }
        }

        /// <summary>admission 已通过但 WebSocket 握手失败：把名额还回去。</summary>
        public void ReleaseAdmission(string key)
        {
            lock (_gate) ReleaseConnLocked(key);
        }

        void ReleaseConnLocked(string key)
        {
            if (key == null) return;
            if (_connsByKey.TryGetValue(key, out var n))
            {
                if (n > 1) _connsByKey[key] = n - 1;
                else _connsByKey.Remove(key);
            }
        }

        public async Task AcceptAsync(WebSocket ws, string ip = null, string key = null)
        {
            // 连接数在 `TryAdmit` 里已经记上（与 JS 的升级时判据同一条）。
            var peer = new Peer(ws) { Address = ip ?? string.Empty, LimitKey = key, Traffic = _traffic };
            lock (_gate) _allPeers.Add(peer);
            _traffic?.WsOpen();
            // net.js helloTimeoutMs（默认 30 s）：从不 hello 的连接按 4002 关闭。
            var helloTimer = new Timer(_ =>
            {
                if (!peer.HelloDone) _ = peer.CloseAsync(4002, "hello timeout");
            }, null, HelloTimeoutMs, Timeout.Infinite);
            try
            {
                await peer.ReceiveLoopAsync((p, text) =>
                {
                    Handle(p, text);
                    return Task.CompletedTask;
                });
            }
            finally
            {
                helloTimer.Dispose();
                Detach(peer);
                _traffic?.WsClose();
                System.Threading.Interlocked.Decrement(ref _socketCount);
                var (code, reason) = peer.CloseInfo;
                await peer.CloseAsync(code == 0 ? 1000 : code, string.IsNullOrEmpty(reason) ? "bye" : reason);
            }
        }

        void Detach(Peer peer)
        {
            Action after = null;
            lock (_gate)
            {
                // `net.js onClose`：这条 socket 的每网络名额还回去。
                ReleaseConnLocked(peer.LimitKey);
                _allPeers.Remove(peer);
                // `net.js onClose` 的 `conn.session = null`：连接没了，重复 hello 的那条快路也就没了。
                peer.Session = null;
                if (peer.Token != null && _peersByToken.TryGetValue(peer.Token, out var byToken) &&
                    ReferenceEquals(byToken, peer))
                    _peersByToken.Remove(peer.Token);
                if (peer.PlayerId != null && _peersById.TryGetValue(peer.PlayerId, out var byId) &&
                    ReferenceEquals(byId, peer))
                    _peersById.Remove(peer.PlayerId);

                // `net.js onClose`：这条连接已经不是会话的那条 socket（顶号换到了新连接）⇒ 什么都不算断线。
                bool replaced = peer.PlayerId != null && _peersById.TryGetValue(peer.PlayerId, out var holder)
                    && !ReferenceEquals(holder, peer);
                if (!replaced)
                {
                    var info = SessionOf(peer.PlayerId);
                    if (info != null)
                    {
                        info.Connected = false;
                        info.DisconnectedAt = NowMs();
                        _peerRelay.Disconnect(info);
                        // `lobby.js onDisconnect`：单人局（对局仍在跑）按官方 singleReconnectTime 保留 24 小时。
                        var room0 = peer.Room;
                        info.ResumeWindowMs = room0 != null && room0.Match != null && room0.Mode == "solo"
                            ? SoloResumeWindowMs : (int?)null;
                    }

                    var room = peer.Room;
                    if (room != null)
                    {
                        var seat = SeatOf(room, peer.PlayerId);
                        var spectator = SpectatorOf(room, peer.PlayerId);
                        if (seat != null)
                        {
                            seat.Connected = false;
                            seat.Ready = false;
                            // 投票人的 socket 断了：版本投票作废（随后这一帧 room.state 一并广播）
                            if (room.VersionVote != null && room.VersionVote.Voters.Contains(peer.PlayerId))
                                VoidVersionVote(room, "members");
                            // 排队中的 contentReady 认的是「页面 + 那一代」：断线一次就不算数了。
                            if (room.NeedsContent) seat.Content = null;
                            seat.ContentGen++;
                        }
                        if (spectator != null)
                        {
                            spectator.Connected = false;
                            spectator.Content = null;
                            spectator.ContentGen++;
                        }
                        // `lobby.js onDisconnect`：宽限期只在大厅里走；对局中的座位保留到重连窗口结束
                        // （单人局是 24 小时），那时才由会话清扫变成永久离开（match.onLeave 'abandoned'）。
                        if (room.Match == null) StartGrace(room, peer.PlayerId);
                        BroadcastRoom(room, RoomState(room));
                        if (room.Match != null && seat != null)
                        {
                            string playerId = peer.PlayerId;
                            after = () =>
                            {
                                lock (room.Gate)
                                {
                                    try { room.Match?.Platform.OnDisconnect(playerId); }
                                    catch (Exception e) { Console.Error.WriteLine("[match] onDisconnect: " + e.Message); }
                                }
                            };
                        }
                    }
                }
            }
            after?.Invoke();
        }

        // ---------------------------------------------------------------------------------------------
        // inbound dispatch
        // ---------------------------------------------------------------------------------------------

        void Handle(Peer peer, string text)
        {
            Dictionary<string, object> msg;
            try { msg = Wire.Parse(text); }
            catch (Exception e) { Console.Error.WriteLine("[ws] bad JSON frame: " + e.Message); return; }
            if (msg == null) return;

            string t = Wire.Str(Wire.Get(msg, "t"));
            if (string.IsNullOrEmpty(t)) return;

            // net.js 的入站管线：先令牌桶（40 msg/s），再重请求桶（2/s）。
            if (!peer.TakeToken())
            {
                if (peer.NoteRateDrop()) peer.RequestClose(1008, "rate limit");
                else ReplyError(peer, msg, "RATE");
                return;
            }
            if (HeavyTypes.Contains(t) && !peer.TakeHeavy())
            {
                ReplyError(peer, msg, "RATE", t + " too often");
                return;
            }
            // net.js：表外消息与字段不合格都只回 BAD_MSG（`unknown type …` / `bad field …`），不进任何处理器。
            string reason = ProtocolC2S.ValidateC2S(msg);
            if (reason != null)
            {
                ReplyError(peer, msg, "BAD_MSG", reason);
                return;
            }

            switch (t)
            {
                case "hello":
                    peer.Delta.Negotiate(Wire.Get(msg, "delta"));
                    Hello(peer, msg);
                    return;
                case "ping":
                    peer.Send(new Dictionary<string, object>
                    {
                        ["t"] = "pong",
                        ["c"] = Wire.Get(msg, "c"),
                        ["s"] = (double)NowMs(),
                    });
                    return;
            }

            // net.js：会话之前的任何业务消息一律 `hello required`（不建会话、不进房间管线）。
            if (peer.Session == null)
            {
                ReplyError(peer, msg, "BAD_MSG", "hello required");
                return;
            }

            if (t.StartsWith("g.", StringComparison.Ordinal) || t.StartsWith("b.", StringComparison.Ordinal))
            {
                HandleGame(peer, msg);
                return;
            }

            Action after;
            lock (_gate) after = HandleRoomMessage(peer, t, msg);
            after?.Invoke();
        }

        void Hello(Peer peer, Dictionary<string, object> msg)
        {
            peer.HelloDone = true;
            // `net.js onHelloMsg` 的三道形状闸：协议版本 / 昵称 / 会话取代（noReplace · claimAt）。
            // 任何一道不合格都**不建会话、不发 welcome**，只回 `error` —— 客户端据此重连或停在错误页。
            object version = Wire.Get(msg, "version");
            if (version != null && !(version is double vd && vd == ProtocolVersion))
            {
                ReplyError(peer, msg, "BAD_MSG", "version mismatch: server " + ProtocolVersion);
                return;
            }
            string name = SanitizeName(Wire.Get(msg, "name"));
            if (name == null)
            {
                ReplyError(peer, msg, "BAD_MSG", "bad field name");
                return;
            }
            Action after = null;
            lock (_gate)
            {
                double nowMs = NowMs();
                string token = Wire.Str(Wire.Get(msg, "token"));
                double? claimAt = Wire.Get(msg, "claimAt") is double claim ? claim : (double?)null;
                bool noReplace = Wire.Get(msg, "noReplace") is bool nr && nr;

                bool resumed = false;
                // `net.js` 的 `repeat`：同一条连接重复 hello —— 会话原样留着（`resumed` 保持 false）。
                SessionInfo info = peer.Session;
                bool accountAuth = false;
                AccountEntry account = null;
                if (info == null)
                {
                    // 按 token 续（断线超过重连窗口的会话等同于不存在：token 不再续上，换一个新的身份）。
                    if (!string.IsNullOrEmpty(token) && _sessions.TryGetValue(token, out var known)
                        && !SessionExpired(known, nowMs))
                    {
                        info = known;
                    }
                    // 账号令牌：内存里没有（服务重启后）或另一台设备新签发的令牌 —— 向账号库核对，落到同一个 playerId。
                    if (info == null && !string.IsNullOrEmpty(token) && _accounts != null)
                    {
                        account = _accounts.ResolveToken(token);
                        if (account != null)
                        {
                            accountAuth = true;
                            if (_sessionById.TryGetValue(account.PlayerId, out var existing))
                            {
                                if (existing.Token != token)
                                {
                                    _sessions.Remove(existing.Token);
                                    existing.Token = token;
                                }
                                info = existing;
                            }
                            else
                            {
                                info = new SessionInfo
                                {
                                    PlayerId = account.PlayerId,
                                    Token = token,
                                    Name = account.Name,
                                    AccountId = account.Id,
                                };
                            }
                            _sessions[token] = info;
                        }
                    }
                    // 内存里已经认出来的账号会话同样走账号接管语义（刷新 / 换设备都不能被 SESSION_IN_USE 挡住）。
                    if (info != null && info.AccountId != null)
                    {
                        accountAuth = true;
                        account ??= _accounts?.FindById(info.AccountId);
                    }
                    if (info != null)
                    {
                        if (!accountAuth)
                        {
                            // 同一个会话还挂在**另一条连接**上：`noReplace`（本机身份恢复候选）或更晚的 `claimAt` 都
                            // 不许顶号，回 SESSION_IN_USE。账号登录总是直接接管旧连接。
                            _peersById.TryGetValue(info.PlayerId, out var holder);
                            bool sameConnection = ReferenceEquals(holder, peer);
                            if (!sameConnection && holder != null && info.Connected
                                && (noReplace || (claimAt != null && info.ClaimAt != null && claimAt > info.ClaimAt)))
                            {
                                ReplyError(peer, msg, "SESSION_IN_USE");
                                return;
                            }
                            if (!sameConnection) info.ClaimAt = claimAt;
                        }
                        info.Connected = true;
                        info.DisconnectedAt = null;
                        resumed = true;
                        token = info.Token;
                    }
                    else
                    {
                        // `SessionRegistry.create`：会话表满了先逐出最老的「离线且不在房间」的会话，否则 server full。
                        if (!EnsureSessionSlotLocked())
                        {
                            ReplyError(peer, msg, "INTERNAL", "server full");
                            return;
                        }
                        token = NewToken();
                        info = new SessionInfo
                        {
                            PlayerId = "p_" + NewToken().Substring(0, 10),
                            Token = token,
                            Name = name,
                            ClaimAt = claimAt,
                        };
                        _sessions[token] = info;
                    }
                }
                else
                {
                    token = info.Token;
                }
                // 账号会话的代号永远取账号资料（客户端 hello.name 不覆盖），改代号后重连即生效。
                if (info.AccountId != null)
                {
                    account ??= _accounts?.FindById(info.AccountId);
                    info.Name = account != null ? account.Name : name;
                }
                else
                {
                    info.Name = name;
                }
                _sessionById[info.PlayerId] = info;
                // 账号换设备 / 重新登录：顶掉同一 playerId 的旧连接。
                if (accountAuth && _peersById.TryGetValue(info.PlayerId, out var oldAcct) && !ReferenceEquals(oldAcct, peer))
                {
                    oldAcct.Session = null;
                    if (!string.IsNullOrEmpty(oldAcct.Token)
                        && _peersByToken.TryGetValue(oldAcct.Token, out var oldTokPeer) && ReferenceEquals(oldTokPeer, oldAcct))
                        _peersByToken.Remove(oldAcct.Token);
                    _ = oldAcct.CloseAsync(4001, "session replaced");
                }
                // `net.js onHelloMsg`：每次 hello 都按这条连接重算地址与限流键（续到另一条连接时跟着变）。
                info.Address = peer.Address;
                info.LimitKey = peer.LimitKey;

                if (_peersByToken.TryGetValue(token, out var old) && !ReferenceEquals(old, peer))
                {
                    _peersByToken.Remove(token);
                    // `net.js detachReplaced`：旧连接上的 `conn.session` 先断开，免得它在关闭前还能用重复 hello 抢回会话。
                    old.Session = null;
                    _ = old.CloseAsync(4001, "session replaced");
                }
                if (!string.IsNullOrEmpty(peer.Token)) _peersByToken.Remove(peer.Token);
                if (!string.IsNullOrEmpty(peer.PlayerId)) _peersById.Remove(peer.PlayerId);

                peer.PlayerId = info.PlayerId;
                peer.Token = token;
                peer.Name = info.Name;
                peer.Session = info;
                _peersByToken[token] = peer;
                _peersById[peer.PlayerId] = peer;
                CancelGrace(peer.PlayerId);

                Room room = null;
                bool asSpectator = false;
                // `lobby.js onHello`：只有**看得见的变化**（重连、改名、新宿主）才广播；纯 resync 只回给请求者。
                bool changed = false;
                string seatName = null;
                foreach (var r in _rooms.Values)
                {
                    var seat = SeatOf(r, peer.PlayerId);
                    if (seat != null && !seat.Left)
                    {
                        room = r;
                        if (!seat.Connected) changed = true;
                        seat.Connected = true;
                        seatName = seat.Name;
                        break;
                    }
                    var spectator = SpectatorOf(r, peer.PlayerId);
                    if (spectator != null)
                    {
                        room = r;
                        asSpectator = true;
                        if (!spectator.Connected) changed = true;
                        spectator.Connected = true;
                        seatName = spectator.Name;
                        break;
                    }
                }
                if (room != null)
                {
                    // 大厅里改名跟着座位走（对局中座位名在对局手里，不改）。名字取会话的（账号开启时是账号名）。
                    if (room.Match == null && seatName != null && seatName != info.Name)
                    {
                        if (asSpectator) SpectatorOf(room, peer.PlayerId).Name = info.Name;
                        else SeatOf(room, peer.PlayerId).Name = info.Name;
                        changed = true;
                    }
                    // 没有宿主（例如原宿主已永久离开）⇒ 按 JS 的 migrateHost 选一个。
                    if (string.IsNullOrEmpty(room.HostId))
                    {
                        var pick = room.Seats.FirstOrDefault(s => s != null && !s.IsBot && !s.Left && s.Connected)
                                   ?? room.Seats.FirstOrDefault(s => s != null && !s.IsBot && !s.Left);
                        room.HostId = pick?.PlayerId;
                        changed = true;
                    }
                }
                peer.Room = room;

                peer.Send(WelcomeFrame(peer, info, token, resumed, msg));

                // `lobby.js onHello`：不在房间里时，把断线期间攒下的通知（grace 超时 / 被踢 / 房间关闭）
                // 和结果回放补发；回到房间里则这两样都作废（房间态与重放本来就会重发）。
                if (room == null)
                {
                    if (info.Notice != null)
                    {
                        peer.Send(new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = info.Notice });
                        info.Notice = null;
                    }
                    if (info.PendingResult != null)
                    {
                        foreach (var frame in info.PendingResult) if (frame != null) peer.Send(frame);
                        info.PendingResult = null;
                    }
                }
                else
                {
                    info.Notice = null;
                    info.PendingResult = null;
                }

                if (room != null)
                {
                    // 看得见的变化才广播；纯 resync 只回给请求者（`room.state` 带本房助战目录的那一份）。
                    if (changed) BroadcastRoom(room, RoomState(room));
                    else
                    {
                        peer.Send(StateFor(room));
                        _peerRelay.Sync(room, MemberSessions(room), peer.Session);
                    }
                    if (room.Match == null) SendReplay(room, peer);
                    if (room.Match != null)
                    {
                        string playerId = peer.PlayerId;
                        after = () =>
                        {
                            lock (room.Gate)
                            {
                                try
                                {
                                    if (asSpectator) room.Match?.Watch.AddSpectator(playerId);
                                    else room.Match?.Platform.OnReconnect(playerId);
                                }
                                catch (Exception e) { Console.Error.WriteLine("[match] onReconnect: " + e.Message); }
                            }
                        };
                    }
                }
            }
            after?.Invoke();
        }

        /// <summary>
        /// `lobby.js welcomeInfo` 的一整帧：hello 与「观战者接管 AI 座位」的会话改绑共用。
        /// `req` 只用来回显 `rid`（改绑不是请求，传 null）。
        /// </summary>
        Dictionary<string, object> WelcomeFrame(Peer peer, SessionInfo info, string token, bool resumed,
            Dictionary<string, object> req)
        {
            var welcome = new Dictionary<string, object>
            {
                ["t"] = "welcome",
                ["playerId"] = peer.PlayerId,
                ["token"] = token,
                ["name"] = info.Name,
                ["serverNow"] = (double)NowMs(),
                ["version"] = ProtocolVersion,
                ["resumed"] = resumed,
                ["diyKitted"] = Kitted.Values,
            };
            // 内容集身份（`welcome.content.vanilla`）：这台服务器的 vanilla `cs`，与 JS 同一条公式；
            // 非官方插件数量 > 0 时再带 `plugins`（`lobby.js welcomeInfo` 的同一格）。
            if (_content != null)
            {
                var welcomeContent = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["vanilla"] = _content.Cs,
                };
                int unofficial = _plugins?.UnofficialCount() ?? 0;
                if (unofficial > 0) welcomeContent["plugins"] = (double)unofficial;
                // 目录提示：有 loaded 插件发布公告时带这一格（`lobby.js welcomeInfo` 的 `hasNotices`）。
                if (_plugins?.HasNotices() == true) welcomeContent["notices"] = true;
                welcome["content"] = welcomeContent;
            }
            // 官方版本（`lobby.js welcomeInfo`）：只有默认 act2 之外还启用了版本时才带这一格。
            var versionRows = _versions?.Welcome();
            if (versionRows != null) welcome["versions"] = versionRows;
            // 测试房间开着才发这一格（`lobby.js welcomeInfo`；客户端据此显示「测试房间」标记）。
            if (_testEnabled) welcome["testMode"] = true;
            // `net.js` 在 `validRid` 时把请求的 rid 回显到 welcome 上（0 … 2^31 的整数）。
            if (req != null && Wire.Get(req, "rid") is double rid && rid >= 0 && rid <= MaxRid && Math.Floor(rid) == rid)
                welcome["rid"] = rid;
            return welcome;
        }

        /// <summary>
        /// `state.resync`（客户端漏了增量帧）：对局中重发整帧 / 重连事件，大厅里补发房间态与回放。
        /// </summary>
        void ResyncPeer(Peer peer)
        {
            peer.Delta.Reset();
            var room = peer.Room;
            if (room == null) return;
            if (room.Match != null)
            {
                string playerId = peer.PlayerId;
                lock (room.Gate)
                {
                    try
                    {
                        if (SpectatorOf(room, playerId) != null) room.Match.Watch.AddSpectator(playerId);
                        else room.Match.Platform.OnReconnect(playerId);
                    }
                    catch (Exception e) { Console.Error.WriteLine("[match] resync onReconnect: " + e.Message); }
                }
                return;
            }
            peer.Send(StateFor(room));
            _peerRelay.Sync(room, MemberSessions(room), peer.Session);
            SendReplay(room, peer);
        }

        Action HandleRoomMessage(Peer peer, string t, Dictionary<string, object> msg)
        {
            if (t == "state.resync")
            {
                ResyncPeer(peer);
                return null;
            }

            switch (t)
            {
                case "plugins.preview":
                    PreviewPlugins(peer, msg);
                    return null;

                case "room.create":
                    return CreateRoom(peer, msg);

                case "room.join":
                    return JoinRoom(peer, msg);

                case "room.addBot":
                    return AddBot(peer, msg);

                case "room.removeBot":
                    RemoveBot(peer, msg);
                    return null;

                case "room.ready":
                    return SetReady(peer, msg);

                case "room.kick":
                    return KickMember(peer, msg);

                case "room.removeSpectator":
                    return RemoveSpectatorMember(peer, msg);

                case "room.setDifficulty":
                    return SetDifficulty(peer, msg);

                case "room.setAiPicksLast":
                    return SetAiPicksLast(peer, msg);

                case "room.setSoloUnlimited":
                    return SetSoloUnlimited(peer, msg);

                case "room.setAiTakeover":
                    return SetAiTakeover(peer, msg);

                case "room.aiRequest":
                case "room.aiVote":
                    return AiTakeover(peer, msg);

                case "room.proposeVersion":
                    ProposeVersion(peer, msg);
                    return null;

                case "room.versionVote":
                    CastVersionVote(peer, msg);
                    return null;

                case "room.cancelVersionVote":
                    CancelVersionVote(peer, msg);
                    return null;

                case "room.start":
                    return StartRoom(peer, msg);

                case "room.leave":
                    return LeaveRoom(peer, msg);

                case "room.loadout":
                    return ApplyLoadout(peer, msg);

                case "room.skins":
                    return ApplySkins(peer, msg);

                case "room.ownership":
                    ApplyOwnership(peer, msg);
                    return null;

                case "room.diy":
                    ApplyDiy(peer, msg);
                    return null;

                case "room.card":
                    ApplyCard(peer, msg);
                    return null;

                case "room.spectate":
                    return SpectateRoom(peer, msg);

                case "room.rerollSetup":
                    RerollSetup(peer, msg, false);
                    return null;

                case "room.cancelReroll":
                    RerollSetup(peer, msg, true);
                    return null;

                case "room.setPlugins":
                    SetPlugins(peer, msg);
                    return null;

                case "room.setMode":
                    SetMode(peer, msg);
                    return null;

                case "room.contentReady":
                    ContentReady(peer, msg);
                    return null;

                case "room.consent":
                    ContentConsent(peer, msg);
                    return null;

                case "p2p.enable":
                    return P2pEnable(peer, msg);

                case "p2p.signal":
                case "p2p.ready":
                    return P2pSignalOrReady(peer, msg);
            }

            // Forge 额外消息（records.mine / resource.*）：这台服务器不跑这些功能，回 `ok` 让客户端
            // 不会停在请求超时上。0.4 表内消息在入口闸就已经被校验并路由，落不到这里。
            ReplyOk(peer, msg);
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        // rooms
        // ---------------------------------------------------------------------------------------------

        /// <summary>
        /// `lobby.js fallbackDifficulty`：这个版本没有点名的难度时，取**低于它的最高一个**，否则取它能给的最低一个。
        /// </summary>
        string FallbackDifficulty(string version, string mode, string asked)
        {
            if (_versions == null) return asked;
            var offered = _versions.Offered(version, mode);
            if (offered.Count == 0) return asked;
            if (offered.Contains(asked)) return asked;
            var order = Stronghold.Sim.ProtocolC2S.DIFFICULTIES;
            int index = order.IndexOf(asked);
            for (int i = index - 1; i >= 0; i--)
                if (offered.Contains(order[i])) return order[i];
            return offered[0];
        }

        Action CreateRoom(Peer peer, Dictionary<string, object> msg)
        {
            string mode = Wire.Str(Wire.Get(msg, "mode")) ?? "solo";
            if (mode != "solo" && mode != "coop")
            {
                ReplyError(peer, msg, "BAD_MSG", "unknown mode");
                return null;
            }
            var current = peer.Room;
            if (current != null && current.Match != null)
            {
                ReplyError(peer, msg, "ROOM_STARTED", "leave your running match first");
                return null;
            }
            // 测试房间（`lobby.js create`）：这台进程没开测试模式就点名拒绝，不是静默建一间普通房。
            bool test = Wire.Get(msg, "test") is bool testFlag && testFlag;
            if (test && !_testEnabled) { ReplyError(peer, msg, "TEST_DISABLED"); return null; }
            // 「全量模拟」：测试房之上的开发者模式，只在本机/局域网测试模式开启时接受，且只有单人房。
            bool dev = Wire.Get(msg, "dev") is bool devFlag && devFlag;
            if (dev && !_testEnabled) { ReplyError(peer, msg, "TEST_DISABLED"); return null; }
            if (dev && (mode != "solo" || !test))
            {
                ReplyError(peer, msg, "BAD_MSG", "full simulation requires a solo test room");
                return null;
            }
            // 官方版本（`lobby.js create`）：缺席 = 服务器的默认版本；不启用 / 没有这种房间 / 数据不可用分别拒绝。
            string version = Wire.Str(Wire.Get(msg, "version")) ?? _versions?.DefaultId ?? OfficialVersions.DefaultVersion;
            if (_versions != null)
            {
                if (!_versions.IsEnabled(version))
                {
                    ReplyError(peer, msg, "VERSION_UNKNOWN", "unknown version " + version);
                    return null;
                }
                if (_versions.Offered(version, mode).Count == 0)
                {
                    ReplyError(peer, msg, "VERSION_UNSUPPORTED", version + " has no " + mode + " rooms");
                    return null;
                }
                if (!_versions.Available(version))
                {
                    ReplyError(peer, msg, "VERSION_UNSUPPORTED", "the data of this version is not available");
                    return null;
                }
            }
            // 协议只接受闭枚举难度；这一版没有的难度往下降（终极 → 绝境）。
            string askedDifficulty = Wire.Str(Wire.Get(msg, "difficulty")) ?? "NORMAL";
            if (!Difficulties.Contains(askedDifficulty)) askedDifficulty = "NORMAL";
            string difficulty = FallbackDifficulty(version, mode, askedDifficulty);
            string roomModeId = null;
            if (_versions != null && _versions.Laddered(version, mode))
            {
                string askedMode = Wire.Str(Wire.Get(msg, "modeId"));
                var versionModes = _versions.ModesOf(version, mode);
                var chosen = versionModes.FirstOrDefault(m => m.Id == askedMode)
                    ?? versionModes.FirstOrDefault(m => m.Difficulty == difficulty)
                    ?? versionModes.FirstOrDefault();
                if (chosen != null)
                {
                    roomModeId = chosen.Id;
                    difficulty = Difficulties.Contains(chosen.Difficulty) ? chosen.Difficulty : "FUNNY";
                }
            }
            // 0.4.1：建房时客户端可显式给 `plugins`（与 `room.setPlugins` 同一条解析；缺席 = 服主默认集合）。
            Dictionary<string, object> initialResolved = null;
            object explicitPlugins = Wire.Get(msg, "plugins");
            if (explicitPlugins != null)
            {
                ParsePluginSelection(explicitPlugins as List<object>, out var wantedIds, out var wantedSettings);
                initialResolved = ResolveRoomContent(wantedIds, wantedSettings,
                    current != null ? current.Content : null, version);
                if (initialResolved.TryGetValue("error", out var pluginError))
                {
                    ReplyError(peer, msg, Wire.Str(pluginError), Wire.Str(Wire.Get(initialResolved, "detail")));
                    return null;
                }
            }
            // `lobby.js create` 的两道房量闸（`maxRooms` 总数 / `maxRoomsPerAddr` 每网络键）。
            if (_rooms.Count >= MaxRooms)
            {
                ReplyError(peer, msg, "INTERNAL", "too many rooms");
                return null;
            }
            string limitKey = SessionOf(peer.PlayerId)?.LimitKey;
            if (limitKey != null && MaxRoomsPerAddr > 0)
            {
                // 正在离开的这间房在「只有我一个真人」时会随这次建房一起消失，不占新名额。
                int leaving = current != null && current.OwnerKey == limitKey
                    && current.Seats.Count(s => s != null && !s.IsBot && !s.Left) == 1
                    && SpectatorOf(current, peer.PlayerId) == null ? 1 : 0;
                if (CountRooms(r => r.OwnerKey == limitKey) - leaving >= MaxRoomsPerAddr)
                {
                    LimitWarn("room limit (" + MaxRoomsPerAddr + ") reached for " + peer.Address);
                    ReplyError(peer, msg, "RATE", "too many rooms from your network");
                    return null;
                }
            }

            Action after = current != null ? RemoveMemberLocked(current, peer.PlayerId) : null;

            // 0.4 已无逐房座位上限：solo 1 座、其余固定 MAX_SEATS（Room 的 Seats 数组）。
            var room = CreateRoomCore(peer, mode, difficulty, test, version, roomModeId, initialResolved, dev);
            // 「不限时」只作用于「solo 且该版本 solo 计时」；其余组合忽略这个键（0.4 create）。
            if (mode == "solo" && Wire.Get(msg, "soloUnlimited") is bool soloUnlimited && soloUnlimited
                && VersionSoloTimed(room.Version))
                room.SoloUnlimited = true;

            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
            Console.WriteLine($"[room] {room.Code} created by {peer.Name} ({mode}/{difficulty})");
            return after;
        }

        Room CreateRoomCore(Peer peer, string mode, string difficulty,
            bool test = false, string version = null, string modeId = null,
            Dictionary<string, object> initialResolved = null, bool dev = false)
        {
            string code;
            do { code = NewCode(); } while (_rooms.ContainsKey(code));
            string roomVersion = version ?? _versions?.DefaultId ?? OfficialVersions.DefaultVersion;

            var room = new Room
            {
                Code = code,
                Mode = mode,
                Difficulty = difficulty,
                HostId = peer.PlayerId,
                Test = test,
                Dev = dev,
                OwnerKey = SessionOf(peer.PlayerId)?.LimitKey,
                Version = roomVersion,
                ModeId = modeId,
                Content = initialResolved != null
                    ? initialResolved["content"] as Dictionary<string, object>
                    : _versions?.Content(roomVersion),
                MaxSpectators = SpectatorSeats,
            };
            room.Seats[0] = new Seat
            {
                Index = 0,
                PlayerId = peer.PlayerId,
                Name = peer.Name,
                IsBot = false,
                Connected = true,
            };
            // 会话上先选好的调配 / 助战 / 皮肤 / 外观 …：进房时落到座位上（`lobby.js humanSeat`）。
            ApplySessionToSeat(SessionOf(peer.PlayerId), room.Seats[0]);
            _rooms[code] = room;
            peer.Room = room;
            ClearSessionNotice(peer.PlayerId);
            if (initialResolved != null)
            {
                // 客户端显式点名的集合：原生注册一起落到这一房。
                room.NativeKits = initialResolved.TryGetValue("kits", out var nk) ? nk as Dictionary<string, object> : null;
                room.NativeInstallers = initialResolved.TryGetValue("installers", out var ni) ? ni as List<object> : null;
                room.NativeMetas = initialResolved.TryGetValue("metas", out var nm) ? nm as List<NativeMeta> : null;
                HoldContent(room.Content);
            }
            else
            {
                // 服主的默认插件（`plugins/config.json default`）：新房间一开始就带上这一集。
                ApplyDefaultPlugins(room);
            }
            return room;
        }

        /// <summary>`lobby.js create` 的 `this.plugins.defaults()` 那一段：默认集合解析失败只警告（房间仍是 vanilla）。</summary>
        void ApplyDefaultPlugins(Room room)
        {
            if (_policy == null || _plugins == null || _content == null) return;
            var pol = _policy.Get();
            if (pol.Rooms == "off" || pol.Default.Count == 0) return;
            var resolved = ResolveRoomContent(pol.Default, new Dictionary<string, object>(StringComparer.Ordinal), null, room.Version);
            if (resolved.ContainsKey("error"))
            {
                string line = "[lobby] the default plugins (" + string.Join(", ", pol.Default) + ") cannot be applied: "
                    + (Wire.Str(Wire.Get(resolved, "error")) ?? "ERROR")
                    + (Wire.Get(resolved, "detail") is string detail ? " (" + detail + ")" : "");
                if (_policyWarned.Add(line)) Console.Error.WriteLine(line);
                return;
            }
            room.Content = (Dictionary<string, object>)resolved["content"];
            room.NativeKits = resolved.TryGetValue("kits", out var nk) ? nk as Dictionary<string, object> : null;
            room.NativeInstallers = resolved.TryGetValue("installers", out var ni) ? ni as List<object> : null;
            room.NativeMetas = resolved.TryGetValue("metas", out var nm) ? nm as List<NativeMeta> : null;
            HoldContent(room.Content);
        }

        /// <summary>`lobby.js BOT_NAMES`：AI 队友的显示名（教程 NPC 优先，用完退回 `AI·<座位号>`）。</summary>
        static readonly string[] BotNames =
        {
            "AI·华法琳", "AI·阿米娅", "AI·惊蛰", "AI·杜宾", "AI·凯尔希", "AI·可露希尔",
        };

        Action AddBot(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null || room.Starting) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            if (room.Mode == "solo") { ReplyError(peer, msg, "ROOM_FULL", "solo rooms cannot have AI teammates"); return null; }
            DropReplay(room, peer.PlayerId);

            int index = FindFreeSeat(room);
            if (index < 0) { ReplyError(peer, msg, "ROOM_FULL"); return null; }

            var used = new HashSet<string>(
                room.Seats.Where(s => s != null && s.IsBot).Select(s => s.Name), StringComparer.Ordinal);
            string botName = BotNames.FirstOrDefault(n => !used.Contains(n)) ?? ("AI·" + (index + 1));
            room.Seats[index] = new Seat
            {
                Index = index,
                PlayerId = "ai_" + NewToken().Substring(0, 8),
                Name = botName,
                IsBot = true,
                Ready = true,
                Connected = true,
            };
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
            return null;
        }

        void RemoveBot(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }
            if (room.Match != null || room.Starting) { ReplyError(peer, msg, "ROOM_STARTED"); return; }

            int seatIndex = (int)Wire.Num(Wire.Get(msg, "seat"), -1);
            Seat target = seatIndex >= 0 && seatIndex < room.Seats.Length ? room.Seats[seatIndex] : null;
            // 只允许移除 AI：以前这里会把**人类**的座位也清掉（那个人还坐在会话里，房间却少了他）。
            if (target == null || !target.IsBot)
            {
                ReplyError(peer, msg, "BAD_TARGET", "seat does not hold an AI");
                return;
            }
            DropReplay(room, peer.PlayerId);
            room.Seats[seatIndex] = null;
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
        }

        /// <summary>`room.setDifficulty { difficulty }`（房主、赛前）：换难度时让**其他真人**重新准备并广播。</summary>
        Action SetDifficulty(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            string difficulty = Wire.Str(Wire.Get(msg, "difficulty"));
            if (difficulty == null || !Difficulties.Contains(difficulty))
            {
                ReplyError(peer, msg, "BAD_MSG", "unknown difficulty");
                return null;
            }
            // 非默认版本只接受它提供的难度；laddered 房间跟着换官方模式 id。
            if (room.Version != OfficialVersions.DefaultVersion && _versions != null)
            {
                if (!_versions.Offered(room.Version, room.Mode).Contains(difficulty))
                {
                    ReplyError(peer, msg, "BAD_TARGET", "this version has no " + difficulty + " rooms");
                    return null;
                }
                if (_versions.Laddered(room.Version, room.Mode))
                {
                    var modes = _versions.ModesOf(room.Version, room.Mode);
                    var chosen = modes.FirstOrDefault(m => m.Difficulty == difficulty) ?? modes.FirstOrDefault();
                    room.ModeId = chosen?.Id;
                }
            }
            DropReplay(room, peer.PlayerId);
            if (room.Difficulty != difficulty)
            {
                room.Difficulty = difficulty;
                foreach (var seat in room.Seats)
                    if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
                ReplyOk(peer, msg);
                BroadcastRoom(room, RoomState(room));
            }
            else ReplyOk(peer, msg);
            return null;
        }

        /// <summary>`shared/constants.js modeIdFor`：`mode_<single|multi>_<difficulty 小写>`。</summary>
        static string ModeIdFor(string roomMode, string difficulty)
            => "mode_" + (roomMode == "solo" ? "single" : "multi")
               + "_" + difficulty.ToLowerInvariant();

        /// <summary>
        /// `room.setMode { modeId }`（房主、赛前）：官方模式 id 等价于改难度；插件模式属于内容集，这台服务器没有
        /// 内容集 ⇒ 一律 `BAD_TARGET` `not a mode of this room`（与 JS 的 `content.modes` 为空时同一条）。
        /// </summary>
        void SetMode(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return; }
            if (room.VersionVote != null) { ReplyError(peer, msg, "VERSION_VOTE"); return; }
            string modeId = Wire.Str(Wire.Get(msg, "modeId"));
            // 非默认版本：官方模式只能来自这一版 config.modes（laddered 的 mode_single_5 之类）。
            if (room.Version != OfficialVersions.DefaultVersion && _versions != null)
            {
                var modes = _versions.ModesOf(room.Version, room.Mode);
                var chosen = modes.FirstOrDefault(m => m.Id == modeId);
                // 不是这一版的官方模式：可能是房间内容集提供的插件模式（上游 `setMode` 的 ladder 分支之后）。
                if (chosen == null) { ApplyContentMode(peer, msg, room, modeId); return; }
                string wanted = Difficulties.Contains(chosen.Difficulty) ? chosen.Difficulty : "FUNNY";
                bool leavingPluginMode = room.Content != null && Wire.Get(room.Content, "modeId") != null;
                if (wanted == room.Difficulty && room.ModeId == modeId && !leavingPluginMode) { ReplyOk(peer, msg); return; }
                DropReplay(room, peer.PlayerId);
                room.ModeId = modeId;
                room.Difficulty = wanted;
                if (leavingPluginMode)
                {
                    var rest = new Dictionary<string, object>(room.Content, StringComparer.Ordinal);
                    rest.Remove("modeId");
                    room.Content = rest;
                }
                foreach (var seat in room.Seats)
                    if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
                ReplyOk(peer, msg);
                BroadcastRoom(room, RoomState(room));
                return;
            }
            string official = null;
            foreach (var d in Difficulties)
                if (ModeIdFor(room.Mode, d) == modeId) { official = d; break; }
            if (official == null) { ApplyContentMode(peer, msg, room, modeId); return; }
            bool contentChanged = false;
            string difficulty = official;
            // 官方模式离开插件模式：`content.modeId` 去掉（集合本身不变）。
            if (room.Content != null && Wire.Get(room.Content, "modeId") != null)
            {
                var rest = new Dictionary<string, object>(room.Content, StringComparer.Ordinal);
                rest.Remove("modeId");
                room.Content = rest;
                contentChanged = true;
            }
            if (difficulty == room.Difficulty && !contentChanged) { ReplyOk(peer, msg); return; }
            DropReplay(room, peer.PlayerId);
            room.Difficulty = difficulty;
            foreach (var seat in room.Seats)
                if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
        }

        /// <summary>
        /// 房间内容集提供的模式（`content.modes`）：房类型必须匹配，难度跟随模式；选中后写 `content.modeId`
        /// （`lobby.js setMode` 的非官方那一支）。
        /// </summary>
        void ApplyContentMode(Peer peer, Dictionary<string, object> msg, Room room, string modeId)
        {
            var mode = (Wire.Get(room.Content, "modes") as List<object> ?? new List<object>())
                .FirstOrDefault(m => Equals(Wire.Get(m as Dictionary<string, object>, "id"), modeId));
            if (mode == null) { ReplyError(peer, msg, "BAD_TARGET", "not a mode of this room"); return; }
            string roomMode = Wire.Str(Wire.Get(mode as Dictionary<string, object>, "roomMode"));
            if (roomMode != room.Mode)
            {
                ReplyError(peer, msg, "BAD_TARGET", "a mode of " + roomMode + " rooms");
                return;
            }
            var modeDifficulty = Wire.Get(mode as Dictionary<string, object>, "difficulty");
            string difficulty = modeDifficulty is string md && Difficulties.Contains(md) ? md : room.Difficulty;
            if (Equals(Wire.Get(room.Content, "modeId"), modeId) && difficulty == room.Difficulty) { ReplyOk(peer, msg); return; }
            DropReplay(room, peer.PlayerId);
            room.Difficulty = difficulty;
            room.Content = new Dictionary<string, object>(room.Content, StringComparer.Ordinal) { ["modeId"] = modeId };
            foreach (var seat in room.Seats)
                if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
        }

        /// <summary>`plugins.preview { version, plugins? }`：为大厅预览解析（不持有）插件集合，回 `{ content, policy }`。</summary>
        void PreviewPlugins(Peer peer, Dictionary<string, object> msg)
        {
            string version = Wire.Str(Wire.Get(msg, "version")) ?? _versions?.DefaultId ?? OfficialVersions.DefaultVersion;
            if (!VersionEnabled(version)) { ReplyError(peer, msg, "VERSION_UNKNOWN"); return; }
            if (!VersionAvailable(version))
            {
                ReplyError(peer, msg, "VERSION_UNSUPPORTED", "the data of this version is not available");
                return;
            }
            var resolved = ResolveInitialContent(Wire.Get(msg, "plugins"), version, null, false);
            if (resolved.TryGetValue("error", out var error))
            {
                ReplyError(peer, msg, Wire.Str(error), Wire.Str(Wire.Get(resolved, "detail")));
                return;
            }
            ReplyOk(peer, msg, KitShared.M("content", resolved["content"], "policy", PluginPolicySummary()));
        }

        /// <summary>`lobby.js parsePluginSelection`：去重 id + 每个插件的标量设置。</summary>
        static void ParsePluginSelection(List<object> plugins, out List<string> ids,
            out Dictionary<string, object> settings)
        {
            ids = new List<string>();
            settings = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var raw in plugins ?? new List<object>())
            {
                var p = raw as Dictionary<string, object>;
                string id = Wire.Str(Wire.Get(p, "id"));
                if (string.IsNullOrEmpty(id)) continue;
                if (!ids.Contains(id)) ids.Add(id);
                if (Wire.Get(p, "settings") is Dictionary<string, object> own) settings[id] = own;
            }
        }

        /// <summary>`lobby.js resolveInitialContent`：显式选择走 resolveContent；缺席走服主默认集合。</summary>
        Dictionary<string, object> ResolveInitialContent(object pluginsRaw, string version,
            Dictionary<string, object> replacing, bool warn)
        {
            if (pluginsRaw != null)
            {
                ParsePluginSelection(pluginsRaw as List<object>, out var ids, out var settings);
                return ResolveRoomContent(ids, settings, replacing, version);
            }
            Dictionary<string, object> initial = version != OfficialVersions.DefaultVersion && _versions != null
                ? _versions.Content(version) : null;
            var pol = _policy?.Get();
            var defaults = pol?.Default ?? new List<string>();
            if (defaults.Count > 0)
            {
                var r = ResolveRoomContent(defaults, new Dictionary<string, object>(StringComparer.Ordinal), replacing, version);
                if (!r.ContainsKey("error")) initial = r["content"] as Dictionary<string, object>;
                else if (warn)
                {
                    string line = "[lobby] the default plugins (" + string.Join(", ", defaults) + ") cannot be applied"
                        + (version != OfficialVersions.DefaultVersion ? " to " + version : "") + ": "
                        + (Wire.Str(Wire.Get(r, "error")) ?? "ERROR")
                        + (Wire.Get(r, "detail") is string d ? " (" + d + ")" : "");
                    if (_policyWarned.Add(line)) Console.Error.WriteLine(line);
                }
            }
            return KitShared.M("content", initial);
        }

        /// <summary>`roomSets.policy()`：`{ rooms, default }`。</summary>
        object PluginPolicySummary()
        {
            var pol = _policy?.Get();
            if (pol == null) return KitShared.M("rooms", "host", "default", new List<object>());
            return KitShared.M("rooms", pol.Rooms, "default", pol.Default.Cast<object>().ToList());
        }

        /// <summary>
        /// `room.setPlugins { plugins }`（`lobby.js setPlugins`）：空集合回到 vanilla；点名 cosmetic 插件 ⇒ 解析出这一房的
        /// 视觉集（`roomSets.resolve` 的 cosmetic 那一半），挂进 `room.state.content`（`cs` 仍是 vanilla 的）。
        /// 拒绝：`PLUGIN_UNKNOWN` / `PLUGIN_BLOCKED` / `PLUGIN_DEPENDENCY` / `PLUGIN_CONFLICT` / `PLUGIN_LIMIT`。
        /// 集合没变就什么都不做（也不把别人取消准备）。
        /// </summary>
        void SetPlugins(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return; }
            if (room.VersionVote != null) { ReplyError(peer, msg, "VERSION_VOTE"); return; }
            var plugins = AccountUtil.A(Wire.Get(msg, "plugins"));
            if (plugins == null)
            {
                ReplyError(peer, msg, "BAD_MSG", "plugins must be an array");
                return;
            }
            var ids = new List<string>();
            var settings = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var item in plugins)
            {
                var itemMap = AccountUtil.D(item);
                string id = AccountUtil.S(itemMap, "id");
                if (string.IsNullOrEmpty(id)) continue;
                if (!ids.Contains(id)) ids.Add(id);
                if (Wire.Get(itemMap, "settings") is Dictionary<string, object> own) settings[id] = own;
            }
            if (ids.Count == 0)
            {
                // 服主把每个房间的插件钉死（`rooms: fixed`）时，原版游戏不是其中一个可选集合。
                var polEmpty = _policy?.Get();
                if (polEmpty != null && polEmpty.Rooms == "fixed" && polEmpty.Default.Count > 0)
                {
                    ReplyError(peer, msg, "PLUGIN_BLOCKED",
                        "this server fixes every room's plugins (plugins/config.json rooms: fixed)");
                    return;
                }
                // 没有插件：回到这一房的基座（默认版本是 null，官方版本是它自己的内容）。
                var baseContent = room.Version != OfficialVersions.DefaultVersion ? _versions?.Content(room.Version) : null;
                if (Equals(Wire.Get(room.Content, "cs"), Wire.Get(baseContent, "cs")))
                {
                    ReplyOk(peer, msg);
                    return;
                }
                var beforeEmpty = room.Content;
                room.Content = baseContent;
                // 换回基座：还等着的「插件变了」提醒作废（`lobby.js setPlugins` 的同一条）。
                room.PluginsChanged = null;
                room.PluginNoticeKeys.Clear();
                if (baseContent != null) HoldContent(baseContent);
                ReleaseContent(beforeEmpty);
                UnreadyOthers(room);
                ReplyOk(peer, msg);
                BroadcastRoom(room, RoomState(room));
                return;
            }
            var resolved = ResolveRoomContent(ids, settings, room.Content, room.Version);
            if (resolved.TryGetValue("error", out var error))
            {
                ReplyError(peer, msg, Wire.Str(error), Wire.Str(Wire.Get(resolved, "detail")));
                return;
            }
            var content = (Dictionary<string, object>)resolved["content"];
            var before = room.Content;
            bool sameSet = Equals(Wire.Get(before, "vs"), Wire.Get(content, "vs"))
                && Equals(Wire.Get(before, "cs"), Wire.Get(content, "cs"));
            if (sameSet && PluginMarks(before) == PluginMarks(content)) { ReplyOk(peer, msg); return; }
            DropReplay(room, peer.PlayerId);
            // 集合还提供之前选中的插件模式时，保留它（`lobby.js setPlugins` 的同一条）。
            if (Wire.Get(before, "modeId") is string previousMode
                && (Wire.Get(content, "modes") as List<object> ?? new List<object>())
                    .Any(m => Equals(Wire.Get(m as Dictionary<string, object>, "id"), previousMode)))
                content["modeId"] = previousMode;
            room.Content = content;
            room.NativeKits = resolved.TryGetValue("kits", out var nativeKitsOut)
                ? nativeKitsOut as Dictionary<string, object> : null;
            room.NativeInstallers = resolved.TryGetValue("installers", out var nativeInstallersOut)
                ? nativeInstallersOut as List<object> : null;
            room.NativeMetas = resolved.TryGetValue("metas", out var nativeMetasOut)
                ? nativeMetasOut as List<NativeMeta> : null;
            if (!sameSet)
            {
                // 换了一份集合：还等着的「插件变了」提醒作废（`lobby.js setPlugins` 的同一条）。
                room.PluginsChanged = null;
                room.PluginNoticeKeys.Clear();
                HoldContent(content);
                ReleaseContent(before);
                UnreadyOthers(room);
                // 换了一份内容集：每一页都要重新加载并核对（`room.contentReady`）。
                if (!Equals(Wire.Get(before, "cs"), Wire.Get(content, "cs")))
                {
                    foreach (var seat in room.Seats)
                        if (seat != null && !seat.IsBot) { seat.Content = null; seat.ConsentCs = null; }
                    foreach (var spectator in room.Spectators) spectator.Content = null;
                }
                var names = ((List<object>)content["plugins"])
                    .Select(p => p is Dictionary<string, object> entry
                        ? Wire.Str(Wire.Get(entry, "id")) + "@" + Wire.Str(Wire.Get(entry, "version"))
                        : "")
                    .Where(x => x.Length > 0);
                string cs = Wire.Str(Wire.Get(content, "cs"));
                Console.WriteLine("[lobby] " + room.Code + " plugins: "
                    + (names.Any() ? string.Join(", ", names) : "none")
                    + (room.Modded ? " (content " + cs.Substring(0, 8) + ")" : ""));
            }
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
        }

        /// <summary>`lobby.js setPlugins` 的 `<id, auto, settings>` 标记串：集合相同但自动位 / 设置变过也算变。</summary>
        static string PluginMarks(Dictionary<string, object> content)
            => JsJson.Stringify(((Wire.Get(content, "plugins") as List<object>) ?? new List<object>())
                .Select(p => (object)new List<object>
                {
                    Wire.Get(p as Dictionary<string, object>, "id"),
                    Truthy(Wire.Get(p as Dictionary<string, object>, "auto")),
                    Wire.Get(p as Dictionary<string, object>, "settings") ?? null,
                }).ToList());

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>`lobby.js resolveContent` + `roomSets.resolve`：cosmetic 那一半走视觉集，content 那一半走内容集。</summary>
        Dictionary<string, object> ResolveRoomContent(List<string> ids, Dictionary<string, object> settings,
            Dictionary<string, object> replacing, string version = null)
        {
            if (_plugins == null || _content == null)
                return KitShared.M("error", "PLUGIN_UNKNOWN", "detail", "this server applies no plugins");
            string ver = string.IsNullOrEmpty(version) ? OfficialVersions.DefaultVersion : version;
            bool versioned = ver != OfficialVersions.DefaultVersion;
            string baseCs = versioned ? _versions?.CsOf(ver) : _content.Cs;
            if (string.IsNullOrEmpty(baseCs))
                return KitShared.M("error", "VERSION_UNSUPPORTED", "detail",
                    "the data of " + ver + " is not available");
            var pol = _policy?.Get();
            if (pol != null && pol.Rooms == "off")
                return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                    "this server's rooms play the original game (plugins/config.json rooms: off)");
            if (pol != null && pol.Rooms == "fixed")
            {
                string want = string.Join(",", pol.Default.OrderBy(x => x, StringComparer.Ordinal));
                if (string.Join(",", ids.OrderBy(x => x, StringComparer.Ordinal)) != want)
                    return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                        "this server fixes every room's plugins (plugins/config.json rooms: fixed)");
            }
            bool ContentClass(PackIndex.PluginInfo p)
                => p.Class == "content" || p.Class == "script" || p.Class == "trusted";
            bool ScopeRoom(PackIndex.PluginInfo p)
                => Wire.Get(p.Manifest, "scope") is List<object> scope && scope.Contains("room");
            bool CosmeticUsable(PackIndex.PluginInfo p)
                => p.Class == "cosmetic" && p.Status == "loaded" && p.Visual != null && ScopeRoom(p);
            bool ContentUsable(PackIndex.PluginInfo p)
                => ContentClass(p) && p.Status == "loaded" && p.Content != null && ScopeRoom(p);
            bool Allowed(PackIndex.PluginInfo p) => _policy == null || _policy.Allows(p.Id, p.Class);
            foreach (var id in ids)
            {
                var p = _plugins.Plugin(id);
                if (p == null)
                    return KitShared.M("error", "PLUGIN_UNKNOWN", "detail",
                        (id.Length > 40 ? id.Substring(0, 40) : id) + " is not installed");
                if (!CosmeticUsable(p) && !ContentUsable(p))
                    return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                        id + " is not a cosmetic or content plugin of scope room this version loads");
                // 脚本 / 受信任类：只有带 **C# 原生 mod**（`<app>/mods/<id>`）并加载成功的才放行；
                // 纯 JS 脚本本端口仍然拒绝（绝不半跑一个脚本内容集）。
                if (p.Class == "script" || p.Class == "trusted")
                {
                    // 这一房的设置（`room.setPlugins … settings`）要进原生 mod 的 `sp.settings`：与内容集用同一条规范化。
                    var native = _plugins.NativeFor(id, SettingsFor(id, settings));
                    if (native?.Error != null)
                        return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                            id + ": native mod failed — " + native.Error);
                    if (!HasNativeRegistrations(native))
                        return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                            id + " is a \"" + p.Class + "\" plugin with no C# native mod (add <app>/mods/" + id + ")");
                }
                if (!Allowed(p))
                    return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                        id + " is not allowed on this server (plugins/config.json)");
            }
            // 原生 mod 注册出来的 kit：并进这一房的注入表（`battle.opts["kits"]`，与内建 kit 同一条解析路径）。
            // 两个插件登记同一个 id 在装配期就失败（原版 extensions.js 的 PLUGIN_SCRIPT_CONFLICT）。
            var nativeKits = new Dictionary<string, object>(StringComparer.Ordinal);
            var nativeInstallers = new List<object>();
            var nativeMetas = new List<NativeMeta>();
            var nativeMetaKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var np = _plugins.Plugin(id);
                var native = np != null && (np.Class == "script" || np.Class == "trusted")
                    ? _plugins.NativeFor(id, SettingsFor(id, settings))
                    : null;
                if (native?.Kits != null)
                    foreach (var kv in native.Kits)
                    {
                        if (nativeKits.ContainsKey(kv.Key))
                            return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                                "two plugins register the kit " + kv.Key + " (" + id + ")");
                        nativeKits[kv.Key] = kv.Value;
                    }
                if (native?.Installers != null) nativeInstallers.AddRange(native.Installers);
                if (native?.Metas != null)
                    foreach (var meta in native.Metas)
                    {
                        if (!nativeMetaKeys.Add(meta.Key))
                            return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                                "two plugins register the meta " + meta.Key + " (" + id + ")");
                        nativeMetas.Add(meta);
                    }
            }
            var order = PluginOrder.ResolvePluginOrder(ids.Select(x => (object)x).ToList(), id =>
            {                var p = _plugins.Plugin(id);
                if (p == null || (!CosmeticUsable(p) && !ContentUsable(p)) || !Allowed(p)) return null;
                return new Dictionary<string, object>(p.Manifest, StringComparer.Ordinal) { ["id"] = p.Id };
            });
            if (order.ContainsKey("error")) return order;
            var entries = ((List<object>)order["order"]).Select(id => _plugins.Plugin(Wire.Str(id))).ToList();
            var appWarnings = new List<object>();
            foreach (var p in entries)
                if (ContentClass(p) && Equals(Wire.Get(p.Manifest, "compatible"), false))
                {
                    string app = Wire.Str(Wire.Get(p.Manifest, "app")) ?? "other versions";
                    var api = Wire.Get(p.Manifest, "api");
                    if (pol == null || !pol.AllowIncompatible)
                        return KitShared.M("error", "PLUGIN_INCOMPATIBLE", "detail",
                            p.Id + " is made for " + app + " (api " + (api == null ? "?" : Convert.ToString(api)) + ")");
                    appWarnings.Add(KitShared.M("code", "app", "params",
                        KitShared.M("id", p.Id, "app", Wire.Get(p.Manifest, "app"))));
                }
            var cosmeticIds = entries.Where(p => p.Class == "cosmetic" || (ContentClass(p) && p.Visual != null))
                .Select(p => p.Id).ToList();
            var contentIds = entries.Where(ContentClass).Select(p => p.Id).ToList();
            Dictionary<string, object> vset = null;
            if (cosmeticIds.Count > 0)
            {
                var visual = _plugins.ResolveRoomSet(cosmeticIds, baseCs, includeContentArt: true);
                if (visual.ContainsKey("error")) return visual;
                vset = (Dictionary<string, object>)visual["content"];
            }
            ContentSet cset = null;
            if (contentIds.Count > 0)
            {
                if (_contents == null)
                    return KitShared.M("error", "PLUGIN_BLOCKED", "detail",
                        "this server cannot build content sets (no content-set builder)");
                var built = _contents.Resolve(contentIds, settings,
                    replacing != null ? Wire.Str(Wire.Get(replacing, "cs")) : null, ver);
                if (!Equals(Wire.Get(built, "ok"), true)) return built;
                cset = (ContentSet)built["set"];
            }
            bool modded = cset != null && cset.Cs != baseCs;
            var vPlugins = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var pRaw in (Wire.Get(vset, "plugins") as List<object>) ?? new List<object>())
                if (pRaw is Dictionary<string, object> pv && Wire.Get(pv, "id") is string vid) vPlugins[vid] = pv;
            var cPlugins = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (cset != null)
                foreach (var pRaw in cset.Plugins)
                    if (pRaw is Dictionary<string, object> pc && Wire.Get(pc, "id") is string cid) cPlugins[cid] = pc;
            var auto = new HashSet<string>(((List<object>)order["auto"]).Select(Wire.Str), StringComparer.Ordinal);
            var list = new List<object>();
            foreach (var p in entries)
            {
                var src = ContentClass(p) ? (cPlugins.TryGetValue(p.Id, out var c) ? c : null)
                    : (vPlugins.TryGetValue(p.Id, out var v) ? v : null);
                var defs = Wire.Get(p.Manifest, "settings") as Dictionary<string, object>;
                var own = settings.TryGetValue(p.Id, out var ownRaw) ? ownRaw as Dictionary<string, object> : null;
                var normalized = Patch.NormalizeSettings(defs, own);
                string hash = Wire.Str(Wire.Get(src, "hash")) ?? "";
                var entry = KitShared.M(
                    "id", p.Id,
                    "version", Wire.Str(Wire.Get(p.Manifest, "version")),
                    "class", p.Class,
                    "hash", hash.Length > 16 ? hash.Substring(0, 16) : hash);
                if (normalized.Count > 0) entry["settings"] = normalized;
                if (auto.Contains(p.Id)) entry["auto"] = true;
                list.Add(entry);
            }
            var warnings = new List<object>();
            if (wireList(vset, "warnings") is List<object> vw) warnings.AddRange(vw);
            warnings.AddRange(appWarnings);
            var content = KitShared.M(
                "cs", modded ? cset.Cs : baseCs,
                "vanilla", !modded);
            // 另一官方版本：房间内容带上版本 id（普通房间的帧逐字节不变）。
            if (versioned) content["version"] = ver;
            if (vset != null && Wire.Get(vset, "vs") != null)
            {
                content["vs"] = Wire.Get(vset, "vs");
                content["plugins"] = list;
                content["warnings"] = warnings;
                content["bytes"] = Wire.Get(vset, "bytes") ?? 0.0;
            }
            else
            {
                content["plugins"] = list;
                content["warnings"] = warnings;
                content["bytes"] = 0.0;
            }
            if (modded)
            {
                content["dataBytes"] = (double)cset.DataBytes;
                content["modes"] = cset.Modes;
                var extra = cset.Kitted.Where(id => id is string s && !Kitted.Values.Contains(s)).Take(200).ToList();
                if (extra.Count > 0) content["kittedExtra"] = extra;
                if (cset.Rules != null) content["rules"] = cset.Rules;
            }
            return KitShared.M("content", content,
                "kits", nativeKits.Count > 0 ? (object)nativeKits : null,
                "installers", nativeInstallers.Count > 0 ? (object)nativeInstallers : null,
                "metas", nativeMetas.Count > 0 ? (object)nativeMetas : null);
        }

        /// <summary>这个插件有没有任何可用的原生 mod 注册（kit / 战场安装器 / 备战期元处理器）。</summary>
        static bool HasNativeRegistrations(NativeMods.Loaded n)
            => n != null && ((n.Kits?.Count ?? 0) > 0 || (n.Installers?.Count ?? 0) > 0 || (n.Metas?.Count ?? 0) > 0);

        /// <summary>这个插件的房间级设置（`Patch.NormalizeSettings(manifest.settings, room settings)`）。</summary>
        Dictionary<string, object> SettingsFor(string id, Dictionary<string, object> settings)
        {
            var p = _plugins?.Plugin(id);
            var defs = Wire.Get(p?.Manifest, "settings") as Dictionary<string, object>;
            var own = settings != null && settings.TryGetValue(id, out var o) ? o as Dictionary<string, object> : null;
            return Patch.NormalizeSettings(defs, own);
        }

        static object wireList(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v : null;

        /// <summary>`lobby.js holdContent`：`vs` 与（非 vanilla 的）内容集都被这一房持有。</summary>
        void HoldContent(Dictionary<string, object> content)
        {
            if (content != null && Wire.Get(content, "vs") is string vs) _plugins?.HoldVisual(vs);
            if (content != null && Wire.Get(content, "vanilla") is bool v && !v
                && Wire.Get(content, "cs") is string cs) _contents?.Hold(cs);
        }

        void ReleaseContent(Dictionary<string, object> content)
        {
            if (content != null && Wire.Get(content, "vs") is string vs) _plugins?.ReleaseVisual(vs);
            if (content != null && Wire.Get(content, "vanilla") is bool v && !v
                && Wire.Get(content, "cs") is string cs) _contents?.Release(cs);
        }

        /// <summary>
        /// `lobby.js refreshPlugins`：把这一房的插件按磁盘上的样子重新应用（房主选的那几个，不是「自动」的）——
        /// 集合仍是同一代视觉集时什么都不做；换了就持有新的、释放旧的、广播 `room.state`。对局中也允许（纯外观集
        /// 从不改战斗）。只有纯外观集的房：有玩法插件的房会被判失败（房主改为收到提醒）。
        /// </summary>
        bool RefreshPluginsLocked(Room room)
        {
            var before = room.Content;
            if (before == null || Wire.Get(before, "vs") == null || Equals(Wire.Get(before, "vanilla"), false))
                return false;
            var ids = ((Wire.Get(before, "plugins") as List<object>) ?? new List<object>())
                .OfType<Dictionary<string, object>>()
                .Where(p => !Truthy(Wire.Get(p, "auto")))
                .Select(p => Wire.Str(Wire.Get(p, "id")))
                .Where(id => id != null)
                .ToList();
            var resolved = ResolveRoomContent(ids, new Dictionary<string, object>(StringComparer.Ordinal), before);
            if (!(Wire.Get(resolved, "content") is Dictionary<string, object> next))
            {
                string detail = Wire.Str(Wire.Get(resolved, "detail"))
                    ?? Wire.Str(Wire.Get(resolved, "error")) ?? "?";
                Console.WriteLine("[lobby] " + room.Code
                    + " plugins changed on disk and no longer apply: " + detail);
                return false;
            }
            if (Equals(Wire.Get(next, "vanilla"), false) || Wire.Get(next, "vs") == null) return false;
            room.PluginsChanged = null;
            if (Equals(Wire.Get(next, "vs"), Wire.Get(before, "vs"))) return true;
            room.Content = next;
            HoldContent(next);
            ReleaseContent(before);
            string names = string.Join(", ", ((List<object>)next["plugins"])
                .OfType<Dictionary<string, object>>()
                .Select(p => Wire.Str(Wire.Get(p, "id")) + "@" + Wire.Str(Wire.Get(p, "version"))));
            Console.WriteLine("[lobby] " + room.Code + " plugins applied again: " + names);
            BroadcastRoom(room, RoomState(room));
            return true;
        }

        /// <summary>
        /// `lobby.js pluginsChanged`：某个集合（视觉集或内容集）里的插件在磁盘上变了 —— 使用它的每一间房的房主被提醒
        /// 「重新应用」。同一代集合（`cs|vs`）只提醒一次；对局中先记着，回到大厅再提醒（`onMatchEnd`）。
        /// 工坊的房（作者 / 只有房主一人）在视觉集变化时当场重新应用，不必提醒。
        /// </summary>
        void PluginsChanged(string key, List<string> ids, string kind)
        {
            if (string.IsNullOrEmpty(key) || ids == null || ids.Count == 0) return;
            lock (_gate)
            {
                foreach (var room in _rooms.Values.ToList())
                {
                    if (room.Disposed) continue;
                    string roomKey = kind == "content"
                        ? Wire.Str(Wire.Get(room.Content, "cs")) : Wire.Str(Wire.Get(room.Content, "vs"));
                    if (!string.Equals(roomKey, key, StringComparison.Ordinal)) continue;
                    string noticeKey = (Wire.Str(Wire.Get(room.Content, "cs")) ?? "") + "|"
                        + (Wire.Str(Wire.Get(room.Content, "vs")) ?? "");
                    if (room.PluginNoticeKeys.TryGetValue(kind, out var told) && told == noticeKey) continue;
                    bool auto;
                    try
                    {
                        auto = AutoApplyPlugins?.Invoke(KitShared.M(
                            "code", room.Code ?? "",
                            "hostId", room.HostId,
                            "humans", (double)ActiveHumanCount(room),
                            "inMatch", room.Match != null)) ?? false;
                    }
                    catch (Exception) { auto = false; }
                    if (kind == "visual" && auto && RefreshPluginsLocked(room)) continue;
                    room.PluginNoticeKeys[kind] = noticeKey;
                    Console.WriteLine("[lobby] " + room.Code + " plugins changed on disk: " + string.Join(", ", ids)
                        + " — the host is asked to apply them again");
                    room.PluginsChanged ??= new List<string>();
                    foreach (var id in ids)
                        if (!room.PluginsChanged.Contains(id)) room.PluginsChanged.Add(id);
                    if (room.Match == null) TellPluginsChangedLocked(room);
                }
            }
        }

        /// <summary>`lobby.js tellPluginsChanged`：只提醒一次（`room.pluginsChanged` 随后清空）。</summary>
        void TellPluginsChangedLocked(Room room)
        {
            var ids = room.PluginsChanged;
            room.PluginsChanged = null;
            if (ids == null || ids.Count == 0) return;
            if (!(Wire.Get(room.Content, "plugins") is List<object> listed) || listed.Count == 0) return;
            string names = string.Join("、", ids.Take(8));
            var frame = new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = "m.toast", ["kind"] = "warn" };
            foreach (var kv in I18n.WireMessage(I18n.Msg(
                "房间插件「{names}」的文件在服务器上变了，请在插件面板中点「重新应用」", KitShared.M("names", names))))
                frame[kv.Key] = kv.Value;
            SendTo(room, room.HostId, frame);
        }

        /// <summary>换了一套内容：房主以外的真人重新准备（JS `setPlugins` 的同一个循环）。</summary>
        void UnreadyOthers(Room room)
        {
            foreach (var seat in room.Seats)
                if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
        }

        /// <summary>
        /// `room.consent { cs, accept }`：只有内容集**受信任**时才可能成功；这台服务器没有内容集 ⇒ 座位真人
        /// 一律 `PLUGIN_CONSENT`，观战者 `SPECTATOR`（`lobby.js consent` 的前三道判据）。
        /// </summary>
        /// <summary>
        /// `room.contentReady { cs, ok? }`：这一页加载并核对了本房的内容集（`ok:false` = 核对失败）。只记当前集合的
        /// 那一份；vanilla 房间 / 旧集合 / 不在座位或观战席上 ⇒ 只是 ack。
        /// </summary>
        void ContentReady(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            string cs = Wire.Str(Wire.Get(msg, "cs"));
            if (!room.NeedsContent || Wire.Str(Wire.Get(room.Content, "cs")) != cs) { ReplyOk(peer, msg); return; }
            var seat = SeatOf(room, peer.PlayerId);
            var spectator = seat == null ? SpectatorOf(room, peer.PlayerId) : null;
            if (seat == null && spectator == null) { ReplyOk(peer, msg); return; }
            bool ok = !Equals(Wire.Get(msg, "ok"), false);
            string state = ok ? "ready" : "failed";
            string current = seat != null ? seat.Content : spectator.Content;
            if (current == state) { ReplyOk(peer, msg); return; }
            if (seat != null) seat.Content = state; else spectator.Content = state;
            if (state == "failed")
                Console.Error.WriteLine("[lobby] " + room.Code + " " + (seat?.Name ?? spectator.Name)
                    + ": the room's content " + cs.Substring(0, 8) + " did not load or check on that page");
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
        }

        void ContentConsent(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            var seat = SeatOf(room, peer.PlayerId);
            if (seat == null || seat.IsBot) { ReplyError(peer, msg, "SPECTATOR"); return; }
            ReplyError(peer, msg, "PLUGIN_CONSENT");
        }

        /// <summary>`lobby.js versionSoloTimed`：这一版的单人局是否用官方计时（默认版本 / 无版本服务 = 否）。</summary>
        bool VersionSoloTimed(string version)
        {
            if (string.IsNullOrEmpty(version) || version == OfficialVersions.DefaultVersion || _versions == null) return false;
            var data = _versions.Data(version);
            var config = Wire.Get(data, "config") as Dictionary<string, object>;
            var rules = Wire.Get(Wire.Get(config, "version") as Dictionary<string, object>, "rules") as Dictionary<string, object>;
            return Wire.Get(rules, "soloTimed") is bool b && b;
        }

        /// <summary>
        /// `room.setSoloUnlimited { on }`（房主、赛前、solo 且该版本 solo 计时）：
        /// 只在该格变化时广播；`on:false` 清掉并让 room.state 不再带这个键。
        /// </summary>
        Action SetSoloUnlimited(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            if (room.Mode != "solo" || !VersionSoloTimed(room.Version))
            {
                ReplyError(peer, msg, "BAD_TARGET", "this version's solo is not timed");
                return null;
            }
            DropReplay(room, peer.PlayerId);
            bool next = Wire.Get(msg, "on") is bool on && on;
            if (room.SoloUnlimited != next)
            {
                room.SoloUnlimited = next;
                BroadcastRoom(room, RoomState(room));
            }
            ReplyOk(peer, msg);
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        // AI 接管（server/aiTakeover.js）：观战者申请继承一个存活 AI 座位，在线真人严格多数通过。
        // ---------------------------------------------------------------------------------------------

        /// <summary>`aiTakeover.js` 的投票时限（30 秒；到期不算通过）。</summary>
        const double AiTakeoverVoteMs = 30_000;

        /// <summary>`resetAiTakeover(room)`：清掉这间房的全部在飞投票与快照。</summary>
        void ResetAiTakeover(Room room)
        {
            if (_aiVotes.TryGetValue(room, out var votes))
            {
                foreach (var vote in votes.Values) vote.Timer?.Dispose();
                votes.Clear();
                _aiVotes.Remove(room);
            }
            room.AiTakeoverVotes.Clear();
        }

        /// <summary>`drop(votes, id)`：作废一票（迟到的回答 / 到期 / 名单变化）。</summary>
        void DropAiVote(Dictionary<string, AiTakeoverVote> votes, string id)
        {
            if (!votes.TryGetValue(id, out var vote)) return;
            vote.Timer?.Dispose();
            votes.Remove(id);
        }

        /// <summary>`snapshot(room, votes)`：写进 `room.state.aiTakeoverVotes` 的公开形状。</summary>
        void SnapshotAiTakeover(Room room, Dictionary<string, AiTakeoverVote> votes)
        {
            room.AiTakeoverVotes = votes.Values.Select(v => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = v.Id,
                ["applicantId"] = v.ApplicantId,
                ["applicantName"] = v.ApplicantName,
                ["botId"] = v.BotId,
                ["expiresAt"] = v.ExpiresAt,
                ["eligible"] = v.Eligible.Cast<object>().ToList(),
                ["yes"] = v.Yes.Cast<object>().ToList(),
                ["no"] = v.No.Cast<object>().ToList(),
            }).ToList();
        }

        /// <summary>
        /// `takeoverVoters(room)`：在线、未离席、未托管的真人座位；一个都没有时退回在线房主。
        /// 读对局玩家的 `autoplay`，调用方必须已持有 `room.Gate`。
        /// </summary>
        List<string> TakeoverVoters(Room room)
        {
            var ids = new List<string>();
            foreach (var seat in room.Seats)
            {
                if (seat == null || seat.IsBot || seat.Left || !seat.Connected) continue;
                MatchPlayerState ps = null;
                var match = room.Match;
                if (match != null) match.players.TryGetValue(seat.PlayerId, out ps);
                if (ps != null && ps.autoplay) continue;
                ids.Add(seat.PlayerId);
            }
            if (ids.Count == 0)
            {
                var host = SeatOf(room, room.HostId);
                if (host != null && host.Connected) ids.Add(room.HostId);
            }
            return ids;
        }

        /// <summary>`reconcileAiTakeover(room)`：名单 / 阶段 / 机器人 / 时限任何一项变化都作废该票。</summary>
        bool ReconcileAiTakeover(Room room)
        {
            if (!_aiVotes.TryGetValue(room, out var votes) || votes.Count == 0) return false;
            var match = room.Match;
            var eligible = match != null ? TakeoverVoters(room) : new List<string>();
            bool changed = false;
            foreach (var vote in votes.Values.ToList())
            {
                var applicant = SessionOf(vote.ApplicantId);
                var spectator = SpectatorOf(room, vote.ApplicantId);
                MatchPlayerState bot = null;
                if (match != null && vote.BotId != null) match.players.TryGetValue(vote.BotId, out bot);
                bool live = match != null && match.phase == "PREP" && match.round == vote.Round
                    && !match.ended && !match.disposed && !match.emergencyFrozen;
                if (!room.AiTakeoverEnabled || room.Modded || !live
                    || spectator == null || !spectator.Connected
                    || applicant == null || !applicant.Connected
                    || bot == null || !bot.isBot || !bot.alive || bot.left
                    || NowMs() >= vote.ExpiresAt
                    || !eligible.SequenceEqual(vote.Eligible))
                {
                    DropAiVote(votes, vote.Id);
                    changed = true;
                }
            }
            if (changed) SnapshotAiTakeover(room, votes);
            return changed;
        }

        /// <summary>
        /// `room.setAiTakeover { on }`（房主、赛前；solo 房没有 AI 座位，modded 房不允许打开）：
        /// 只在该格变化时广播，并让其他真人重新准备。
        /// </summary>
        Action SetAiTakeover(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            bool on = Wire.Get(msg, "on") is bool b && b;
            if (room.Mode == "solo" || (on && room.Modded)) { ReplyError(peer, msg, "BAD_TARGET"); return null; }
            DropReplay(room, peer.PlayerId);
            if (room.AiTakeoverEnabled != on)
            {
                room.AiTakeoverEnabled = on;
                ResetAiTakeover(room);
                foreach (var seat in room.Seats)
                    if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
                BroadcastRoom(room, RoomState(room));
            }
            ReplyOk(peer, msg);
            return null;
        }

        /// <summary>`room.aiRequest` / `room.aiVote`：在房间锁之外执行（要读对局状态，锁序 room.Gate → _gate）。</summary>
        Action AiTakeover(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            string type = Wire.Str(Wire.Get(msg, "t"));
            return () =>
            {
                string detail;
                bool changed;
                lock (room.Gate)
                {
                    lock (_gate) detail = AiTakeoverLocked(room, peer, type, msg, out changed);
                }
                if (changed && !room.Disposed) BroadcastRoom(room, RoomState(room));
                if (detail != null) ReplyError(peer, msg, "BAD_TARGET", detail);
                else ReplyOk(peer, msg);
            };
        }

        /// <summary>`aiTakeoverInProcess` 的选举部分：申请建票 / 投票计票 / 达阈值转移座位。</summary>
        string AiTakeoverLocked(Room room, Peer peer, string type, Dictionary<string, object> msg, out bool changed)
        {
            changed = ReconcileAiTakeover(room);
            var match = room.Match;
            if (!room.AiTakeoverEnabled || room.Mode != "coop" || room.Modded || match == null
                || match.phase != "PREP" || match.ended || match.disposed || match.emergencyFrozen)
                return "AI handover requires preparation in an original-content match";
            if (!_aiVotes.TryGetValue(room, out var votes))
                _aiVotes[room] = votes = new Dictionary<string, AiTakeoverVote>(StringComparer.Ordinal);
            if (type == "room.aiRequest")
            {
                string botId = Wire.Str(Wire.Get(msg, "botId"));
                var session = SessionOf(peer.PlayerId);
                var spectator = SpectatorOf(room, peer.PlayerId);
                MatchPlayerState bot = null;
                if (botId != null) match.players.TryGetValue(botId, out bot);
                if (spectator == null || session == null || !session.Connected || bot == null
                    || !bot.isBot || bot.left || !bot.alive)
                    return "a spectator must select an active AI";
                if (votes.Values.Any(v => v.ApplicantId == peer.PlayerId || v.BotId == botId))
                    return "request already pending";
                var eligible = TakeoverVoters(room);
                if (eligible.Count == 0) return "no online voter available";
                room.AiTakeoverSeq = room.AiTakeoverSeq >= int.MaxValue ? 1 : room.AiTakeoverSeq + 1;
                string id = room.AiTakeoverSeq.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var vote = new AiTakeoverVote
                {
                    Id = id,
                    ApplicantId = peer.PlayerId,
                    ApplicantName = peer.Name,
                    BotId = botId,
                    Round = match.round,
                    Eligible = eligible,
                    ExpiresAt = NowMs() + AiTakeoverVoteMs,
                };
                votes[id] = vote;
                string voteId = id;
                vote.Timer = new System.Threading.Timer(_ =>
                {
                    lock (room.Gate)
                    {
                        lock (_gate)
                        {
                            if (_aiVotes.TryGetValue(room, out var cur)
                                && cur.TryGetValue(voteId, out var live) && ReferenceEquals(live, vote))
                            {
                                DropAiVote(cur, voteId);
                                SnapshotAiTakeover(room, cur);
                                if (!room.Disposed) BroadcastRoom(room, RoomState(room));
                            }
                        }
                    }
                }, null, (long)AiTakeoverVoteMs, System.Threading.Timeout.Infinite);
                SnapshotAiTakeover(room, votes);
                changed = true;
                return null;
            }

            string wanted = Wire.Str(Wire.Get(msg, "voteId"));
            if (wanted == null || !votes.TryGetValue(wanted, out var v)) return "request expired";
            if (!v.Eligible.Contains(peer.PlayerId)) return "only online human room teammates can vote";
            bool approve = Wire.Get(msg, "approve") is bool ap && ap;
            (approve ? v.No : v.Yes).Remove(peer.PlayerId);
            (approve ? v.Yes : v.No).Add(peer.PlayerId);
            int required = v.Eligible.Count / 2 + 1;
            if (v.No.Count >= required)
            {
                DropAiVote(votes, v.Id);
                SnapshotAiTakeover(room, votes);
                changed = true;
                return null;
            }
            if (v.Yes.Count >= required)
            {
                string applicantId = v.ApplicantId, botId = v.BotId;
                DropAiVote(votes, v.Id);
                string detail = TransferAiSeat(room, applicantId, botId);
                SnapshotAiTakeover(room, votes);
                changed = true;
                return detail;
            }
            SnapshotAiTakeover(room, votes);
            changed = true;
            return null;
        }

        /// <summary>
        /// `transferAiSeat` 的进程内分支：把观战者的会话 / 连接 / 座位整体改绑到 AI 座位，再让对局把人接过来。
        /// 调用方必须已持有 `room.Gate` 与 `_gate`。
        /// </summary>
        string TransferAiSeat(Room room, string applicantId, string botId)
        {
            var match = room.Match;
            var session = SessionOf(applicantId);
            var spectator = SpectatorOf(room, applicantId);
            var peer = PeerOf(applicantId);
            MatchPlayerState ps = null;
            if (match != null && botId != null) match.players.TryGetValue(botId, out ps);
            var seat = SeatOf(room, botId);
            if (!room.AiTakeoverEnabled || room.Mode != "coop" || room.Modded)
                return "AI handover is disabled";
            if (session == null || !session.Connected || peer == null || peer.Session == null
                || spectator == null || !spectator.Connected
                || ps == null || !ps.isBot || ps.left || !ps.alive || seat == null
                || match == null || match.phase != "PREP" || match.ended || match.disposed
                || match.emergencyFrozen || SessionOf(botId) != null)
                return "AI handover unavailable";

            CancelGrace(applicantId);
            room.Spectators.Remove(spectator);
            try { match.Watch.RemoveSpectator(applicantId); }
            catch (Exception e) { Console.Error.WriteLine("[match] removeSpectator: " + e.Message); }
            // 会话与连接改绑到 AI 座位（同一 token 继续续这条会话）。
            _sessionById.Remove(applicantId);
            session.PlayerId = botId;
            _sessionById[botId] = session;
            _peersById.Remove(applicantId);
            peer.PlayerId = botId;
            _peersById[botId] = peer;
            peer.Room = room;
            session.Notice = null;
            session.PendingResult = null;

            var accepted = match.AcceptAiHandover(botId, session.Name);
            if (accepted != null && Wire.Get(accepted, "error") != null)
                return Wire.Str(Wire.Get(accepted, "detail")) ?? "AI handover unavailable";

            seat.IsBot = false;
            seat.Connected = true;
            seat.Left = false;
            seat.Ready = false;
            seat.Name = session.Name;
            peer.Delta.Reset();
            peer.Send(WelcomeFrame(peer, session, session.Token, false, null));
            // 上游改绑后由 `onHelloMsg` 触发一次整份重发：m.public + m.private（新玩家马上能操作）。
            try { match.Platform.OnReconnect(botId); }
            catch (Exception e) { Console.Error.WriteLine("[match] aiHandover resync: " + e.Message); }
            return null;
        }

        /// <summary>`memberSessions(room)`：在线、未离席的真人座位与观战者（带当前连接）。</summary>
        List<P2pMember> MemberSessions(Room room)
        {
            var list = new List<P2pMember>();
            lock (_gate)
            {
                foreach (var s in room.Seats)
                {
                    if (s == null || s.IsBot || s.Left) continue;
                    if (_peersById.TryGetValue(s.PlayerId, out var p) && p.Session != null && p.Session.Connected)
                        list.Add(new P2pMember { Session = p.Session, Peer = p });
                }
                foreach (var spectator in room.Spectators)
                {
                    if (_peersById.TryGetValue(spectator.PlayerId, out var p) && p.Session != null && p.Session.Connected)
                        list.Add(new P2pMember { Session = p.Session, Peer = p });
                }
            }
            return list;
        }

        /// <summary>`p2p.enable { enabled }`：把能力绑到当前连接；房间里的成员顺带重算计划并回发 config。</summary>
        Action P2pEnable(Peer peer, Dictionary<string, object> msg)
        {
            bool enabled = Wire.Get(msg, "enabled") is bool b && b;
            _peerRelay.Enable(peer.Session, peer, enabled);
            var room = peer.Room;
            if (room != null) _peerRelay.Sync(room, MemberSessions(room), peer.Session);
            else peer.Send(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "p2p.config",
                ["enabled"] = false,
            });
            ReplyOk(peer, msg);
            return null;
        }

        /// <summary>`p2p.signal` / `p2p.ready`：先按当前成员重算计划，再转发 / 计租。</summary>
        Action P2pSignalOrReady(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            _peerRelay.Sync(room, MemberSessions(room));
            string type = Wire.Str(Wire.Get(msg, "t"));
            string code = type == "p2p.signal"
                ? _peerRelay.Signal(room, peer.Session, peer, msg)
                : _peerRelay.Ready(room, peer.Session, peer, msg);
            if (code != null) ReplyError(peer, msg, code);
            else ReplyOk(peer, msg);
            return null;
        }

        /// <summary>`lobby.js Room.versionVote` 的三条时钟（[ASSUMED]，与 0.4 默认一致）。</summary>
        const double VersionVoteMs = 60_000;
        const double VersionRetryMs = 5_000;
        const double VersionProposeGapMs = 300;

        /// <summary>`lobby.js versionEnabled`：没有版本服务时只有默认版本。</summary>
        bool VersionEnabled(string version)
            => _versions != null ? _versions.IsEnabled(version) : version == OfficialVersions.DefaultVersion;

        /// <summary>`lobby.js versionAvailable`：这一版的数据可用。</summary>
        bool VersionAvailable(string version)
            => version == OfficialVersions.DefaultVersion || _versions == null || _versions.Available(version);

        /// <summary>`lobby.js offered(version, mode)` 非空。</summary>
        bool VersionOffered(string version, string mode)
            => _versions != null ? _versions.Offered(version, mode).Count > 0 : version == OfficialVersions.DefaultVersion;

        /// <summary>`room.activeHumans()`：真人座位（走了的人不算）。</summary>
        static List<Seat> ActiveHumans(Room room)
            => room.Seats.Where(s => s != null && !s.IsBot && !s.Left).ToList();

        /// <summary>`fallbackDifficulty(version, mode, d)`：这一版没有该难度就往下降，否则取它的最低一档。</summary>
        string FallbackDifficultyFor(string version, string mode, string difficulty)
        {
            if (_versions == null) return difficulty;
            var offered = _versions.Offered(version, mode);
            if (offered.Count == 0 || offered.Contains(difficulty)) return difficulty;
            int at = ProtocolC2S.DIFFICULTIES.IndexOf(difficulty);
            for (int i = Math.Max(0, at) - 1; i >= 0; i--)
                if (offered.Contains(ProtocolC2S.DIFFICULTIES[i])) return ProtocolC2S.DIFFICULTIES[i];
            return offered[0];
        }

        /// <summary>`ladderMode(version, mode, difficulty, asked)`：规程的官方模式 id。</summary>
        string LadderModeFor(string version, string mode, string difficulty, string asked)
        {
            if (_versions == null || !_versions.Laddered(version, mode)) return null;
            var list = _versions.ModesOf(version, mode);
            var chosen = list.FirstOrDefault(m => m.Id == asked)
                ?? list.FirstOrDefault(m => m.Difficulty == difficulty)
                ?? list.FirstOrDefault();
            return chosen?.Id;
        }

        /// <summary>
        /// `room.proposeVersion { version }`（房主、赛前）：只有一位还在的真人就立刻切换，否则在有座位的真人之间投票。
        /// </summary>
        void ProposeVersion(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }
            if (room.Match != null || room.Starting) { ReplyError(peer, msg, "ROOM_STARTED"); return; }
            string version = Wire.Str(Wire.Get(msg, "version"));
            if (!VersionEnabled(version)) { ReplyError(peer, msg, "VERSION_UNKNOWN"); return; }
            if (!VersionOffered(version, room.Mode))
            {
                ReplyError(peer, msg, "VERSION_UNSUPPORTED", version + " has no " + room.Mode + " rooms");
                return;
            }
            if (version == room.Version) { ReplyError(peer, msg, "ALREADY"); return; }
            if (room.VersionVote != null) { ReplyError(peer, msg, "VERSION_VOTE"); return; }
            double now = NowMs();
            if (now - room.VersionProposeAt < VersionProposeGapMs || now < room.VersionRetryAt)
            {
                ReplyError(peer, msg, "RATE");
                return;
            }
            var humans = ActiveHumans(room);
            if (humans.Any(s => !s.Connected)) { ReplyError(peer, msg, "NOT_READY"); return; }
            if (!VersionAvailable(version))
            {
                ReplyError(peer, msg, "VERSION_UNSUPPORTED", "the data of this version is not available");
                return;
            }
            room.VersionProposeAt = now;
            // 版本房只跑 vanilla（内容集与版本数据不混用）：没有需要在新版本上重新解析的插件。
            DropReplay(room, peer.PlayerId);
            if (humans.Count == 1)
            {
                ApplyVersion(room, version, "alone");
                ReplyOk(peer, msg);
                return;
            }
            room.VersionVoteSeq = room.VersionVoteSeq >= int.MaxValue ? 1 : room.VersionVoteSeq + 1;
            int id = room.VersionVoteSeq;
            var timer = new System.Threading.Timer(_ =>
            {
                lock (_gate)
                {
                    if (!room.Disposed && room.VersionVote?.Id == id) VoidVersionVote(room, "expired");
                }
            }, null, (long)Math.Max(0, VersionVoteMs), System.Threading.Timeout.Infinite);
            room.VersionVote = new RoomVersionVote
            {
                Id = id,
                ProposerId = peer.PlayerId,
                Version = version,
                Voters = humans.Select(s => s.PlayerId).ToList(),
                Agreed = new HashSet<string>(new[] { peer.PlayerId }, StringComparer.Ordinal),
                ExpiresAt = now + VersionVoteMs,
                Timer = timer,
            };
            BroadcastRoom(room, RoomState(room));
            ReplyOk(peer, msg);
        }

        /// <summary>`room.versionVote { voteId, agree }`：拒绝即撤票；最后一位同意就切换。</summary>
        void CastVersionVote(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return; }
            var vote = room.VersionVote;
            if (vote == null) { ReplyError(peer, msg, "WRONG_PHASE"); return; }
            double voteId = Wire.Num(Wire.Get(msg, "voteId"), double.NaN);
            if (double.IsNaN(voteId) || (int)voteId != vote.Id) { ReplyError(peer, msg, "BAD_TARGET", "vote changed"); return; }
            if (!vote.Voters.Contains(peer.PlayerId)) { ReplyError(peer, msg, "BAD_TARGET", "not a voter"); return; }
            DropReplay(room, peer.PlayerId);
            bool agree = Wire.Get(msg, "agree") is bool b && b;
            if (!agree)
            {
                VoidVersionVote(room, "declined", peer.Name);
                ReplyOk(peer, msg);
                return;
            }
            if (vote.Agreed.Contains(peer.PlayerId)) { ReplyOk(peer, msg); return; }
            vote.Agreed.Add(peer.PlayerId);
            if (vote.Voters.All(vote.Agreed.Contains)) ApplyVersion(room, vote.Version, "vote");
            else BroadcastRoom(room, RoomState(room));
            ReplyOk(peer, msg);
        }

        /// <summary>`room.cancelVersionVote { voteId }`（房主）：投票结束，房间版本不变。</summary>
        void CancelVersionVote(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }
            if (room.VersionVote == null) { ReplyError(peer, msg, "WRONG_PHASE"); return; }
            double voteId = Wire.Num(Wire.Get(msg, "voteId"), double.NaN);
            if (double.IsNaN(voteId) || (int)voteId != room.VersionVote.Id)
            {
                ReplyError(peer, msg, "BAD_TARGET", "vote changed");
                return;
            }
            DropReplay(room, peer.PlayerId);
            VoidVersionVote(room, "cancelled");
            ReplyOk(peer, msg);
        }

        /// <summary>
        /// 结束版本投票但不切换：`declined` / `expired` / `members` / `cancelled` 的提示与广播方式同 0.4；
        /// 被拒 / 过期后 5 秒内不允许再发起。
        /// </summary>
        void VoidVersionVote(Room room, string reason, string name = "")
        {
            var vote = room.VersionVote;
            if (vote == null) return;
            vote.Timer?.Dispose();
            room.VersionVote = null;
            if (reason == "declined" || reason == "expired") room.VersionRetryAt = NowMs() + VersionRetryMs;
            if (room.Disposed) return;
            if (reason != "members") BroadcastRoom(room, RoomState(room));
            Dictionary<string, object> toast;
            if (reason == "declined")
                toast = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "m.toast", ["kind"] = "warn",
                    ["msgid"] = "{name}拒绝了切换版本",
                    ["params"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = name ?? "" },
                };
            else
                toast = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "m.toast",
                    ["kind"] = reason == "cancelled" ? "info" : "warn",
                    ["msgid"] = reason == "expired" ? "切换版本投票已超时，房间版本未改变"
                        : reason == "cancelled" ? "创建者取消了切换版本投票"
                        : "同盟成员有变动，切换版本投票已取消",
                };
            if (reason != "cancelled") { BroadcastRoom(room, toast); return; }
            foreach (var seat in room.Seats)
                if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) SendTo(room, seat.PlayerId, toast);
            foreach (var spectator in room.Spectators)
                if (spectator.PlayerId != room.HostId) SendTo(room, spectator.PlayerId, toast);
        }

        /// <summary>
        /// `applyVersion(room, version, how)`：切到该版本 —— 难度回退、官方模式、内容基座、全员页面重新加载、
        /// 其他真人取消就绪、清掉结果回放与座位设置（该版本没有的名片干员一并清掉）。
        /// </summary>
        void ApplyVersion(Room room, string version, string how)
        {
            var vote = room.VersionVote;
            if (vote != null) { vote.Timer?.Dispose(); room.VersionVote = null; }
            // 这一房的内容在新版本的基座上重新组合（内容集失败时：原本就有内容集的房间不静默退回 vanilla）。
            var beforeContent = room.Content;
            var nextContent = _versions?.Content(version);
            var keepIds = new List<string>();
            var keepSettings = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var raw in Wire.Get(beforeContent, "plugins") as List<object> ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> entry) || Equals(Wire.Get(entry, "auto"), true)) continue;
                string pid = Wire.Str(Wire.Get(entry, "id"));
                if (string.IsNullOrEmpty(pid)) continue;
                keepIds.Add(pid);
                if (Wire.Get(entry, "settings") is Dictionary<string, object> s) keepSettings[pid] = s;
            }
            if (keepIds.Count > 0)
            {
                var recomposed = ResolveRoomContent(keepIds, keepSettings, beforeContent, version);
                if (!recomposed.ContainsKey("error") && Wire.Get(recomposed, "content") is Dictionary<string, object> rc)
                    nextContent = rc;
                else if (room.Modded)
                {
                    // 投票期间插件变了 / 池子满了：不许把对局悄悄变成 vanilla，版本也不切。
                    Console.Error.WriteLine("[lobby] " + room.Code + " plugins (" + string.Join(", ", keepIds)
                        + ") cannot be applied to " + version + "; version unchanged");
                    BroadcastRoom(room, RoomState(room));
                    return;
                }
                else
                {
                    Console.Error.WriteLine("[lobby] " + room.Code + " plugins (" + string.Join(", ", keepIds)
                        + ") dropped on the switch to " + version);
                }
            }
            if (nextContent != null) HoldContent(nextContent);
            if (beforeContent != null) ReleaseContent(beforeContent);
            room.Version = version;
            // 「不限时」只属于「solo 且该版本 solo 计时」；两个第一期版本之间切换保持不变
            if (room.Mode != "solo" || !VersionSoloTimed(version)) room.SoloUnlimited = false;
            room.Difficulty = FallbackDifficultyFor(version, room.Mode, room.Difficulty);
            room.ModeId = LadderModeFor(version, room.Mode, room.Difficulty, room.ModeId);
            room.Content = nextContent;
            room.NativeKits = null;
            room.NativeInstallers = null;
            room.NativeMetas = null;
            room.PluginsChanged = null;
            room.PluginNoticeKeys.Clear();
            room.LastPublic = null;
            room.ReplayPublic = null;
            room.ReplayFrames.Clear();
            room.ReplayPending.Clear();
            var data = RoomDataFor(room);
            var chess = Wire.Get(data, "chess") as Dictionary<string, object>;
            bool HasOperator(string charId)
            {
                if (charId == null || chess == null) return false;
                foreach (var rec in chess.Values)
                    if (Wire.Str(Wire.Get(rec as Dictionary<string, object>, "charId")) == charId) return true;
                return false;
            }
            foreach (var seat in room.Seats)
            {
                if (seat == null || seat.IsBot) continue;
                seat.Content = null;
                seat.ConsentCs = null;
                if (seat.PlayerId != room.HostId) seat.Ready = false;
                seat.Loadout = null;
                seat.Ops = null;
                seat.NotOwned = null;
                seat.Diy = null;
                seat.LoadoutCs = null;
                seat.NotOwnedCs = null;
                seat.DiyCs = null;
                if (seat.Card is string card && !HasOperator(card)) seat.Card = null;
            }
            foreach (var spectator in room.Spectators) spectator.Content = null;
            BroadcastRoom(room, RoomState(room));
        }

        /// <summary>`room.setAiPicksLast { on }`（房主、赛前、co-op 才有人工智能座位）：变值时让其他真人重新准备。</summary>
        Action SetAiPicksLast(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            if (room.Mode == "solo") { ReplyError(peer, msg, "BAD_TARGET", "solo rooms have no AI teammates"); return null; }
            if (!(Wire.Get(msg, "on") is bool on)) { ReplyError(peer, msg, "BAD_MSG", "on must be true or false"); return null; }
            DropReplay(room, peer.PlayerId);
            if (room.AiPicksLast != on)
            {
                room.AiPicksLast = on;
                foreach (var seat in room.Seats)
                    if (seat != null && !seat.IsBot && seat.PlayerId != room.HostId) seat.Ready = false;
                ReplyOk(peer, msg);
                BroadcastRoom(room, RoomState(room));
            }
            else ReplyOk(peer, msg);
            return null;
        }

        Action SetReady(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return null; }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            var seat = SeatOf(room, peer.PlayerId);
            if (seat == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            DropReplay(room, peer.PlayerId);
            bool ready = Wire.Truthy(Wire.Get(msg, "ready"));
            // 玩法插件房间：页面必须先加载并核对这一房的内容集（`lobby.js` 的 `CONTENT_NOT_READY`）。
            if (ready && room.NeedsContent && seat.Content != "ready")
            {
                ReplyError(peer, msg, "CONTENT_NOT_READY");
                return null;
            }
            seat.Ready = ready;
            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
            return null;
        }

        Action StartRoom(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            if (room.Match != null || room.Starting) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            if (room.VersionVote != null) { ReplyError(peer, msg, "VERSION_VOTE"); return null; }
            // 测试房间在这台进程关掉测试模式后也开不起来（`lobby.js startMatch` 的同一条；正常情况下建不出来）。
            if (room.Test && !_testEnabled) { ReplyError(peer, msg, "TEST_DISABLED"); return null; }

            var humans = room.Seats.Where(s => s != null && !s.IsBot).ToList();
            var bots = room.Seats.Where(s => s != null && s.IsBot).ToList();
            if (room.Mode == "solo" && (humans.Count != 1 || bots.Count > 0))
            {
                ReplyError(peer, msg, "BAD_MSG", "invalid seat configuration");
                return null;
            }
            foreach (var s in humans)
            {
                if (s.PlayerId != room.HostId && (!s.Connected || !s.Ready))
                {
                    ReplyError(peer, msg, "NOT_READY");
                    return null;
                }
            }
            // 玩法插件房间：每一名真人的页面都要报 `room.contentReady`（`lobby.js start` 的同一个闸）。
            if (room.NeedsContent && !room.Dev && humans.Any(s => s.Content != "ready"))
            {
                ReplyError(peer, msg, "CONTENT_NOT_READY");
                return null;
            }
            // `lobby.js start` 的每网络对局闸：这一局的 starter 在同一网络键下已经跑着几局。
            string matchKey = SessionOf(peer.PlayerId)?.LimitKey;
            if (matchKey != null && MaxMatchesPerAddr > 0
                && CountRooms(r => r.Match != null && r.MatchKey == matchKey) >= MaxMatchesPerAddr)
            {
                LimitWarn("match limit (" + MaxMatchesPerAddr + ") reached for " + peer.Address);
                ReplyError(peer, msg, "RATE", "too many running matches from your network");
                return null;
            }

            room.Starting = true;
            DropReplay(room, peer.PlayerId);
            ReplyOk(peer, msg);
            return () => StartMatch(room, matchKey);
        }

        void StartMatch(Room room, string matchKey = null)
        {
            // 从别处（排队）启动时也撤销版本投票（`lobby.js startMatch` 的同一条）
            if (room.VersionVote != null) VoidVersionVote(room, "members");
            var seats = new List<object>();
            var spectators = new List<object>();
            lock (_gate)
            {
                foreach (var seat in room.Seats)
                {
                    if (seat == null || seat.Left) continue;
                    if (!seat.IsBot && _sessionById.TryGetValue(seat.PlayerId, out var seatSession))
                        seat.AccountId = seatSession.AccountId;
                    seats.Add(SeatOptions(seat, room));
                }
                foreach (var spectator in room.Spectators)
                    spectators.Add(spectator.PlayerId);
            }

            var scheduler = new PumpScheduler(room.Gate, _pump);
            lock (_gate)
            {
                room.Results.Clear();
                room.SharedResult = null;
                room.LastPublic = null;
                room.ReplayPublic = null;
                room.ReplayFrames.Clear();
                room.ReplayPending.Clear();
            }
            // 这一局的数据面（`lobby.js`: `assets = roomAssets.forRoom(room.modSet)`）：声明了子集的房间只跑
            // 「官方 + 它点名的包」；没声明（或声明全部）时 `ForRoom` 返回的正是进程级那一份本体。
            var roomData = RoomDataFor(room);
            // 闭包里要读它（`broadcast` 的掉帧自愈）；真正的实例在 opts 建好之后才构造。
            MatchSession match = null;
            // `installPrepDsl(data)`（`match/host/entry.js`）：内容集的备战规格在开战前注册进这一局的注册表，
            // 起局失败会抛（一局不能在丢了备战效果的情况下开）。注册出来的键在玩家建好后补成 prep-only 引用。
            var prepDslKeys = new List<string>();
            MatchMetaRegistry prepRegistry = null;
            bool hasDsl = Wire.Get(roomData, "dsl") is Dictionary<string, object> dslTable && dslTable.Count > 0;
            bool hasNativeMeta = room.NativeMetas != null && room.NativeMetas.Count > 0;
            if (hasDsl || hasNativeMeta)
                prepRegistry = MatchDefaultRegistry.Create(roomData);
            var opts = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["roomCode"] = room.Code,
                ["mode"] = room.Mode,
                ["difficulty"] = room.Difficulty,
                ["seats"] = seats,
                ["spectators"] = spectators,
                ["hostId"] = room.HostId,
                ["seed"] = (double)Random.Shared.Next(1, int.MaxValue),
                // `matchNo` = 这间房打过的第几局（+1）：配合同一个 seed 让各局的 battleId 不撞车（DESIGN §14）。
                ["matchNo"] = (double)(room.MatchCount + 1),
                ["aiPicksLast"] = room.AiPicksLast,
                ["data"] = roomData,
                ["scheduler"] = scheduler,
                ["send"] = (Func<string, Dictionary<string, object>, bool>)((pid, frame) =>
                {
                    if (frame != null && Wire.Str(Wire.Get(frame, "t")) == "m.result")
                        lock (_gate) room.Results[pid] = frame;
                    return SendTo(room, pid, frame);
                }),
                ["broadcast"] = (Action<Dictionary<string, object>>)(frame =>
                {
                    string type = frame != null ? Wire.Str(Wire.Get(frame, "t")) : null;
                    // 开启 p2p 时公开帧盖上投递序号（两种传输共享同一顺序；关闭时帧逐字节不变）。
                    if (_peerRelay.Enabled && type == "m.public") frame = _peerRelay.StampPublic(room, frame);
                    if (type == "m.public")
                    {
                        // The replay baseline must be a FULL frame (a delta has no state to stand on after reload).
                        bool full = frame != null && !frame.ContainsKey("delta");
                        if (full) lock (_gate) room.LastPublic = frame;
                        // 每帧公开态都复核在飞的接管投票（`lobby.js matchBroadcast` 的 reconcileAiTakeover）。
                        lock (room.Gate)
                        {
                            lock (_gate) ReconcileAiTakeover(room);
                        }
                    }
                    else if (type == "m.result")
                    {
                        lock (_gate) room.SharedResult = frame;
                    }
                    // 有人没收到这一帧 ⇒ 他落后于增量 `m.public` 的基线：让引擎下一帧发整帧（JS `publicDeliveryGap`）。
                    bool gap = BroadcastRoom(room, frame);
                    if (gap && match != null) match.MarkMembershipChanged();
                }),
                ["onEnd"] = (Action<Dictionary<string, object>>)(summary => OnMatchEnd(room, summary)),
            };
            // 另一官方版本（`lobby.js startMatch`）：这一版的 cs / 官方模式；默认 act2 的 opts 不长这些键。
            if (room.Version != OfficialVersions.DefaultVersion)
            {
                opts["version"] = room.Version;
                opts["cs"] = _versions?.CsOf(room.Version);
                opts["modeId"] = room.ModeId ?? ModeIdFor(room.Mode, room.Difficulty);
            }
            // 「重返星尘」的盟约 / 干员技能（音符、持续攻击等）与「全量模拟」的战斗内容由 C# 引擎实现，
            // 客户端 `/sim/` 里没有对应实现（也没有现场刷怪能力）：这些房间必须服务端跑战斗。
            if (room.Dev || string.Equals(room.Version, "act3autochess@V3_1_stardust", StringComparison.Ordinal))
                opts["clientCombat"] = false;
            Console.WriteLine($"[dbg-combat] version={room.Version} dev={room.Dev} test={room.Test} clientCombat={Wire.Get(opts, "clientCombat")}");
            // 测试房间（`room.create.test`）：普通房间的 opts 不多这个键。
            if (room.Test) opts["test"] = true;
            // 「全量模拟」：跳过草拟、无限回合、空波次（只有测试房可能带这个键）。
            if (room.Dev) opts["dev"] = true;
            // 「不限时」（`room.soloUnlimited`）：默认对局的 opts 不多这个键。
            if (room.Mode == "solo" && room.SoloUnlimited) opts["soloUnlimited"] = true;
            // 原生 mod 的 kit（`workshopKits` → MatchBattleOpts 复制成 `opts["kits"]`）：只有带 C# mod 的房间才有。
            if (room.NativeKits != null && room.NativeKits.Count > 0) opts["workshopKits"] = room.NativeKits;
            // content / enemy 注册折成的战场安装器：与包自带的 `battleInstallers` 同一条路径。
            if (room.NativeInstallers != null && room.NativeInstallers.Count > 0)
                opts["battleInstallers"] = room.NativeInstallers;
            // 内容集声明的交互窗口（PLUGIN API v2）：原版由对局宿主注入（`match/host/entry.js`），本服务器把对局跑在
            // 进程内，所以由大厅把 `set.offers` 交给引擎；没有窗口的房间不多这个键。
            if (room.Modded && Wire.Get(room.Content, "cs") is string offerCs
                && _contents?.Get(offerCs)?.Offers is List<object> offerList && offerList.Count > 0)
                opts["offers"] = offerList;

            try
            {
                if (prepRegistry != null)
                {
                    // 原生 mod 的 `sp.meta.register`：原版是进程级 extension meta（内置 + 内容之后、DSL 之前注册）；
                    // 本端口按房间注入 —— 只有选了该插件的房间才带这些处理器（处理器属主供预算 / 错误归因）。
                    if (room.NativeMetas != null)
                        foreach (var meta in room.NativeMetas)
                            prepRegistry.RegisterOwned(meta.Key, meta.Handler, meta.PluginId);
                    prepDslKeys = MatchPrepDsl.Install(prepRegistry, roomData);
                    opts["registry"] = prepRegistry;
                }
                match = new MatchSession(opts, roomData);
                // `grantPrepDsl` 在 `super()` 之后跑（原版 ContentMatch 的构造函数）。
                MatchPrepDsl.Grant(match, prepDslKeys);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[match] construction failed: " + e);
                scheduler.Dispose();
                lock (room.Gate) room.Starting = false;
                lock (_gate) ResetAiTakeover(room);
                BroadcastRoom(room, RoomState(room));
                BroadcastRoom(room, new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = "match failed to start" });
                return;
            }

            lock (room.Gate)
            {
                room.Match = match;
                room.MatchKey = matchKey;
                room.Scheduler = scheduler;
                room.Starting = false;
                room.MatchCount++;
            }
            BroadcastRoom(room, RoomState(room));
            Console.WriteLine($"[match] {room.Code} started ({room.Mode}/{room.Difficulty}, {seats.Count} seats)");

            lock (room.Gate)
            {
                try { match.Platform.Start(); }
                catch (Exception e) { Console.Error.WriteLine("[match] start failed: " + e); }
            }
        }

        /// <summary>
        /// 账号中心战绩：对局结束时给每个入座的账号写一条结算摘要（测试房 / 全量模拟不记）。
        /// 自己的那一行保留整份结算行（干员阵容、盟约、统计），队友只留摘要。
        /// </summary>
        void RecordMatchForAccounts(Room room, Dictionary<string, object> summary)
        {
            if (_accounts == null || summary == null) return;
            if (room.Test || room.Dev) return;
            if (Wire.Get(summary, "test") is bool testFlag && testFlag) return;
            var seatsByAccount = new List<(string accountId, string playerId)>();
            lock (_gate)
            {
                foreach (var seat in room.Seats)
                {
                    if (seat == null || seat.IsBot) continue;
                    string accountId = seat.AccountId;
                    if (string.IsNullOrEmpty(accountId) && _sessionById.TryGetValue(seat.PlayerId, out var sess))
                        accountId = sess?.AccountId;
                    if (!string.IsNullOrEmpty(accountId)) seatsByAccount.Add((accountId, seat.PlayerId));
                }
            }
            if (seatsByAccount.Count == 0) return;
            var rowByPid = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var compactPlayers = new List<object>();
            if (Wire.Get(summary, "players") is List<object> rows)
            {
                foreach (var raw in rows)
                {
                    if (!(raw is Dictionary<string, object> row)) continue;
                    string pid = Wire.Str(Wire.Get(row, "playerId"));
                    if (pid != null) rowByPid[pid] = row;
                    compactPlayers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = Wire.Get(row, "name"),
                        ["isBot"] = Wire.Get(row, "isBot") is bool b && b,
                        ["seat"] = Wire.Get(row, "seat"),
                        ["victory"] = Wire.Get(row, "victory"),
                        ["roundsPassed"] = Wire.Get(row, "roundsPassed"),
                        ["bandId"] = Wire.Get(row, "bandId"),
                    });
                }
            }
            double now = NowMs();
            foreach (var (accountId, playerId) in seatsByAccount)
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "r_" + Guid.NewGuid().ToString("N").Substring(0, 16),
                    ["at"] = now,
                    ["code"] = room.Code,
                    ["mode"] = room.Mode,
                    ["modeId"] = Wire.Get(summary, "modeId"),
                    ["difficulty"] = Wire.Get(summary, "difficulty"),
                    ["version"] = room.Version,
                    ["victory"] = Wire.Get(summary, "victory"),
                    ["roundsPassed"] = Wire.Get(summary, "roundsPassed"),
                    ["hiddenCleared"] = Wire.Get(summary, "hiddenCleared"),
                    ["reason"] = Wire.Get(summary, "reason"),
                    ["durationMs"] = Wire.Get(summary, "durationMs"),
                    ["players"] = compactPlayers,
                };
                if (rowByPid.TryGetValue(playerId, out var own)) rec["self"] = own;
                try { _accounts.AddRecord(accountId, rec); }
                catch (Exception e) { Console.Error.WriteLine("[accounts] record failed: " + e.Message); }
            }
        }

        void OnMatchEnd(Room room, Dictionary<string, object> summary)
        {
            lock (room.Gate)
            {
                room.Match = null;
                room.MatchKey = null;
                room.Starting = false;
            }
            try { RecordMatchForAccounts(room, summary); }
            catch (Exception e) { Console.Error.WriteLine("[accounts] record match: " + e.Message); }
            Console.WriteLine("[match] " + room.Code + " ended: " + Wire.Stringify(summary ?? new Dictionary<string, object>()));

            bool noHumans;
            lock (_gate)
            {
                // 对局结束：在飞的接管投票全部作废（`lobby.js onMatchEnd` 的 resetAiTakeover）。
                ResetAiTakeover(room);
                // The result replay the room still owes every seated human: the last full public + that player's
                // m.result (the shared one is the fallback, exactly like server/lobby.js buildReplay).
                room.ReplayPublic = room.LastPublic;
                room.ReplayFrames.Clear();
                room.ReplayPending.Clear();
                foreach (var seat in room.Seats)
                {
                    if (seat == null || seat.IsBot || seat.Left) continue;
                    var frame = room.Results.TryGetValue(seat.PlayerId, out var own) ? own : room.SharedResult;
                    if (frame == null) continue;
                    room.ReplayFrames[seat.PlayerId] = frame;
                    room.ReplayPending.Add(seat.PlayerId);
                }
                room.Results.Clear();
                room.SharedResult = null;

                // A match ended: seats whose player left during it are freed now (JS onMatchEnd clears `left` seats).
                for (int i = 0; i < room.Seats.Length; i++)
                    if (room.Seats[i] != null && room.Seats[i].Left) room.Seats[i] = null;
                noHumans = !room.Seats.Any(s => s != null && !s.IsBot);
            }
            if (noHumans)
            {
                Action dispose;
                lock (_gate) dispose = DisposeRoomLocked(room, "empty", null);
                dispose?.Invoke();
                return;
            }

            BroadcastRoom(room, RoomState(room));
            // 对局中变过的插件：房主现在可以「重新应用」了（`lobby.js onMatchEnd` 与 `broadcastState` 同一位置）。
            lock (_gate)
                if (room.PluginsChanged != null) TellPluginsChangedLocked(room);
            _pump.Post(() =>
            {
                lock (room.Gate)
                {
                    try { room.Scheduler?.Dispose(); } catch { /* ignore */ }
                    room.Scheduler = null;
                }
            });
        }

        Action JoinRoom(Peer peer, Dictionary<string, object> msg)
        {
            string code = NormalizeCode(Wire.Str(Wire.Get(msg, "code")));
            if (code == null || !_rooms.TryGetValue(code, out var room))
            {
                ReplyError(peer, msg, "ROOM_NOT_FOUND");
                return null;
            }
            // 测试房间要客人明确认过（`testAck: true`），否则 `TEST_CONFIRM`（`lobby.js join`）。
            if (room.Test && !(Wire.Get(msg, "testAck") is bool ack && ack))
            {
                ReplyError(peer, msg, "TEST_CONFIRM");
                return null;
            }
            var cur = peer.Room;
            if (cur == room && SeatOf(room, peer.PlayerId) is { Left: false })
            {
                ReplyOk(peer, msg);
                // 幂等的重复 join：单单播给请求者，并带上助战目录（`lobby.js sendState`）。
                peer.Send(StateFor(room));
                return null;
            }
            if (cur != null && cur.Match != null)
            {
                ReplyError(peer, msg, "ROOM_STARTED", "leave your running match first");
                return null;
            }
            if (room.Match != null) { ReplyError(peer, msg, "ROOM_STARTED"); return null; }
            if (room.Mode == "solo") { ReplyError(peer, msg, "ROOM_FULL", "solo room"); return null; }

            int index = FindFreeSeat(room);
            if (index < 0) { ReplyError(peer, msg, "ROOM_FULL"); return null; }

            Action after = null;
            if (cur != null)
            {
                if (cur == room) RemoveSpectatorEntry(room, peer.PlayerId);
                else after = RemoveMemberLocked(cur, peer.PlayerId);
            }
            if (room.Disposed) { ReplyError(peer, msg, "ROOM_NOT_FOUND"); return after; }

            string joinError = JoinSeatCore(peer, room);
            if (joinError != null) { ReplyError(peer, msg, joinError); return after; }
            ClearSessionNotice(peer.PlayerId);

            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
            Console.WriteLine($"[room] {room.Code} + {peer.Name} (seat {SeatOf(room, peer.PlayerId)?.Index})");
            return after;
        }

        /// <summary>Seats a human at the lowest free seat (the ordinary `room.join`; quick match uses it too).</summary>
        string JoinSeatCore(Peer peer, Room room)
        {
            if (room.Disposed) return "ROOM_NOT_FOUND";
            if (room.Match != null) return "ROOM_STARTED";
            int index = FindFreeSeat(room);
            if (index < 0) return "ROOM_FULL";
            // 真人坐下（含观战者转座位）：版本投票作废，提示先发给看到投票的成员
            if (room.VersionVote != null) VoidVersionVote(room, "members");
            room.Seats[index] = new Seat
            {
                Index = index,
                PlayerId = peer.PlayerId,
                Name = peer.Name,
                IsBot = false,
                Connected = true,
            };
            ApplySessionToSeat(SessionOf(peer.PlayerId), room.Seats[index]);
            peer.Room = room;
            if (string.IsNullOrEmpty(room.HostId)) room.HostId = peer.PlayerId;
            return null;
        }

        Action SpectateRoom(Peer peer, Dictionary<string, object> msg)
        {
            string code = NormalizeCode(Wire.Str(Wire.Get(msg, "code")));
            if (code == null || !_rooms.TryGetValue(code, out var room))
            {
                ReplyError(peer, msg, "ROOM_NOT_FOUND");
                return null;
            }
            // 测试房间要观战者也明确认过（`lobby.js spectate` 与 join 同一条）。
            if (room.Test && !(Wire.Get(msg, "testAck") is bool ack && ack))
            {
                ReplyError(peer, msg, "TEST_CONFIRM");
                return null;
            }

            var cur = peer.Room;
            if (cur == room)
            {
                if (SeatOf(room, peer.PlayerId) != null)
                {
                    ReplyError(peer, msg, "ALREADY", "seated as a player");
                    return null;
                }
                ReplyOk(peer, msg);
                // 幂等的重复 spectate：与 join 同一条，单单播 + 助战目录。
                peer.Send(StateFor(room));
                return null;
            }
            if (cur != null && cur.Match != null)
            {
                ReplyError(peer, msg, "ROOM_STARTED", "leave your running match first");
                return null;
            }
            if (room.Mode == "solo") { ReplyError(peer, msg, "ROOM_FULL", "solo room"); return null; }
            if (room.Spectators.Count >= room.MaxSpectators)
            {
                ReplyError(peer, msg, "ROOM_FULL", "no free spectator seat");
                return null;
            }

            Action after = cur != null ? RemoveMemberLocked(cur, peer.PlayerId) : null;
            if (room.Disposed) { ReplyError(peer, msg, "ROOM_NOT_FOUND"); return after; }

            room.Spectators.Add(new Spectator
            {
                PlayerId = peer.PlayerId,
                Name = peer.Name,
                Connected = true,
            });
            peer.Room = room;
            ClearSessionNotice(peer.PlayerId);

            ReplyOk(peer, msg);
            BroadcastRoom(room, RoomState(room));
            Console.WriteLine($"[room] {room.Code} + spectator {peer.Name}");

            if (room.Match != null)
            {
                string playerId = peer.PlayerId;
                var previous = after;
                after = () =>
                {
                    previous?.Invoke();
                    lock (room.Gate)
                    {
                        try { room.Match?.Watch.AddSpectator(playerId); }
                        catch (Exception e) { Console.Error.WriteLine("[match] addSpectator: " + e.Message); }
                    }
                };
            }
            return after;
        }

        Action KickMember(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }
            DropReplay(room, peer.PlayerId);

            // `lobby.js kick { seat, playerId }`：座位号与里面那个人都得对上 —— 一个停在旧 `room.state` 上的房主
            // 因此踢不到刚换进来的人（`seat changed hands`），也不会把 AI 当成玩家踢掉。
            int seatIndex = (int)Wire.Num(Wire.Get(msg, "seat"), -1);
            string targetId = Wire.Str(Wire.Get(msg, "playerId"));
            Seat seat = seatIndex >= 0 && seatIndex < room.Seats.Length ? room.Seats[seatIndex] : null;
            if (seat == null || seat.Left) { ReplyError(peer, msg, "BAD_TARGET", "seat holds no player"); return null; }
            if (targetId == null || seat.PlayerId != targetId)
            {
                ReplyError(peer, msg, "BAD_TARGET", "seat changed hands");
                return null;
            }
            if (seat.IsBot) { ReplyError(peer, msg, "BAD_TARGET", "seat holds an AI (room.removeBot)"); return null; }
            if (seat.PlayerId == peer.PlayerId) { ReplyError(peer, msg, "BAD_TARGET", "cannot kick yourself"); return null; }

            string name = seat.Name;
            var target = PeerOf(seat.PlayerId);
            var targetInfo = SessionOf(seat.PlayerId);
            // `lobby.js kick`：结果回放要在移出**之前**取；在线就现在发 `room.closed`，离线则留给下一次 resume
            // （与 grace 超时同一条路：先 `room.closed {kicked}`，再补发回放）。
            var replay = ReplayFrames(room, seat.PlayerId);
            Action after = RemoveMemberLocked(room, seat.PlayerId);
            if (target != null)
                target.Send(new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = "kicked" });
            else if (targetInfo != null)
            {
                targetInfo.Notice = "kicked";
                targetInfo.PendingResult = replay;
            }
            Console.WriteLine($"[room] {room.Code} {name} removed by the host");
            ReplyOk(peer, msg);
            return after;
        }

        Action RemoveSpectatorMember(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return null; }

            string targetId = Wire.Str(Wire.Get(msg, "playerId"));
            if (SpectatorOf(room, targetId) == null)
            {
                ReplyError(peer, msg, "BAD_TARGET", "not a spectator of this room");
                return null;
            }

            var target = PeerOf(targetId);
            var targetInfo = SessionOf(targetId);
            var replay = ReplayFrames(room, targetId);
            Action after = RemoveMemberLocked(room, targetId);
            if (target != null)
                target.Send(new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = "kicked" });
            else if (targetInfo != null)
            {
                targetInfo.Notice = "kicked";
                targetInfo.PendingResult = replay;
            }
            ReplyOk(peer, msg);
            return after;
        }

        Action LeaveRoom(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return null; }
            Action after = RemoveMemberLocked(room, peer.PlayerId);
            ReplyOk(peer, msg);
            return after;
        }

        /// <summary>
        /// `room.rerollSetup` / `room.cancelReroll`（`lobby.js rerollSetup`）：房主在 INFO_CHECK 发起 / 撤销
        /// **整局重抽**投票；单人房当场生效（服务端直接重抽），多人房等所有真人同意。
        /// </summary>
        void RerollSetup(Peer peer, Dictionary<string, object> msg, bool cancel)
        {
            var room = peer.Room;
            if (room == null) { ReplyError(peer, msg, "NOT_IN_ROOM"); return; }
            if (SpectatorOf(room, peer.PlayerId) != null) { ReplyError(peer, msg, "SPECTATOR"); return; }
            if (room.HostId != peer.PlayerId) { ReplyError(peer, msg, "NOT_HOST"); return; }

            Dictionary<string, object> res = null;
            lock (room.Gate)
            {
                var match = room.Match;
                if (match != null)
                {
                    res = cancel
                        ? match.CancelSetupReroll(peer.PlayerId, (int)Wire.Num(Wire.Get(msg, "voteId")))
                        : match.RequestSetupReroll(peer.PlayerId, (int)Wire.Num(Wire.Get(msg, "setupRevision")));
                }
            }
            if (res == null) { ReplyError(peer, msg, "WRONG_PHASE"); return; }
            ReplyResult(peer, msg, res);
        }

        /// <summary>
        /// The result replay after a reconnect / reload in a room whose match already ended: last full m.public plus
        /// this player's m.result (server/lobby.js replayFor).
        /// </summary>
        void SendReplay(Room room, Peer peer)
        {
            if (!room.ReplayPending.Contains(peer.PlayerId)) return;
            if (room.ReplayPublic != null) peer.Send(room.ReplayPublic);
            if (room.ReplayFrames.TryGetValue(peer.PlayerId, out var result) && result != null) peer.Send(result);
        }

        /// <summary>`lobby.js replayFor`：这一格结果回放要发的帧（共享的 `m.public` + 本人的 `m.result`）。
        /// 必须在移出房间（`dropReplay`）**之前**取；没有待补发的回放时返回 null。</summary>
        List<Dictionary<string, object>> ReplayFrames(Room room, string playerId)
        {
            if (playerId == null || !room.ReplayPending.Contains(playerId)) return null;
            var frames = new List<Dictionary<string, object>>();
            if (room.ReplayPublic != null) frames.Add(room.ReplayPublic);
            if (room.ReplayFrames.TryGetValue(playerId, out var result) && result != null) frames.Add(result);
            return frames;
        }

        /// <summary>The player moved on from the result screen (acted in the room): stop replaying it.</summary>
        void DropReplay(Room room, string playerId)
        {
            if (!room.ReplayPending.Remove(playerId)) return;
            room.ReplayFrames.Remove(playerId);
            if (room.ReplayPending.Count == 0)
            {
                room.ReplayPublic = null;
                room.ReplayFrames.Clear();
            }
        }

        /// <summary>
        /// Removes a player or spectator from a room (lobby state only). Returns the engine call to run *after* the
        /// lobby lock is released — match methods must never be called while `_gate` is held (their timers take the
        /// room gate and then `_gate`).
        /// </summary>
        Action RemoveMemberLocked(Room room, string playerId)
        {
            if (room.Disposed) return null;
            CancelGrace(playerId);

            int spectatorIndex = room.Spectators.FindIndex(s => s.PlayerId == playerId);
            if (spectatorIndex >= 0)
            {
                room.Spectators.RemoveAt(spectatorIndex);
                var spectatorPeer = PeerOf(playerId);
                if (spectatorPeer != null && spectatorPeer.Room == room) spectatorPeer.Room = null;
                BroadcastRoom(room, RoomState(room));
                if (room.Match != null)
                {
                    return () =>
                    {
                        lock (room.Gate)
                        {
                            try { room.Match?.Watch.RemoveSpectator(playerId); }
                            catch (Exception e) { Console.Error.WriteLine("[match] removeSpectator: " + e.Message); }
                        }
                    };
                }
                return null;
            }

            var seat = SeatOf(room, playerId);
            if (seat == null) return null;

            Action engine = null;
            if (room.Match != null)
            {
                seat.Connected = false;
                seat.Ready = false;
                seat.Left = true;
                engine = () =>
                {
                    lock (room.Gate)
                    {
                        try { room.Match?.Platform.OnLeave(playerId); }
                        catch (Exception e) { Console.Error.WriteLine("[match] onLeave: " + e.Message); }
                    }
                };
            }
            else
            {
                room.Seats[seat.Index] = null;
                // 一个真人座位被释放：版本投票作废
                if (room.VersionVote != null) VoidVersionVote(room, "members");
            }

            var peer = PeerOf(playerId);
            if (peer != null && peer.Room == room) peer.Room = null;

            if (room.HostId == playerId)
            {
                var next = room.Seats.FirstOrDefault(s => s != null && !s.IsBot && !s.Left && s.PlayerId != playerId);
                room.HostId = next?.PlayerId;
            }

            bool noHumans = !room.Seats.Any(s => s != null && !s.IsBot && !s.Left && s.PlayerId != playerId);
            if (noHumans) return DisposeRoomLocked(room, "empty", engine);

            BroadcastRoom(room, RoomState(room));
            return engine;
        }

        /// <summary>Deletes a room; spectators hear why (players already left for reason 'empty').</summary>
        Action DisposeRoomLocked(Room room, string reason, Action engine)
        {
            if (room.Disposed) return engine;
            room.Disposed = true;
            _rooms.Remove(room.Code);
            ResetAiTakeover(room);
            _peerRelay.Forget(room);
            // 这一房的视觉集 / 内容集不再被它持有（`lobby.js disposeRoom` 的 releaseContent）。
            ReleaseContent(room.Content);

            // `lobby.js disposeRoom`：观战者**总要**被告知房间为什么没了；断线的记在会话上，resume 时补发。
            foreach (var spectator in room.Spectators)
            {
                CancelGrace(spectator.PlayerId);
                var peer = PeerOf(spectator.PlayerId);
                if (peer != null)
                {
                    if (peer.Room == room) peer.Room = null;
                    peer.Send(new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = reason });
                }
                else
                {
                    var spectatorInfo = SessionOf(spectator.PlayerId);
                    if (spectatorInfo != null) spectatorInfo.Notice = reason;
                }
            }
            room.Spectators.Clear();

            for (int i = 0; i < room.Seats.Length; i++)
            {
                var seat = room.Seats[i];
                if (seat == null || seat.IsBot) continue;
                CancelGrace(seat.PlayerId);
                var peer = PeerOf(seat.PlayerId);
                if (peer != null && peer.Room == room) peer.Room = null;
                // 已经离场的人与「房间自然空掉」这两种情况不发 `room.closed`（与 JS 逐字相同）。
                if (seat.Left || reason == "empty") continue;
                if (peer != null)
                    peer.Send(new Dictionary<string, object> { ["t"] = "room.closed", ["reason"] = reason });
                else
                {
                    var seatInfo = SessionOf(seat.PlayerId);
                    if (seatInfo != null) seatInfo.Notice = reason;
                }
            }
            Array.Clear(room.Seats, 0, room.Seats.Length);

            var match = room.Match;
            room.Match = null;
            room.MatchKey = null;
            return () =>
            {
                engine?.Invoke();
                lock (room.Gate)
                {
                    try { match?.Platform.Dispose(); } catch { /* ignore */ }
                    try { room.Scheduler?.Dispose(); } catch { /* ignore */ }
                    room.Scheduler = null;
                }
            };
        }

        static void RemoveSpectatorEntry(Room room, string playerId)
        {
            int index = room.Spectators.FindIndex(s => s.PlayerId == playerId);
            if (index >= 0) room.Spectators.RemoveAt(index);
        }

        /// <summary>
        /// Disconnect grace (JS `startGrace`): a member keeps its seat for the reconnect window — 10 minutes, 24 hours
        /// for a solo run — then is removed for good. `SP_GRACE_MS` overrides the default (used by the smoke tests).
        /// </summary>
        void StartGrace(Room room, string playerId)
        {
            if (playerId == null) return;
            CancelGrace(playerId);
            int ms = GraceMs;
            Timer timer = null;
            timer = new Timer(_ => GraceExpired(room, playerId, timer), null, ms, Timeout.Infinite);
            _grace[playerId] = timer;
        }

        void CancelGrace(string playerId)
        {
            if (playerId == null) return;
            if (_grace.Remove(playerId, out var timer)) timer.Dispose();
        }

        void GraceExpired(Room room, string playerId, Timer timer)
        {
            Action after = null;
            lock (_gate)
            {
                // A reconnect may have replaced this timer in the meantime.
                if (!_grace.TryGetValue(playerId, out var current) || !ReferenceEquals(current, timer)) return;
                _grace.Remove(playerId);
                // `lobby.js startGrace` 的定时器回调：宽限期内开了局就不再按超时移除（座位交给对局与重连窗口）。
                if (room.Disposed || room.Match != null) return;
                var seat = SeatOf(room, playerId);
                var spectator = SpectatorOf(room, playerId);
                if (seat == null && spectator == null) return;
                if (seat != null && seat.Connected) return;
                if (spectator != null && spectator.Connected) return;
                // `lobby.js startGrace`：超时被移出的人在下次 resume 时先收 `room.closed {timeout}`，
                // 再补发断线前那一局的结果回放（回放必须在移除之前取 —— removeMember 会 dropReplay）。
                var info = SessionOf(playerId);
                var live = PeerOf(playerId);
                if (info != null && (live == null || ReferenceEquals(live.Room, room)))
                {
                    info.Notice = "timeout";
                    info.PendingResult = ReplayFrames(room, playerId);
                }
                after = RemoveMemberLocked(room, playerId);
                Console.WriteLine("[room] " + room.Code + " " + playerId + " grace expired");
            }
            after?.Invoke();
        }

        // ---------------------------------------------------------------------------------------------
        // session expiry (server/net.js SessionRegistry): disconnected sessions are purged after the window
        // ---------------------------------------------------------------------------------------------

        /// <summary>`net.js SessionRegistry.windowOf` / `isExpired`：会话自己的窗口只有比注册表更长时才生效。</summary>
        static bool SessionExpired(SessionInfo info, double now)
        {
            if (info.Connected || info.DisconnectedAt == null) return false;
            int window = Math.Max(ReconnectWindowMs, info.ResumeWindowMs ?? 0);
            return now - info.DisconnectedAt.Value > window;
        }

        /// <summary>`net.js SessionRegistry.evictOne`：会话表满时逐出最老的「离线且不在房间」的会话。</summary>
        bool EnsureSessionSlotLocked()
        {
            if (_sessions.Count < MaxSessions) return true;
            foreach (var entry in _sessions)
            {
                var info = entry.Value;
                if (info.Connected) continue;
                if (RoomOfPlayer(info.PlayerId) != null) continue;
                _sessions.Remove(entry.Key);
                _sessionById.Remove(info.PlayerId);
                return true;
            }
            return false;
        }

        /// <summary>这个 playerId 现在坐在哪间房（座位或观战位）；没有房间是 null。</summary>
        Room RoomOfPlayer(string playerId)
        {
            if (playerId == null) return null;
            foreach (var room in _rooms.Values)
                if (SeatOf(room, playerId) != null || SpectatorOf(room, playerId) != null) return room;
            return null;
        }

        /// <summary>
        /// `net.js Network.sweep` + `lobby.js onExpire`：断线超过窗口的会话从注册表逐出（token 作废），
        /// 通知与待补发回放一并丢掉，野排队列忘掉这个人，还占着的座位/观战位按永久离开移除。
        /// </summary>
        void SweepSessions()
        {
            List<Action> afters = null;
            lock (_gate)
            {
                double now = NowMs();
                // `net.js sweep`：认证桶也跟着回收（空闲超过一个重连窗口就丢），否则它自己就是一张会长大的表。
                if (_authBuckets.Count > 0)
                {
                    List<string> idle = null;
                    foreach (var entry in _authBuckets)
                        if (now - entry.Value.At > ReconnectWindowMs) (idle ??= new()).Add(entry.Key);
                    if (idle != null) foreach (var key in idle) _authBuckets.Remove(key);
                }
                List<KeyValuePair<string, SessionInfo>> expired = null;
                foreach (var entry in _sessions)
                {
                    if (SessionExpired(entry.Value, now)) (expired ??= new()).Add(entry);
                }
                if (expired == null) return;

                foreach (var entry in expired)
                {
                    var info = entry.Value;
                    _sessions.Remove(entry.Key);
                    _sessionById.Remove(info.PlayerId);
                    info.Notice = null;
                    info.PendingResult = null;
                    var room = RoomOfPlayer(info.PlayerId);
                    if (room == null) continue;
                    var after = RemoveMemberLocked(room, info.PlayerId);
                    if (after != null) (afters ??= new()).Add(after);
                }
            }
            if (afters != null) foreach (var after in afters) after();
        }

        // ---------------------------------------------------------------------------------------------
        // pre-match settings / in-match routing
        // ---------------------------------------------------------------------------------------------

        /// <summary>
        /// `room.loadout { entries, ops }`（`lobby.js loadout`）：整份按房间数据校验（未知 / 隐藏 / 精锐 id、非法技能或
        /// 模组……），通过的那一份存到会话与座位；对局已开始时再交给对局（相位门禁在对局那边）。**不在房间里也收** ——
        /// 大厅先选好、进房时 `humanSeat` 会带上（`roomOf` 为空只是没有座位可写）。
        /// </summary>
        Action ApplyLoadout(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            var data = RoomDataFor(room);
            var res = LoadoutModel.CheckLoadout(Wire.Get(msg, "entries"), id => ChessRecord(data, id));
            if (IsErrorResult(res)) { ReplyResult(peer, msg, res); return null; }
            // `opsCharIds`（shared/protocol.js cultivationCharIds）—— 不是皮肤那一张干员表。
            var ids = ProtocolExtras.CultivationCharIds(KitShared.Get(data, "chess"), KitShared.Get(data, "backups"));
            var resOps = LoadoutModel.CheckLoadoutOps(Wire.Get(msg, "ops"), id => ids.Contains(id),
                id => ProtocolExtras.CharPotentialChanges(data, id));
            if (IsErrorResult(resOps)) { ReplyResult(peer, msg, resOps); return null; }

            object loadout = res.TryGetValue("loadout", out var lv) ? lv : new Dictionary<string, object>(StringComparer.Ordinal);
            object ops = resOps.TryGetValue("ops", out var ov) ? ov : new Dictionary<string, object>(StringComparer.Ordinal);
            string cs = CsOf(room);
            var info = SessionOf(peer.PlayerId);
            if (info != null) { info.Loadout = loadout; info.Ops = ops; info.LoadoutCs = cs; }
            if (room == null) { ReplyOk(peer, msg); return null; }
            var seat = SeatOf(room, peer.PlayerId);
            if (seat != null) { seat.Loadout = loadout; seat.Ops = ops; seat.LoadoutCs = cs; }
            if (room.Match == null || seat == null) { ReplyOk(peer, msg); return null; }

            string playerId = peer.PlayerId;
            return () =>
            {
                Dictionary<string, object> matchRes;
                lock (room.Gate)
                {
                    matchRes = room.Match != null
                        ? room.Match.Platform.SetLoadout(playerId, loadout as Dictionary<string, object>, ops)
                        : new Dictionary<string, object> { ["error"] = "NOT_IN_ROOM" };
                }
                if (!IsErrorResult(matchRes) && seat != null) { seat.Loadout = loadout; seat.Ops = ops; }
                ReplyResult(peer, msg, matchRes);
            };
        }

        /// <summary>`room.skins { skins }`（`lobby.js skins`）：按本房干员表留下认识的 charId，其余丢掉；不认识的整套
        /// 结构才 `BAD_MSG bad skin selection`。皮肤只改外观 ⇒ 没有相位门禁，对局中直接交给对局。</summary>
        Action ApplySkins(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            var ids = ProtocolExtras.OperatorCharIds(RoomDataFor(room));
            var res = ProtocolExtras.CheckSkinSelection(Wire.Get(msg, "skins"), id => ids.Contains(id));
            if (IsErrorResult(res)) { ReplyResult(peer, msg, res); return null; }
            object skins = res.TryGetValue("skins", out var sv) ? sv : new Dictionary<string, object>(StringComparer.Ordinal);

            var info = SessionOf(peer.PlayerId);
            if (info != null) info.Skins = skins;
            if (room == null) { ReplyOk(peer, msg); return null; }
            var seat = SeatOf(room, peer.PlayerId);
            if (seat != null) seat.Skins = skins;
            if (room.Match == null || seat == null) { ReplyOk(peer, msg); return null; }

            string playerId = peer.PlayerId;
            return () =>
            {
                Dictionary<string, object> matchRes;
                lock (room.Gate)
                {
                    matchRes = room.Match != null
                        ? room.Match.Platform.SetSkins(playerId, skins)
                        : new Dictionary<string, object> { ["error"] = "NOT_IN_ROOM" };
                }
                if (!IsErrorResult(matchRes) && seat != null) seat.Skins = skins;
                ReplyResult(peer, msg, matchRes);
            };
        }

        /// <summary>`room.ownership { notOwned }`（`lobby.js ownership`）：只留可下掉的棋子（排序去重）并按结构校验；
        /// 对局已开始 ⇒ 存起来等下一局（`ROOM_STARTED`）。</summary>
        void ApplyOwnership(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            var res = OwnershipModel.CheckNotOwned(Wire.Get(msg, "notOwned"), id => ChessRecord(RoomDataFor(room), id));
            if (IsErrorResult(res)) { ReplyResult(peer, msg, res); return; }
            object list = res.TryGetValue("notOwned", out var nv) ? nv : new List<object>();
            string cs = CsOf(room);
            var info = SessionOf(peer.PlayerId);
            if (info != null) { info.NotOwned = list; info.NotOwnedCs = cs; }
            var seat = room != null ? SeatOf(room, peer.PlayerId) : null;
            if (seat != null) { seat.NotOwned = list; seat.NotOwnedCs = cs; }
            if (room != null && room.Match != null && seat != null)
            {
                ReplyError(peer, msg, "ROOM_STARTED", "stored for the next match");
                return;
            }
            ReplyOk(peer, msg);
        }

        /// <summary>`room.diy { picks }`（`lobby.js diy`）：按本房数据与自选池校验，留下的存会话与座位；对局中存起来等下一局。</summary>
        void ApplyDiy(Peer peer, Dictionary<string, object> msg)
        {
            var room = peer.Room;
            var data = RoomDataFor(room);
            var diyData = new DiyData
            {
                chess = data != null && data.TryGetValue("chess", out var cv) ? cv as Dictionary<string, object> : null,
                backups = data != null && data.TryGetValue("backups", out var bv) ? bv as Dictionary<string, object> : null,
            };
            var kitted = KittedFor(room).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var res = UiDiyModel.CheckDiyPicks(Wire.Get(msg, "picks"), diyData, id => kitted.Contains(id));
            if (IsErrorResult(res)) { ReplyResult(peer, msg, res); return; }
            object picks = res.TryGetValue("picks", out var pv) ? pv : new Dictionary<string, object>(StringComparer.Ordinal);
            string cs = CsOf(room);
            var info = SessionOf(peer.PlayerId);
            if (info != null) { info.Diy = picks; info.DiyCs = cs; }
            var seat = room != null ? SeatOf(room, peer.PlayerId) : null;
            if (seat != null) { seat.Diy = picks; seat.DiyCs = cs; }
            if (room != null && room.Match != null && seat != null)
            {
                ReplyError(peer, msg, "ROOM_STARTED", "stored for the next match");
                return;
            }
            ReplyOk(peer, msg);
        }

        /// <summary>`room.card { charId }`（名片干员，纯展示）：只接受本房内容里的干员；`''` = 清空；比赛中也接受。</summary>
        void ApplyCard(Peer peer, Dictionary<string, object> msg)
        {
            string id = Wire.Str(Wire.Get(msg, "charId")) ?? "";
            var room = peer.Room;
            if (id.Length > 0 && !ProtocolExtras.OperatorCharIds(RoomDataFor(room)).Contains(id))
            {
                ReplyError(peer, msg, "BAD_MSG", "unknown operator");
                return;
            }
            string card = id.Length > 0 ? id : null;
            var info = SessionOf(peer.PlayerId);
            if (info != null) info.Card = card;
            var seat = room != null ? SeatOf(room, peer.PlayerId) : null;
            if (seat != null && !Equals(seat.Card, card))
            {
                seat.Card = card;
                BroadcastRoom(room, RoomState(room));
            }
            ReplyOk(peer, msg);
        }

        void HandleGame(Peer peer, Dictionary<string, object> msg)
        {
            Room room;
            lock (_gate) room = peer.Room;
            if (room == null)
            {
                ReplyError(peer, msg, "NOT_IN_ROOM");
                return;
            }

            // `g.leave` is the lobby's: it frees the seat / spectator slot and tells the match (match onLeave).
            if (Wire.Str(Wire.Get(msg, "t")) == "g.leave")
            {
                Action after;
                lock (_gate)
                {
                    if (room.Match == null)
                    {
                        ReplyError(peer, msg, "WRONG_PHASE", "no running match");
                        return;
                    }
                    after = RemoveMemberLocked(room, peer.PlayerId);
                    ReplyOk(peer, msg);
                }
                after?.Invoke();
                return;
            }

            // `shared/testMode.js guardTestMessage`（JS 在 testTrace 的 handle 包装里做）：过大的 `g.test` 体
            // 在对局看到它之前换成 `{ t, cmd, oversize }`，审计日志因此不会留住原始载荷。回执仍按**原始**请求
            // 的 rid（守卫后的那一份不带 rid）。
            var request = msg;
            if (Wire.Str(Wire.Get(msg, "t")) == "g.test"
                && TestMode.GuardTestMessage(msg) is Dictionary<string, object> guarded)
                msg = guarded;

            Dictionary<string, object> res;
            bool reconciled = false;
            lock (room.Gate)
            {
                var match = room.Match;
                if (match == null) res = new Dictionary<string, object> { ["error"] = "NOT_IN_ROOM" };
                else res = match.Platform.Handle(peer.PlayerId, msg);
                // 任何 g.* / b.* 之后都复核接管票（`lobby.js handle` 的 afterReconcile）。
                lock (_gate) reconciled = ReconcileAiTakeover(room);
            }
            if (reconciled) BroadcastRoom(room, RoomState(room));
            ReplyResult(peer, request, res);
        }

        // ---------------------------------------------------------------------------------------------
        // frames
        // ---------------------------------------------------------------------------------------------

        /// <summary>`lobby.js sendState`：单播的 `room.state`（0.4 已无助战目录）。</summary>
        Dictionary<string, object> StateFor(Room room) => RoomState(room);

        Dictionary<string, object> RoomState(Room room)
        {
            var seats = new List<object>();
            var spectators = new List<object>();
            lock (_gate)
            {
                int cap = room.Seats.Length;
                for (int i = 0; i < cap; i++)
                {
                    var s = room.Seats[i];
                    if (s == null) { seats.Add(null); continue; }
                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seat"] = (double)s.Index,
                        ["playerId"] = s.PlayerId,
                        ["name"] = s.Name,
                        ["isBot"] = s.IsBot,
                        ["ready"] = s.Ready,
                        ["connected"] = s.Connected,
                    };
                    if (!s.IsBot && s.Card != null) entry["card"] = s.Card;
                    // 玩法插件房间：这一页加载并核对了本房内容集没有？（`lobby.js toState` 的同一条）
                    if (room.NeedsContent && !s.IsBot) entry["content"] = s.Content ?? "loading";
                    seats.Add(entry);
                }
                foreach (var spectator in room.Spectators)
                {
                    var spectatorEntry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = spectator.PlayerId,
                        ["name"] = spectator.Name,
                        ["connected"] = spectator.Connected,
                    };
                    if (room.NeedsContent) spectatorEntry["content"] = spectator.Content ?? "loading";
                    spectators.Add(spectatorEntry);
                }
            }

            var state = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "room.state",
                ["code"] = room.Code,
                ["hostId"] = room.HostId,
                ["mode"] = room.Mode,
                ["difficulty"] = room.Difficulty,
                ["aiPicksLast"] = room.AiPicksLast,
                ["inMatch"] = room.Match != null,
                ["seats"] = seats,
                ["spectators"] = spectators,
            };
            // 座位容量（`lobby.js toState`）：**只在 ≠ MAX_SEATS（4）时**带 —— 一个 4 座房的帧因此逐字节不变，
            // 客户端的 `normalizeSeats` 把缺席读成 4。
            // 测试房间：只在测试房里带这一格（普通房间的帧逐字节不变）。
            if (room.Test) state["test"] = true;
            // 「不限时」：只在开着时带（普通房间的帧逐字节不变）。
            if (room.SoloUnlimited) state["soloUnlimited"] = true;
            // 观战者接管 AI 座位（`lobby.js Room.state`）：未开启的房间不带这两格。
            if (room.AiTakeoverEnabled)
            {
                state["aiTakeoverEnabled"] = true;
                state["aiTakeoverVotes"] = room.AiTakeoverVotes;
            }
            // 打开着的版本投票（`lobby.js Room.state`）：默认房间不带这一格。
            if (room.VersionVote is RoomVersionVote vote)
            {
                double remaining = Math.Max(0, Math.Floor(vote.ExpiresAt - NowMs() + 0.5));
                state["versionVote"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = (double)vote.Id,
                    ["proposerId"] = vote.ProposerId,
                    ["version"] = vote.Version,
                    ["voters"] = vote.Voters.Cast<object>().ToList(),
                    ["agreed"] = vote.Voters.Where(vote.Agreed.Contains).Cast<object>().ToList(),
                    ["remainingMs"] = remaining,
                };
            }
            // 房间选中的视觉集（`lobby.js toState` 的 `content`）：vanilla 房间不带这一格（与从前逐字节相同）。
            if (room.Content != null) state["content"] = room.Content;
            // 另一官方版本（`lobby.js Room.state`）：默认 act2 的房间不带这两格（帧逐字节不变）。
            if (room.Version != OfficialVersions.DefaultVersion) state["version"] = room.Version;
            if (room.ModeId != null) state["modeId"] = room.ModeId;
            // 观战席数量（`lobby.js Room.state`）：默认 2 的房间不带这一格（帧逐字节不变）。
            if (room.MaxSpectators != Room.DefaultSpectators) state["maxSpectators"] = (double)room.MaxSpectators;
            return state;
        }

        bool SendTo(Room room, string playerId, Dictionary<string, object> frame)
        {
            if (playerId == null) return false;
            Peer peer;
            lock (_gate) _peersById.TryGetValue(playerId, out peer);
            // 没有会话的 AI 座位当作已送达（不产生掉帧）；被观战者接管的 `ai_*` 座位有会话，必须真的发出去。
            if (peer == null) return playerId.StartsWith("ai_", StringComparison.Ordinal);
            peer.Send(frame);
            return true;
        }

        /// <summary>
        /// `lobby.js broadcastRoom`：发给每个连着的成员。**返回 true = 至少一个人没收到**（已关 / 缓冲超限 / 掉帧）——
        /// 对局据此把下一帧 `m.public` 改成整帧（`match.markMembershipChanged()`，DESIGN §8.2 的增量帧自愈）。
        /// </summary>
        bool BroadcastRoom(Room room, Dictionary<string, object> frame)
        {
            var members = MemberSessions(room);
            _peerRelay.Sync(room, members);
            string type = frame != null ? Wire.Str(Wire.Get(frame, "t")) : null;
            // 对等转发（server/peerRelay.js）：中继位与就绪的接收方由它接管，其余仍走大厅的 fanout。
            HashSet<SessionInfo> routed = _peerRelay.Enabled && type == "m.public"
                ? _peerRelay.Broadcast(room, members, frame)
                : null;
            bool gap = false;
            foreach (var member in members)
            {
                if (routed != null && routed.Contains(member.Session)) continue;
                if (!member.Peer.Send(frame)) gap = true;
            }
            return gap;
        }

        void ReplyOk(Peer peer, Dictionary<string, object> req)
        {
            object rid = Wire.Get(req, "rid");
            if (rid == null) return;
            peer.Send(new Dictionary<string, object> { ["t"] = "ok", ["rid"] = rid });
        }

        /// <summary>`net.js`：处理器可带 `reply` 负载，合并进 `ok` 帧（0.4.1，plugins.preview）。</summary>
        void ReplyOk(Peer peer, Dictionary<string, object> req, Dictionary<string, object> reply)
        {
            object rid = Wire.Get(req, "rid");
            var frame = new Dictionary<string, object>(StringComparer.Ordinal);
            if (reply != null) foreach (var kv in reply) frame[kv.Key] = kv.Value;
            frame["t"] = "ok";
            if (rid != null) frame["rid"] = rid;
            peer.Send(frame);
        }

        void ReplyError(Peer peer, Dictionary<string, object> req, string code, string detail = null)
        {
            var frame = new Dictionary<string, object>
            {
                ["t"] = "error",
                ["code"] = code,
            };
            object rid = Wire.Get(req, "rid");
            if (rid != null) frame["rid"] = rid;
            if (!string.IsNullOrEmpty(detail)) frame["detail"] = detail;
            peer.Send(frame);
        }

        void ReplyResult(Peer peer, Dictionary<string, object> req, Dictionary<string, object> res)
        {
            if (res != null && res.TryGetValue("error", out var code))
            {
                ReplyError(peer, req, Convert.ToString(code), res.TryGetValue("detail", out var d) ? Convert.ToString(d) : null);
                return;
            }
            ReplyOk(peer, req);
        }

        // ---------------------------------------------------------------------------------------------
        // helpers
        // ---------------------------------------------------------------------------------------------

        static Seat SeatOf(Room room, string playerId)
        {
            if (playerId == null) return null;
            foreach (var s in room.Seats)
                if (s != null && s.PlayerId == playerId) return s;
            return null;
        }

        static int FindFreeSeat(Room room)
        {
            int cap = room.Seats.Length;
            for (int i = 0; i < cap; i++)
                if (room.Seats[i] == null) return i;
            return -1;
        }

        static Spectator SpectatorOf(Room room, string playerId)
            => playerId == null ? null : room.Spectators.Find(s => s.PlayerId == playerId);

        Peer PeerOf(string playerId)
        {
            if (playerId == null) return null;
            _peersById.TryGetValue(playerId, out var peer);
            return peer;
        }

        /// <summary>`net.js registry.byId`：按 playerId 找会话（断线未过期的会话仍然在）。</summary>
        SessionInfo SessionOf(string playerId)
        {
            if (playerId == null) return null;
            _sessionById.TryGetValue(playerId, out var info);
            return info;
        }

        /// <summary>`lobby.js` 的 create / join / spectate：再次进入房间时断线通知与待补发回放都作废。</summary>
        void ClearSessionNotice(string playerId)
        {
            var info = SessionOf(playerId);
            if (info == null) return;
            info.Notice = null;
            info.PendingResult = null;
        }

        /// <summary>`lobby.js dataFor(room)`：这一局的数据。</summary>
        Dictionary<string, object> RoomDataFor(Room room)
        {
            // `lobby.js dataFor`：玩法插件房间先用它内容集的合并数据（可能是某一官方版本基座上的集合）。
            if (room != null && room.Modded && Wire.Get(room.Content, "cs") is string cs)
            {
                var d = _contents?.DataOf(cs);
                if (d != null) return d;
            }
            // 非默认官方版本：这一版自己的 data/versions/<slug>/（`versions.data`）。
            if (room != null && room.Version != OfficialVersions.DefaultVersion)
            {
                var versionData = _versions?.Data(room.Version);
                if (versionData != null) return versionData;
            }
            return _data;
        }

        /// <summary>`lobby.js kittedFor`：内容集自己的自选干员表，否则原版 `KITTED_CHARS`。</summary>
        List<object> KittedFor(Room room)
        {
            if (room != null && room.Modded && Wire.Get(room.Content, "cs") is string cs)
            {
                var k = _contents?.KittedOf(cs);
                if (k != null) return k;
            }
            return Kitted.Values;
        }

        /// <summary>`lobby.js lookup('chess', id, data)` 的记录面。</summary>
        static Dictionary<string, object> ChessRecord(Dictionary<string, object> data, string id)
            => data != null ? ServerData.Lookup(data, "chess", id) as Dictionary<string, object> : null;

        static bool IsErrorResult(Dictionary<string, object> res)
            => res != null && res.ContainsKey("error");

        /// <summary>`lobby.js humanSeat`：会话上先选好的局外设置落到座位上（进房 / 建房时那一条路）。</summary>
        static void ApplySessionToSeat(SessionInfo info, Seat seat)
        {
            if (info == null || seat == null) return;
            seat.Loadout = info.Loadout;
            seat.Ops = info.Ops;
            seat.LoadoutCs = info.LoadoutCs;
            seat.NotOwned = info.NotOwned;
            seat.NotOwnedCs = info.NotOwnedCs;
            seat.Diy = info.Diy;
            seat.DiyCs = info.DiyCs;
            seat.Skins = info.Skins;
            seat.Card = info.Card;
        }

        /// <summary>房间表里满足谓词的房间数（`lobby.js countRooms`）。</summary>
        int CountRooms(Func<Room, bool> pred)
        {
            int n = 0;
            foreach (var room in _rooms.Values) if (pred(room)) n++;
            return n;
        }

        /// <summary>`lobby.js limitWarn`：每网络限流的拒绝对日志最多每 10 秒一行（其余只计数）。</summary>
        void LimitWarn(string text)
        {
            double now = NowMs();
            if (now - _limitLogAt < 10_000) { _limitLogSuppressed++; return; }
            string more = _limitLogSuppressed > 0 ? " (+" + _limitLogSuppressed + " similar refusals)" : "";
            _limitLogAt = now;
            _limitLogSuppressed = 0;
            Console.Error.WriteLine("[lobby] " + text + more);
        }

        /// <summary>`room.join` / `room.spectate` take a 4-character room code (normalised like the lobby).</summary>
        static string NormalizeCode(string code)
        {
            string norm = (code ?? "").Trim().ToUpperInvariant();
            return norm.Length == 4 ? norm : null;
        }

        Dictionary<string, object> SeatOptions(Seat s, Room room)
        {
            // 在别的内容里核对过的设置，按这一房的数据再过滤一次（`lobby.js seatSettings`；机器人不带设置）。
            var own = s.IsBot ? null : SeatSettings(room, s, RoomDataFor(room));
            var opts = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seat"] = (double)s.Index,
                ["playerId"] = s.PlayerId,
                ["name"] = s.Name,
                ["isBot"] = s.IsBot,
                ["connected"] = true,
                ["loadout"] = own != null ? own["loadout"] : null,
                ["ops"] = own != null ? own["ops"] : null,
                ["notOwned"] = own != null ? own["notOwned"] : null,
                ["diy"] = own != null ? own["diy"] : null,
                ["skins"] = own != null ? own["skins"] : null,
            };
            return opts;
        }

        /// <summary>`lobby.js csOf(room)`：一份设置是按哪一份内容核对的（这一房的内容集，否则服务器原版）。</summary>
        /// <summary>`lobby.js UNVERIFIED_CS`：页面还没核对房间内容时发来的设置戳（一律按不认识处理）。</summary>
        const string UnverifiedCs = "unverified";

        string CsOf(Room room) => Wire.Get(room?.Content, "cs") as string ?? _content?.Cs;

        /// <summary>
        /// `lobby.js dataOfCs(cs)`：一份设置当初是按哪份数据核对的 —— 服务器 vanilla / 某官方版本 / 某内容集；
        /// 不认识（未核对的戳）返回 null。
        /// </summary>
        Dictionary<string, object> DataOfCs(string cs)
        {
            if (string.IsNullOrEmpty(cs) || cs == UnverifiedCs) return null;
            if (_content != null && cs == _content.Cs) return _data;
            string versionId = _versions?.IdOfCs(cs);
            if (versionId != null)
            {
                var d = _versions.Data(versionId);
                if (d != null) return d;
            }
            return _contents?.DataOf(cs);
        }

        /// <summary>
        /// `lobby.js seatSettings`：一份设置是在**别的内容**里核对的时候，按这一房的 `data` 再过滤一次 —— 这房不认识的
        /// id 丢掉、其余留下（从不因为一条不认识就整份拒绝）。皮肤本来就只按干员表过滤（skinId 住在视觉覆盖层里）。
        /// </summary>
        Dictionary<string, object> SeatSettings(Room room, Seat s, Dictionary<string, object> data)
        {
            string cs = CsOf(room);
            bool versioned = room.Version != OfficialVersions.DefaultVersion;
            bool Other(string checkedCs)
                => !string.IsNullOrEmpty(cs) && (checkedCs ?? _content?.Cs ?? null) != cs;
            object loadout = s.Loadout, ops = s.Ops, notOwned = s.NotOwned, diy = s.Diy, skins = null;
            Dictionary<string, object> ChessOf(string id) => ChessRecord(data, id);
            // 同一枚 chess id 在两份数据里是不是同一位干员（版本之间 id 复用，charId 才是身份）。
            bool SameOperator(Dictionary<string, object> from, string id)
            {
                if (from == null) return true;
                var to = ChessRecord(data, id);
                if (to == null || Wire.Get(to, "charId") == null) return false;
                return Equals(Wire.Get(ChessRecord(from, id), "charId"), Wire.Get(to, "charId"));
            }

            if (loadout != null && Other(s.LoadoutCs))
            {
                var from = DataOfCs(s.LoadoutCs ?? _content?.Cs);
                var keep = new Dictionary<string, object>(StringComparer.Ordinal);
                if (from != null || !versioned)
                    foreach (var kv in (Dictionary<string, object>)loadout)
                    {
                        if (!SameOperator(from, kv.Key)) continue;
                        if (!(kv.Value is Dictionary<string, object> e)) continue;
                        var one = new Dictionary<string, object>(StringComparer.Ordinal) { ["skill"] = KitShared.Get(e, "skill") };
                        var module = KitShared.Get(e, "module");
                        if (module != null) one["module"] = module;
                        var entries = new Dictionary<string, object>(StringComparer.Ordinal) { [kv.Key] = one };
                        var r = LoadoutModel.CheckLoadout(entries, ChessOf);
                        if (r != null && !IsErrorResult(r) && KitShared.Get(r, "loadout") is Dictionary<string, object> got
                            && got.TryGetValue(kv.Key, out var kept))
                            keep[kv.Key] = kept;
                    }
                loadout = keep;
                var ids = ProtocolExtras.CultivationCharIds(KitShared.Get(data, "chess"), KitShared.Get(data, "backups"));
                var keepOps = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)ops ?? new Dictionary<string, object>(StringComparer.Ordinal))
                {
                    if (!(kv.Value is Dictionary<string, object> e)) continue;
                    // 潜能对这名干员没有可见变化（插件 `char_x_` 没有曲线）时只留练度 —— 与页面 sanitizeOps 同一条。
                    var one = ProtocolExtras.CharPotentialChanges(data, kv.Key) == false
                        ? KitShared.M("cultivate", KitShared.Get(e, "cultivate"))
                        : KitShared.M("potential", KitShared.Get(e, "potential"), "cultivate", KitShared.Get(e, "cultivate"));
                    var entries = KitShared.M(kv.Key, one);
                    var r = LoadoutModel.CheckLoadoutOps(entries, id => ids.Contains(id),
                        id => ProtocolExtras.CharPotentialChanges(data, id));
                    if (r != null && !IsErrorResult(r) && KitShared.Get(r, "ops") is Dictionary<string, object> got
                        && got.TryGetValue(kv.Key, out var kept))
                        keepOps[kv.Key] = kept;
                }
                ops = keepOps;
            }
            if (notOwned != null && Other(s.NotOwnedCs))
            {
                var from = DataOfCs(s.NotOwnedCs ?? _content?.Cs);
                if (from == null && versioned) notOwned = null;
                else
                {
                    var filtered = ((List<object>)notOwned).Where(id => SameOperator(from, id as string)).ToList();
                    var r = OwnershipModel.CheckNotOwned(filtered, ChessOf);
                    notOwned = r != null && !IsErrorResult(r) && r.TryGetValue("notOwned", out var kept) ? kept : null;
                }
            }
            if (diy != null && Other(s.DiyCs))
            {
                var diyData = new DiyData
                {
                    chess = KitShared.Get(data, "chess") as Dictionary<string, object>,
                    backups = KitShared.Get(data, "backups") as Dictionary<string, object>,
                };
                var kitted = KittedFor(room).OfType<string>().ToHashSet(StringComparer.Ordinal);
                var r = UiDiyModel.CheckDiyPicks(diy, diyData, id => kitted.Contains(id));
                diy = r != null && !IsErrorResult(r) && r.TryGetValue("picks", out var kept) ? kept : null;
            }
            if (s.Skins is Dictionary<string, object> skinMap)
            {
                var ids = ProtocolExtras.OperatorCharIds(data);
                var r = ProtocolExtras.CheckSkinSelection(skinMap, id => ids.Contains(id));
                if (r != null && !IsErrorResult(r))
                    skins = r.TryGetValue("skins", out var kept) ? kept : new Dictionary<string, object>(StringComparer.Ordinal);
            }
            return KitShared.M("loadout", loadout, "ops", ops, "notOwned", notOwned, "diy", diy, "skins", skins);
        }

        string NewCode()
        {
            // 与 `server/lobby.js` 的 `CODE_ALPHABET` 一致：**只有字母**、去掉易混的 I / O。
            // （`server/matchRecords.js` 的房间号判据是 `^[A-HJ-NP-Z]{4}$`，带数字的房间号会被战绩静默丢掉。）
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            var chars = new char[4];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = alphabet[Random.Shared.Next(alphabet.Length)];
            return new string(chars);
        }

        static string NewToken() => Guid.NewGuid().ToString("N");

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        internal static Dictionary<string, object> LoadData(string appDir)
        {
            string dir = Path.Combine(appDir, "data");
            string[] names =
            {
                "enemies", "stages", "waves", "factions", "config", "bosses", "bands", "bonds",
                "chess", "items", "tokens", "garrisons", "choices", "backups",
                // 原版 `loadData(dir)` 是把 data/*.json 全读进来的：效果文本（机变卡 / 策略卡）与结算评语覆盖也在这两份里。
                "effects", "tuning",
            };
            var data = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var name in names)
            {
                string file = Path.Combine(dir, name + ".json");
                if (!File.Exists(file))
                {
                    Console.Error.WriteLine("[server] missing data file: " + file);
                    continue;
                }
                data[name] = Json.Parse(File.ReadAllText(file));
            }
            return data;
        }
    }
}


