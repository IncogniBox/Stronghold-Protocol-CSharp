// Stronghold.Sim.Parity / MatchMessagingParity.cs
//
// server/match/match/messaging.js 的对拍（第 636 批）：单播 / 广播 / toast / ticker / 脏标记 / 私有去重 /
// m.public 整帧→增量→keepalive / 节流定时器 / 拒绝降级 / 单播整帧。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;
using Ctx = System.Collections.Generic.Dictionary<string, object>;

static partial class Program
{
    sealed class MsgSched : IMessagingScheduler
    {
        public double t = 1000;
        readonly List<(double at, Action fn)> q = new List<(double, Action)>();
        public double Now() => t;
        public object SetTimeout(Action fn, double ms)
        {
            var h = new object();
            q.Add((t + ms, fn));
            return h;
        }
        public void Advance(double ms)
        {
            double target = t + ms;
            while (true)
            {
                int idx = -1;
                double best = double.PositiveInfinity;
                for (int i = 0; i < q.Count; i++)
                    if (q[i].at <= target && q[i].at < best) { best = q[i].at; idx = i; }
                if (idx < 0) break;
                var item = q[idx];
                q.RemoveAt(idx);
                t = item.at;
                item.fn();
            }
            t = target;
        }
    }

    sealed class MsgHost : IMatchMessagingHost
    {
        public bool Disposed { get; set; }
        public readonly List<MatchPlayerState> players = new List<MatchPlayerState>();
        public readonly List<MatchPlayerState> spectators = new List<MatchPlayerState>();
        public readonly List<object> sends = new List<object>();
        public readonly List<Ctx> bcasts = new List<Ctx>();
        public readonly List<object> errors = new List<object>();
        public readonly List<string> scouts = new List<string>();
        public bool sendThrows, sendResult = true;
        public readonly MsgSched sched = new MsgSched();
        public Ctx gdConfig;
        public Ctx pubView;
        public readonly Dictionary<string, MatchPlayerState> mates = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public readonly Dictionary<string, Ctx> privViews = new Dictionary<string, Ctx>(StringComparer.Ordinal);
        readonly Dictionary<string, string> lastPriv = new Dictionary<string, string>(StringComparer.Ordinal);

        public MatchPlayerState PlayerOrSpectator(string playerId)
            => players.Concat(spectators).FirstOrDefault(p => p != null && p.playerId == playerId);
        public bool SendFn(string playerId, Ctx msg)
        {
            if (sendThrows) throw new InvalidOperationException("socket down");
            sends.Add(new List<object> { playerId, msg });
            return sendResult;
        }
        public void BroadcastFn(Ctx msg) => bcasts.Add(msg);
        public void ReportError(string label, Exception e) => errors.Add(new List<object> { label, e?.Message ?? "" });
        public IMessagingScheduler Sched => sched;
        public Ctx GdConfig => gdConfig;
        public Ctx PublicView() => pubView;
        public MatchPlayerState BossMateOf(MatchPlayerState ps)
            => ps != null && mates.TryGetValue(ps.playerId, out var m) ? m : null;
        public void NotifyPrepScouts(MatchPlayerState ps) => scouts.Add(ps.playerId);
        public Ctx PrivateView(MatchPlayerState ps)
            => privViews.TryGetValue(ps.playerId, out var v) ? v : KitShared.M("t", "m.private", "playerId", ps.playerId);
        public string LastPrivOf(MatchPlayerState ps) => lastPriv.TryGetValue(ps.playerId, out var s) ? s : null;
        public void SetLastPriv(MatchPlayerState ps, string json) => lastPriv[ps.playerId] = json;
    }

    static MatchPlayerState MsgPs(string id, bool isBot = false, bool connected = true, bool left = false)
        => new MatchPlayerState { playerId = id, name = id.ToUpperInvariant(), isBot = isBot, connected = connected, left = left };

    static MsgHost MsgHostOf()
    {
        var h = new MsgHost
        {
            gdConfig = KitShared.M("broadcasts", new List<object>
            {
                KitShared.M("id", "shop", "type", "SHOP_LEVEL", "text", "商店等级 {0}", "priority", 2.0,
                    "params", new List<object> { "3" }),
                KitShared.M("id", "shop_hi", "type", "SHOP_LEVEL", "text", "商店等级高 {0}", "priority", 3.0,
                    "params", new List<object> { "5" }),
                KitShared.M("id", "boss", "type", "BOSS_HIT", "text", "首领 {0}/{1}", "priority", 1.0),
            }),
            pubView = KitShared.M("phase", "PREP", "round", 1.0, "players", new List<object>(),
                "fields", new List<object>(), "serverNow", 111.0),
        };
        return h;
    }

    static Ctx Summarize(Ctx frame)
    {
        if (frame == null) return null;
        object Pick(string k) => frame.TryGetValue(k, out var v) ? v : null;
        return KitShared.M(
            "t", Pick("t"),
            "delta", frame.ContainsKey("delta") && Json.Truthy(frame["delta"]),
            "keys", frame.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
            "gone", Pick("gone"), "players", Pick("players"), "fields", Pick("fields"),
            "round", Pick("round"), "serverNow", Pick("serverNow"));
    }

    static List<object> MsgRows(double n)
        => new List<object> { KitShared.M("playerId", "p0", "seat", 0.0, "lp", n) };

    static void CompareMatchMessaging(string path, string root)
    {
        var got = new Ctx(StringComparer.Ordinal);

        // ---- send ----
        {
            var h = MsgHostOf();
            var human = MsgPs("p0"); var bot = MsgPs("p1", isBot: true); var gone = MsgPs("p2", left: true);
            h.players.Add(human); h.players.Add(bot); h.players.Add(gone);
            bool r1 = MatchMessaging.SendTo(h, "p0", KitShared.M("t", "x"));
            bool r2 = MatchMessaging.SendTo(h, "p1", KitShared.M("t", "x"));
            bool r3 = MatchMessaging.SendTo(h, "p2", KitShared.M("t", "x"));
            bool r4 = MatchMessaging.SendTo(h, "nope", KitShared.M("t", "x"));
            h.sendThrows = true;
            bool r5 = MatchMessaging.SendTo(h, "p0", KitShared.M("t", "x"));
            h.sendThrows = false;
            MatchMessaging.Broadcast(h, KitShared.M("t", "b"));
            h.Disposed = true;
            bool r6 = MatchMessaging.SendTo(h, "p0", KitShared.M("t", "x"));
            h.Disposed = false;
            got["send"] = KitShared.M("r1", r1, "r2", r2, "r3", r3, "r4", r4, "r5", r5, "r6", r6,
                "sends", h.sends, "bcasts", h.bcasts.Cast<object>().ToList(), "errors", h.errors);
        }

        // ---- toast ----
        {
            var h = MsgHostOf();
            var a = MsgPs("p0"); var b = MsgPs("p1", connected: false);
            h.players.Add(a); h.players.Add(b);
            MatchMessaging.Toast(h, a, "info", "普通提示");
            MatchMessaging.Toast(h, a, "warn", I18n.Msg("获得{name}", KitShared.M(
                "name", KitShared.M("dn", "玛恩纳"), "n", 3.0, "bad", KitShared.M("x", 1.0))));
            MatchMessaging.Toast(h, b, "info", "断线的人收不到");
            MatchMessaging.Toast(h, null, "info", "x");
            got["toast"] = KitShared.M("sends", h.sends);
        }

        // ---- ticker ----
        {
            var h = MsgHostOf();
            MatchMessaging.TickerFor(h, "SHOP_LEVEL", new List<object> { 4.0 });
            MatchMessaging.TickerFor(h, "SHOP_LEVEL", new List<object> { 6.0 }, param: "5");
            MatchMessaging.TickerFor(h, "BOSS_HIT", new List<object> { 250000.0, 500000.0 });
            MatchMessaging.TickerFor(h, "NOPE", new List<object> { 1.0 });
            var p0 = MsgPs("p0");
            h.players.Add(p0);
            MatchMessaging.TickerFor(h, "SHOP_LEVEL", new List<object> { 3.0 }, playerId: "p0", to: "p0");
            MatchMessaging.TickerText(h, "自定义 {0}", 2);
            MatchMessaging.TickerText(h, I18n.Msg("【{label}】开始", KitShared.M("label", "联盟")));
            MatchMessaging.TickerText(h, null);
            MatchMessaging.TickerText(h, new string('x', 260), 0);
            var bcasts = h.bcasts.Select(f => (object)KitShared.M(
                "t", f.TryGetValue("t", out var t) ? t : null,
                "id", f.TryGetValue("id", out var id) ? id : null,
                "type", f.TryGetValue("type", out var ty) ? ty : null,
                "priority", f.TryGetValue("priority", out var pr) ? pr : null,
                "text", f.TryGetValue("text", out var tx) ? tx : null,
                "msgid", f.TryGetValue("msgid", out var mid) ? mid : null,
                "params", f.TryGetValue("params", out var pa) ? pa : null,
                "args", f.TryGetValue("args", out var ag) ? ag : null,
                "playerId", f.TryGetValue("playerId", out var pid) ? pid : null)).ToList();
            var sends = h.sends.Select(o => (object)new List<object>
            {
                ((List<object>)o)[0], KitShared.Get(((List<object>)o)[1], "t"),
                KitShared.Get(((List<object>)o)[1], "type"),
            }).ToList();
            got["ticker"] = KitShared.M("bcasts", bcasts, "sends", sends);
        }

        // ---- private ----
        {
            var h = MsgHostOf();
            var a = MsgPs("p0"); var b = MsgPs("p1", isBot: true); var mate = MsgPs("p2");
            h.players.Add(a); h.players.Add(b);
            h.mates["p0"] = mate;
            h.privViews["p0"] = KitShared.M("t", "m.private", "playerId", "p0", "v", 1.0);
            var st = new MatchMessagingState();
            MatchMessaging.MarkPrivate(h, st, a);
            var dirtyAfterMark = st.privDirty.Select(p => p.playerId).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
            MatchMessaging.Flush(h, st);
            int first = h.sends.Count;
            h.privViews["p0"] = KitShared.M("t", "m.private", "playerId", "p0", "v", 1.0);
            if (!st.privDirty.Contains(a)) st.privDirty.Add(a);
            MatchMessaging.MarkPrivate(h, st, b);
            MatchMessaging.Flush(h, st);
            var second = h.sends.Select(o => (object)((List<object>)o)[0]).ToList();
            got["private"] = KitShared.M("dirtyAfterMark", dirtyAfterMark, "first", (double)first,
                "second", second, "scouts", h.scouts.Cast<object>().ToList(),
                "lastPriv", h.LastPrivOf(a));
        }

        // ---- publicFlow ----
        {
            var h = MsgHostOf();
            var st = new MatchMessagingState();
            h.pubView = KitShared.M("phase", "PREP", "round", 1.0, "players", MsgRows(3), "fields", new List<object>(),
                "serverNow", 100.0);
            MatchMessaging.MaybeSendPublic(h, st, false);    // 0.4：第一帧就是整帧
            var f1 = Summarize(h.bcasts[0]);
            h.sched.Advance(100);
            MatchMessaging.MaybeSendPublic(h, st, false);    // nothing changed
            int frames2 = h.bcasts.Count;
            h.sched.Advance(100);
            h.pubView = KitShared.M("phase", "PREP", "round", 2.0, "players", MsgRows(2), "fields", new List<object>(),
                "serverNow", 200.0);
            MatchMessaging.MaybeSendPublic(h, st, false);
            var f3 = Summarize(h.bcasts.Count > 1 ? h.bcasts[1] : null);
            for (int i = 0; i < 31; i++)
            {
                h.sched.Advance(100);
                h.pubView = KitShared.M("phase", "PREP", "round", 10.0 + i, "players", MsgRows(1),
                    "fields", new List<object>(), "serverNow", 300.0 + i);
                MatchMessaging.MaybeSendPublic(h, st, false);
            }
            var framesAll = h.bcasts.Select(Summarize).Cast<object>().ToList();
            h.sched.Advance(100);
            h.pubView = KitShared.M("phase", "PREP", "round", 99.0, "players", MsgRows(1),
                "fields", new List<object>(), "serverNow", 999.0);
            MatchMessaging.MaybeSendPublic(h, st, false);
            int deltaCount = framesAll.Count(o => o is Ctx d && Json.Truthy(d["delta"]));
            int fullCount = framesAll.Count(o => !(o is Ctx d && Json.Truthy(d["delta"])));
            got["publicFlow"] = KitShared.M("f1", f1, "frames2", (double)frames2, "f3", f3,
                "deltaCount", (double)deltaCount, "fullAfter", (double)fullCount,
                "frames", framesAll, "last", Summarize(h.bcasts[h.bcasts.Count - 1]),
                "errors", h.errors);
        }

        // ---- throttle ----
        {
            var h = MsgHostOf();
            var st = new MatchMessagingState();
            h.pubView = KitShared.M("phase", "PREP", "round", 1.0, "players", new List<object>(),
                "fields", new List<object>(), "serverNow", 1.0);
            st.pubDirty = true;
            MatchMessaging.Flush(h, st);
            int sentNow = h.bcasts.Count;
            h.pubView = KitShared.M("phase", "PREP", "round", 2.0, "players", new List<object>(),
                "fields", new List<object>(), "serverNow", 2.0);
            st.pubDirty = true;
            MatchMessaging.Flush(h, st);
            bool pending = st.pubTimer != null;
            h.sched.Advance(100);
            got["throttle"] = KitShared.M("sentNow", (double)sentNow, "pending", pending,
                "after", (double)h.bcasts.Count, "frames", h.bcasts.Select(Summarize).Cast<object>().ToList());
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchmessaging." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchmessaging." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchmessaging 对拍 " + count + " 项");
    }
}
