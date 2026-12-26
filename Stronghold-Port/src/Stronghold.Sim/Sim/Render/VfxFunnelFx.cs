// Stronghold.Sim / Sim/Render/VfxFunnelFx.cs
//
// public/js/render/vfx/funnelfx.js：驭械术士的浮游单元（FunnelFx）。计划来自 VfxFunnels.FunnelPlan。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    /// <summary>浮游单元效果的句柄（kill = 客户端停用而不留生命周期残影）。</summary>
    public interface IFunnelHandle
    {
        bool Alive { get; }
        void Stop();
        void Kill();
    }

    /// <summary>渲染层的一次 track 回调可改的字段。</summary>
    public sealed class FxTrack
    {
        public double[] Anchor = new double[3];
        public bool Mirror, Jit;
        public double Yaw, Pitch;
    }

    public sealed class FunnelPlayOpts
    {
        public object follow, loop, important, skip, flipFrom;
        public Action<FxTrack> track;
    }

    public interface IFunnelFxWiring
    {
        bool Active { get; }
        Dictionary<string, object> Idx { get; }
        double Time { get; }
        List<TalentFxTimer> Timers { get; }
        object Tier { get; }
        double? HeightAt(int row, int col);
        IFunnelHandle SpawnTracked(string key, double[] pos, double groundZ, bool loop, bool important,
            Action<FxTrack> track);
        object LibDef(string key);
        Dictionary<string, object> RecordOf(Dictionary<string, object> info);
        object UnitKeyOf(Dictionary<string, object> v);
        string FxKey(string key, Dictionary<string, object> v);
        Dictionary<string, object> UnitOf(Dictionary<string, object> v);
        Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v);
        Dictionary<string, object> Pose(Dictionary<string, object> v);
        Dictionary<string, object> SkinFor(Dictionary<string, object> v);
        Dictionary<string, object> ViewOf(object id);
        bool SkillOn(Dictionary<string, object> v);
        string SkillId(Dictionary<string, object> v);
        double SkillsFrame { get; }
        IFunnelHandle PlayOn(string key, Dictionary<string, object> v, FunnelPlayOpts o);
        double FlightTime(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind);
        void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, double? mount);
    }

    public sealed class VfxFunnelFx
    {
        public const double RETURN_S = 2;
        public const double LUNGE_S = 0.85;
        const double SNAP = 0.6;
        const double HIT_WINDOW = 0.35;
        const double FLY_H = 0.3;

        static readonly Dictionary<string, double> DIR_ANGLE = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["RIGHT"] = 0, ["UP"] = Math.PI / 2, ["LEFT"] = Math.PI, ["DOWN"] = -Math.PI / 2,
        };

        public sealed class FunnelUnit
        {
            public object id, key;
            public Dictionary<string, object> v;
            public Dictionary<string, object> plan, rec, srec;
            public string dmgType;
            public double attachN, frame = -1, fxFrame = -1, fxK, remoteN, seen, lastT = double.NaN, s3Wait = double.NaN;
            public Dictionary<string, HomeEntry> home = new Dictionary<string, HomeEntry>(StringComparer.Ordinal);
            public Dictionary<string, OutEntry> outM = new Dictionary<string, OutEntry>(StringComparer.Ordinal);
            public Dictionary<object, Pend> pend = new Dictionary<object, Pend>();
            public HashSet<string> remote = new HashSet<string>(StringComparer.Ordinal);
            public List<Dictionary<string, object>> targets = new List<Dictionary<string, object>>();
            public bool overload, appearNext, drawable;
            public bool? skillOn;
            public S3State s3;
            public string lastMode;
        }

        public sealed class HomeEntry
        {
            public IFunnelHandle h;
            public string key;
            public double? mount;
            public Dictionary<string, object> unit;
        }

        public sealed class OutEntry
        {
            public double until;
            public IFunnelHandle hit;
            public double n, t1, seed;
        }

        public sealed class Pend
        {
            public string mode;
            public double t, window, n, t1;
            public bool body;
            public List<double> units = new List<double>();
        }

        public sealed class S3State
        {
            public List<Drone> drones = new List<Drone>();
            public double n;
            public bool drawable;
        }

        public sealed class Drone
        {
            public double k, x, y, hx, hy, v, age, idleT, seed;
            public Dictionary<string, object> unit, t;
            public string phase;
            public double[] orbit;
            public IFunnelHandle h, trace, latched;
            public string latchedKey;
            public FunnelUnit ownerU;
        }

        readonly IFunnelFxWiring _w;
        readonly Dictionary<object, FunnelUnit> _units = new Dictionary<object, FunnelUnit>();
        readonly Dictionary<string, Dictionary<string, object>> _plans =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        List<Dictionary<string, object>> _views = new List<Dictionary<string, object>>();
        int _sweep;
        object _tier;
        bool _wasActive;

        public VfxFunnelFx(IFunnelFxWiring w)
        {
            _w = w;
        }

        // ---- 工具 ----------------------------------------------------------------------------------------------------

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static string JsStr(object v) => StrKey(v);

        static string JsStrOr(object v, string dflt) => Truthy(v) ? StrKey(v) : dflt;

        static double JsNum(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            }
            return double.NaN;
        }

        static int ToInt32(object v)
        {
            var d = JsNum(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d) % 4294967296.0;
            if (d < 0) d += 4294967296.0;
            return (int)(d >= 2147483648.0 ? d - 4294967296.0 : d);
        }

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        static object IdOf(Dictionary<string, object> v)
        {
            var info = Get(v, "info") as Dictionary<string, object>;
            var id = Get(info, "id");
            return id ?? Get(v, "id");
        }

        static bool AliveV(Dictionary<string, object> v)
            => v != null && !Truthy(Get(v, "destroyed")) && !Equals(Get(v, "alive"), false);

        static bool FiniteV(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>seed 化的 [0,1)（rnd）。</summary>
        static double Rnd(object id, int n)
        {
            uint h = 2166136261;
            foreach (char c in (id == null ? "" : JsStr(id)))
                h = unchecked((h ^ c) * 16777619u);
            h = unchecked((h ^ (uint)(n | 0)) * 2654435761u);
            h ^= h >> 15;
            return h / 4294967296.0;
        }

        void Later(double s, Action fn) => VfxSkillFx.Later(_w.Timers, _w.Time, s, fn);

        // ---- 解析 ----------------------------------------------------------------------------------------------------

        public FunnelUnit Of(Dictionary<string, object> v)
        {
            if (v == null || _w.Idx == null) return null;
            var id = IdOf(v);
            if (id == null) return null;
            if (!_units.TryGetValue(id, out var U))
            {
                U = null;
                var info = Get(v, "info") as Dictionary<string, object>;
                if (info != null && !Equals(Get(info, "side"), "enemy") && !Equals(Get(info, "kind"), "device")
                    && !Equals(Get(info, "kind"), "item"))
                {
                    var key = _w.UnitKeyOf(v);
                    var plan = Plan(key);
                    if (plan != null)
                    {
                        var rec = Record(info);
                        var diy = Get(info, "diy") as Dictionary<string, object>;
                        double? si = IntOf(Get(diy, "skillIndex")) ?? IntOf(Get(info, "skillIndex"));
                        var srec = VfxSkills.SkillRecordOf(rec, si.HasValue ? (double?)si.Value : null);
                        U = new FunnelUnit
                        {
                            id = id, key = key, v = v, plan = plan, rec = rec, srec = srec,
                            dmgType = Get(rec, "dmgType") is string dt ? dt : null,
                        };
                    }
                }
                _units[id] = U;
            }
            if (U != null) U.v = v;
            return U;
        }

        Dictionary<string, object> Record(Dictionary<string, object> info)
        {
            try { return _w.RecordOf(info); } catch { return null; }
        }

        public Dictionary<string, object> Plan(object key)
        {
            if (!Truthy(key) || _w.Idx == null) return null;
            var k = JsStr(key);
            if (!_plans.TryGetValue(k, out var p))
            {
                p = VfxFunnels.FunnelPlan(_w.Idx, k);
                _plans[k] = p;
            }
            return p;
        }

        bool On(FunnelUnit U) => U.skillOn ?? (U.v != null && _w.SkillOn(U.v));

        bool Has(string key, Dictionary<string, object> v = null) => Truthy(_w.FxKey(key, v));

        string ModeName(FunnelUnit U, Dictionary<string, object> v)
        {
            var u = _w.UnitOf(v);
            var m = u != null ? _w.ModeOf(u, v) : null;
            return Get(m, "name") as string ?? "Default";
        }

        double Count(FunnelUnit U, Dictionary<string, object> m)
        {
            var funnels = Arr(Get(m, "funnels"));
            double n = funnels.Count;
            double k = U.attachN > 0 ? U.attachN : VfxFunnels.InitialCount(U.srec, n);
            if (On(U))
            {
                var c = JsNum(Get(Get(U.srec, "bb") as Dictionary<string, object>, "attack@cnt"));
                if (U.remoteN > 0) k = Math.Max(k, U.remoteN);
                else if (!double.IsNaN(c) && !double.IsInfinity(c) && c >= 0) k = Math.Max(k, 1 + Math.Floor(c));
            }
            return Math.Max(1, Math.Min(n, k));
        }

        /// <summary>这是浮游单元的 passive general ability 的 binding（由 FunnelFx 画）。</summary>
        public bool Owns(object unitKey, Dictionary<string, object> b)
        {
            if (b == null || !Equals(Get(b, "source"), "ability") || !Truthy(Get(b, "node"))) return false;
            var plan = Plan(unitKey);
            var idle = plan != null ? Get(plan, "idleNodes") as List<object> : null;
            return idle != null && idle.Any(x => Equals(x, Get(b, "node")));
        }

        // ---- home ----------------------------------------------------------------------------------------------------

        sealed class Want
        {
            public string key;
            public double? mount;
            public Dictionary<string, object> unit;
        }

        List<Want> WantList(FunnelUnit U, Dictionary<string, object> v, string mode)
        {
            var outp = new List<Want>();
            bool back = Truthy(Get(_w.Pose(v), "back"));
            var modes = Get(U.plan, "modes") as Dictionary<string, object>;
            var m = modes != null && modes.TryGetValue(mode, out var mv) ? Obj(mv) : null;
            var d = Get(U.plan, "dispersed") as Dictionary<string, object>;
            if (d != null && U.s3 != null) return outp;
            if (m != null)
            {
                if (!Truthy(Get(m, "idle"))) return outp;
                double n = Count(U, m);
                var funnels = Arr(Get(m, "funnels"));
                foreach (var fRaw in funnels.Take((int)n))
                {
                    var f = Obj(fRaw);
                    if (!Truthy(Get(f, "idle")) || U.outM.ContainsKey(mode + "|" + JsStr(Get(f, "i")))) continue;
                    string key = U.overload && Truthy(Get(f, "overload"))
                        ? JsStr(Get(f, "overload")) : JsStr(Get(f, "idle"));
                    if (back && Truthy(Get(f, "back")) && !(U.overload && Truthy(Get(f, "overload"))))
                        key = JsStr(Get(f, "back"));
                    if (!Has(key, v)) continue;
                    outp.Add(new Want { key = key, mount = MountOf(key), unit = f });
                }
                return outp;
            }
            if (d != null && Arr(Get(d, "modes")).Any(x => Equals(x, mode))) return outp;
            foreach (var gRaw in Arr(Get(U.plan, "general")))
            {
                var g = Obj(gRaw);
                if (!Arr(Get(g, "modes")).Any(x => Equals(x, mode))) continue;
                foreach (var eRaw in Arr(Get(g, "idle")))
                {
                    var e = Obj(eRaw);
                    var key = JsStr(Get(e, "key"));
                    if (!Has(key, v)) continue;
                    outp.Add(new Want { key = key, mount = IntOf(Get(e, "mount")).HasValue ? (double?)IntOf(Get(e, "mount")).Value : null, unit = null });
                }
            }
            return outp;
        }

        double? MountOf(string key)
        {
            var s = Get(Get(_w.Idx, "prefabs") as Dictionary<string, object>, key) as Dictionary<string, object>;
            return IntOf(Get(s, "follow")).HasValue ? (double?)IntOf(Get(s, "follow")).Value : null;
        }

        IFunnelHandle HomeShot(FunnelUnit U, string key)
        {
            if (!Has(key, U.v) || U.v == null) return null;
            return _w.PlayOn(key, U.v, new FunnelPlayOpts { follow = true });
        }

        void SyncHome(FunnelUnit U, Dictionary<string, object> v, string mode)
        {
            var want = WantList(U, v, mode);
            var keys = new HashSet<string>(want.Select(e => e.key + "|" + (e.mount.HasValue ? JsStr(e.mount.Value) : "null")), StringComparer.Ordinal);
            foreach (var k in U.home.Keys.ToList())
            {
                var t = U.home[k];
                if (!keys.Contains(k) || !t.h.Alive)
                {
                    if (!keys.Contains(k)) t.h.Stop();
                    U.home.Remove(k);
                }
            }
            foreach (var e in want)
            {
                var k = e.key + "|" + (e.mount.HasValue ? JsStr(e.mount.Value) : "null");
                if (U.home.TryGetValue(k, out var cur)) { cur.unit = e.unit; continue; }
                if (U.appearNext && e.unit != null && Truthy(Get(e.unit, "appear")))
                    HomeShot(U, JsStr(Get(e.unit, "appear")));
                var h = _w.PlayOn(e.key, v, new FunnelPlayOpts { follow = true, loop = true, important = true });
                if (h != null) U.home[k] = new HomeEntry { h = h, key = e.key, mount = e.mount, unit = e.unit };
            }
            U.appearNext = false;
        }

        OutEntry Leave(FunnelUnit U, string mode, Dictionary<string, object> f, double until)
        {
            var slot = mode + "|" + JsStr(Get(f, "i"));
            if (U.outM.TryGetValue(slot, out var o))
            {
                o.until = Math.Max(o.until, until);
                return o;
            }
            var rec = new OutEntry { until = until };
            U.outM[slot] = rec;
            var idleMount = MountOf(JsStr(Get(f, "idle")));
            foreach (var k in U.home.Keys.ToList())
            {
                var t = U.home[k];
                if (ReferenceEquals(t.unit, f) || (t.unit == null && Nullable.Equals(t.mount, idleMount)))
                {
                    t.h.Kill();
                    U.home.Remove(k);
                }
            }
            if (Truthy(Get(f, "disappear"))) HomeShot(U, JsStr(Get(f, "disappear")));
            return rec;
        }

        void Back(FunnelUnit U, string slot, Dictionary<string, object> f)
        {
            U.outM.TryGetValue(slot, out var o);
            U.outM.Remove(slot);
            if (o != null && o.hit != null) o.hit.Stop();
            if (f != null && Truthy(Get(f, "appear")) && U.v != null && AliveV(U.v))
            {
                var mode = ModeName(U, U.v);
                if (WantList(U, U.v, mode).Any(e => ReferenceEquals(e.unit, f)))
                    HomeShot(U, JsStr(Get(f, "appear")));
            }
        }

        // ---- 攻击 ----------------------------------------------------------------------------------------------------

        Dictionary<string, object> Shot(FunnelUnit U, string mode)
        {
            bool on = _w.SkillOn(U.v);
            var sid = _w.SkillId(U.v);
            var skills = Get(U.plan, "skills") as Dictionary<string, object>;
            if (on && sid != null && skills != null && skills.TryGetValue(sid, out var s) && Truthy(s)) return Obj(s);
            return Arr(Get(U.plan, "general")).Select(Obj).FirstOrDefault(g => Arr(Get(g, "modes")).Any(x => Equals(x, mode)));
        }

        public bool CastStart(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind,
            Dictionary<string, object> info = null)
        {
            info = info ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var U = Active() ? Of(src) : null;
            if (U == null || tgt == null) return false;
            var mode = ModeName(U, src);
            if (Modes(U).ContainsKey(mode)) return false;
            var g = Shot(U, mode);
            return Casts(U, g, "start", info) > 0;
        }

        Dictionary<string, object> Modes(FunnelUnit U) => Get(U.plan, "modes") as Dictionary<string, object>
            ?? new Dictionary<string, object>(StringComparer.Ordinal);

        int Casts(FunnelUnit U, Dictionary<string, object> g, string phase, Dictionary<string, object> info)
        {
            int n = 0;
            foreach (var eRaw in Arr(Get(g, "cast")))
            {
                var e = Obj(eRaw);
                if (phase != "all" && !Equals(Get(e, "phase"), phase)) continue;
                var skip = phase == "start" ? Get(info, "skip") : null;
                var h = _w.PlayOn(JsStr(Get(e, "key")), U.v, new FunnelPlayOpts { follow = true, skip = skip });
                if (h == null) continue;
                n++;
                if (Truthy(Get(e, "loop")))
                {
                    var left = JsNum(Get(info, "left"));
                    Later(phase == "start" && left > 0 ? Math.Min(3, left) : 0.6, () => h.Stop());
                }
            }
            return n;
        }

        /// <summary>b.ev 'atk'：浮游单元的那一部分；{skipBody} 或 null。</summary>
        public Dictionary<string, object> Attack(Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, bool again = false, bool wound = false)
        {
            var U = Active() ? Of(src) : null;
            if (U == null || tgt == null || string.IsNullOrEmpty(kind) || kind == "none") return null;
            var mode = ModeName(U, src);
            var m = Modes(U).TryGetValue(mode, out var mv) ? Obj(mv) : null;
            if (m == null)
            {
                var g = Shot(U, mode);
                if (g == null || again) return D("skipBody", false);
                Casts(U, g, wound ? "strike" : "all", new Dictionary<string, object>(StringComparer.Ordinal));
                var pk = JsStr(Get(g, "projectileKey"));
                var proj = pk != null
                    ? Get(Get(_w.Idx, "projectiles") as Dictionary<string, object>, pk) as Dictionary<string, object>
                    : null;
                if (proj != null)
                    _w.Fly(proj, src, tgt, kind, time,
                        IntOf(Get(g, "mount")).HasValue ? (double?)IntOf(Get(g, "mount")).Value : null);
                return D("skipBody", false);
            }
            if (U.remote.Contains(mode)) return D("skipBody", false);
            var fr = _w.SkillsFrame;
            if (U.frame != fr) { U.frame = fr; U.targets = new List<Dictionary<string, object>>(); }
            int j = U.targets.Count;
            U.targets.Add(tgt);
            var tid = IdOf(tgt);
            var window = _w.FlightTime(src, tgt, kind) + HIT_WINDOW;
            if (j == 0)
            {
                U.pend[tid] = new Pend { mode = mode, t = time, window = window, body = true };
                var back = _w.Time + window + LUNGE_S;
                if (Truthy(Get(m, "idle")) && Equals(Get(m, "cls"), "MultiFunnelsNormalAttack"))
                {
                    var funnels = Arr(Get(m, "funnels"));
                    foreach (var f in funnels.Take((int)Count(U, m))) Leave(U, mode, Obj(f), back);
                }
            }
            else
            {
                if (j == 1)
                {
                    var firstId = IdOf(U.targets[0]);
                    if (U.pend.TryGetValue(firstId, out var p0) && p0.t == time && p0.body)
                    {
                        p0.body = false;
                        p0.units = new List<double> { 0 };
                    }
                }
                if (U.pend.TryGetValue(tid, out var p) && p.t == time && !p.body) p.units.Add(j);
                else U.pend[tid] = new Pend { mode = mode, t = time, window = window, body = false, units = new List<double> { j } };
            }
            return D("skipBody", j > 0);
        }

        /// <summary>b.ev 'dmg'：附着的浮游单元命中落地。</summary>
        public bool Damage(Dictionary<string, object> v, double time, string type = null)
        {
            if (!Active() || v == null) return false;
            var tid = IdOf(v);
            bool drew = false;
            foreach (var U in _units.Values)
            {
                if (U == null || !U.pend.TryGetValue(tid, out var p)) continue;
                if (time - p.t > p.window || U.remote.Contains(p.mode) || (p.n > 0 && time != p.t1))
                {
                    U.pend.Remove(tid);
                    continue;
                }
                if (type != null && U.dmgType != null && type != U.dmgType) continue;
                if (p.n == 0) p.t1 = time;
                p.n++;
                if (p.body && p.n < 2) continue;
                double k = p.body ? p.n - 2
                    : (p.units.Count > 0 ? p.units[(int)Math.Min(p.n - 1, p.units.Count - 1)] : 0);
                var modes = Modes(U);
                var m = modes.TryGetValue(p.mode, out var mv) ? Obj(mv) : null;
                var funnels = m != null ? Arr(Get(m, "funnels")) : new List<object>();
                if (funnels.Count == 0) continue;
                var f = Obj(funnels[(int)Math.Min(k, funnels.Count - 1)]);
                if (f == null) continue;
                if (p.body) U.attachN = Math.Max(U.attachN, Math.Min(funnels.Count, p.n - 1));
                var groups = Arr(Get(f, "hits"));
                var g = groups.Count > 0 ? Arr(groups[0]) : new List<object>();
                foreach (var key in g)
                    if (_w.PlayOn(JsStr(key), v, new FunnelPlayOpts { flipFrom = U.v }) != null)
                        drew = true;
                var slot = p.mode + "|" + JsStr(Get(f, "i"));
                if (U.outM.TryGetValue(slot, out var o)) o.until = Math.Max(o.until, _w.Time + LUNGE_S);
                else if (Truthy(Get(m, "idle")) && k < Count(U, m)) Leave(U, p.mode, f, _w.Time + LUNGE_S);
            }
            return drew;
        }

        bool Active() => _w.Active && _w.Idx != null;

        // ---- 远程单元（kit 的 'drone' fx） ---------------------------------------------------------------------------

        Dictionary<string, object> EnemyAt(double x, double y)
        {
            Dictionary<string, object> best = null;
            double bd = SNAP;
            foreach (var v in _views)
            {
                if (v == null || !Truthy(Get(v, "isEnemy")) || !AliveV(v)) continue;
                var d = DetMath.Hypot(JsNum(Get(v, "x")) - x, JsNum(Get(v, "y")) - y);
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        bool RemoteHit(FunnelUnit U, double x, double y)
        {
            var v = U.v;
            var mode = ModeName(U, v);
            var m = Modes(U).TryGetValue(mode, out var mv) ? Obj(mv) : null;
            if (m == null) return false;
            if (!U.remote.Contains(mode))
            {
                U.remote.Add(mode);
                foreach (var tid in U.pend.Where(kv => kv.Value.mode == mode).Select(kv => kv.Key).ToList())
                    U.pend.Remove(tid);
            }
            var fr = _w.SkillsFrame;
            if (U.fxFrame != fr) { U.fxFrame = fr; U.fxK = 0; }
            double n = Count(U, m);
            var funnels = Arr(Get(m, "funnels"));
            var f = funnels.Count > 0 ? Obj(funnels[(int)(U.fxK++ % Math.Max(1, n))]) : null;
            if (f == null) return false;
            var now = _w.Time;
            var slot = mode + "|" + JsStr(Get(f, "i"));
            bool fresh = !U.outM.ContainsKey(slot);
            var o = Leave(U, mode, f, now + RETURN_S);
            o.until = now + RETURN_S;
            if (fresh) o.n = JsNum(Get(f, "i"));
            var groups = U.overload && Truthy(Get(f, "overloadHits")) ? Arr(Get(f, "overloadHits")) : Arr(Get(f, "hits"));
            var g = groups.Count > 0 ? Arr(groups[(int)(o.n % groups.Count)]) : new List<object>();
            o.n++;
            var tgt = EnemyAt(x, y) ?? D("id", "fx:" + JsStr(IdOf(v)), "x", x, "y", y, "z", 0.0);
            if (o.hit != null) { o.hit.Stop(); o.hit = null; }
            bool drew = false;
            var skin = _w.SkinFor(tgt);
            o.seed += 1;
            foreach (var keyObj in g)
            {
                var key = JsStr(keyObj);
                var j = Jitter(key, JsStr(U.id) + "|" + JsStr(Get(f, "i")), o.seed);
                Action<FxTrack> track = null;
                if (Get(tgt, "info") != null)
                    track = fx =>
                    {
                        if (AliveV(tgt))
                        {
                            var p = VfxMounts.UnitPoint(skin, "hit", _w.Pose(tgt), fx.Anchor);
                            if (!ReferenceEquals(p, fx.Anchor)) Array.Copy(p, fx.Anchor, 3);
                        }
                        else if (fx.Jit) return;
                        fx.Anchor[0] += j[0]; fx.Anchor[1] += j[1]; fx.Anchor[2] += j[2];
                        fx.Jit = true;
                    };
                var h = _w.PlayOn(key, tgt, new FunnelPlayOpts
                {
                    flipFrom = v, loop = true, important = true, track = track,
                });
                if (h != null) { drew = true; o.hit = h; }
            }
            return drew || g.Any(k => Has(JsStr(k), tgt));
        }

        double[] Jitter(string key, string id, double n)
        {
            var def = Obj(_w.LibDef(key));
            var desc = Get(def, "desc") as Dictionary<string, object>;
            var nodes = Arr(Get(desc, "nodes"));
            var b = nodes.Count > 0 ? Obj(nodes[0]) : null;
            var bs = Arr(Get(b, "behaviours"));
            var fh = bs.Select(Obj).FirstOrDefault(x => Equals(Get(x, "class"), "FunnelHitEffect"));
            List<double> r = null;
            if (Get(Obj(Get(fh, "fields")), "_randomRange") is List<object> rr)
                r = rr.Select(x => Math.Abs(JsNum(x))).ToList();
            if (r == null) return new double[] { 0, 0, 0 };
            var outp = new double[3];
            for (int i = 0; i < Math.Min(3, r.Count); i++)
                outp[i] = r[i] > 0 ? (Rnd(id, (int)n * 3 + i) * 2 - 1) * r[i] : 0;
            return outp;
        }

        // ---- 荒芜拉普兰德 S3：散开的单元 -----------------------------------------------------------------------------

        static readonly double[] SPREAD = { 0.1, 1.9, 2 };
        static readonly double[] CHASE = { 2, 1, 4 };
        const double ORBIT_R = 0.9, ORBIT_V = 1, S3_SIDE = 1.5, S3_TIMES = 1.3;

        bool ReleaseS3(FunnelUnit U, double n)
        {
            var d = Get(U.plan, "dispersed") as Dictionary<string, object>;
            var v = U.v;
            if (d == null || v == null || !(n > 0)) return false;
            bool first = U.s3 == null;
            if (first)
                U.s3 = new S3State
                {
                    drawable = Arr(Get(d, "units")).Any(u => Has(JsStr(Get(Obj(u), "main")), U.v)),
                };
            var dirStr = JsStrOr(Get(v, "dir"), "").ToUpperInvariant();
            double a0 = DIR_ANGLE.TryGetValue(dirStr, out var da) ? da
                : (JsNum(Get(v, "visFacing")) is double vf ? vf : 1) < 0 ? Math.PI : 0;
            for (int i = 0; i < (int)n; i++)
            {
                double a = a0 + 2 * Math.PI * i / n;
                int k = U.s3.drones.Count;
                var units = Arr(Get(d, "units"));
                var unit = units.Count > 0 ? Obj(units[Math.Min(k, units.Count - 1)]) : null;
                var marks = Get(d, "marks") as Dictionary<string, object>;
                var dr = new Drone
                {
                    k = k, unit = unit, x = JsNum(Get(v, "x")), y = JsNum(Get(v, "y")),
                    hx = Math.Cos(a), hy = Math.Sin(a), v = SPREAD[0], age = 0, phase = "spread",
                    latchedKey = marks != null ? Get(marks, "latched") as string : null,
                    seed = U.s3.n++, ownerU = U,
                };
                dr.h = Flight(U, dr);
                U.s3.drones.Add(dr);
            }
            if (first)
            {
                foreach (var k in U.home.Keys.ToList())
                {
                    var t = U.home[k];
                    if (t.unit != null && Truthy(Get(t.unit, "disappear"))) HomeShot(U, JsStr(Get(t.unit, "disappear")));
                    t.h.Kill();
                }
                U.home.Clear();
                foreach (var eRaw in Arr(Get(d, "start")))
                {
                    var e = Obj(eRaw);
                    var h = _w.PlayOn(JsStr(Get(e, "key")), v, new FunnelPlayOpts { follow = true, loop = true, important = true });
                    if (h != null)
                    {
                        var s = JsNum(Get(e, "s"));
                        Later(s > 0 ? s : 0.6, () => h.Stop());
                    }
                }
            }
            return U.s3.drawable;
        }

        IFunnelHandle Flight(FunnelUnit U, Drone dr)
        {
            var key = dr.unit != null ? _w.FxKey(JsStr(Get(dr.unit, "main")), U.v) : null;
            if (!Truthy(key)) return null;
            var def = Obj(_w.LibDef(key));
            var pos = FlyPos(dr);
            return _w.SpawnTracked(key, pos, pos[2], true, true, fx =>
            {
                var p = FlyPos(dr);
                fx.Anchor[0] = p[0]; fx.Anchor[1] = p[1]; fx.Anchor[2] = p[2];
                bool flip = def != null ? Truthy(Get(def, "flipIfLeft"))
                    : Truthy(Get(Obj(_w.LibDef(key)), "flipIfLeft"));
                if (flip && dr.hx < 0) { fx.Mirror = true; fx.Yaw = Math.Atan2(dr.hy, -dr.hx); }
                else { fx.Mirror = false; fx.Yaw = Math.Atan2(dr.hy, dr.hx); }
                fx.Pitch = 0;
            });
        }

        double[] FlyPos(Drone dr)
        {
            if (dr.phase == "lock" && dr.t != null && AliveV(dr.t))
            {
                var u = _w.SkinFor(dr.t);
                return VfxMounts.UnitPoint(u, "hit", _w.Pose(dr.t), new double[3]);
            }
            double g = Math.Max(0, _w.HeightAt((int)JsRound(dr.y), (int)JsRound(dr.x)) ?? 0);
            return new[] { dr.x - 10, dr.y - 9, -(g + FLY_H) };
        }

        bool Lock(FunnelUnit U, Dictionary<string, object> tgt, double x, double y)
        {
            var D0 = U.s3?.drones;
            if (D0 == null || D0.Count == 0) return false;
            double tx = tgt != null ? JsNum(Get(tgt, "x")) : x;
            double ty = tgt != null ? JsNum(Get(tgt, "y")) : y;
            bool Free(Drone dr) => dr.phase == "spread" || dr.phase == "seek" || dr.t == null || !AliveV(dr.t);
            Drone best = null;
            double bd = double.PositiveInfinity;
            foreach (var dr in D0)
            {
                if (!Free(dr)) continue;
                var d = DetMath.Hypot(dr.x - tx, dr.y - ty);
                if (d < bd) { bd = d; best = dr; }
            }
            if (best == null) return true;
            if (best.t != null && !AliveV(best.t)) Lost(U, best);
            Marks(best, null);
            best.t = tgt;
            best.phase = tgt != null ? "chase" : "seek";
            best.v = CHASE[0];
            best.orbit = null;
            var marks = Get(U.plan, "dispersed") is Dictionary<string, object> dd
                ? Get(dd, "marks") as Dictionary<string, object> : null;
            if (tgt != null && marks != null && Has(JsStr(Get(marks, "trace"))))
                best.trace = _w.PlayOn(JsStr(Get(marks, "trace")), tgt,
                    new FunnelPlayOpts { follow = true, loop = true, important = true });
            return true;
        }

        void Marks(Drone dr, Dictionary<string, object> latchOn)
        {
            if (dr.trace != null && latchOn == null) { dr.trace.Stop(); dr.trace = null; }
            if (dr.latched != null) { dr.latched.Stop(); dr.latched = null; }
            if (latchOn != null && Has(dr.latchedKey))
                dr.latched = _w.PlayOn(dr.latchedKey, latchOn,
                    new FunnelPlayOpts { follow = true, loop = true, important = true });
        }

        void Lost(FunnelUnit U, Drone dr)
        {
            double h = S3_SIDE / 2;
            var atX = dr.t != null ? JsNum(Get(dr.t, "x")) : dr.x;
            var atY = dr.t != null ? JsNum(Get(dr.t, "y")) : dr.y;
            dr.x = atX + (Rnd(U.id, (int)dr.seed * 7 + 1) * 2 - 1) * h;
            dr.y = atY + (Rnd(U.id, (int)dr.seed * 7 + 2) * 2 - 1) * h;
            dr.seed += 3;
            Marks(dr, null);
            dr.t = null;
            dr.phase = "seek";
            dr.orbit = null;
            dr.idleT = 0;
        }

        void StepS3(FunnelUnit U, double dt)
        {
            var D0 = U.s3?.drones;
            if (D0 == null || !(dt > 0)) return;
            double Acc(Drone dr, double[] lim)
            {
                double v1 = Math.Min(lim[2], dr.v + lim[1] * dt);
                double s = ((dr.v + v1) / 2) * dt;
                dr.v = v1;
                return s;
            }
            var times = JsNum(Get(Get(U.srec, "bb") as Dictionary<string, object>, "attack@times"));
            double spreadT = !double.IsNaN(times) && !double.IsInfinity(times) && times >= 0 ? times : S3_TIMES;
            foreach (var dr in D0)
            {
                if (dr.phase == "spread")
                {
                    var s = Acc(dr, SPREAD);
                    dr.x += dr.hx * s; dr.y += dr.hy * s;
                    dr.age += dt;
                    if (dr.age >= spreadT) { dr.phase = "seek"; dr.idleT = 0; }
                    continue;
                }
                if ((dr.phase == "chase" || dr.phase == "lock") && !AliveV(dr.t)) Lost(U, dr);
                if (dr.phase == "seek")
                {
                    dr.idleT += dt;
                    if (dr.idleT < 0.25) continue;
                    if (dr.orbit == null)
                        dr.orbit = new[] { dr.x - dr.hy * ORBIT_R, dr.y + dr.hx * ORBIT_R };
                    double a = Math.Atan2(dr.y - dr.orbit[1], dr.x - dr.orbit[0]) + (ORBIT_V / ORBIT_R) * dt;
                    dr.x = dr.orbit[0] + ORBIT_R * Math.Cos(a);
                    dr.y = dr.orbit[1] + ORBIT_R * Math.Sin(a);
                    dr.hx = -Math.Sin(a); dr.hy = Math.Cos(a);
                    continue;
                }
                if (dr.phase == "chase")
                {
                    var s = Acc(dr, CHASE);
                    double dx = JsNum(Get(dr.t, "x")) - dr.x, dy = JsNum(Get(dr.t, "y")) - dr.y;
                    double L = DetMath.Hypot(dx, dy);
                    if (L > s + 0.12)
                    {
                        if (L > 1e-9) { dr.hx = dx / L; dr.hy = dy / L; }
                        dr.x += dr.hx * s; dr.y += dr.hy * s;
                        continue;
                    }
                    dr.phase = "lock";
                    Marks(dr, dr.t);
                }
                if (dr.phase == "lock" && dr.t != null)
                {
                    dr.x = JsNum(Get(dr.t, "x"));
                    dr.y = JsNum(Get(dr.t, "y"));
                }
            }
        }

        bool Pulse(FunnelUnit U, double x, double y)
        {
            var D0 = U.s3?.drones;
            if (D0 == null) return false;
            Drone best = null;
            double bd = 0.5;
            foreach (var dr in D0)
            {
                if ((dr.phase != "lock" && dr.phase != "chase") || dr.t == null || !AliveV(dr.t)) continue;
                var d = DetMath.Hypot(JsNum(Get(dr.t, "x")) - x, JsNum(Get(dr.t, "y")) - y)
                    + (dr.phase == "chase" ? 0.01 : 0);
                if (d < bd) { bd = d; best = dr; }
            }
            if (best != null)
            {
                if (best.phase == "chase") { best.phase = "lock"; Marks(best, best.t); }
                var hits = Arr(Get(best.unit, "hits"));
                foreach (var key in hits.Count > 0 ? Arr(hits[0]) : new List<object>())
                    _w.PlayOn(JsStr(key), best.t, new FunnelPlayOpts { flipFrom = U.v });
                return U.s3.drawable;
            }
            Drone near = null;
            bd = 2;
            foreach (var dr in D0)
            {
                if (dr.phase == "lock") continue;
                var d = DetMath.Hypot(dr.x - x, dr.y - y);
                if (d < bd) { bd = d; near = dr; }
            }
            if (near != null && bd > 0.25)
            {
                near.x += (x - near.x) / 2;
                near.y += (y - near.y) / 2;
                if (near.orbit != null) near.orbit = null;
            }
            return U.s3.drawable;
        }

        void EndS3(FunnelUnit U)
        {
            if (U.s3 == null) return;
            foreach (var dr in U.s3.drones) { dr.h?.Stop(); Marks(dr, null); }
            U.s3 = null;
            U.appearNext = true;
        }

        // ---- 信号 ----------------------------------------------------------------------------------------------------

        public bool Skill(Dictionary<string, object> v, bool on)
        {
            var U = Of(v);
            if (U == null) return false;
            var was = U.skillOn;
            U.skillOn = on;
            if (!Active()) return false;
            if (on && !(was ?? false))
            {
                U.overload = false;
                var m = Modes(U).TryGetValue(ModeName(U, v), out var mv) ? Obj(mv) : null;
                if (m != null && !Truthy(Get(m, "idle")))
                {
                    foreach (var k in U.home.Keys.ToList())
                    {
                        var t = U.home[k];
                        if (t.unit != null && Truthy(Get(t.unit, "disappear")))
                            HomeShot(U, JsStr(Get(t.unit, "disappear")));
                        t.h.Kill();
                    }
                    U.home.Clear();
                }
                else if (m != null) U.appearNext = true;
                return false;
            }
            if (!on && (was ?? false))
            {
                var mode = ModeName(U, v);
                var mounts = new HashSet<double?>(WantList(U, v, mode).Select(e => e.mount));
                foreach (var slot in U.outM.Keys.ToList())
                {
                    var o = U.outM[slot];
                    var parts = slot.Split('|');
                    var m0 = parts[0];
                    int idx = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    var mm = Modes(U).TryGetValue(m0, out var mvv) ? Obj(mvv) : null;
                    var funnels = Arr(Get(mm, "funnels"));
                    var f = idx >= 0 && idx < funnels.Count ? Obj(funnels[idx]) : null;
                    if (o.hit != null) o.hit.Stop();
                    U.outM.Remove(slot);
                    if (f != null && Truthy(Get(f, "appear"))
                        && mounts.Contains(MountOf(JsStr(Get(f, "appear")))))
                        HomeShot(U, JsStr(Get(f, "appear")));
                }
                if (U.s3 != null) EndS3(U);
                var prev = U.lastMode != null && Modes(U).TryGetValue(U.lastMode, out var pv) ? Obj(pv) : null;
                if (prev != null && !Truthy(Get(prev, "idle"))) U.appearNext = true;
                U.overload = false;
                U.remoteN = 0;
            }
            return false;
        }

        public bool SimFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            if (!Active() || extra == null) return false;
            if (kind == "droneLock")
            {
                var U = Get(extra, "src") != null ? Of(_w.ViewOf(Get(extra, "src"))) : null;
                if (U == null) return false;
                var d = Get(U.plan, "dispersed") as Dictionary<string, object>;
                if (d != null && U.s3 != null)
                    return Lock(U, _w.ViewOf(Get(extra, "id")), x, y) && U.s3.drawable;
                return Drawable(U) && RemoteMode(U) != null;
            }
            var U2 = Get(extra, "id") != null ? Of(_w.ViewOf(Get(extra, "id"))) : null;
            if (U2 == null) return false;
            if (kind == "drones")
            {
                double n = Math.Max(0, Math.Floor(JsNum(Get(extra, "n"))));
                if (Get(U2.plan, "dispersed") != null && DispersedMode(U2)) return ReleaseS3(U2, n);
                if (RemoteMode(U2) != null) { U2.remoteN += n; return Drawable(U2); }
                return false;
            }
            if (kind == "drone")
            {
                if (U2.s3 != null) return Pulse(U2, x, y);
                if (RemoteMode(U2) != null) return RemoteHit(U2, x, y);
                return false;
            }
            if (kind == "overload")
            {
                var m = RemoteMode(U2);
                if (m == null) return false;
                bool any = Arr(Get(m, "funnels")).Any(f =>
                {
                    var fo = Obj(f);
                    return (Truthy(Get(fo, "overload")) && Has(JsStr(Get(fo, "overload")), U2.v))
                        || Arr(Get(fo, "overloadHits")).Any(g => Arr(g).Any(k => Has(JsStr(k), U2.v)));
                });
                if (!any) return false;
                U2.overload = true;
                foreach (var t in U2.home.Values) t.h.Kill();
                U2.home.Clear();
                return true;
            }
            return false;
        }

        Dictionary<string, object> RemoteMode(FunnelUnit U)
        {
            if (U.v == null) return null;
            var m = Modes(U).TryGetValue(ModeName(U, U.v), out var mv) ? Obj(mv) : null;
            return m != null && Arr(Get(m, "funnels")).Any(f => Arr(Get(Obj(f), "hits")).Count > 0) ? m : null;
        }

        bool DispersedMode(FunnelUnit U)
        {
            var d = Get(U.plan, "dispersed") as Dictionary<string, object>;
            return d != null && U.v != null
                && (Arr(Get(d, "modes")).Any(x => Equals(x, ModeName(U, U.v))) || (U.skillOn ?? false));
        }

        bool Drawable(FunnelUnit U)
        {
            if (!U.drawable)
            {
                var projs = Get(_w.Idx, "projectiles") as Dictionary<string, object>;
                U.drawable = VfxFunnels.PlanKeysList(U.plan, projs).Any(k => Has(k, U.v));
            }
            return U.drawable;
        }

        public void Sync(List<Dictionary<string, object>> views)
        {
            _views = views ?? new List<Dictionary<string, object>>();
            bool active = Active();
            var tier = _w.Tier;
            if (_tier == null) { _tier = tier; _wasActive = active; }
            if (!Equals(tier, _tier) || active != _wasActive)
            {
                foreach (var U in _units.Values) if (U != null) StopAll(U, false);
                _tier = tier;
                _wasActive = active;
            }
            if (!active) return;
            var now = _w.Time;
            int sweep = ++_sweep;
            foreach (var v in _views)
            {
                var U = Of(v);
                if (U == null) continue;
                U.seen = sweep;
                bool up = AliveV(v) && !Truthy(Get(v, "down"));
                if (!up)
                {
                    if (U.home.Count > 0 || U.outM.Count > 0 || U.s3 != null) StopAll(U, true);
                    continue;
                }
                double dt = !double.IsNaN(U.lastT) ? Math.Max(0, Math.Min(0.25, now - U.lastT)) : 0;
                U.lastT = now;
                var mode = ModeName(U, v);
                foreach (var slot in U.outM.Keys.ToList())
                {
                    var o = U.outM[slot];
                    if (now < o.until) continue;
                    var parts = slot.Split('|');
                    var mm = Modes(U).TryGetValue(parts[0], out var mvv) ? Obj(mvv) : null;
                    var funnels = Arr(Get(mm, "funnels"));
                    int idx = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    Back(U, slot, idx >= 0 && idx < funnels.Count ? Obj(funnels[idx]) : null);
                }
                var d = Get(U.plan, "dispersed") as Dictionary<string, object>;
                if (d != null && U.s3 == null && Arr(Get(d, "modes")).Any(x => Equals(x, mode)) && On(U))
                {
                    if (double.IsNaN(U.s3Wait)) U.s3Wait = now;
                    else if (now - U.s3Wait > 0.4)
                    {
                        var c = JsNum(Get(Get(U.srec, "bb") as Dictionary<string, object>, "attack@cnt"));
                        ReleaseS3(U, 1 + (!double.IsNaN(c) && !double.IsInfinity(c) && c > 0 ? Math.Floor(c) : 0));
                    }
                }
                else U.s3Wait = double.NaN;
                if (U.s3 != null) StepS3(U, dt);
                SyncHome(U, v, mode);
                U.lastMode = mode;
            }
            foreach (var U in _units.Values)
                if (U != null && U.seen != sweep && (U.home.Count > 0 || U.outM.Count > 0 || U.s3 != null))
                    StopAll(U, true);
        }

        void StopAll(FunnelUnit U, bool reset)
        {
            foreach (var t in U.home.Values) t.h.Stop();
            U.home.Clear();
            foreach (var o in U.outM.Values) o.hit?.Stop();
            U.outM.Clear();
            U.pend.Clear();
            if (U.s3 != null)
            {
                foreach (var dr in U.s3.drones) { dr.h?.Stop(); Marks(dr, null); }
                U.s3 = null;
            }
            U.overload = false;
            U.lastT = double.NaN;
            if (reset)
            {
                U.attachN = 0;
                U.skillOn = null;
                U.remoteN = 0;
                U.appearNext = false;
            }
        }

        public void Release(Dictionary<string, object> v)
        {
            var id = IdOf(v);
            FunnelUnit U = null;
            if (id != null) _units.TryGetValue(id, out U);
            if (U != null) StopAll(U, true);
        }

        /// <summary>战斗里浮游单元能播的每个键（预载）。</summary>
        public List<object> Keys(List<Dictionary<string, object>> views)
        {
            var outp = new List<object>();
            var projs = Get(_w.Idx, "projectiles") as Dictionary<string, object>;
            foreach (var v in views)
            {
                var U = Of(v);
                if (U == null) continue;
                foreach (var k in VfxFunnels.PlanKeysList(U.plan, projs))
                    if (!outp.Contains(k)) outp.Add(k);
            }
            return outp;
        }

        public void Clear()
        {
            _units.Clear();
            _plans.Clear();
            _views = new List<Dictionary<string, object>>();
        }
    }
}
