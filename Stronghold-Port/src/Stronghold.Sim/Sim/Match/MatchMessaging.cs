// Stronghold.Sim / Match/MatchMessaging.cs
//
// 逐行移植自原工程 server/match/match/messaging.js —— Match 的**消息面**（mixin 的静态化）：
//   * `sendTo` / `broadcast` / `toast` / `tickerFor` / `tickerText`（配置广播按 type，CUSTOM 行）；
//   * 脏标记：`markPublic` / `markPublicFull` / `markMembershipChanged` / `markPrivate`（首领回合也点配对队友）；
//   * `flush`：只发改过的 m.private（`_lastPriv` 去重，机器人 / 离开 / 断线跳过，但仍通知备战的侦察），
//     然后发节流（DELAYS.PUBLIC_THROTTLE）去重的 m.public；
//   * `_maybeSendPublic`：整帧（无共享基线 / `_pubFull` / 拒绝降级）或 `viewsDelta` 的增量帧。
//     个增量后自愈成整帧；`serverNow` 每帧都带；
//   * `_sendFullPublic`：给单个成员单播整帧（重连 / 观战 / 主动要）。
// 实例字段集中放在 `MatchMessagingState`；宿主只提供发送、视图、时钟与错误上报。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>定时器句柄（真实宿主 = MatchScheduler；对拍里是虚拟时钟）。</summary>
    public interface IMessagingScheduler
    {
        double Now();
        object SetTimeout(Action fn, double ms);
    }

    /// <summary>`MatchMessaging` 需要的对局面。</summary>
    public interface IMatchMessagingHost
    {
        bool Disposed { get; }
        /// <summary>`players.get(id) || spectators.get(id)`（观战席也按这个形状返回）。</summary>
        MatchPlayerState PlayerOrSpectator(string playerId);
        bool SendFn(string playerId, Dictionary<string, object> msg);
        void BroadcastFn(Dictionary<string, object> msg);
        void ReportError(string label, Exception e);
        IMessagingScheduler Sched { get; }
        Dictionary<string, object> GdConfig { get; }
        Dictionary<string, object> PublicView();
        /// <summary>`_bossMateOf(ps)`：首领回合里与自己配对的队友（没有则 null）。</summary>
        MatchPlayerState BossMateOf(MatchPlayerState ps);
        /// <summary>`_notifyPrepScouts(ps)`：把这位玩家的备战侦察发给观战者。</summary>
        void NotifyPrepScouts(MatchPlayerState ps);
        Dictionary<string, object> PrivateView(MatchPlayerState ps);
        string LastPrivOf(MatchPlayerState ps);
        void SetLastPriv(MatchPlayerState ps, string json);
        /// <summary>`this._flushPeek()`（同盟盟约速查浮窗的名册增量）。</summary>
        void FlushPeek() { }
    }

    /// <summary>m.public 的增量帧状态（Match 构造器的那几个字段）。</summary>
    public sealed class MatchMessagingState
    {
        public bool pubDirty;
        public string lastPubJson = "";
        public double lastPubAt = double.NegativeInfinity;
        public object pubTimer;
        /// <summary>`Set&lt;PlayerState&gt;`（引用语义）。</summary>
        public readonly List<MatchPlayerState> privDirty = new List<MatchPlayerState>();
    }

    public static class MatchMessaging
    {
        static object Get(object o, string k)
            => o is Dictionary<string, object> d && k != null && d.TryGetValue(k, out var v) ? v : null;
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v)
        {
            if (v == null) return "";
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }

        static bool Skipped(MatchPlayerState ps)
            => ps == null || ps.isBot || ps.left;

        public static bool SendTo(IMatchMessagingHost host, string playerId, Dictionary<string, object> msg)
        {
            if (host.Disposed) return false;
            var ps = host.PlayerOrSpectator(playerId);
            if (ps == null || ps.isBot || ps.left) return false;
            try { return host.SendFn(playerId, msg); }
            catch (Exception e) { host.ReportError("send", e); return false; }
        }

        public static void Broadcast(IMatchMessagingHost host, Dictionary<string, object> msg)
        {
            if (host.Disposed) return;
            try { host.BroadcastFn(msg); }
            catch (Exception e) { host.ReportError("broadcast", e); }
        }

        /// <summary>`toast(ps, kind, text)`：text 是字符串或 `msg()`。</summary>
        public static void Toast(IMatchMessagingHost host, MatchPlayerState ps, string kind, object text)
        {
            if (ps == null || ps.isBot || ps.left || !ps.connected) return;
            var msg = KitShared.M("t", "m.toast", "kind", kind);
            foreach (var kv in I18n.WireMessage(text)) msg[kv.Key] = kv.Value;
            SendTo(host, ps.playerId, msg);
        }

        /// <summary>配置广播（config.broadcasts 按 type；`param` 选变体）。</summary>
        public static void TickerFor(IMatchMessagingHost host, string type, List<object> args = null,
            string playerId = null, string to = null, object param = null)
        {
            args ??= new List<object>();
            var list = Get(host.GdConfig, "broadcasts") is List<object> all
                ? all.Where(b => b is Dictionary<string, object> bd && Get(bd, "type") as string == type)
                    .Cast<Dictionary<string, object>>().ToList()
                : new List<Dictionary<string, object>>();
            var b = list.Count > 0 ? list[0] : null;
            if (param != null)
            {
                string want = Str(param);
                var hit = list.FirstOrDefault(x => Get(x, "params") is List<object> ps && ps.Any(p => Str(p) == want));
                if (hit != null) b = hit;
            }
            string tpl = Get(b, "text") as string;
            if (tpl == null) return;
            string text = Regex.Replace(tpl, @"\{(\d)\}", m =>
            {
                int i = m.Groups[1].Value[0] - '0';
                object a = i < args.Count ? args[i] : null;
                return a != null ? Str(a) : "";
            });
            var msg = KitShared.M("t", "m.ticker", "text", text, "id", Get(b, "id"), "type", type,
                "priority", Num(Get(b, "priority")),
                "playerId", playerId, "args", args.Select(a => (object)Str(a)).ToList());
            if (!string.IsNullOrEmpty(to)) SendTo(host, to, msg);
            else Broadcast(host, msg);
        }

        /// <summary>自定义 ticker 行（type CUSTOM，文本截 200）。</summary>
        public static void TickerText(IMatchMessagingHost host, object text, double priority = 0)
        {
            if (text == null || Str(text).Length == 0) return;
            var w = I18n.WireMessage(text);
            string shown = (Get(w, "text") as string ?? "");
            if (shown.Length > 200) shown = shown.Substring(0, 200);
            var msg = KitShared.M("t", "m.ticker");
            foreach (var kv in w) msg[kv.Key] = kv.Value;
            msg["text"] = shown;
            msg["id"] = null;
            msg["type"] = "CUSTOM";
            msg["priority"] = priority;
            msg["playerId"] = null;
            Broadcast(host, msg);
        }

        public static void MarkPublic(MatchMessagingState st) => st.pubDirty = true;

        /// <summary>房间成员变化（加入 / 离开 / 掉线 / 回来）：0.4 的 m.public 恒为整帧，等价于标记一次公开刷新。</summary>
        public static void MarkMembershipChanged(MatchMessagingState st) => MarkPublic(st);

        public static void MarkPrivate(IMatchMessagingHost host, MatchMessagingState st, MatchPlayerState ps)
        {
            if (ps == null) return;
            if (!st.privDirty.Contains(ps)) st.privDirty.Add(ps);
            st.pubDirty = true;
            var mate = host.BossMateOf(ps);
            if (mate != null && !st.privDirty.Contains(mate)) st.privDirty.Add(mate);
        }

        /// <summary>发待发的 m.private（逐人、只发改动）与 m.public（节流）。</summary>
        public static void Flush(IMatchMessagingHost host, MatchMessagingState st, bool forcePublic = false)
        {
            if (host.Disposed) return;
            if (st.privDirty.Count > 0)
            {
                var list = st.privDirty.ToList();
                st.privDirty.Clear();
                foreach (var ps in list)
                {
                    if (!(ps.isBot || ps.left || !ps.connected)) SendPrivate(host, ps, false);
                    host.NotifyPrepScouts(ps);
                }
            }
            if (st.pubDirty || forcePublic) MaybeSendPublic(host, st, forcePublic);
            host.FlushPeek();
        }

        /// <summary>`_sendPrivate(ps, force)`：逐人发 m.private（去重；force 时必发）。</summary>
        public static void SendPrivate(IMatchMessagingHost host, MatchPlayerState ps, bool force)
        {
            Dictionary<string, object> view;
            try { view = host.PrivateView(ps); }
            catch (Exception e) { host.ReportError("privateView", e); return; }
            string json = JsJson.Stringify(view);
            if (!force && json == host.LastPrivOf(ps)) return;
            host.SetLastPriv(ps, json);
            SendTo(host, ps.playerId, view);
        }

        public static void MaybeSendPublic(IMatchMessagingHost host, MatchMessagingState st, bool force)
        {
            const double THROTTLE = 100.0;   // MatchCommon.DELAYS["PUBLIC_THROTTLE"]
            double now = host.Sched.Now();
            if (!force && now - st.lastPubAt < THROTTLE)
            {
                if (st.pubTimer == null)
                {
                    double wait = Math.Max(1, THROTTLE - (now - st.lastPubAt));
                    st.pubTimer = host.Sched.SetTimeout(() =>
                    {
                        st.pubTimer = null;
                        if (host.Disposed) return;
                        try { MaybeSendPublic(host, st, false); }
                        catch (Exception e) { host.ReportError("public", e); }
                    }, wait);
                }
                return;
            }
            st.pubDirty = false;
            Dictionary<string, object> full;
            try { full = host.PublicView(); }
            catch (Exception e) { host.ReportError("publicView", e); return; }
            // 0.4：m.public 只发整帧（没有 delta / 周期兜底整帧），去重按去掉 serverNow 的 JSON
            string json;
            try
            {
                var rest = new Dictionary<string, object>(full, StringComparer.Ordinal);
                rest.Remove("serverNow");
                json = JsJson.Stringify(rest);
            }
            catch (Exception e)
            {
                host.ReportError("public", e);
                json = null;
            }
            if (!force && json != null && json == st.lastPubJson) return;
            st.lastPubJson = json;
            st.lastPubAt = host.Sched.Now();
            Broadcast(host, full);
        }
    }
}
