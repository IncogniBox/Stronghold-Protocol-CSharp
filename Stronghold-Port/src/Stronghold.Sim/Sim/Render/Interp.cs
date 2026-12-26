// Stronghold.Sim / Render/Interp.cs
//
// 逐行移植自原工程 public/js/render/interp.js：战斗渲染用的快照插值缓冲（纯逻辑，无 Unity 依赖）。
//   * 保留约 2 秒快照（每个 id → 元组，入缓冲时归一化）；
//   * 按到达时间估计 rate（滑动窗口、钳制，默认 2）；
//   * 渲染时钟 renderT 落后最新快照 delay 真实秒，按 rate 前进并缓慢纠偏（偏差过大硬对齐）；
//   * 外推保护：renderT 最多越过最新快照 maxExtrapolate*rate 游戏秒；
//   * sample()：按 renderT 在相邻两个快照间插值 x/y/hp/sp，flags/anim 取较旧的那个；
//   * 事件队列：b.ev 批次盖上游戏时间戳，renderT 越过时间戳后由 takeEvents() 交付。
//
// 快照元组布局（DESIGN §8.2）：[id, x, y, hp, maxHp, sp, spMax, flags, anim]，可选 elem 追加到 9..12。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>归一化后的快照。</summary>
    public sealed class SnapFrame
    {
        public double t;
        public double at;
        public object raw;
        public Dictionary<object, List<object>> units = new Dictionary<object, List<object>>();
        public List<object> down;
        public Dictionary<object, List<object>> ammo;
        public Dictionary<object, List<object>> wolves;
        public Dictionary<object, List<object>> coins;
        public Dictionary<object, List<object>> energy;
        public Dictionary<object, List<object>> charges;
        public Dictionary<object, double> layers;
        public Dictionary<object, double> neg;
        public Dictionary<object, double> stand;
        public Dictionary<object, double> standCut;
    }

    /// <summary>插值后的一帧单位状态（跨调用复用）。</summary>
    public sealed class UnitSample
    {
        public object id;
        public double x, y, hp, maxHp, sp, spMax;
        public int flags, anim;
        public double vx, vy, seen;
        public string el;
        public double elFill, elUntil, elDur;
        public List<object> ammo, wolves, coins, energy, charges;
        public double layers, neg;
    }

    public sealed class InterpEvent
    {
        public double t;
        public List<object> ev;
    }

    public static class Interp
    {
        public const int MAX_EVENTS = 6000;

        public static readonly HashSet<string> ELEMENT_KEYS =
            new HashSet<string>(StringComparer.Ordinal) { "neural", "erosion", "burn", "apoptosis", "necrosis" };

        /// <summary>可丢弃的纯表现事件（绝不改变状态）。</summary>
        public static readonly HashSet<string> COSMETIC_EVENTS =
            new HashSet<string>(StringComparer.Ordinal) { "atk", "dmg", "heal", "fx", "layer", "bounty", "cast" };

        /// <summary>shared/protocol.js fxForm：'fx' 事件里携带敌人模型 form 的（属于状态，不能丢）。</summary>
        public static string FxForm(List<object> ev)
        {
            if (ev == null || ev.Count < 5 || (ev[0] as string) != "fx") return null;
            if (!(ev[4] is Dictionary<string, object> x)) return null;
            if (!x.TryGetValue("id", out var id) || id == null) return null;
            if (!x.ContainsKey("form")) return null;
            return x["form"] as string;
        }

        /// <summary>是否可在过期/队列满时丢弃。</summary>
        public static bool IsCosmeticEvent(List<object> ev)
            => ev != null && ev.Count > 0 && ev[0] is string k && COSMETIC_EVENTS.Contains(k) && FxForm(ev) == null;

        public static bool IsCosmeticEvent(object ev) => ev is List<object> l && IsCosmeticEvent(l);

        /// <summary>b.snap / b.ev 载荷的游戏时间：优先 gt，其次 t；否则 NaN。</summary>
        public static double FrameTime(Dictionary<string, object> msg)
        {
            if (msg == null) return double.NaN;
            double t = msg.TryGetValue("gt", out var g) && g is double gd ? gd
                : msg.TryGetValue("t", out var tv) && tv is double td ? td : double.NaN;
            return double.IsNaN(t) || double.IsInfinity(t) ? double.NaN : t;
        }

        public static double Fin(object v, double d = 0)
            => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>JS 的 `v | 0`（ToInt32）。</summary>
        public static int ToI32(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0;
            double t = Math.Truncate(v);
            if (t >= -2147483648.0 && t <= 2147483647.0) return (int)t;
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return m >= 2147483648.0 ? (int)(m - 4294967296.0) : (int)m;
        }

        static bool IsSafeInteger(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v && Math.Abs(v) <= 9007199254740991.0;

        /// <summary>Number.isInteger（有限整数）。</summary>
        static bool IsInteger(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        static bool IsNumberLike(object v) => v is double;

        static List<object> ListOf(object v) => v as List<object>;

        /// <summary>归一化 b.snap；不可用时返回 null。</summary>
        public static SnapFrame NormalizeSnapshot(Dictionary<string, object> snap)
        {
            if (snap == null) return null;
            double t = FrameTime(snap);
            if (double.IsNaN(t)) return null;
            var outp = new SnapFrame { t = t, raw = snap };
            var units = outp.units;
            var list = snap.TryGetValue("units", out var uv) ? ListOf(uv) : null;
            if (list != null)
                foreach (var u in list)
                {
                    if (!(u is List<object> arr) || arr.Count < 3) continue;
                    object id = arr[0];
                    if (!(id is double || id is string)) continue;
                    if (!IsNumberLike(arr[1]) || !IsNumberLike(arr[2])) continue;
                    double x = (double)arr[1], y = (double)arr[2];
                    if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) continue;
                    units[id] = new List<object>
                    {
                        id, x, y, Fin(arr[3]), Fin(arr[4]), Fin(arr[5]), Fin(arr[6]),
                        (double)ToI32(Fin(arr[7])), (double)ToI32(Fin(arr[8])),
                    };
                }
            if (snap.TryGetValue("elem", out var ev) && ListOf(ev) is List<object> elist)
                foreach (var e in elist)
                {
                    if (!(e is List<object> ea) || ea.Count < 2 || !(ea[1] is string ek) || !ELEMENT_KEYS.Contains(ek)) continue;
                    if (!units.TryGetValue(ea[0], out var tu) || tu.Count != 9) continue;
                    tu.Add(ek);
                    tu.Add(Clamp(Fin(ea.Count > 2 ? ea[2] : null), 0, 1));
                    tu.Add(Fin(ea.Count > 3 ? ea[3] : null));
                    tu.Add(Math.Max(0, Fin(ea.Count > 4 ? ea[4] : null)));
                }
            outp.ammo = CountList(snap, "ammo", units);
            outp.wolves = CountList(snap, "wolves", units);
            outp.coins = CountList(snap, "coins", units);
            outp.energy = CountList(snap, "energy", units);
            outp.charges = CountList(snap, "charges", units);
            if (snap.TryGetValue("layers", out var lv) && ListOf(lv) is List<object> llist)
                foreach (var e in llist)
                {
                    if (!(e is List<object> ea) || !units.ContainsKey(ea[0])) continue;
                    if (!IsSafeInteger(Fin(ea.Count > 1 ? ea[1] : null, double.NaN)) || Fin(ea[1]) < 1) continue;
                    (outp.layers ?? (outp.layers = new Dictionary<object, double>()))[ea[0]] = Fin(ea[1]);
                }
            if (snap.TryGetValue("neg", out var nv) && ListOf(nv) is List<object> nlist)
                foreach (var e in nlist)
                {
                    if (!(e is List<object> ea) || !units.ContainsKey(ea[0])) continue;
                    double fill = Fin(ea.Count > 1 ? ea[1] : null, double.NaN);
                    if (double.IsNaN(fill) || !(fill > 0)) continue;
                    (outp.neg ?? (outp.neg = new Dictionary<object, double>()))[ea[0]] = Math.Min(1, fill);
                }
            if (snap.TryGetValue("down", out var dv) && ListOf(dv) is List<object> dlist)
                foreach (var d in dlist)
                {
                    if (!(d is List<object> da) || da.Count < 1) continue;
                    if (!(da[0] is double || da[0] is string)) continue;
                    var e = new List<object>
                    {
                        da[0], Fin(da.Count > 1 ? da[1] : null),
                        Math.Max(0, Fin(da.Count > 2 ? da[2] : null)),
                        (double)ToI32(Fin(da.Count > 3 ? da[3] : null)),
                    };
                    if (da.Count > 5 && IsInteger(Fin(da[4], double.NaN)) && IsInteger(Fin(da[5], double.NaN)))
                    {
                        e.Add(da[4]); e.Add(da[5]);
                    }
                    (outp.down ?? (outp.down = new List<object>())).Add(e);
                }
            if (snap.TryGetValue("stand", out var sv) && ListOf(sv) is List<object> slist)
                foreach (var e in slist)
                {
                    if (!(e is List<object> ea) || !units.ContainsKey(ea[0])) continue;
                    double until = Fin(ea.Count > 1 ? ea[1] : null, double.NaN);
                    if (double.IsNaN(until) || !(until > t)) continue;
                    (outp.stand ?? (outp.stand = new Dictionary<object, double>()))[ea[0]] = until;
                }
            if (snap.TryGetValue("standCut", out var scv) && ListOf(scv) is List<object> sclist)
                foreach (var e in sclist)
                {
                    if (!(e is List<object> ea) || !units.ContainsKey(ea[0])) continue;
                    double at = Fin(ea.Count > 1 ? ea[1] : null, double.NaN);
                    if (double.IsNaN(at) || at < 0 || at > t) continue;
                    (outp.standCut ?? (outp.standCut = new Dictionary<object, double>()))[ea[0]] = at;
                }
            return outp;
        }

        /// <summary>[[id, left, max]] → id → [left, max]（ammo/wolves/coins/energy/charges）。</summary>
        static Dictionary<object, List<object>> CountList(Dictionary<string, object> snap, string key,
            Dictionary<object, List<object>> units)
        {
            if (!snap.TryGetValue(key, out var lv) || !(lv is List<object> list)) return null;
            Dictionary<object, List<object>> m = null;
            foreach (var e in list)
            {
                if (!(e is List<object> ea) || ea.Count < 3 || !units.ContainsKey(ea[0])) continue;
                double left = Fin(ea[1], double.NaN), max = Fin(ea[2], double.NaN);
                if (!IsSafeInteger(left) || !IsSafeInteger(max) || left < 0 || max < 1 || left > max) continue;
                (m ?? (m = new Dictionary<object, List<object>>()))[ea[0]] = new List<object> { left, max };
            }
            return m;
        }
    }

    /// <summary>render/interp.js 的 SnapshotBuffer。</summary>
    public sealed class SnapshotBuffer
    {
        public double delay, defaultRate, minRate, maxRate, maxExtrapolate, keep, teleport, snapAfter;
        public List<SnapFrame> snaps = new List<SnapFrame>();
        public List<(double t, double at)> arrivals = new List<(double, double)>();
        public double rate;
        public double renderT = double.NaN;
        public double lastNow = double.NaN;
        public double interval;
        public List<InterpEvent> events = new List<InterpEvent>();
        public Dictionary<string, object> meta;

        public SnapshotBuffer(Dictionary<string, object> options = null)
        {
            var opts = options ?? new Dictionary<string, object>();
            double O(string k, double d) => opts.TryGetValue(k, out var v) ? Interp.Fin(v, d) : d;
            delay = Math.Max(0, O("delay", 0.1));
            defaultRate = Interp.Clamp(O("rate", 2), 0.05, 20);
            minRate = O("minRate", 0.25);
            maxRate = O("maxRate", 8);
            maxExtrapolate = Math.Max(0, O("maxExtrapolate", 0.12));
            keep = Math.Max(0.5, O("keep", 2.5));
            teleport = Math.Max(0.5, O("teleport", 2.5));
            snapAfter = Math.Max(0.2, O("snapAfter", 0.75));
            Reset();
        }

        public void Reset()
        {
            snaps = new List<SnapFrame>();
            arrivals = new List<(double, double)>();
            rate = defaultRate;
            renderT = double.NaN;
            lastNow = double.NaN;
            interval = 0.1 * defaultRate / 2;
            events = new List<InterpEvent>();
            meta = null;
        }

        public double NewestT => snaps.Count > 0 ? snaps[snaps.Count - 1].t : double.NaN;
        public double OldestT => snaps.Count > 0 ? snaps[0].t : double.NaN;
        public int Size => snaps.Count;

        public bool Push(Dictionary<string, object> snap, double now)
        {
            var s = Interp.NormalizeSnapshot(snap);
            if (s == null) return false;
            now = Interp.Fin(now, double.IsNaN(lastNow) ? 0 : lastNow);
            double newest = NewestT;
            if (snaps.Count > 0)
            {
                if (s.t < newest - 5) Reset();          // 服务器重开（新战斗）：旧事件作废
                else if (s.t <= newest) return false;
            }
            s.at = now;
            var prev = snaps.Count > 0 ? snaps[snaps.Count - 1] : null;
            if (prev != null)
            {
                double dt = s.t - prev.t;
                if (dt > 0 && dt < 2) interval = interval * 0.8 + dt * 0.2;
            }
            snaps.Add(s);
            meta = (Dictionary<string, object>)s.raw;
            arrivals.Add((s.t, now));
            while (arrivals.Count > 2 && now - arrivals[0].at > 1.5) arrivals.RemoveAt(0);
            if (arrivals.Count >= 4)
            {
                var a = arrivals[0];
                var b = arrivals[arrivals.Count - 1];
                double dReal = b.at - a.at, dGame = b.t - a.t;
                if (dReal > 0.2 && dGame > 0)
                    rate = Interp.Clamp(rate * 0.7 + (dGame / dReal) * 0.3, minRate, maxRate);
            }
            double horizon = s.t - keep * rate;
            while (snaps.Count > 2 && snaps[1].t < horizon) snaps.RemoveAt(0);
            if (double.IsNaN(renderT)) renderT = Math.Max(snaps[0].t, s.t - delay * rate);
            else if (renderT < snaps[0].t) renderT = snaps[0].t;
            return true;
        }

        public int PushEvents(List<object> evs, double now, double t)
        {
            if (evs == null || evs.Count == 0) return 0;
            double stamp = !double.IsNaN(t) && !double.IsInfinity(t) ? t : double.NaN;
            if (double.IsNaN(stamp))
            {
                double n = NewestT;
                stamp = !double.IsNaN(n) ? n - interval * 0.5 : (double.IsNaN(renderT) ? 0 : renderT);
            }
            int added = 0;
            foreach (var raw in evs)
            {
                if (!(raw is List<object> ev) || ev.Count == 0 || !(ev[0] is string)) continue;
                events.Add(new InterpEvent { t = stamp, ev = ev });
                added++;
            }
            if (events.Count > Interp.MAX_EVENTS)
            {
                var keep = new List<InterpEvent>();
                int excess = events.Count - Interp.MAX_EVENTS, shed = 0;
                foreach (var e in events)
                {
                    if (shed < excess && Interp.IsCosmeticEvent(e.ev)) { shed++; continue; }
                    keep.Add(e);
                }
                events = keep.Count > Interp.MAX_EVENTS * 2
                    ? keep.GetRange(keep.Count - Interp.MAX_EVENTS * 2, Interp.MAX_EVENTS * 2)
                    : keep;
            }
            if (events.Count > 1 && added > 0 && added < events.Count
                && events[events.Count - 1].t < events[events.Count - 1 - added].t)
                events = events.OrderBy(e => e.t).ToList();
            return added;
        }

        /// <summary>把渲染时钟推进到真实时间 now（秒）。第一个快照之前返回 NaN。</summary>
        public double Update(double now)
        {
            now = Interp.Fin(now, 0);
            if (snaps.Count == 0) { lastNow = now; return double.NaN; }
            double dt = !double.IsNaN(lastNow) ? Interp.Clamp(now - lastNow, 0, 1) : 0;
            lastNow = now;
            double newest = NewestT;
            double target = newest - delay * rate;
            if (double.IsNaN(renderT)) renderT = target;
            renderT += dt * rate;
            double err = target - renderT;
            if (Math.Abs(err) > snapAfter * rate) renderT = target;
            else renderT += err * Math.Min(1, dt * 3);
            double cap = newest + maxExtrapolate * rate;
            if (renderT > cap) renderT = cap;
            if (renderT < snaps[0].t) renderT = snaps[0].t;
            return renderT;
        }

        public double SnapToNewest()
        {
            if (snaps.Count > 0) renderT = NewestT;
            return renderT;
        }

        /// <summary>t ≤ time 的最新快照下标（都晚于 time 时 -1）。</summary>
        int IndexAt(double time)
        {
            int lo = 0, hi = snaps.Count - 1, ans = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (snaps[mid].t <= time) { ans = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return ans;
        }

        /// <summary>time 之后第一个快照的游戏时间；没有则 NaN。</summary>
        public double NextSnapT(double time)
        {
            int i = IndexAt(time) + 1;
            return !double.IsNaN(time) && i < snaps.Count ? snaps[i].t : double.NaN;
        }

        public List<object> DownAt(double time)
        {
            if (snaps.Count == 0 || double.IsNaN(time)) return null;
            int ia = IndexAt(time);
            return snaps[ia < 0 ? 0 : ia].down;
        }

        static double MovementStart(SnapFrame a, SnapFrame b, object id)
        {
            double until = a.stand != null && a.stand.TryGetValue(id, out var u) ? u : double.NaN;
            double cutAt = b.standCut != null && b.standCut.TryGetValue(id, out var c) ? c : double.NaN;
            bool inside = !double.IsNaN(until) && until > a.t && until <= b.t
                && !(!double.IsNaN(cutAt) && cutAt >= a.t && cutAt <= b.t);
            return inside ? until : a.t;
        }

        static bool Redeployed(List<object> a, List<object> b)
            => Convert.ToInt32(b[8]) == Snapshot.Anim.DEPLOY && Convert.ToInt32(a[8]) != Snapshot.Anim.DEPLOY;

        /// <summary>time（默认 renderT）处的插值状态；返回/复用 out 里的 UnitSample。</summary>
        public Dictionary<object, UnitSample> Sample(double time = double.NaN, Dictionary<object, UnitSample> outMap = null)
        {
            var outp = outMap ?? new Dictionary<object, UnitSample>();
            if (double.IsNaN(time)) time = renderT;
            if (snaps.Count == 0 || double.IsNaN(time)) { outp.Clear(); return outp; }
            int ia = IndexAt(time);
            if (ia < 0) ia = 0;
            var A = snaps[ia];
            var B = ia + 1 < snaps.Count ? snaps[ia + 1] : null;
            double span = B != null ? B.t - A.t : 0;
            double alpha = B != null && span > 0 ? Interp.Clamp((time - A.t) / span, 0, 1) : 0;
            var P = B == null && ia > 0 ? snaps[ia - 1] : null;
            double ext = B == null ? Interp.Clamp(time - A.t, 0, maxExtrapolate * rate) : 0;
            double stamp = A.t;
            foreach (var kv in A.units)
            {
                object id = kv.Key;
                var a = kv.Value;
                if (!outp.TryGetValue(id, out var o))
                {
                    o = new UnitSample { id = id };
                    outp[id] = o;
                }
                var b = B != null ? (B.units.TryGetValue(id, out var bb) ? bb : null) : null;
                if (b != null)
                {
                    double dx = (double)b[1] - (double)a[1], dy = (double)b[2] - (double)a[2];
                    bool tele = dx * dx + dy * dy > teleport * teleport || Redeployed(a, b);
                    double start = MovementStart(A, B, id);
                    double moveSpan = B.t - start;
                    double moveAlpha = moveSpan > 0 ? Interp.Clamp((time - start) / moveSpan, 0, 1) : 0;
                    o.x = tele ? (alpha < 1 ? (double)a[1] : (double)b[1]) : (double)a[1] + dx * moveAlpha;
                    o.y = tele ? (alpha < 1 ? (double)a[2] : (double)b[2]) : (double)a[2] + dy * moveAlpha;
                    o.vx = !tele && moveSpan > 0 && (start == A.t || time >= start) ? dx / moveSpan : 0;
                    o.vy = !tele && moveSpan > 0 && (start == A.t || time >= start) ? dy / moveSpan : 0;
                    o.hp = (double)a[3] + ((double)b[3] - (double)a[3]) * alpha;
                    o.maxHp = (double)b[4] != 0 ? (double)b[4] : (double)a[4];
                    o.sp = (double)a[5] + ((double)b[5] - (double)a[5]) * alpha;
                    o.spMax = (double)b[6] != 0 ? (double)b[6] : (double)a[6];
                }
                else
                {
                    double vx = 0, vy = 0;
                    bool blocked = ((int)Convert.ToDouble(a[7]) & Snapshot.UF.BLOCKED) != 0;
                    bool stands = A.stand != null && A.stand.ContainsKey(id);
                    if (P != null && ext > 0 && Convert.ToInt32(a[8]) != Snapshot.Anim.DIE
                        && Convert.ToInt32(a[8]) != Snapshot.Anim.STUN && !blocked && !stands)
                    {
                        var p = P.units.TryGetValue(id, out var pp) ? pp : null;
                        double dtp = A.t - P.t;
                        double moveSpan = A.t - MovementStart(P, A, id);
                        if (p != null && dtp > 0 && moveSpan > 0)
                        {
                            double dx = (double)a[1] - (double)p[1], dy = (double)a[2] - (double)p[2];
                            if (dx * dx + dy * dy <= teleport * teleport && !Redeployed(p, a))
                            {
                                vx = dx / moveSpan; vy = dy / moveSpan;
                            }
                        }
                    }
                    o.x = (double)a[1] + vx * ext;
                    o.y = (double)a[2] + vy * ext;
                    o.vx = vx; o.vy = vy;
                    o.hp = (double)a[3]; o.maxHp = (double)a[4]; o.sp = (double)a[5]; o.spMax = (double)a[6];
                }
                if (o.hp > o.maxHp && o.maxHp > 0) o.hp = o.maxHp;
                else if (!(o.hp > 0)) o.hp = 0;
                o.flags = (int)Convert.ToDouble(a[7]);
                o.anim = (int)Convert.ToDouble(a[8]);
                if (a.Count > 9)
                {
                    o.el = (string)a[9]; o.elFill = (double)a[10]; o.elUntil = (double)a[11]; o.elDur = (double)a[12];
                }
                else if (o.el != null)
                {
                    o.el = null; o.elFill = 0; o.elUntil = 0; o.elDur = 0;
                }
                o.ammo = A.ammo != null && A.ammo.TryGetValue(id, out var am) ? am : null;
                o.wolves = A.wolves != null && A.wolves.TryGetValue(id, out var wv) ? wv : null;
                o.coins = A.coins != null && A.coins.TryGetValue(id, out var cn) ? cn : null;
                o.energy = A.energy != null && A.energy.TryGetValue(id, out var en) ? en : null;
                o.charges = A.charges != null && A.charges.TryGetValue(id, out var ch) ? ch : null;
                o.layers = A.layers != null && A.layers.TryGetValue(id, out var ly) ? ly : 0;
                o.neg = A.neg != null && A.neg.TryGetValue(id, out var ng) ? ng : 0;
                o.seen = stamp;
            }
            var drop = outp.Keys.Where(k => !A.units.ContainsKey(k)).ToList();
            foreach (var k in drop) outp.Remove(k);
            return outp;
        }

        /// <summary>交付 time 之前（含）的事件；dropCosmeticBefore 之前的纯表现事件被丢弃。</summary>
        public List<object> TakeEvents(double time, List<object> outp = null,
            double? dropCosmeticBefore = null, Dictionary<object, double> late = null)
        {
            var o = outp ?? new List<object>();
            if (events.Count == 0 || double.IsNaN(time)) return o;
            int n = 0;
            while (n < events.Count && events[n].t <= time) n++;
            if (n == 0) return o;
            for (int i = 0; i < n; i++)
            {
                var e = events[i];
                if (dropCosmeticBefore.HasValue && e.t < dropCosmeticBefore.Value)
                {
                    if (Interp.IsCosmeticEvent(e.ev)) continue;
                    if (late != null) late[e.ev] = time - e.t;
                }
                o.Add(e.ev);
            }
            events.RemoveRange(0, n);
            return o;
        }

        /// <summary>预看：(from, to] 内的事件（升序，不消费）。</summary>
        public void ForEachUpcoming(double from, double to, Action<List<object>, double> fn)
        {
            foreach (var e in events)
            {
                if (e.t > to) break;
                if (e.t > from) fn(e.ev, e.t);
            }
        }

        public List<object> FlushEvents(List<object> outp = null)
        {
            var o = outp ?? new List<object>();
            foreach (var e in events) o.Add(e.ev);
            events.Clear();
            return o;
        }
    }
}
