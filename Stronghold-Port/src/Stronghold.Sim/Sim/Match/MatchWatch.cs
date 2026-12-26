// Stronghold.Sim / Match/MatchWatch.cs
//
// 逐行移植自原工程 server/match/match/watch.js —— 观战面：
// 观战席（替身像被淘汰的玩家一样看战场）、两种战斗模式下的 g.watch（首领分组限制、备战期侦察队友棋盘）、
// 谁看哪块场地（默认分配、首领场、重连重发、观战席的 spec 去掉资金）、场地的 m.field + b.snap，
// 以及备战期侦察推送的去重。场地 / 帧构造留在宿主接口（`IMatchWatchHost`）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    /// <summary>按插入序的 string → string（JS 的 Map：`watchers` / `watchPref` 都靠这个顺序）。</summary>
    public sealed class WatchMap
    {
        readonly List<KeyValuePair<string, string>> _list = new List<KeyValuePair<string, string>>();

        public void Set(string key, string value)
        {
            for (int i = 0; i < _list.Count; i++)
                if (_list[i].Key == key) { _list[i] = new KeyValuePair<string, string>(key, value); return; }
            _list.Add(new KeyValuePair<string, string>(key, value));
        }
        public string Get(string key)
        {
            foreach (var kv in _list) if (kv.Key == key) return kv.Value;
            return null;
        }
        public bool Has(string key) => _list.Any(kv => kv.Key == key);
        public bool Delete(string key)
        {
            int i = _list.FindIndex(kv => kv.Key == key);
            if (i < 0) return false;
            _list.RemoveAt(i);
            return true;
        }
        public void Clear() => _list.Clear();
        public int Count => _list.Count;
        public IEnumerable<KeyValuePair<string, string>> Entries => _list;
    }

    /// <summary>观战面要读的一名棋手（含观战席替身）。</summary>
    public interface IMatchWatchPlayer
    {
        string PlayerId { get; }
        bool IsBot { get; }
        bool Left { get; }
        bool Alive { get; }
        bool Connected { get; }
        bool Spectator { get; }
        /// <summary>`ps._prepScoutSig`（备战期侦察推送的去重签名）。</summary>
        string PrepScoutSig { get; set; }
    }

    /// <summary>一块战斗场地 / 一个 `n:<pid>` 侦察目标要读的面。</summary>
    public interface IMatchWatchField
    {
        string FieldId { get; }
        /// <summary>'normal' / 'boss' / 'hidden' / 'unite'。</summary>
        string Kind { get; }
        List<string> Players { get; }
        bool Cc { get; }
        bool Live { get; }
        Dictionary<string, object> FieldMeta();
        Dictionary<string, object> Snapshot();
        Dictionary<string, object> Spec { get; }
        Dictionary<string, object> SpectatorSpec { get; set; }
    }

    /// <summary>观战面需要的一局（JS 的 `m`）。</summary>
    public interface IMatchWatchHost
    {
        bool Disposed { get; }
        bool ClientCombat { get; }
        string Phase { get; }
        IEnumerable<IMatchWatchPlayer> Order { get; }
        bool HasPlayer(string playerId);
        IMatchWatchPlayer Player(string playerId);
        IMatchWatchPlayer Spectator(string playerId);
        IMatchWatchPlayer CreateSpectator(string playerId);
        IEnumerable<IMatchWatchPlayer> Spectators { get; }
        void AddSpectator(IMatchWatchPlayer spectator);
        bool RemoveSpectator(string playerId);
        List<IMatchWatchField> Fields { get; }
        WatchMap Watchers { get; }
        WatchMap WatchPref { get; }
        void Guard(Action fn);
        void Resync(IMatchWatchPlayer spectator);
        void MarkMembershipChanged();
        void SendTo(string playerId, Dictionary<string, object> payload);
        void ReportError(string label, Exception e);
        /// <summary>`this._startMsg(f, playerId, { watch })`。</summary>
        Dictionary<string, object> StartMsg(IMatchWatchField f, string playerId, bool watch);
        /// <summary>`this._sendStart(playerId, f, { watch })`。</summary>
        void SendStart(string playerId, IMatchWatchField f, bool watch);
        /// <summary>`this.fieldOf(ps)`。</summary>
        string FieldOf(IMatchWatchPlayer ps);
        /// <summary>`this.prepFieldMeta(ps)`。</summary>
        Dictionary<string, object> PrepFieldMeta(IMatchWatchPlayer ps);
    }

    public sealed class MatchWatch
    {
        readonly IMatchWatchHost h;

        public MatchWatch(IMatchWatchHost host) { h = host; }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;

        /// <summary>稳定签名（JS 用 `JSON.stringify(meta)`；这里排序键，只用于「有没有变」）。</summary>
        static string Sig(object v)
        {
            var sb = new StringBuilder();
            AppendSig(sb, v);
            return sb.ToString();
        }

        static void AppendSig(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is double d) { sb.Append(d.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is string s) { sb.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"'); return; }
            if (v is List<object> arr)
            {
                sb.Append('[');
                for (int i = 0; i < arr.Count; i++) { if (i > 0) sb.Append(','); AppendSig(sb, arr[i]); }
                sb.Append(']');
                return;
            }
            if (v is Dictionary<string, object> o)
            {
                sb.Append('{');
                bool first = true;
                foreach (var k in o.Keys.OrderBy(x => x, StringComparer.Ordinal))
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('"').Append(k).Append("\":");
                    AppendSig(sb, o[k]);
                }
                sb.Append('}');
                return;
            }
            sb.Append("null");
        }

        /// <summary>观战席在战斗中 / 重连 / 请求重同步时登记一次，然后按被淘汰玩家的样子重发（`_resync`）。</summary>
        public void AddSpectator(string playerId)
        {
            if (h.Disposed) return;
            var s = SpectatorSeat(playerId);
            if (s != null) h.Guard(() => h.Resync(s));
        }

        /// <summary>观战席离开（房间离开 / g.leave / 被房主移除 / 重连窗口过期）。</summary>
        public void RemoveSpectator(string playerId)
        {
            if (h.RemoveSpectator(playerId)) h.Watchers.Delete(playerId);
        }

        /// <summary>观战席的替身，只创建一次（玩家 id 或坏 id 返回 null）。</summary>
        public IMatchWatchPlayer SpectatorSeat(string playerId)
        {
            if (string.IsNullOrEmpty(playerId) || h.HasPlayer(playerId)) return null;
            var s = h.Spectator(playerId);
            if (s == null)
            {
                s = h.CreateSpectator(playerId);
                h.AddSpectator(s);
            }
            return s;
        }

        /// <summary>所有能看场地的人：还在局里的真人（座位序），然后是观战席的替身。</summary>
        List<IMatchWatchPlayer> Viewers()
        {
            var outp = (h.Order ?? Enumerable.Empty<IMatchWatchPlayer>()).Where(ps => !ps.IsBot && !ps.Left).ToList();
            outp.AddRange(h.Spectators ?? Enumerable.Empty<IMatchWatchPlayer>());
            return outp;
        }

        /// <summary>g.watch { fieldId, playerId? }。</summary>
        public Dictionary<string, object> Watch(IMatchWatchPlayer ps, string fieldId, string playerId = null)
        {
            if (fieldId == null) return MatchCommon.Fail("BAD_TARGET");
            if (h.ClientCombat && h.Fields.Count > 0 && h.Fields.Any(x => x.Cc)) return WatchClient(ps, fieldId, playerId);
            var f = h.Fields.FirstOrDefault(x => x.FieldId == fieldId);
            if (f != null)
            {
                h.Watchers.Set(ps.PlayerId, fieldId);
                WatchPrefSet(ps, f, playerId);
                SendField(ps.PlayerId, fieldId);
                return MatchCommon.Ok();
            }
            if (fieldId.StartsWith("n:", StringComparison.Ordinal))
            {
                // 备战期侦察：只在没有任何战斗场地时有效。
                if (h.Fields.Count > 0) return MatchCommon.Fail("BAD_TARGET", "no such field");
                var target = h.Player(fieldId.Substring(2));
                if (target == null || !target.Alive) return MatchCommon.Fail("BAD_TARGET");
                h.Watchers.Set(ps.PlayerId, fieldId);
                if (!ReferenceEquals(target, ps)) h.WatchPref.Set(ps.PlayerId, target.PlayerId);
                NotifyPrepScouts(target, ps.PlayerId);
                return MatchCommon.Ok();
            }
            return MatchCommon.Fail("BAD_TARGET");
        }

        /// <summary>这次手动观战记下的「跟着谁」：是这块场地的玩家才记，单人场地记那一位，绝不记自己。</summary>
        void WatchPrefSet(IMatchWatchPlayer ps, IMatchWatchField f, string playerId)
        {
            var players = f?.Players ?? new List<string>();
            string pid = playerId != null && players.Contains(playerId) ? playerId
                : players.Count == 1 ? players[0] : null;
            if (pid != null && pid != ps.PlayerId) h.WatchPref.Set(ps.PlayerId, pid);
        }

        /// <summary>被淘汰的真人 / 观战席跟着谁：仍在局里的观战偏好，否则座位序里第一个还在的，绝不是自己。</summary>
        public string WatchTargetOf(IMatchWatchPlayer ps)
        {
            bool Ok(string pid)
            {
                if (pid == null || pid == ps.PlayerId) return false;
                var t = h.Player(pid);
                return t != null && t.Alive && !t.Left;
            }
            var pref = h.WatchPref.Get(ps.PlayerId);
            if (Ok(pref)) return pref;
            return (h.Order ?? Enumerable.Empty<IMatchWatchPlayer>()).FirstOrDefault(q => Ok(q.PlayerId))?.PlayerId;
        }

        /// <summary>被跟的那位在这批场地里的那块（这一阶段没有场地时 null）。</summary>
        public IMatchWatchField WatchTargetField(IMatchWatchPlayer ps, List<IMatchWatchField> fields)
        {
            var pid = WatchTargetOf(ps);
            if (pid == null) return null;
            return fields.FirstOrDefault(f => f.Players != null && f.Players.Contains(pid));
        }

        /// <summary>这个座位跟人吗（被淘汰的真人或观战席，且还在房间里）。</summary>
        public bool Follows(IMatchWatchPlayer ps)
            => ps != null && !ps.IsBot && !ps.Left && (ps.Spectator || !ps.Alive);

        /// <summary>备战阶段：被淘汰的真人 / 观战席侦察它跟着的那位的棋盘；`keep` 保留本阶段已有的侦察。</summary>
        public void FollowScout(IMatchWatchPlayer ps, bool keep = false)
        {
            if (!Follows(ps) || h.Fields.Count > 0) return;
            var cur = keep ? h.Watchers.Get(ps.PlayerId) : null;
            var kept = cur != null && cur.StartsWith("n:", StringComparison.Ordinal) ? h.Player(cur.Substring(2)) : null;
            var target = kept != null && kept.Alive && !kept.Left ? kept : h.Player(WatchTargetOf(ps));
            if (target == null) return;
            h.Watchers.Set(ps.PlayerId, "n:" + target.PlayerId);
            if (ps.Connected) NotifyPrepScouts(target, ps.PlayerId);
        }

        /// <summary>客户端战斗下的 g.watch：观看者拿到场地 spec，本地复刻追到场地时钟。</summary>
        Dictionary<string, object> WatchClient(IMatchWatchPlayer ps, string fieldId, string playerId)
        {
            var f = h.Fields.FirstOrDefault(x => x.FieldId == fieldId);
            if (f == null) return MatchCommon.Fail("BAD_TARGET", "no such field");
            h.Watchers.Set(ps.PlayerId, f.FieldId);
            WatchPrefSet(ps, f, playerId);
            h.SendTo(ps.PlayerId, h.StartMsg(f, ps.PlayerId, !(f.Players ?? new List<string>()).Contains(ps.PlayerId)));
            return MatchCommon.Ok();
        }

        /// <summary>重连 / 重同步：玩家所在场地的 spec；被淘汰 / 观战席看它跟的那块，否则跟着的那位的场地。</summary>
        public void ResendBattle(IMatchWatchPlayer ps)
        {
            if (!h.Fields.Any(f => f.Cc)) { FollowScout(ps, true); return; }
            var fid = h.Watchers.Get(ps.PlayerId);
            var f = fid != null ? h.Fields.FirstOrDefault(x => x.FieldId == fid) : null;
            if (f == null)
                f = h.Fields.FirstOrDefault(x => x.Players != null && x.Players.Contains(ps.PlayerId))
                    ?? (h.Phase == "UNITE" && h.Fields.Count > 0 ? h.Fields[0] : null);
            if (f == null && !ps.Alive) f = WatchTargetField(ps, h.Fields) ?? (h.Fields.Count > 0 ? h.Fields[0] : null);
            if (f == null) return;
            h.Watchers.Set(ps.PlayerId, f.FieldId);
            h.SendTo(ps.PlayerId, h.StartMsg(f, ps.PlayerId, !(f.Players ?? new List<string>()).Contains(ps.PlayerId)));
        }

        public void DefaultWatch()
        {
            h.Watchers.Clear();
            foreach (var ps in Viewers())
            {
                var own = h.Fields.FirstOrDefault(f => f.Players != null && f.Players.Contains(ps.PlayerId));
                // 被淘汰的真人 / 观战席：跟着的那位的场地，否则第一块。
                var f = own ?? WatchTargetField(ps, h.Fields) ?? (h.Fields.Count > 0 ? h.Fields[0] : null);
                if (f == null) continue;
                h.Watchers.Set(ps.PlayerId, f.FieldId);
                if (ps.Connected) SendField(ps.PlayerId, f.FieldId);
            }
        }

        /// <summary>首领场的 b.start：玩家拿到自己那组，被淘汰 / 观战席拿到跟着的那位的，否则第一块。</summary>
        public void WatchBossFields(List<IMatchWatchField> fields)
        {
            foreach (var ps in Viewers())
            {
                var own = fields.FirstOrDefault(f => f.Players != null && f.Players.Contains(ps.PlayerId));
                var f = own ?? WatchTargetField(ps, fields) ?? (fields.Count > 0 ? fields[0] : null);
                if (f == null) continue;
                h.Watchers.Set(ps.PlayerId, f.FieldId);
                h.SendStart(ps.PlayerId, f, own == null);
            }
        }

        /// <summary>观战席看到的 spec：场地自己的那份去掉玩家 `contentInfo.funds`（其余计数保留）。</summary>
        public Dictionary<string, object> SpectatorSpec(IMatchWatchField f)
        {
            if (f.SpectatorSpec == null)
            {
                var s = f.Spec;
                Dictionary<string, object> Strip(object pRaw)
                {
                    var p = Obj(pRaw);
                    if (p == null) return null;
                    var ci = Obj(Get(p, "contentInfo"));
                    if (ci == null || !ci.ContainsKey("funds")) return p;
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in p) if (kv.Key != "contentInfo") outp[kv.Key] = kv.Value;
                    var ci2 = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in ci) if (kv.Key != "funds") ci2[kv.Key] = kv.Value;
                    outp["contentInfo"] = ci2;
                    return outp;
                }
                if (s != null && Get(s, "players") is List<object> players)
                {
                    var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in s) copy[kv.Key] = kv.Value;
                    copy["players"] = players.Select(p => (object)Strip(p)).ToList();
                    f.SpectatorSpec = copy;
                }
                else f.SpectatorSpec = s;
            }
            return f.SpectatorSpec;
        }

        /// <summary>当前在看这块场地的真人（场地玩家 + 观看者，含观战席）。</summary>
        public List<string> HumansShowing(IMatchWatchField f)
        {
            var set = new HashSet<string>(f.Players ?? new List<string>(), StringComparer.Ordinal);
            foreach (var kv in h.Watchers.Entries) if (kv.Value == f.FieldId) set.Add(kv.Key);
            return set.Where(pid =>
            {
                var ps = h.Player(pid) ?? h.Spectator(pid);
                return ps != null && !ps.IsBot && !ps.Left;
            }).ToList();
        }

        public List<string> WatchersOf(string fieldId)
            => h.Watchers.Entries.Where(kv => kv.Value == fieldId).Select(kv => kv.Key).ToList();

        /// <summary>`_sendField(playerId, fieldId)`：场地的 m.field + b.snap，或 `n:<pid>` 的备战侦察。</summary>
        public void SendField(string playerId, string fieldId)
        {
            var f = h.Fields.FirstOrDefault(x => x.FieldId == fieldId);
            if (f != null)
            {
                Dictionary<string, object> meta;
                try { meta = f.FieldMeta(); }
                catch (Exception e) { h.ReportError("fieldMeta", e); return; }
                var payload = new Dictionary<string, object>(StringComparer.Ordinal);
                if (meta != null) foreach (var kv in meta) payload[kv.Key] = kv.Value;
                payload["t"] = "m.field";
                payload["fieldId"] = f.FieldId;
                payload["kind"] = f.Kind;
                payload["live"] = f.Live;
                h.SendTo(playerId, payload);
                try { h.SendTo(playerId, MatchFields.SnapFrame(f.FieldId, f.Snapshot())); }
                catch (Exception e) { h.ReportError("snapshot", e); }
                return;
            }
            if (fieldId != null && fieldId.StartsWith("n:", StringComparison.Ordinal))
            {
                var target = h.Player(fieldId.Substring(2));
                if (target != null && target.Alive) h.SendTo(playerId, h.PrepFieldMeta(target));
            }
        }

        /// <summary>备战期把 prepFieldMeta 推给正在侦察 `ps` 的人（`to` 总是收到当前视图；其余只在视图变了时收到）。</summary>
        public void NotifyPrepScouts(IMatchWatchPlayer ps, string to = null)
        {
            if (ps == null || !ps.Alive || h.Fields.Count > 0) return;
            var fid = "n:" + ps.PlayerId;
            var watchers = WatchersOf(fid);
            if (watchers.Count == 0) return;
            var meta = h.PrepFieldMeta(ps);
            var sig = Sig(meta);
            bool changed = sig != ps.PrepScoutSig;
            ps.PrepScoutSig = sig;
            var dest = changed ? watchers : (to != null ? new List<string> { to } : new List<string>());
            foreach (var pid in dest) h.SendTo(pid, meta);
        }
    }
}
