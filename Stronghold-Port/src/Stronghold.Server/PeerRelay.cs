// Stronghold.Server / PeerRelay.cs
//
// 逐行移植自上游 0.4 `server/peerRelay.js`：coop 公开快照的 WebRTC 星形转发。
// 服务端仍然权威；中继只把「签名后的同一份 m.public」交给房里的中继位转发给就绪的接收方，
// 看门狗超时后仍走 WebSocket 兜底。默认关闭（`SP_P2P=1` 才启用），关闭时线上字节与原来完全一致。
using System.Security.Cryptography;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>一条成员会话 + 它当前的连接（`session` 与 `session.ws`）。</summary>
    internal sealed class P2pMember
    {
        public Lobby.SessionInfo Session;
        public Peer Peer;
    }

    /// <summary>一条已交给接收方、但还没被证明送达的公开快照。</summary>
    internal sealed class P2pPending
    {
        public double Seq;
        public string Payload;
        public Dictionary<string, object> Frame;
        public Dictionary<string, object> View;
        public double ArmedAck;
    }

    /// <summary>`plan.peers` 的一项。</summary>
    internal sealed class P2pPeer
    {
        public Lobby.SessionInfo Session;
        public Peer Peer;
        public bool Ready;
        public bool Blocked;
        public double LeaseUntil;
        public double Ack;
        public P2pPending Pending;
        public Timer Timer;
        public double SignalAt = double.NegativeInfinity;
        public int Signals;
    }

    /// <summary>`this.rooms` 的一项：一间房的转发计划。</summary>
    internal sealed class P2pPlan
    {
        public Room Room;
        public Stronghold.Sim.MatchSession Match;
        public string Epoch;
        public double Seq;
        public List<P2pMember> Members = new();
        public List<P2pPeer> Peers = new();
    }

    /// <summary>`publicDeliveries` 的一项：一间房的投递序号。</summary>
    internal sealed class P2pStream
    {
        public string Epoch;
        public double Seq;
    }

    internal sealed class PeerRelay
    {
        /// <summary>`P2P_LEASE_MS`：接收方租约（毫秒）。</summary>
        public const double P2P_LEASE_MS = 3000;
        /// <summary>`P2P_ACK_MS`：看门狗时限（毫秒）。</summary>
        public const double P2P_ACK_MS = 2500;
        /// <summary>`P2P_FRAME_BYTES`：超过这个大小的快照仍走可靠 WebSocket。</summary>
        public const int P2P_FRAME_BYTES = 60 * 1024;

        /// <summary>`p2pEnabledFromEnv`：只有显式打开才启用（SP_P2P=1/true/on）。</summary>
        public bool Enabled { get; private set; }

        readonly object _gate = new object();
        readonly double _ackMs;
        readonly Func<double> _now;
        readonly Dictionary<Lobby.SessionInfo, Peer> _capabilities = new();
        readonly Dictionary<Room, P2pPlan> _rooms = new();
        readonly Dictionary<Room, P2pStream> _streams = new();
        readonly List<object> _iceServers;
        ECDsa _keys;
        Dictionary<string, object> _publicJwk;

        public PeerRelay(Func<double> now, double ackMs = P2P_ACK_MS)
        {
            _now = now;
            _ackMs = ackMs;
            Enabled = P2pEnabledFromEnv();
            try
            {
                _iceServers = ParseIceServers(Environment.GetEnvironmentVariable("SP_P2P_ICE_SERVERS"));
            }
            catch
            {
                _iceServers = new List<object>();
                Enabled = false;
                Console.Error.WriteLine("[p2p] Invalid SP_P2P_ICE_SERVERS; peer delivery disabled");
            }
        }

        /// <summary>`p2pEnabledFromEnv`。</summary>
        public static bool P2pEnabledFromEnv()
        {
            string value = (Environment.GetEnvironmentVariable("SP_P2P") ?? "").Trim().ToLowerInvariant();
            return value == "1" || value == "true" || value == "on";
        }

        /// <summary>`parseIceServers`：最多 8 台；urls 统一成数组；不记录凭据。</summary>
        public static List<object> ParseIceServers(string value)
        {
            var outList = new List<object>();
            if (string.IsNullOrEmpty(value)) return outList;
            var servers = Stronghold.Sim.Json.Parse(value) as List<object>;
            if (servers == null || servers.Count > 8) throw new InvalidOperationException("expected up to 8 ICE servers");
            foreach (var raw in servers)
            {
                if (!(raw is Dictionary<string, object> server)) throw new InvalidOperationException("invalid ICE server");
                var urls = Wire.Get(server, "urls") is string one
                    ? new List<object> { one }
                    : Wire.Get(server, "urls") as List<object>;
                if (urls == null || urls.Count == 0 || urls.Count > 8)
                    throw new InvalidOperationException("invalid ICE urls");
                foreach (var u in urls)
                {
                    if (!(u is string url) || url.Length > 2048
                        || !System.Text.RegularExpressions.Regex.IsMatch(url, @"^(stun|stuns|turn|turns):\S+$",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                        throw new InvalidOperationException("invalid ICE urls");
                }
                var entry = new Dictionary<string, object>(StringComparer.Ordinal) { ["urls"] = urls };
                foreach (var key in new[] { "username", "credential" })
                {
                    var v = Wire.Get(server, key);
                    if (v == null) continue;
                    if (!(v is string s) || s.Length > 2048) throw new InvalidOperationException("invalid ICE credentials");
                    entry[key] = s;
                }
                outList.Add(entry);
            }
            return outList;
        }

        /// <summary>`capable(session)`：开关打开、会话在线，且它的能力绑在当前这条连接上。</summary>
        public bool Capable(Lobby.SessionInfo session, Peer peer)
            => Enabled && session != null && session.Connected && peer != null
                && _capabilities.TryGetValue(session, out var bound) && ReferenceEquals(bound, peer);

        /// <summary>`enable(session, enabled)`。</summary>
        public void Enable(Lobby.SessionInfo session, Peer peer, bool enabled)
        {
            lock (_gate)
            {
                if (enabled && Enabled) _capabilities[session] = peer;
                else _capabilities.Remove(session);
                if (!CapableLocked(session, peer)) peer.Send(ConfigDisabled());
            }
        }

        bool CapableLocked(Lobby.SessionInfo session, Peer peer)
            => Enabled && session != null && session.Connected && peer != null
                && _capabilities.TryGetValue(session, out var bound) && ReferenceEquals(bound, peer);

        /// <summary>`disconnect(session)`：连接没了，能力随之作废。</summary>
        public void Disconnect(Lobby.SessionInfo session)
        {
            if (session == null) return;
            lock (_gate) _capabilities.Remove(session);
        }

        /// <summary>`sync(room, sessions, requester)`：成员 / 连接 / 对局变化后重算转发计划。</summary>
        public P2pPlan Sync(Room room, List<P2pMember> sessions, Lobby.SessionInfo requester = null)
        {
            lock (_gate)
            {
                if (!Enabled) return null;
                var members = (sessions ?? new List<P2pMember>())
                    .Where(m => m != null && m.Session != null && m.Session.Connected && m.Peer != null
                        && !m.Peer.IsClosed && ReferenceEquals(m.Peer.Room, room))
                    .ToList();
                var peers = room.Mode == "coop" && !room.Disposed
                    ? members.Where(m => CapableLocked(m.Session, m.Peer)).ToList()
                    : new List<P2pMember>();
                _rooms.TryGetValue(room, out var previous);
                bool same = previous != null && ReferenceEquals(previous.Match, room.Match)
                    && previous.Members.Count == members.Count
                    && previous.Members.Select((m, i) => ReferenceEquals(m.Session, members[i].Session)
                        && ReferenceEquals(m.Peer, members[i].Peer)).All(x => x)
                    && previous.Peers.Count == peers.Count
                    && previous.Peers.Select((p, i) => ReferenceEquals(p.Session, peers[i].Session)).All(x => x);
                if (same)
                {
                    if (requester != null) Config(previous, requester);
                    return previous;
                }
                if (previous != null) ClearLocked(room);
                if (peers.Count < 2)
                {
                    foreach (var m in peers) m.Peer.Send(ConfigDisabled());
                    return null;
                }
                EnsureKeys();
                var plan = new P2pPlan
                {
                    Room = room,
                    Match = room.Match,
                    Epoch = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
                    Seq = 0,
                    Members = members,
                };
                foreach (var m in members)
                    plan.Peers.Add(new P2pPeer { Session = m.Session, Peer = m.Peer });
                _rooms[room] = plan;
                foreach (var p in plan.Peers) Config(plan, p.Session);
                return plan;
            }
        }

        /// <summary>`config(plan, session)`：把这一轮转发计划发给一个成员。</summary>
        void Config(P2pPlan plan, Lobby.SessionInfo session)
        {
            var entry = plan.Peers.FirstOrDefault(p => ReferenceEquals(p.Session, session));
            if (entry == null) return;
            var frame = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "p2p.config",
                ["enabled"] = true,
                ["epoch"] = plan.Epoch,
                ["relayId"] = plan.Peers[0].Session.PlayerId,
                ["peers"] = plan.Peers.Select(p => (object)p.Session.PlayerId).ToList(),
                ["publicKey"] = _publicJwk,
                ["iceServers"] = _iceServers,
                ["leaseMs"] = P2P_LEASE_MS,
            };
            entry.Peer.Send(frame);
        }

        /// <summary>`signal(room, session, msg)`：SDP / ICE 只在中继位与一名接收方之间转发。</summary>
        public string Signal(Room room, Lobby.SessionInfo session, Peer peer, Dictionary<string, object> msg)
        {
            lock (_gate)
            {
                _rooms.TryGetValue(room, out var plan);
                string epoch = Wire.Str(Wire.Get(msg, "epoch"));
                if (plan == null || epoch != plan.Epoch)
                    return CapableLocked(session, peer) ? null : "BAD_TARGET";
                var from = plan.Peers.FirstOrDefault(p => ReferenceEquals(p.Session, session));
                string toId = Wire.Str(Wire.Get(msg, "to"));
                var to = plan.Peers.FirstOrDefault(p => p.Session.PlayerId == toId);
                if (from == null || to == null || ReferenceEquals(from, to)
                    || (!ReferenceEquals(from, plan.Peers[0]) && !ReferenceEquals(to, plan.Peers[0])))
                    return "BAD_TARGET";
                // 网络本身的 40/s 桶之外，转发 SDP/ICE 再单独限 24/s，防止一个房间被放大。
                double now = _now();
                if (double.IsNegativeInfinity(from.SignalAt) || now - from.SignalAt >= 1000)
                {
                    from.SignalAt = now;
                    from.Signals = 0;
                }
                if (++from.Signals > 24) return "RATE";
                var frame = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "p2p.signal",
                    ["epoch"] = plan.Epoch,
                    ["from"] = session.PlayerId,
                };
                if (Wire.Get(msg, "description") is Dictionary<string, object> desc)
                {
                    frame["description"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["type"] = Wire.Get(desc, "type"),
                        ["sdp"] = Wire.Get(desc, "sdp"),
                    };
                }
                else
                {
                    var cand = Wire.Get(msg, "candidate") as Dictionary<string, object>;
                    frame["candidate"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["candidate"] = Wire.Get(cand, "candidate"),
                        ["sdpMid"] = Wire.Get(cand, "sdpMid"),
                        ["sdpMLineIndex"] = Wire.Get(cand, "sdpMLineIndex"),
                    };
                }
                to.Peer.Send(frame);
                return null;
            }
        }

        /// <summary>`ready(room, session, msg)`：接收方每秒续租（`seq` 是它已应用到的水位）。</summary>
        public string Ready(Room room, Lobby.SessionInfo session, Peer peer, Dictionary<string, object> msg)
        {
            lock (_gate)
            {
                _rooms.TryGetValue(room, out var plan);
                string epoch = Wire.Str(Wire.Get(msg, "epoch"));
                if (plan == null || epoch != plan.Epoch)
                    return CapableLocked(session, peer) ? null : "BAD_TARGET";
                var entry = plan.Peers.FirstOrDefault(p => ReferenceEquals(p.Session, session));
                double seq = Wire.Num(Wire.Get(msg, "seq"), double.NaN);
                if (entry == null || double.IsNaN(seq) || seq > plan.Seq || seq < entry.Ack) return "BAD_TARGET";
                bool ready = Wire.Get(msg, "ready") is bool b && b;
                if (!ready) entry.Blocked = false;
                if (ready && entry.Blocked) return null;
                entry.Ack = seq;
                if (!ready)
                {
                    // 这条路线被放弃：它在飞的快照立刻改走 WebSocket。
                    Fallback(plan, entry);
                    return null;
                }
                entry.Ready = true;
                entry.LeaseUntil = _now() + P2P_LEASE_MS;
                return null;
            }
        }

        void ClearPending(P2pPeer peer)
        {
            peer.Timer?.Dispose();
            peer.Timer = null;
            peer.Pending = null;
        }

        /// <summary>`watch(plan, peer)`：只管最新一份快照；到期时确认过也补发，没确认就拆路线。</summary>
        void Watch(P2pPlan plan, P2pPeer peer)
        {
            peer.Timer?.Dispose();
            peer.Timer = new Timer(_ =>
            {
                lock (_gate)
                {
                    if (!_rooms.TryGetValue(plan.Room, out var cur) || !ReferenceEquals(cur, plan) || peer.Pending == null) return;
                    peer.Timer = null;
                    bool confirmed = peer.Ack >= peer.Pending.Seq || peer.Ack > peer.Pending.ArmedAck;
                    if (confirmed) Resend(plan, peer);
                    else Fallback(plan, peer, true);
                }
            }, null, (long)_ackMs, Timeout.Infinite);
        }

        /// <summary>`resend(plan, peer)`：把在飞快照放回它自己的 WebSocket（同一份签名帧）。</summary>
        void Resend(P2pPlan plan, P2pPeer peer)
        {
            var pending = peer.Pending;
            ClearPending(peer);
            if (pending == null) return;
            peer.Peer.Send(pending.Frame);
        }

        /// <summary>`fallback`：放弃转发路线，把在飞快照放回 WebSocket（`teardown` 时标 `fallback` 并封住这位接收方）。</summary>
        void Fallback(P2pPlan plan, P2pPeer peer, bool teardown = false)
        {
            var pending = peer.Pending;
            ClearPending(peer);
            peer.Ready = false;
            peer.LeaseUntil = 0;
            if (teardown) peer.Blocked = true;
            if (pending == null) return;
            if (teardown)
            {
                var frame = new Dictionary<string, object>(pending.Frame, StringComparer.Ordinal) { ["fallback"] = true };
                peer.Peer.Send(frame);
            }
            else
            {
                peer.Peer.Send(pending.View);
            }
        }

        P2pPlan RawFallback(Room room, List<P2pMember> sessions, P2pPlan plan)
        {
            // 新快照到来时还有在飞的：拆掉计划让大厅自己的 fanout 服务所有人，再重新同步。
            if (plan.Peers.Any(p => p.Pending != null))
            {
                ClearLocked(room);
                return Sync(room, sessions);
            }
            return null;
        }

        /// <summary>
        /// 尝试为一份 m.public 走对等路线。中继位收到签名帧（它必须原样转发，所以绕过增量传输）；
        /// 其余成员仍由大厅的 fanout 负责。返回本次被接管的成员；null = 整份交给大厅。
        /// </summary>
        public HashSet<Lobby.SessionInfo> Broadcast(Room room, List<P2pMember> sessions, Dictionary<string, object> view)
        {
            lock (_gate)
            {
                var plan = Sync(room, sessions);
                if (plan == null) return null;
                double now = _now();
                var relay = plan.Peers[0];
                var receivers = relay.Ready && relay.LeaseUntil > now
                    ? plan.Peers.Skip(1).Where(p => p.Ready && p.LeaseUntil > now).ToList()
                    : new List<P2pPeer>();
                if (receivers.Count == 0) { RawFallback(room, sessions, plan); return null; }
                double seq = plan.Seq + 1;
                string payload = Wire.Stringify(view);
                var unsigned = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "p2p.frame",
                    ["epoch"] = plan.Epoch,
                    ["seq"] = seq,
                    ["payload"] = payload,
                    ["signature"] = new string('A', 88),
                };
                if (Encoding.UTF8.GetByteCount(Wire.Stringify(unsigned)) >= P2P_FRAME_BYTES)
                {
                    RawFallback(room, sessions, plan);
                    return null;
                }
                var frame = new Dictionary<string, object>(unsigned, StringComparer.Ordinal)
                {
                    ["signature"] = Sign(plan.Epoch, seq, payload),
                };
                if (!relay.Peer.Send(frame))
                {
                    // 中继位的 socket 发不出去：这条路线谁都服务不了，拆掉交给大厅 fanout。
                    ClearLocked(room);
                    return null;
                }
                plan.Seq = seq;
                var handled = new HashSet<Lobby.SessionInfo> { relay.Session };
                foreach (var peer in receivers)
                {
                    handled.Add(peer.Session);
                    peer.Pending = new P2pPending
                    {
                        Seq = seq,
                        Payload = payload,
                        Frame = frame,
                        View = view,
                        ArmedAck = peer.Ack,
                    };
                    if (peer.Timer == null) Watch(plan, peer);
                }
                return handled;
            }
        }

        /// <summary>`stampPublic`：开启 p2p 时给 m.public 盖上投递序号（两种传输共享同一顺序）。</summary>
        public Dictionary<string, object> StampPublic(Room room, Dictionary<string, object> frame)
        {
            if (!Enabled || frame == null || Wire.Str(Wire.Get(frame, "t")) != "m.public") return frame;
            lock (_gate)
            {
                if (!_streams.TryGetValue(room, out var stream))
                    _streams[room] = stream = new P2pStream
                    {
                        Epoch = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
                        Seq = 0,
                    };
                double seq = ++stream.Seq;
                return new Dictionary<string, object>(frame, StringComparer.Ordinal)
                {
                    ["deliveryEpoch"] = stream.Epoch,
                    ["deliverySeq"] = seq,
                };
            }
        }

        /// <summary>`clear(room)`：拆掉这间房的计划，在飞的快照放回 WebSocket，并关闭成员的 p2p。</summary>
        public void Clear(Room room)
        {
            lock (_gate) ClearLocked(room);
        }

        void ClearLocked(Room room)
        {
            if (!_rooms.TryGetValue(room, out var plan)) return;
            _rooms.Remove(room);
            foreach (var peer in plan.Peers)
            {
                Fallback(plan, peer);
                peer.Peer.Send(ConfigDisabled());
            }
        }

        /// <summary>房间销毁时连投递序号一起忘掉（`publicDeliveries` 不跨房保留）。</summary>
        public void Forget(Room room)
        {
            lock (_gate)
            {
                ClearLocked(room);
                _streams.Remove(room);
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                foreach (var room in _rooms.Keys.ToList()) ClearLocked(room);
            }
        }

        void EnsureKeys()
        {
            if (_keys != null) return;
            _keys = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var p = _keys.ExportParameters(false);
            _publicJwk = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kty"] = "EC",
                ["crv"] = "P-256",
                ["x"] = Base64Url(p.Q.X),
                ["y"] = Base64Url(p.Q.Y),
            };
        }

        string Sign(string epoch, double seq, string payload)
        {
            var material = Wire.Stringify(new List<object> { epoch, seq, payload });
            var sig = _keys.SignData(Encoding.UTF8.GetBytes(material), HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            return Convert.ToBase64String(sig);
        }

        static string Base64Url(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        static Dictionary<string, object> ConfigDisabled()
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = "p2p.config", ["enabled"] = false };
    }
}
