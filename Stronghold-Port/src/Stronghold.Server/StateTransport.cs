// Stronghold.Server / StateTransport.cs
//
// 逐行移植自上游 0.4 `server/stateTransport.js`：连接本地的 m.public 增量基线。
// 只在该连接 hello 里声明了 delta=1 时启用；没有协商 / 解码失败的客户端继续收整帧（旧格式不变）。
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal sealed class StateTransport
    {
        /// <summary>`stateTransport.js DELTA_KINDS`：0.4 只压 m.public；m.private 仍旧整帧。</summary>
        static readonly HashSet<string> DeltaKinds = new HashSet<string>(StringComparer.Ordinal) { "m.public" };

        /// <summary>`snapshots` WeakMap：msg -> { encoded, view, patches }。编码（而不是可变对象）才是基线。</summary>
        static readonly ConditionalWeakTable<object, Snapshot> Snapshots = new ConditionalWeakTable<object, Snapshot>();

        sealed class Snapshot
        {
            public string encoded;
            public object view;
            /// <summary>`patches: WeakMap<previousSnapshot, opsJson | false>`；null 值 = 不划算（false）。</summary>
            public readonly Dictionary<object, string> patches = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        }

        sealed class Channel
        {
            public Snapshot snapshot;
            public long seq;
        }

        readonly Dictionary<string, Channel> kinds = new Dictionary<string, Channel>(StringComparer.Ordinal);
        readonly object _gate = new object();
        long _seq;
        string _roomCode;

        public bool Enabled { get; private set; }

        /// <summary>`negotiateStateDelta(ws, version)`：重复 hello 保留已有基线。</summary>
        public void Negotiate(object version)
        {
            bool enabled = version is double d && d == StateDelta.Version;
            lock (_gate)
            {
                if (enabled) { Enabled = true; return; }
                Enabled = false;
                kinds.Clear();
            }
        }

        /// <summary>`resetStateDelta(ws)`：清基线，序号不回退。</summary>
        public void Reset() { lock (_gate) kinds.Clear(); }

        /// <summary>`setStateDeltaRoom(ws, roomCode)`：换房时清基线。</summary>
        public void SetRoom(string roomCode)
        {
            lock (_gate)
            {
                if (_roomCode == roomCode) return;
                _roomCode = roomCode;
                kinds.Clear();
            }
        }

        static string FullFrame(string kind, long seq, string encoded)
            => "{\"t\":\"m.state\",\"kind\":" + Wire.Stringify(kind) + ",\"seq\":" + seq + ",\"full\":" + encoded + "}";

        static string DeltaFrame(string kind, long seq, long baseSeq, string patch)
            => "{\"t\":\"m.state\",\"kind\":" + Wire.Stringify(kind) + ",\"seq\":" + seq
               + ",\"base\":" + baseSeq + ",\"patch\":" + patch + "}";

        /// <summary>
        /// `prepareStateFrame(ws, msg, encoded)`：把一帧状态压成 `m.state`（整帧或增量）。
        /// `commit` 只在调用方成功把帧交给 socket 之后执行。
        /// </summary>
        public string Prepare(Dictionary<string, object> frame, string encoded, out Action commit)
        {
            commit = null;
            if (!Enabled) return encoded;
            string kind = Wire.Str(Wire.Get(frame, "t"));
            if (!DeltaKinds.Contains(kind)) return encoded;
            lock (_gate)
            {
                if (!Snapshots.TryGetValue(frame, out var snapshot) || snapshot.encoded != encoded)
                {
                    object view;
                    // 预编码的字节可能是任何东西：不要在发送路径上抛错。
                    try { view = Json.Parse(encoded); } catch { view = null; }
                    if (!(view is Dictionary<string, object>))
                    {
                        // 原实现返回 usable:false，由调用方自己编码整帧；C# 这里 encoded 就是整帧。
                        return encoded;
                    }
                    snapshot = new Snapshot { encoded = encoded, view = view };
                    Snapshots.Remove(frame);
                    Snapshots.Add(frame, snapshot);
                }
                kinds.TryGetValue(kind, out var previous);
                long seq = ++_seq;
                string data = FullFrame(kind, seq, encoded);
                if (previous != null && !ReferenceEquals(previous.snapshot, snapshot))
                {
                    // 补丁只和内容有关，可跨连接共享；序号不是。
                    if (!snapshot.patches.TryGetValue(previous.snapshot, out var patch))
                    {
                        var ops = StateDelta.Diff(previous.snapshot.view, snapshot.view);
                        patch = ops != null ? Wire.Stringify(ops) : null;
                        snapshot.patches[previous.snapshot] = patch;
                    }
                    if (patch != null)
                    {
                        string delta = DeltaFrame(kind, seq, previous.seq, patch);
                        // 比较真实 UTF-8 字节，不是字符串长度。大改动回退整帧。
                        if (Encoding.UTF8.GetByteCount(delta) < Encoding.UTF8.GetByteCount(data)) data = delta;
                    }
                }
                commit = () => { lock (_gate) kinds[kind] = new Channel { snapshot = snapshot, seq = seq }; };
                return data;
            }
        }
    }
}
