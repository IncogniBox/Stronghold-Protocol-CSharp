using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;

namespace Stronghold.Server
{
    /// <summary>One WebSocket connection. Frames are queued so timer threads never touch the socket concurrently.</summary>
    internal sealed class Peer
    {
        /// <summary>`server/http/websocket.js WS_MAX_PAYLOAD`：一条消息（含分片累计）的上限 64 KiB；
        /// 超过时按 `ws` 库的做法用 1009（message too big）关掉连接。</summary>
        const int MaxPayloadBytes = 64 * 1024;
        /// <summary>net.js `snapDropBytes`：拥塞时跳过可丢的 `b.snap`。</summary>
        const long SnapDropBytes = 1L << 20;
        /// <summary>net.js `hardBufferBytes`：发送队列超过这个量就断开。</summary>
        const long HardBufferBytes = 16L << 20;

        readonly WebSocket _ws;
        readonly Channel<string> _outbox = Channel.CreateUnbounded<string>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        readonly Task _writer;
        readonly object _closeGate = new object();
        readonly TokenBucket _bucket = new TokenBucket(40, 40);
        readonly TokenBucket _heavyBucket = new TokenBucket(2, 6);
        long _queuedBytes;
        double _dropWindowAt;
        int _drops;
        bool _closed;
        volatile bool _loopDone;
        int _closeCode;
        string _closeReason;

        /// <summary>请求关闭：由接收循环在下一条消息后退出，再由 AcceptAsync 统一走关闭握手（避免并发 Receive）。</summary>
        public void RequestClose(int code, string reason)
        {
            if (_closeCode == 0)
            {
                _closeCode = code;
                _closeReason = reason;
            }
        }

        public bool CloseRequested => _closeCode != 0;

        /// <summary>`net.js network.close` 的 1 秒兜底：关闭帧来不及握手时直接终止 socket。</summary>
        public void Abort()
        {
            try { _ws.Abort(); } catch { /* 已经断了 */ }
        }

        public (int code, string reason) CloseInfo => (_closeCode, _closeReason);

        public string PlayerId;
        public string Token;
        public string Name;
        /// <summary>对端地址（`net.js session.addr`；`session.local` 由它推出）。</summary>
        public string Address;
        /// <summary>`net.js conn.key`：每网络限流键（IPv4 或 IPv6 /64；本地端无转发头时是 null = 不限）。</summary>
        public string LimitKey;
        /// <summary>`net.js session.local`：回环 / 私网地址（开发者功能只认这一格）。</summary>
        public bool Local => Lobby.IsLocalIp(Address);
        /// <summary>`server/stateTransport.js`：这条连接的状态增量基线（hello 协商后才启用）。</summary>
        public readonly StateTransport Delta = new StateTransport();
        Room _room;
        public Room Room
        {
            get => _room;
            set { _room = value; Delta.SetRoom(value?.Code); }
        }
        /// <summary>`hello` 是否已经到达（hello timeout 用）。</summary>
        public volatile bool HelloDone;
        /// <summary>`server/http/traffic.js`：这条 socket 的收发计数（`/healthz?traffic=1`）。</summary>
        public Traffic Traffic;
        /// <summary>`net.js conn.session`：这条连接已经确认的那条会话（`hello` 重复发时不再要口令）。</summary>
        public Lobby.SessionInfo Session;
        /// <summary>`net.js`：这条连接的输出与限流。</summary>

        public Peer(WebSocket ws)
        {
            _ws = ws;
            _writer = Task.Run(WriterLoopAsync);
        }

        public bool IsClosed
        {
            get { lock (_closeGate) return _closed; }
        }

        /// <summary>主令牌桶：40 msg/s，burst 40。</summary>
        public bool TakeToken() => _bucket.Take(NowMs());

        /// <summary>重请求桶：g.watch / g.publicFull / room.loadout … 2/s，burst 6。</summary>
        public bool TakeHeavy() => _heavyBucket.Take(NowMs());

        /// <summary>一次限流命中；一秒内超过 400 次就按滥用断开（1008）。</summary>
        public bool NoteRateDrop()
        {
            double now = NowMs();
            if (now - _dropWindowAt > 1000)
            {
                _dropWindowAt = now;
                _drops = 0;
            }
            return ++_drops > 400;
        }

        /// <summary>
        /// 发一帧；**返回 false = 这一帧没有被这条 socket 收下**（已关、缓冲超限被断开、或 `b.snap` 在软上限上被丢）。
        /// `lobby.js broadcastRoom` 的 `sent / dropped` 用同一个判据：漏掉一帧的人会落后于增量 `m.public` 的基线。
        /// </summary>
        public bool Send(object frame)
        {
            if (IsClosed) return false;
            string text = Wire.Stringify(frame);
            Action commit = null;
            if (frame is Dictionary<string, object> stateFrame)
                text = Delta.Prepare(stateFrame, text, out commit);
            long queued = Interlocked.Read(ref _queuedBytes);
            if (queued > HardBufferBytes)
            {
                RequestClose(1008, "backpressure");
                return false;
            }
            bool droppable = frame is Dictionary<string, object> dict &&
                             Wire.Str(Wire.Get(dict, "t")) == "b.snap";
            if (droppable && queued > SnapDropBytes) return false;

            int bytes = Encoding.UTF8.GetByteCount(text);
            Traffic?.WsSent(bytes);
            Interlocked.Add(ref _queuedBytes, bytes);
            if (!_outbox.Writer.TryWrite(text))
            {
                Interlocked.Add(ref _queuedBytes, -bytes);
                return false;
            }
            commit?.Invoke();
            return true;
        }

        static double NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        async Task WriterLoopAsync()
        {
            try
            {
                await foreach (var text in _outbox.Reader.ReadAllAsync())
                {
                    int bytes = Encoding.UTF8.GetByteCount(text);
                    try
                    {
                        if (_ws.State != WebSocketState.Open) break;
                        await _ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);
                    }
                    finally
                    {
                        Interlocked.Add(ref _queuedBytes, -bytes);
                    }
                }
            }
            catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException || e is OperationCanceledException)
            {
                // The socket went away; the receive loop will clean the session up.
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[ws] send failed: " + e.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _queuedBytes, 0);
            }
        }

        public async Task ReceiveLoopAsync(Func<Peer, string, Task> onText)
        {
            var buffer = new byte[64 * 1024];
            using var payload = new MemoryStream();
            try
            {
                while (_ws.State == WebSocketState.Open)
                {
                    var result = await _ws.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    if (result.MessageType != WebSocketMessageType.Text) continue;
                    payload.Write(buffer, 0, result.Count);
                    if (payload.Length > MaxPayloadBytes)
                    {
                        // 与 `ws` 的 `maxPayload` 同一条：超限不是「丢掉这条消息继续」，而是 1009 关闭。
                        RequestClose(1009, "Max payload size exceeded");
                        break;
                    }
                    if (!result.EndOfMessage) continue;
                    string text = Encoding.UTF8.GetString(payload.GetBuffer(), 0, (int)payload.Length);
                    Traffic?.WsReceived(payload.Length);
                    payload.SetLength(0);
                    await onText(this, text);
                    if (CloseRequested) break;
                }
            }
            catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException || e is OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[ws] receive failed: " + e.Message);
            }
            finally
            {
                _loopDone = true;
                _outbox.Writer.TryComplete();
            }
        }

        public async Task CloseAsync(int code, string reason)
        {
            lock (_closeGate)
            {
                if (_closed) return;
                _closed = true;
            }
            _outbox.Writer.TryComplete();
            // Let queued frames (e.g. the RATE errors that preceded a 1008 close) go out before the close frame.
            try { await Task.WhenAny(_writer, Task.Delay(1000)); } catch { /* ignore */ }
            try
            {
                if (_ws.State == WebSocketState.Open)
                    await _ws.CloseOutputAsync((WebSocketCloseStatus)code, reason, CancellationToken.None);
            }
            catch
            {
                // ignore
            }

            // Drain inbound once the receive loop is gone: closing with unread data resets the TCP stream, and the
            // peer then sees 1006 instead of our close code (the flood test caught this).
            if (_loopDone)
            {
                try
                {
                    using var cts = new CancellationTokenSource(1000);
                    var drain = new byte[64 * 1024];
                    while (_ws.State == WebSocketState.CloseSent || _ws.State == WebSocketState.Open)
                    {
                        var result = await _ws.ReceiveAsync(drain, cts.Token);
                        if (result.MessageType == WebSocketMessageType.Close) break;
                    }
                }
                catch
                {
                    // timeout / socket gone
                }
            }
        }
    }

    /// <summary>net.js `TokenBucket`：容量 `burst`，按 `ratePerSec` 连续补充；每条连接一个。</summary>
    internal sealed class TokenBucket
    {
        readonly double _rate;
        readonly double _burst;
        double _tokens;
        double _at;

        public TokenBucket(double ratePerSec, double burst)
        {
            _rate = ratePerSec / 1000.0;
            _burst = burst;
            _tokens = burst;
            _at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        /// <summary>最后一次取用（毫秒）：HTTP 只读路由用它回收空闲桶（`routes.js` 的 `RECORDS_BUCKET_IDLE_MS`）。</summary>
        public double At => _at;

        public bool Take(double now)
        {
            double dt = Math.Max(0, now - _at);
            _at = now;
            _tokens = Math.Min(_burst, _tokens + dt * _rate);
            if (_tokens >= 1)
            {
                _tokens -= 1;
                return true;
            }
            return false;
        }
    }

    /// <summary>One room. All engine calls for this room run under <see cref="Gate"/>.</summary>
    internal sealed class Room
    {
        /// <summary>`shared/constants.js MAX_SEATS`：上游固定 4 座（0.4 已无逐房 seatCap）。</summary>
        public static readonly int MaxSeatCap = 4;
        /// <summary>`shared/constants.js MAX_SPECTATORS`（默认 2）；`SP_MAX_SPECTATORS` 在 1–8 内覆盖。</summary>
        public const int DefaultSpectators = 2;
        /// <summary>`room.maxSpectators`：这间合作房有几个观战席（0.4.1）。</summary>
        public int MaxSpectators = DefaultSpectators;

        public readonly object Gate = new object();
        public readonly Seat[] Seats = new Seat[MaxSeatCap];
        /// <summary>`room.spectators`: watchers do not hold a seat and never gate `room.start`.</summary>
        public readonly List<Spectator> Spectators = new();

        public string Code;
        public string Mode = "solo";
        public string Difficulty = "NORMAL";
        /// <summary>`lobby.js room.version`：这一房玩的官方版本（`shared/versions.js` id）。</summary>
        public string Version = OfficialVersions.DefaultVersion;
        /// <summary>laddered 版本（规程 solo）保留的官方模式 id；其它房间是 null。</summary>
        public string ModeId;
        public string HostId;
        /// <summary>`lobby.js room.ownerKey`：建房者的每网络限流键（null = 不限流的本地端）。</summary>
        public string OwnerKey;
        /// <summary>`lobby.js room.matchKey`：跑这一局的人（开局者）的每网络限流键。</summary>
        public string MatchKey;
        /// <summary>`lobby.js room.content`（`room.setPlugins` 选中的视觉集 / 内容集）；null = 没选过。</summary>
        public Dictionary<string, object> Content;
        /// <summary>这一房的原生 mod kit（id → KitBuilder）：`room.setPlugins` 解析结果，开战时注入 `opts["workshopKits"]`。</summary>
        public Dictionary<string, object> NativeKits;
        /// <summary>这一房的原生 mod content / enemies 安装器（`battleInstallers` 的形状）。</summary>
        public List<object> NativeInstallers;
        /// <summary>这一房的原生 mod 备战期元处理器（`sp.meta.register`）：开战时注册进这一局的注册表。</summary>
        public List<NativeMeta> NativeMetas;
        /// <summary>`lobby.js room.modded`：有玩法插件（内容集的 `cs` 不是 vanilla）。视觉集房间仍是 vanilla。</summary>
        public bool Modded => Content != null && Equals(Wire.Get(Content, "vanilla"), false)
            && Wire.Get(Content, "cs") is string cs && Stronghold.Sim.Identity.IsContentHash(cs);
        /// <summary>
        /// `lobby.js room.needsContent`：玩法插件房，或非默认官方版本房 —— 每一名真人的页面都要加载并核对这一房的内容。
        /// </summary>
        public bool NeedsContent => Modded || Version != OfficialVersions.DefaultVersion;
        /// <summary>
        /// `lobby.js room.pluginsChanged`：这一房的集合里有插件在磁盘上变了、房主还没被告知（对局中先记着，
        /// 回到大厅再告诉）；null = 没有待告知的。
        /// </summary>
        public List<string> PluginsChanged;
        /// <summary>
        /// `lobby.js room.pluginNoticeKeys`：`visual` / `content` → 已经提醒过的那一代集合（`cs|vs`）。同一代只提醒一次。
        /// </summary>
        public readonly Dictionary<string, string> PluginNoticeKeys = new(StringComparer.Ordinal);
        /// <summary>`lobby.js room.test`：测试房间（`room.create.test`，不计入任何记录）。</summary>
        public bool Test;
        /// <summary>「全量模拟」：测试房之上的开发者模式（跳过草拟、无限回合、空波次）。</summary>
        public bool Dev;
        public bool AiPicksLast;
        /// <summary>`lobby.js room.soloUnlimited`：「不限时」的单人房（只在该版本 solo 计时时允许）。</summary>
        public bool SoloUnlimited;
        /// <summary>`lobby.js room.aiTakeoverEnabled`：房主赛前允许观战者接管 AI 座位（§35.100）。</summary>
        public bool AiTakeoverEnabled;
        /// <summary>`room.aiTakeoverVotes`：room.state 里的投票快照（仅开启时发送）。</summary>
        public List<Dictionary<string, object>> AiTakeoverVotes = new();
        /// <summary>`room.aiTakeoverSeq`：投票 id 序号（以字符串下发）。</summary>
        public int AiTakeoverSeq;
        /// <summary>`lobby.js room.versionVote`：打开着的版本投票（null = 没有）。</summary>
        public RoomVersionVote VersionVote;
        /// <summary>`room.versionVoteSeq`：上一个投票 id（room.state.versionVote.id）。</summary>
        public int VersionVoteSeq;
        /// <summary>`room.versionProposeAt` / `versionRetryAt`（一次发起 / 被拒或过期后的冷却）。</summary>
        public double VersionProposeAt = double.NegativeInfinity;
        public double VersionRetryAt = double.NegativeInfinity;
        public bool Starting;
        public bool Disposed;
        /// <summary>`room.matchCount`：这间房打过的第几局（战绩行的 `matchNo`）。</summary>
        public int MatchCount;
        public Stronghold.Sim.MatchSession Match;
        public PumpScheduler Scheduler;

        // ---- replay (the JS room keeps these next to the match) ----------------------------------------
        /// <summary>m.result frames of the running match, per player (unicast) plus a shared one.</summary>
        public readonly Dictionary<string, Dictionary<string, object>> Results = new(StringComparer.Ordinal);
        public Dictionary<string, object> SharedResult;
        /// <summary>Latest FULL m.public of the running match (the result screen replay's baseline).</summary>
        public Dictionary<string, object> LastPublic;
        /// <summary>At match end: the replay the lobby still owes each seated human.</summary>
        public Dictionary<string, object> ReplayPublic;
        public readonly Dictionary<string, Dictionary<string, object>> ReplayFrames = new(StringComparer.Ordinal);
        public readonly HashSet<string> ReplayPending = new(StringComparer.Ordinal);
    }

    /// <summary>`lobby.js room.versionVote`：一次打开着的版本切换投票。</summary>
    internal sealed class RoomVersionVote
    {
        public int Id;
        public string ProposerId;
        public string Version;
        public List<string> Voters = new();
        public HashSet<string> Agreed = new(StringComparer.Ordinal);
        public double ExpiresAt;
        public Timer Timer;
    }

    /// <summary>`server/aiTakeover.js` 的一票：一名观战者申请接管一个 AI 座位。</summary>
    internal sealed class AiTakeoverVote
    {
        public string Id;
        public string ApplicantId;
        public string ApplicantName;
        public string BotId;
        public int Round;
        public List<string> Eligible;
        public HashSet<string> Yes = new(StringComparer.Ordinal);
        public HashSet<string> No = new(StringComparer.Ordinal);
        public double ExpiresAt;
        public Timer Timer;
    }

    internal sealed class Spectator
    {
        public string PlayerId;
        public string Name;
        public bool Connected = true;
        /// <summary>`lobby.js seat.content`：'loading'（null）/ 'ready' / 'failed'（只在玩法插件房间里用）。</summary>
        public string Content;
        public int ContentGen;
    }

    internal sealed class Seat
    {
        public int Index;
        public string PlayerId;
        public string Name;
        public bool IsBot;
        public bool Ready;
        public bool Connected = true;
        /// <summary>`seat.left`: the player left a running match; the seat is freed when the match ends.</summary>
        public bool Left;
        public object Loadout;
        public object Ops;
        public object NotOwned;
        public object Diy;
        public object Skins;
        public object Card;
        /// <summary>`lobby.js seat.loadoutCs / notOwnedCs / diyCs`：这份设置是为哪一份内容核对的（换集合时据此过滤）。</summary>
        public string LoadoutCs;
        public string NotOwnedCs;
        public string DiyCs;
        /// <summary>入座时的账号 id（账号中心战绩用；匿名座位为 null）。</summary>
        public string AccountId;
        /// <summary>`lobby.js seat.content`：'loading'（null）/ 'ready' / 'failed'（只在玩法插件房间里用）。</summary>
        public string Content;
        /// <summary>`seat.contentGen`：这个座位断线次数（排队中的 contentReady 用它认页面）。</summary>
        public int ContentGen;
        /// <summary>`seat.consentCs`：这名玩家同意的受信任内容集的 `cs`；没同意 / 集合变过是 null。</summary>
        public string ConsentCs;
    }
}
