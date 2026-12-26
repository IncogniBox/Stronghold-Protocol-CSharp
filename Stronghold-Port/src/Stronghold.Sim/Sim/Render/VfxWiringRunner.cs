// Stronghold.Sim / Sim/Render/VfxWiringRunner.cs
//
// public/js/render/vfx/wiring.js 的 FxWiring 本体：战斗事件 → 官方特效。
// 纯函数部分（CAST_LOOP_S / wolfHolds / seedOf / pickAttacks / modeVariant）在 VfxWiring.cs，这里不重复。
// 内部持有已移植的 VfxSkillFxRunner（SkillFx）、VfxTalentFx（TalentFx）、VfxFunnelFx（FunnelFx），
// 以本类同时实现 ISkillFxWiring / ITalentFxWiring / IFunnelFxWiring 作为它们的接线面。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    /// <summary>wiring 的 spawn 落点（与渲染层 FxPlace 分离，便于对拍）。</summary>
    public sealed class WiringPlace
    {
        public double[] Pos = new double[3];
        public double GroundZ;
        public double Yaw;
        public bool Mirror, FlipY;
        public double[] MountRot, RootRot;
    }

    /// <summary>wiring 的 spawn 选项。</summary>
    public sealed class WiringSpawnOpts
    {
        public Action<IWiringHandle> Track;
        public object Data;
        public bool Loop, Important;
        public double Skip;
        public Dictionary<string, object> Owner;
    }

    /// <summary>一局特效系统交给 wiring 的句柄（原 JS 的 FxHandle）。</summary>
    public interface IWiringHandle : ITalentFxHandle, IFunnelHandle
    {
        new bool Alive { get; }
        new void Stop();
        void Kill();
        string Key { get; }
        double Time { get; set; }
        object Def { get; set; }
        double[] Anchor { get; }
        double GroundZ { get; set; }
        double Yaw { get; set; }
        bool Mirror { get; set; }
        bool FlipY { get; set; }
        double[] MountRot { get; set; }
        double[] RootRot { get; set; }
        bool Hidden { get; set; }
        double Pitch { get; set; }
        void LinkLines(double[] a, double[] b);
    }

    /// <summary>余 S3 火墙控制器（yuwall.js 的 YuWall；渲染层实现）。</summary>
    public interface IWiringWall
    {
        bool Alive { get; }
        void Update();
        void Kill();
        void Stop();
    }

    /// <summary>wiring 依赖的官方特效系统（system.js OfficialFx 的渲染侧）。</summary>
    public interface IWiringOfx
    {
        bool Active { get; }
        double Time { get; }
        List<TalentFxTimer> Timers { get; }
        bool Lite { get; }
        object Tier { get; }
        Dictionary<string, object> Idx { get; }
        bool LibHas(string key);
        object LibDef(string key);
        HashSet<string> LibDefs { get; }
        int Preload(List<string> keys, bool half);
        void Warm(List<string> keys);
        void NotePluginUnit(string unit);
        double? HeightAt(int row, int col);
        double? CamTilt();
        Dictionary<string, object> FieldRect();
        double? CamX();
        bool CanPreload { get; }
        void Preload(string key, Action done);
        IWiringHandle Spawn(string key, WiringPlace place, WiringSpawnOpts opts);
    }

    /// <summary>FxWiring 的选项（原 JS 的 opts）。</summary>
    public sealed class WiringOpts
    {
        public Func<Dictionary<string, object>, object> UnitKey;
        public Func<Dictionary<string, object>, Dictionary<string, object>> Record;
        public Func<object, Dictionary<string, object>> View;
        public Func<Dictionary<string, object>, string> Skin;
        public Func<string, double> Speed;
    }

    /// <summary>playOn 的完整选项（各接口的 opts 都收敛到这里）。</summary>
    public sealed class WiringPlayOpts
    {
        public object follow, loop, important, toward, flipFrom, skip, strike, fourFace, stick;
        public Action<IWiringHandle> track;
        public object data;
    }

    public sealed class VfxWiringRunner : ISkillFxWiring, ITalentFxWiring, IFunnelFxWiring, IYuWallWiring
    {
        // ---- 常量 ----------------------------------------------------------------------------------------------------

        const double MELEE_WINDOW = 0.4;
        const double ARRIVAL_WINDOW = 0.35;
        const double CLAIM_LEAD = 0.2;
        const double CHAIN_WINDOW = 0.5;
        const double BLOCK_REACH = 0.75, BLOCK_REACH_AIR = 0.95;

        const int UF_BLOCKED = 1, UF_STUNNED = 2, UF_FROZEN = 4, UF_STEALTH = 8;
        const int UF_COLD = 128, UF_SLEEP = 256, UF_FLYING = 512;

        static readonly HashSet<string> HP_TYPES = new HashSet<string>(StringComparer.Ordinal) { "phys", "arts", "true" };
        static readonly HashSet<string> CHAIN = new HashSet<string>(StringComparer.Ordinal) { "chain", "chainHeal" };
        static readonly HashSet<int> SEEN_FLAGS = new HashSet<int> { 0, 9, 11, 12, 16, 17, 23, 25, 33, 43 };
        static readonly HashSet<double> CAST_START_EVENTS = new HashSet<double> { 0, 2 };
        static readonly HashSet<int> GROUND_SPAWNS = new HashSet<int> { 5, 7, 17, 26, 35 };
        static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };
        static readonly double[] ID_ROT = { 0, 0, 0, 1 };

        static readonly Regex MODE_VARIANT_RE = new Regex(
            @"^(.*?)(?:\[(down|d|up|u|lr)\]|\((down|d|up|u|lr)\))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // ---- 状态 ----------------------------------------------------------------------------------------------------

        readonly IWiringOfx _ofx;
        readonly WiringOpts _opts;
        readonly Dictionary<string, object> _idx;

        readonly HashSet<Flight> _flights = new HashSet<Flight>();
        readonly HashSet<IWiringWall> _walls = new HashSet<IWiringWall>();
        readonly Dictionary<string, IWiringHandle> _loops = new Dictionary<string, IWiringHandle>(StringComparer.Ordinal);
        readonly Dictionary<object, MeleeRec> _melee = new Dictionary<object, MeleeRec>();
        readonly Dictionary<object, object> _forms = new Dictionary<object, object>();
        readonly Dictionary<object, Dictionary<string, object>> _formMaps = new Dictionary<object, Dictionary<string, object>>();
        readonly Dictionary<object, Dictionary<string, object>> _lastTargets = new Dictionary<object, Dictionary<string, object>>();
        readonly Dictionary<object, Dictionary<object, int>> _picks = new Dictionary<object, Dictionary<object, int>>();
        readonly Dictionary<object, double> _arrived = new Dictionary<object, double>();
        readonly Dictionary<object, double> _pendingHit = new Dictionary<object, double>();
        readonly Dictionary<object, double> _healed = new Dictionary<object, double>();
        readonly Dictionary<object, List<AirHit>> _inAir = new Dictionary<object, List<AirHit>>();
        readonly Dictionary<object, ChainRec> _chains = new Dictionary<object, ChainRec>();
        readonly Dictionary<object, KeyBox> _keyCache = new Dictionary<object, KeyBox>();
        readonly Dictionary<object, double> _attackN = new Dictionary<object, double>();
        readonly Dictionary<object, double> _castFrame = new Dictionary<object, double>();

        readonly VfxSkillFxRunner _skills;
        readonly VfxTalentFx _talents;
        readonly VfxFunnelFx _funnels;

        static readonly object NullId = new object();
        static object K(object id) => id ?? NullId;

        sealed class KeyBox { public bool Has; public object Value; public KeyBox(bool h, object v) { Has = h; Value = v; } }

        sealed class RefComparer : IEqualityComparer<object>
        {
            public static readonly RefComparer Instance = new RefComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        public sealed class MeleeRec
        {
            public List<Dictionary<string, object>> hits = new List<Dictionary<string, object>>();
            public Dictionary<string, object> src;
            public double t, n = 0, seed;
            public double? hitT;
            public double window = MELEE_WINDOW;
            public List<List<Dictionary<string, object>>> modeGroups;
            public Dictionary<string, object> modeOpts;
            public List<object> groups;
            public Dictionary<string, object> hitOpts;
            public List<object> buffs;
            public object U;
        }

        sealed class AirHit
        {
            public double from, until, frame;
            public double? t;
        }

        sealed class ChainRec
        {
            public Dictionary<string, object> proj;
            public List<Dictionary<string, object>> rows;
            public Dictionary<string, object> src;
            public string line;
            public double at, until;
        }

        /// <summary>一次攻击从模式里挑出的行（AttackSet 的返回）。</summary>
        public sealed class AttackRows
        {
            public List<object> cast = new List<object>(), castTarget = new List<object>(), inputTarget = new List<object>();
            public List<object> hit = new List<object>();
            public List<List<object>> groups;
            public Dictionary<string, object> hitOpts;
            public string projectileKey;
            public Dictionary<string, object> shot;
            public string shotClass;
        }

        public sealed class Placing
        {
            public double spawn;
            public Dictionary<string, object> fmp, follow;
            public string rotKind;
            public bool rotFollow, loaded, onGround, keep;
        }

        sealed class Flight
        {
            public double t = -1, dur;
            public double[] from, to, pos, next;
            public bool done;
            public FlightBack back;
            public IWiringHandle rope;
        }

        sealed class FlightBack
        {
            public double last, speed, travelled;
            public double[] from, to;
            public Dictionary<string, object> mv;
            public int seed;
            public VfxFlight.Arc arc;
            public double hs, ht, dist;
            public bool done;
        }

        sealed class WallHandle : IWiringHandle
        {
            readonly IWiringWall _wall;
            public WallHandle(IWiringWall wall, string key) { _wall = wall; Key = key; }
            public string Key { get; }
            public bool Alive => _wall.Alive;
            public double Time { get; set; }
            public object Def { get; set; }
            public double[] Anchor { get; } = new double[3];
            public double GroundZ { get; set; }
            public double Yaw { get; set; }
            public bool Mirror { get; set; }
            public bool FlipY { get; set; }
            public double[] MountRot { get; set; }
            public double[] RootRot { get; set; }
            public bool Hidden { get; set; }
            public double Pitch { get; set; }
            public void Stop() => _wall.Stop();
            public void Kill() => _wall.Kill();
            public void LinkLines(double[] a, double[] b) { }
        }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static string JsStr(object v) => StrKey(v);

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

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static string Lc(object k) => k is string s && s.Length > 0 ? s.ToLowerInvariant() : null;

        static object IdOf(Dictionary<string, object> v) => v == null ? null : Get(Get(v, "info") as Dictionary<string, object>, "id") ?? Get(v, "id");

        static bool IntIs(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static Dictionary<string, object> Beyond(Dictionary<string, object> a, Dictionary<string, object> b)
            => D("x", JsNum(Get(b, "x")) + (JsNum(Get(b, "x")) - JsNum(Get(a, "x"))),
                 "y", JsNum(Get(b, "y")) + (JsNum(Get(b, "y")) - JsNum(Get(a, "y"))));

        public VfxWiringRunner(IWiringOfx ofx, WiringOpts opts)
        {
            _ofx = ofx;
            _opts = opts ?? new WiringOpts();
            _idx = ofx.Idx;
            if (_idx != null) VfxMounts.SetIndexVersion(JsNum(Get(_idx, "version")));
            _skills = new VfxSkillFxRunner(this);
            _talents = new VfxTalentFx(this);
            _funnels = new VfxFunnelFx(this);
        }

        public Dictionary<string, object> Index => _idx;
        public VfxSkillFxRunner Skills => _skills;
        public VfxTalentFx Talents => _talents;
        public VfxFunnelFx Funnels => _funnels;
        public int WallCount => _walls.Count;
        /// <summary>画过的弹道数 / 到达数（宿主统计与冒烟用）。</summary>
        public int Shots { get; private set; }
        public int Arrivals { get; private set; }

        // ---- ISkillFxWiring / ITalentFxWiring / IFunnelFxWiring ------------------------------------------------

        public bool Active => _ofx.Active;
        public Dictionary<string, object> Idx => _idx;
        public double Time => _ofx.Time;
        public List<TalentFxTimer> Timers => _ofx.Timers;
        public object Tier => _ofx.Tier;
        public bool LibHas(string key) => key != null && _ofx.LibHas(key);
        public double? HeightAt(int row, int col) => _ofx.HeightAt(row, col);
        public double Frame => _skills.Frame;
        public double SkillsFrame => _skills.Frame;

        public object UnitKeyOf(Dictionary<string, object> v)
        {
            if (v == null || _idx == null) return null;
            object id = Get(Get(v, "info") as Dictionary<string, object>, "id") ?? Get(v, "id");
            if (_keyCache.TryGetValue(K(id), out var box)) return box.Value;
            object k = null;
            var cands = new List<object>();
            var info = Get(v, "info") as Dictionary<string, object>;
            if (_opts.UnitKey != null && info != null)
            {
                var uk = _opts.UnitKey(info);
                if (uk is List<object> lst) cands.AddRange(lst);
                else if (uk != null) cands.Add(uk);
            }
            var rec = info != null && _opts.Record != null ? _opts.Record(info) : null;
            var pluginUnits = Get(_idx, "pluginUnits") as Dictionary<string, object>;
            var plugin = Get(pluginUnits, rec != null ? JsStr(Get(rec, "charId")) : null);
            if (Truthy(plugin)) cands.Insert(0, plugin);
            var fx = Get(rec, "fx") as Dictionary<string, object>;
            if (Truthy(Get(fx, "unit")))
            {
                var unit = JsStr(Get(fx, "unit"));
                _ofx.NotePluginUnit(unit);
                if (HasOwn(Get(_idx, "units") as Dictionary<string, object>, unit)) cands.Insert(0, Get(fx, "unit"));
            }
            cands.Add(Get(info, "spine"));
            cands.Add(Get(info, "defId"));
            foreach (var cRaw in cands)
            {
                if (!Truthy(cRaw)) continue;
                var c = JsStr(cRaw);
                if (Truthy(Get(Get(_idx, "units") as Dictionary<string, object>, c))) { k = cRaw; break; }
                var baseK = Regex.Replace(c, @"_\d+$", "");
                if (baseK != c && Truthy(Get(Get(_idx, "units") as Dictionary<string, object>, baseK))) { k = baseK; break; }
            }
            _keyCache[K(id)] = new KeyBox(true, k);
            return k;
        }

        static bool HasOwn(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);

        public Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v) => Mode(u, v, null);

        public Dictionary<string, object> UnitOf(Dictionary<string, object> v)
        {
            var k = UnitKeyOf(v);
            return k != null ? Get(Get(_idx, "units") as Dictionary<string, object>, JsStr(k)) as Dictionary<string, object> : null;
        }

        public Dictionary<string, object> ViewOf(object id)
        {
            if (id == null || _opts.View == null) return null;
            var v = _opts.View(id);
            return v != null && !Truthy(Get(v, "destroyed")) ? v : null;
        }

        public bool StatusShows(Dictionary<string, object> v, string key)
        {
            var st = Get(Get(_idx, "generic") as Dictionary<string, object>, "status") as Dictionary<string, object>;
            if (st == null) return false;
            object id = Get(v, "id") ?? Get(Get(v, "info") as Dictionary<string, object>, "id");
            foreach (var kv in st)
            {
                if (Lc(kv.Value) != key) continue;
                var slot = JsStr(id) + "|" + kv.Key;
                if (_loops.TryGetValue(slot, out var h) && h.Alive) return true;
            }
            return false;
        }

        public object SkinOf(Dictionary<string, object> info)
            => _opts.Skin != null && info != null ? (object)_opts.Skin(info) : null;

        public Dictionary<string, object> SkinOfUnit(Dictionary<string, object> u)
            => u != null && Truthy(Get(u, "skin")) && _idx != null
                ? Get(Get(_idx, "skins") as Dictionary<string, object>, JsStr(Get(u, "skin"))) as Dictionary<string, object>
                : null;

        /// <summary>0.4 `skinOf(unit)`：只按索引单位自带的 `skin` 取妆扮（不再有 opts.skin）。</summary>
        public Dictionary<string, object> SkinFor(Dictionary<string, object> v) => SkinFor(v, UnitOf(v), false);

        public Dictionary<string, object> SkinFor(Dictionary<string, object> v, Dictionary<string, object> u, bool hasU)
            => SkinOfUnit(hasU ? u : UnitOf(v));

        public string FxKey(string key, Dictionary<string, object> v)
        {
            var k = Lc(key);
            if (k == null) return null;
            var skin = v != null ? SkinFor(v) : null;
            string fxk = null;
            if (skin != null && Get(skin, "fx") is string fx && fx.Length > 0) fxk = k + "_" + fx.ToLowerInvariant();
            if (fxk != null && _ofx.LibHas(fxk)) return fxk;
            return _ofx.LibHas(k) ? k : null;
        }

        public Dictionary<string, object> Pose(Dictionary<string, object> v)
        {
            var info = Get(v, "info") as Dictionary<string, object>;
            object vis = Get(v, "visFacing") ?? Get(v, "facing");
            double facing = vis != null ? JsNum(vis) : 1;
            bool back = false;
            var wb = Get(v, "_wantsBack");
            if (wb is Func<bool> f0) back = f0() && Truthy(Get(v, "entryBack"));
            else if (wb is Func<object> f1) back = Truthy(f1()) && Truthy(Get(v, "entryBack"));
            var pose = D(
                "x", JsNum(Get(v, "x")),
                "y", JsNum(Get(v, "y")),
                "z", (TruthyNum(Get(v, "z"))) + (TruthyNum(Get(v, "hover"))),
                "left", facing < 0,
                "back", back,
                "view", Get(v, "boneView") ?? v,
                "tilt", _ofx.CamTilt());
            return pose;
        }

        static double TruthyNum(object v)
        {
            if (v is double d) return d != 0 && !double.IsNaN(d) ? d : 0;
            if (v is int i) return i;
            return 0;
        }

        double? CamTilt() => _ofx.CamTilt();

        // ---- 预载 ----------------------------------------------------------------------------------------------------

        // Both inputTarget layers of skchr_dusk_1. The cast layers belong on the caster only.
        static readonly string[] DuskInkHits = { "dusk_skill_01_hit_02", "dusk_skill_01_hit" };

        public List<object> KeysFor(List<Dictionary<string, object>> views, bool generic = true)
        {
            var keys = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(object k) { if (Truthy(k) && seen.Add(JsStr(k))) keys.Add(k); }
            var g = generic ? Get(_idx, "generic") as Dictionary<string, object> : null;
            if (g != null)
            {
                foreach (var f in new[] { "hit", "die", "birth", "status" })
                {
                    var m = Get(g, f) as Dictionary<string, object>;
                    if (m == null) continue;
                    foreach (var kv in m) if (Truthy(kv.Value)) Add(kv.Value);
                }
            }
            void Walk(object aRaw, int depth)
            {
                var a = Obj(aRaw);
                if (a == null || depth > 4) return;
                foreach (var f in new[] { "cast", "hit", "castTarget", "inputTarget" })
                    foreach (var eRaw in Arr(Get(a, f)))
                    {
                        var e = Obj(eRaw);
                        if (e == null) continue;
                        foreach (var k in Arr(Get(e, "effects"))) Add(k);
                        foreach (var k in Arr(Get(e, "slots"))) Add(k);
                        var hook = Get(e, "hookEffectAfterFirstAttack");
                        if (Truthy(hook)) Add(hook);
                    }
                var pks = new List<object> { Get(a, "projectileKey") };
                pks.AddRange(Arr(Get(a, "extraProjectileKeys")));
                foreach (var pk in pks)
                {
                    var p = pk != null ? Get(Get(_idx, "projectiles") as Dictionary<string, object>, Lc(pk)) as Dictionary<string, object> : null;
                    if (p == null) continue;
                    foreach (var k in Arr(Get(p, "effects"))) Add(k);
                }
                foreach (var sub in Arr(Get(a, "abilities"))) Walk(sub, depth + 1);
            }
            foreach (var v in views ?? new List<Dictionary<string, object>>())
            {
                var u = UnitOf(v);
                if (u == null) continue;
                if (Equals(UnitKeyOf(v), "char_2015_dusk"))
                    foreach (var key in DuskInkHits) Add(key);
                foreach (var mRaw in Arr(Get(u, "modes")))
                {
                    var m = Obj(mRaw);
                    Walk(Get(m, "attack"), 0);
                    Walk(Get(m, "combat"), 0);
                    if (Truthy(Get(m, "overrideStartEffect"))) Add(Get(m, "overrideStartEffect"));
                    if (Truthy(Get(m, "overrideDeadEffect"))) Add(Get(m, "overrideDeadEffect"));
                }
                if (Truthy(Get(u, "startEffect"))) Add(Get(u, "startEffect"));
                if (Truthy(Get(u, "deadEffect"))) Add(Get(u, "deadEffect"));
            }
            var viewList = views ?? new List<Dictionary<string, object>>();
            foreach (var k in _skills.Keys(viewList)) Add(k);
            foreach (var k in _talents.Keys(viewList)) Add(k);
            foreach (var k in _funnels.Keys(viewList)) Add(k);
            var fx = new List<string>();
            var fxSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var v in viewList)
            {
                var s = SkinFor(v);
                var fxs = s != null ? Get(s, "fx") as string : null;
                if (!string.IsNullOrEmpty(fxs) && fxSeen.Add(fxs)) fx.Add(fxs);
            }
            var outp = new List<object>();
            var outSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kRaw in keys)
            {
                var b = Lc(kRaw);
                if (b == null) continue;
                if (_ofx.LibHas(b) && outSeen.Add(b)) outp.Add(b);
                foreach (var f in fx)
                {
                    var s = b + "_" + f.ToLowerInvariant();
                    if (_ofx.LibHas(s) && outSeen.Add(s)) outp.Add(s);
                }
            }
            return outp;
        }

        public int Begin(List<Dictionary<string, object>> views)
        {
            if (!_ofx.Active) return 0;
            if (!Ready() || _idx == null) return 0;
            var keys = KeysFor(views, true).Select(x => JsStr(x)).ToList();
            int n = _ofx.Preload(keys, _ofx.Lite);
            _ofx.Warm(keys);
            return n;
        }

        public void More(List<Dictionary<string, object>> views)
        {
            if (!_ofx.Active || _idx == null) return;
            var keys = KeysFor(views, false).Select(x => JsStr(x))
                .Where(k => !(_ofx.LibDefs != null && _ofx.LibDefs.Contains(k))).ToList();
            if (keys.Count == 0) return;
            _ofx.Preload(keys, _ofx.Lite);
            _ofx.Warm(keys);
        }

        public bool Ready()
        {
            if (_idx == null) return false;
            VfxMounts.SetIndexVersion(JsNum(Get(_idx, "version")));
            return true;
        }

        // ---- 模式 / 形态 ---------------------------------------------------------------------------------------------

        public Dictionary<string, object> Mode(Dictionary<string, object> u, Dictionary<string, object> v, bool? skillOn = null)
        {
            var modes = Arr(Get(u, "modes"));
            if (modes.Count == 0) return null;
            var st = _skills.State(v, skillOn);
            object sn = IntOf(Get(Get(v, "info") as Dictionary<string, object>, "skillIndex")) is int si ? "S" + (si + 1) : null;
            object name = st.plan != null ? Get(st.plan, "modeName") : sn;
            if (st.on && (Truthy(name) || sn != null))
            {
                var m = VfxWiring.ModeVariant(modes, JsStr(name ?? sn), Facing(v), !Truthy(name));
                if (m != null) return m;
            }
            var fm = VfxSkillFx.FormMode(u, FormOf(v), FormMap(UnitKeyOf(v)));
            if (fm != null)
            {
                var m = modes.Select(Obj).FirstOrDefault(x => Equals(Get(x, "name"), fm));
                if (m != null && (Truthy(Get(m, "attack")) || Truthy(Get(m, "combat")))) return m;
            }
            return VfxWiring.ModeVariant(modes, "Default", Facing(v))
                ?? modes.Select(Obj).FirstOrDefault(x => Equals(Get(x, "name"), "Default"))
                ?? Obj(modes[0]);
        }

        string Facing(Dictionary<string, object> v)
        {
            var d = Get(v, "dir") is string ds ? ds.ToUpperInvariant() : null;
            if (d == "UP" || d == "DOWN" || d == "LEFT" || d == "RIGHT") return d;
            return Truthy(Get(Pose(v), "left")) ? "LEFT" : "RIGHT";
        }

        public object FormOf(Dictionary<string, object> v)
        {
            object id = v != null ? Get(v, "id") ?? Get(Get(v, "info") as Dictionary<string, object>, "id") : null;
            if (id != null && _forms.TryGetValue(K(id), out var f)) return f;
            return Get(v, "form") ?? Get(Get(v, "info") as Dictionary<string, object>, "form");
        }

        public Dictionary<string, object> FormMap(object key)
        {
            if (!Truthy(key) || _idx == null) return null;
            if (_formMaps.TryGetValue(key, out var m)) return m;
            m = VfxTalents.FormModes(_idx, key);
            _formMaps[key] = m;
            return m;
        }

        public bool Form(Dictionary<string, object> v, object form, Dictionary<string, object> extra = null)
        {
            if (v == null) return false;
            object id = Get(v, "id") ?? Get(Get(v, "info") as Dictionary<string, object>, "id");
            if (id != null) _forms[K(id)] = form is string ? form : null;
            if (_idx == null || !_ofx.Active || !(form is string fs)) return false;
            return _talents.Form(v, fs, extra);
        }

        object LastTargetObj(object id)
        {
            if (!_lastTargets.TryGetValue(K(id), out var t)) return null;
            return t != null && !Truthy(Get(t, "destroyed")) && !Equals(Get(t, "alive"), false) ? t : null;
        }

        Dictionary<string, object> ISkillFxWiring.LastTarget(object id) => LastTargetObj(id) as Dictionary<string, object>;
        object ITalentFxWiring.LastTarget(object id) => LastTargetObj(id);

        // ---- 变体 / 暂停 ----------------------------------------------------------------------------------------------

        public object Variant(Dictionary<string, object> sw, Dictionary<string, object> v, Dictionary<string, object> pose)
        {
            var dir = Get(v, "dir") is string ds ? ds.ToUpperInvariant() : null;
            if (Truthy(Get(sw, "back")) && (Truthy(Get(pose, "back")) || dir == "UP")) return Get(sw, "back");
            if (Truthy(Get(sw, "right")) && (!Truthy(Get(pose, "left")) != Truthy(Get(sw, "reverse")))) return Get(sw, "right");
            if (dir == "UP" && Truthy(Get(sw, "up"))) return Get(sw, "up");
            if (dir == "DOWN" && Truthy(Get(sw, "down"))) return Get(sw, "down");
            if (dir == "LEFT" && Truthy(Get(sw, "left"))) return Get(sw, "left");
            return null;
        }

        public bool Paused(Dictionary<string, object> pz, Dictionary<string, object> v, Dictionary<string, object> pose)
        {
            bool any = false, all = !Truthy(Get(pz, "unknown"));
            var conds = Arr(Get(pz, "conds"));
            foreach (var qRaw in conds)
            {
                var q = Obj(qRaw);
                bool? h = null;
                switch (JsStr(Get(q, "kind")))
                {
                    case "flag":
                        if (Arr(Get(q, "flags")).Any(f => SEEN_FLAGS.Contains(ToInt32(f))))
                            h = Arr(Get(q, "flags")).Any(f => Abnormal(v, ToInt32(f)));
                        break;
                    case "notFlag":
                        if (SEEN_FLAGS.Contains(ToInt32(Arr(Get(q, "flags")).FirstOrDefault())))
                            h = !Abnormal(v, ToInt32(Arr(Get(q, "flags")).FirstOrDefault()));
                        break;
                    case "combo":
                        if (JsNum(Get(q, "combo")) == 0) h = Abnormal(v, 43);
                        break;
                    case "back":
                        h = Truthy(Get(pose, "back")) || (Get(v, "dir") is string d1 && d1.ToUpperInvariant() == "UP");
                        break;
                    case "right":
                        h = !Truthy(Get(pose, "left"));
                        break;
                }
                bool p = h.HasValue && (Truthy(Get(q, "no")) ? !h.Value : h.Value);
                if (p) any = true; else all = false;
            }
            return Truthy(Get(pz, "all")) ? all && conds.Count > 0 : any;
        }

        /// <summary>视图是否显示某个异常 flag（abnormal）。</summary>
        public static bool Abnormal(Dictionary<string, object> v, int flag)
        {
            int f = ToInt32(Get(v, "flags"));
            var st = Get(v, "statuses");
            bool Has(string k)
            {
                if (st is HashSet<string> hs) return hs.Contains(k);
                if (st is Dictionary<string, object> ds) return Truthy(Get(ds, k));
                return false;
            }
            switch (flag)
            {
                case 0: return (f & UF_STUNNED) != 0 || Has("stun");
                case 9: case 17: return (f & UF_STEALTH) != 0;
                case 16: return (f & UF_FROZEN) != 0 || Has("freeze");
                case 23: return (f & UF_COLD) != 0 || Has("cold");
                case 25: return Has("levitate");
                case 12: return Has("silence");
                case 11: return Has("disarm");
                case 33: return Has("fear");
                case 43: return (f & UF_SLEEP) != 0 || Has("sleep");
                default: return false;
            }
        }

        static double BodyYaw(Dictionary<string, object> v, Dictionary<string, object> pose)
        {
            var d = Get(v, "dir") is string ds ? ds.ToUpperInvariant() : null;
            if (d == "UP") return Math.PI / 2;
            if (d == "DOWN") return -Math.PI / 2;
            if (d == "LEFT") return Math.PI;
            if (d == "RIGHT") return 0;
            return Truthy(Get(pose, "left")) ? Math.PI : 0;
        }

        // ---- playOn --------------------------------------------------------------------------------------------------

        IWiringHandle PlayOnCore(string key, Dictionary<string, object> v, WiringPlayOpts o)
        {
            o = o ?? new WiringPlayOpts();
            string k = FxKey(key, v);
            if (k == null) return null;
            if (VfxYuWall.IsYuWallSource(key))
            {
                var wall = new VfxYuWallInstance(this, v);
                _walls.Add(wall);
                return new WallHandle(wall, k);
            }
            var u = UnitOf(v);
            var skin = SkinFor(v, u, true);
            object defRaw = _ofx.LibDef(k);
            var def = defRaw as Dictionary<string, object>;
            if (def != null && Truthy(Get(def, "switchable")))
            {
                var alt = Lc(Variant(Get(def, "switchable") as Dictionary<string, object>, v, Pose(v)));
                if (alt == "common_empty") return null;
                if (alt != null && alt != k && _ofx.LibHas(alt))
                {
                    k = alt;
                    defRaw = _ofx.LibDef(k);
                    def = defRaw as Dictionary<string, object>;
                }
            }
            var pose = Pose(v);
            pose["strike"] = Truthy(o.strike);
            var sum = def != null ? null : Get(Get(_idx, "prefabs") as Dictionary<string, object>, k) as Dictionary<string, object>;
            var P = PlacingOf(def, sum, o);
            if (Get(v, "info") == null) P.loaded = false;
            var fmpKind = P.fmp != null ? VfxMounts.MountKind(JsNum(Get(P.fmp, "mount"))) : null;
            bool hasMountPoint = !string.IsNullOrEmpty(fmpKind) && VfxMounts.PointOffset(skin, fmpKind, Truthy(Get(pose, "back"))) != null;
            double[] pos = P.fmp != null && hasMountPoint
                ? VfxMounts.MountPoint(skin, JsNum(Get(P.fmp, "mount")), pose)
                : VfxMounts.SpawnPoint(skin, P.spawn, pose);
            double ground = TruthyNum(Get(v, "z"));
            if (P.onGround) pos[2] = -ground;
            var place = new WiringPlace
            {
                Pos = pos,
                GroundZ = -ground,
                Yaw = 0,
                Mirror = false,
                FlipY = false,
                MountRot = null,
                RootRot = null,
            };
            Rotate(P, place, skin, pose);
            Orient(def, place, pose, o, v);
            var opts = new WiringSpawnOpts
            {
                Track = o.track,
                Data = o.data,
                Loop = Truthy(o.loop),
                Important = Truthy(o.important),
                Skip = JsNum(o.skip) > 0 ? JsNum(o.skip) : 0,
                Owner = v,
            };
            bool stick = Truthy(o.stick);
            if (o.track == null && (P.follow != null || P.keep || stick || def == null || Truthy(Get(def, "direction"))
                || Truthy(Get(def, "pause")) || Arr(Get(def, "onPlay")).Count > 0))
            {
                var d = def;
                var at0 = new[] { JsNum(Get(pose, "x")), JsNum(Get(pose, "y")), JsNum(Get(pose, "z")) };
                var kept = new Dictionary<IWiringHandle, double[]>();
                var chained = new Dictionary<object, Placing>(RefComparer.Instance);
                opts.Track = fx =>
                {
                    if (v == null || Truthy(Get(v, "destroyed"))) return;
                    if (d == null)
                    {
                        var dn = _ofx.LibDef(k) as Dictionary<string, object>;
                        if (dn != null)
                        {
                            d = dn;
                            P = PlacingOf(d, null, o);
                            if (Get(v, "info") == null) P.loaded = false;
                            var pl = new WiringPlace
                            {
                                Yaw = fx.Yaw, Mirror = fx.Mirror, FlipY = fx.FlipY, MountRot = null, RootRot = null,
                            };
                            Rotate(P, pl, skin, pose);
                            Orient(d, pl, pose, o, v);
                            fx.Yaw = pl.Yaw; fx.Mirror = pl.Mirror; fx.FlipY = pl.FlipY;
                            fx.MountRot = pl.MountRot; fx.RootRot = pl.RootRot;
                        }
                    }
                    var p = Pose(v);
                    var Q = P;
                    if (d != null && fx.Def != null && !ReferenceEquals(fx.Def, d))
                    {
                        if (!chained.TryGetValue(fx.Def, out Q))
                        {
                            Q = PlacingOf(fx.Def as Dictionary<string, object>, null, new WiringPlayOpts());
                            chained[fx.Def] = Q;
                            if (Get(v, "info") == null) Q.loaded = false;
                            var pl = new WiringPlace { MountRot = null, RootRot = null };
                            Rotate(Q, pl, skin, p);
                            fx.MountRot = pl.MountRot; fx.RootRot = pl.RootRot;
                        }
                    }
                    var G = Q.fmp != null ? Q : P;
                    if (G.follow != null)
                    {
                        VfxMounts.MountPoint(skin, JsNum(Get(G.follow, "mount")), p, fx.Anchor);
                        if (G.onGround) fx.Anchor[2] = -TruthyNum(Get(v, "z"));
                        fx.GroundZ = -TruthyNum(Get(v, "z"));
                        if (Q.rotFollow && Q.loaded)
                            fx.MountRot = VfxMounts.MountRotation(skin, Q.rotKind, p, fx.MountRot ?? new double[] { 0, 0, 0, 1 });
                    }
                    else if (stick && !Equals(Get(v, "alive"), false))
                    {
                        var sp = VfxMounts.SpawnPoint(skin, P.spawn, p);
                        fx.Anchor[0] = sp[0]; fx.Anchor[1] = sp[1];
                        fx.Anchor[2] = P.onGround ? -TruthyNum(Get(v, "z")) : sp[2];
                        fx.GroundZ = -TruthyNum(Get(v, "z"));
                    }
                    else if ((P.keep || Q.keep) && !Equals(Get(v, "alive"), false))
                    {
                        if (!kept.TryGetValue(fx, out var at)) kept[fx] = at = new[] { at0[0], at0[1], at0[2] };
                        fx.Anchor[0] += JsNum(Get(p, "x")) - at[0];
                        fx.Anchor[1] += JsNum(Get(p, "y")) - at[1];
                        fx.Anchor[2] = P.onGround ? -TruthyNum(Get(v, "z")) : fx.Anchor[2] - (JsNum(Get(p, "z")) - at[2]);
                        at[0] = JsNum(Get(p, "x")); at[1] = JsNum(Get(p, "y")); at[2] = JsNum(Get(p, "z"));
                        fx.GroundZ = -TruthyNum(Get(v, "z"));
                    }
                    if (d != null && Truthy(Get(d, "direction")))
                    {
                        var pl = new WiringPlace { Yaw = fx.Yaw, Mirror = fx.Mirror, FlipY = fx.FlipY, MountRot = fx.MountRot };
                        Orient(d, pl, p, new WiringPlayOpts(), v);
                        fx.Yaw = pl.Yaw; fx.Mirror = pl.Mirror; fx.FlipY = pl.FlipY;
                    }
                    if (d != null && Truthy(Get(d, "pause")))
                        fx.Hidden = Paused(Get(d, "pause") as Dictionary<string, object>, v, p);
                };
            }
            return _ofx.Spawn(k, place, opts);
        }

        public Placing PlacingOf(Dictionary<string, object> def, Dictionary<string, object> sum, WiringPlayOpts o)
        {
            o = o ?? new WiringPlayOpts();
            double spawn;
            if (def != null) spawn = JsNum(Get(def, "spawn"));
            else spawn = IntIs(Get(sum, "spawn")) ? JsNum(Get(sum, "spawn")) : 2;
            Dictionary<string, object> fmp = null;
            if (def != null)
            {
                var followRaw = Get(def, "follow");
                if (Truthy(followRaw) && !Truthy(Get(followRaw as Dictionary<string, object>, "owner")))
                    fmp = followRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            }
            else if (IntIs(Get(sum, "follow"))) fmp = D("mount", Get(sum, "follow"));
            var followD = fmp ?? (Truthy(o.follow) ? Get(def, "follow") as Dictionary<string, object> : null);
            string rotKind = null;
            bool rotFollow = false;
            if (def != null)
            {
                if (fmp != null && !Truthy(Get(fmp, "keepRot")))
                {
                    rotKind = JsNum(Get(fmp, "mount")) == 0 ? "foot" : VfxMounts.MountKind(JsNum(Get(fmp, "mount")));
                    rotFollow = !string.IsNullOrEmpty(rotKind);
                }
                else rotKind = VfxMounts.SpawnRotation(spawn);
            }
            bool keep = followD == null && (Truthy(o.follow) || Truthy(Get(def, "holdByOwner")));
            return new Placing
            {
                spawn = spawn,
                fmp = fmp,
                follow = followD,
                rotKind = rotKind,
                rotFollow = rotFollow,
                loaded = def != null,
                onGround = GROUND_SPAWNS.Contains((int)spawn) && fmp == null,
                keep = keep,
            };
        }

        void Rotate(Placing P, WiringPlace place, Dictionary<string, object> skin, Dictionary<string, object> pose)
        {
            place.MountRot = null;
            place.RootRot = null;
            if (!P.loaded) return;
            if (P.rotKind == "graphic") place.RootRot = VfxMounts.GraphicRotation(skin);
            else if (!string.IsNullOrEmpty(P.rotKind)) place.MountRot = VfxMounts.MountRotation(skin, P.rotKind, pose);
            else place.RootRot = ID_ROT;
        }

        void Orient(Dictionary<string, object> def, WiringPlace place, Dictionary<string, object> pose, WiringPlayOpts o, Dictionary<string, object> v)
        {
            if (def == null) return;
            var rtRaw = Get(def, "rotateType");
            if (!(rtRaw is double rtd)) return;
            int rt = (int)rtd;
            if (rt == 1 && place.MountRot != null) return;
            if (rt == 1)
            {
                bool left = Truthy(Get(pose, "left"));
                var flipFrom = o.flipFrom as Dictionary<string, object>;
                if (flipFrom != null) left = JsNum(Get(flipFrom, "x")) > JsNum(Get(pose, "x"));
                bool defLeft = Get(def, "leftIsDefault") is bool lb && lb;
                bool flip = left != defLeft;
                bool rotYOk = def.TryGetValue("rotY", out var ry) && !double.IsNaN(JsNum(ry)) && JsNum(ry) >= 0;
                if (rotYOk) place.FlipY = flip; else place.Mirror = flip;
            }
            else if (rt == 2 || rt == 4)
            {
                double a;
                var toward = o.toward as Dictionary<string, object>;
                if (Truthy(o.fourFace) || Truthy(Get(def, "useBodyRotation")) || toward == null) a = BodyYaw(v, pose);
                else
                {
                    double dx = JsNum(Get(toward, "x")) - JsNum(Get(pose, "x"));
                    double dy = JsNum(Get(toward, "y")) - JsNum(Get(pose, "y"));
                    a = Math.Abs(dx) + Math.Abs(dy) > 1e-4 ? FxMath.Atan2(dy, dx) : BodyYaw(v, pose);
                }
                if (rt == 2) a = JsRound(a / (Math.PI / 2)) * (Math.PI / 2);
                place.Yaw = a;
            }
        }

        // ---- 施放行 --------------------------------------------------------------------------------------------------

        public List<object> RowKeys(Dictionary<string, object> e, Dictionary<string, object> v, int nth)
        {
            if (e == null) return new List<object>();
            if (nth > 0 && Truthy(Get(e, "onlyOnce"))) return new List<object>();
            if (nth > 0 && Truthy(Get(e, "hookEffectAfterFirstAttack")))
                return new List<object> { Get(e, "hookEffectAfterFirstAttack") };
            var keys = Arr(Get(e, "effects")).Where(Truthy).ToList();
            if (!Truthy(Get(e, "directionType")) || !(Get(e, "slots") is List<object> slots))
                return keys.Take(1).ToList();
            int i = DirIndex(Get(e, "directionType"), v);
            var k = i >= 0 && i < slots.Count ? slots[i] : null;
            return Truthy(k) ? new List<object> { k } : new List<object>();
        }

        public int DirIndex(object directionType, Dictionary<string, object> v)
        {
            var pose = Pose(v);
            var d = Get(v, "dir") is string ds ? ds.ToUpperInvariant() : null;
            double t = JsNum(directionType);
            if (t == 1) return Truthy(Get(pose, "left")) ? 3 : 1;
            if (t == 2) return Truthy(Get(pose, "back")) || d == "UP" ? 0 : 2;
            int i = d != null ? Array.IndexOf(DIRS, d) : -1;
            return i >= 0 ? i : Truthy(Get(pose, "back")) ? 0 : Truthy(Get(pose, "left")) ? 3 : 1;
        }

        public void Casts(AttackRows a, Dictionary<string, object> src, Dictionary<string, object> tgt, string phase,
            Dictionary<string, object> info = null)
        {
            info = info ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int nth = (int)(_attackN.TryGetValue(K(IdOf(src)), out var n0) ? n0 : 0);
            var groups = new (List<object> rows, bool onTarget)[]
            {
                (a.cast, false), (a.castTarget, true), (a.inputTarget, true),
            };
            foreach (var (rows, onTarget) in groups)
            {
                if (!onTarget && Get(info, "owner") is bool ow && !ow) continue;
                foreach (var eRaw in rows ?? new List<object>())
                {
                    var e = Obj(eRaw);
                    if (e == null) continue;
                    var se = Get(e, "startEvent");
                    bool first = se == null || CAST_START_EVENTS.Contains(JsNum(se));
                    if ((phase == "start" && !first) || (phase == "strike" && first) || (onTarget && tgt == null)) continue;
                    object skip = phase == "start" ? Get(info, "skip") : null;
                    foreach (var kRaw in RowKeys(e, src, nth))
                    {
                        IWiringHandle h;
                        if (onTarget)
                            h = PlayOnCore(JsStr(kRaw), tgt, new WiringPlayOpts
                            {
                                toward = Beyond(src, tgt), flipFrom = src, skip = skip,
                            });
                        else
                            h = PlayOnCore(JsStr(kRaw), src, new WiringPlayOpts
                            {
                                toward = tgt, fourFace = Truthy(Get(e, "useFourDirectionalFace")), skip = skip,
                                strike = phase != "start",
                            });
                        if (h != null)
                        {
                            bool loopRow = !Truthy(Get(e, "oneshot"));
                            double left = JsNum(Get(info, "left"));
                            double delay = phase == "start" && left > 0 ? Math.Min(3, left) : VfxWiring.CAST_LOOP_S;
                            var hh = h;
                            _ofx.Timers.Add(new TalentFxTimer
                            {
                                At = _ofx.Time + delay,
                                Fn = () =>
                                {
                                    var d = _ofx.LibDef(hh.Key) as Dictionary<string, object>;
                                    if (loopRow || Truthy(Get(d, "isLoop"))) hh.Stop();
                                },
                            });
                        }
                    }
                }
            }
        }

        // ---- 攻击 ----------------------------------------------------------------------------------------------------

        public AttackRows AttackSet(Dictionary<string, object> u, Dictionary<string, object> m,
            Dictionary<string, object> src, Dictionary<string, object> tgt, string kind, int nth)
        {
            if (m == null) return null;
            var a = Get(m, "attack") as Dictionary<string, object>;
            int flags = ToInt32(Get(src, "flags"));
            bool blockedBlow = (flags & UF_BLOCKED) != 0 && (kind == "none" || Truthy(Get(src, "isEnemy")));
            if (Truthy(Get(m, "combat")) && (a == null || blockedBlow)) a = Get(m, "combat") as Dictionary<string, object>;
            if (a == null) return null;
            bool heal = tgt != null && !Truthy(Get(tgt, "isEnemy")) && !Truthy(Get(src, "isEnemy"));
            object id = IdOf(src);
            if (!_picks.TryGetValue(K(id), out var mem))
            {
                mem = new Dictionary<object, int>(RefComparer.Instance);
                _picks[K(id)] = mem;
            }
            var pickKind = new PickKind
            {
                heal = heal,
                ranged = !string.IsNullOrEmpty(kind) && kind != "none",
                blocked = (flags & UF_BLOCKED) != 0,
            };
            var list = VfxWiring.PickAttacks(a, pickKind, VfxWiring.SeedOf(id, nth), 0, nth, mem);
            var set = new AttackRows();
            int modeIdx = (Arr(Get(u, "modes"))).IndexOf(m);
            foreach (var x in list)
            {
                var ems = Arr(Get(x, "emitters"));
                bool Ok(Dictionary<string, object> r)
                    => RowOk(r, ems.Count > 0 && Get(r, "emitter") is double ei && ei >= 0 && ei < ems.Count ? Obj(ems[(int)ei]) : null,
                        src, nth, modeIdx);
                foreach (var f in new[] { "cast", "castTarget", "inputTarget" })
                {
                    var target = f == "cast" ? set.cast : f == "castTarget" ? set.castTarget : set.inputTarget;
                    foreach (var rRaw in Arr(Get(x, f)))
                        if (Ok(Obj(rRaw))) target.Add(rRaw);
                }
                foreach (var rRaw in Arr(Get(x, "hit")))
                {
                    var r = Obj(rRaw);
                    if (!Ok(r)) continue;
                    var em = Get(r, "emitter") is double ei2 && ei2 >= 0 && ei2 < ems.Count ? Obj(ems[(int)ei2]) : null;
                    bool multi = JsStr(Get(em, "class")) == "MultiHitUberEffectEmitter";
                    var groupRaw = Get(r, "group");
                    if (multi && IntIs(groupRaw))
                    {
                        if (set.groups == null)
                        {
                            int count = Math.Max((int)JsNum(groupRaw) + 1, ToInt32(Get(Get(em, "groups") as Dictionary<string, object>, "hitGroups")));
                            set.groups = new List<List<object>>();
                            for (int i = 0; i < count; i++) set.groups.Add(null);
                            set.hitOpts = D(
                                "loop", JsNum(Get(em, "useLoopHitEffect")) == 1,
                                "random", JsNum(Get(em, "useRandomHitEffect")) == 1,
                                "once", JsNum(Get(em, "oncePerTarget")) == 1);
                        }
                        int gidx = (int)JsNum(groupRaw);
                        if (gidx >= set.groups.Count)
                            while (set.groups.Count <= gidx) set.groups.Add(null);
                        if (set.groups[gidx] == null) set.groups[gidx] = new List<object>();
                        set.groups[gidx].Add(rRaw);
                    }
                    else if (multi && ToInt32(Get(Get(em, "groups") as Dictionary<string, object>, "hitGroups")) > 0
                             && JsNum(Get(em, "keepBaseHitEffect")) != 1)
                    {
                        // 无组的基础行让位给组
                    }
                    else set.hit.Add(rRaw);
                }
                if (set.projectileKey == null && Lc(Get(x, "projectileKey")) != null)
                {
                    set.projectileKey = Lc(Get(x, "projectileKey"));
                    set.shot = VfxSkillPlan.ShotOf(x, Get(_idx, "projectiles") as Dictionary<string, object>);
                    set.shotClass = JsStr(Get(x, "class"));
                }
            }
            return set;
        }

        public bool RowOk(Dictionary<string, object> r, Dictionary<string, object> em, Dictionary<string, object> src,
            int nth, int modeIdx)
        {
            if (r == null) return false;
            var buffKey = Get(r, "buffKey");
            if (Truthy(buffKey))
                return JsStr(Get(em, "class")) == "VigilWolfEffectEmitter" && VfxWiring.WolfHolds(src, JsStr(buffKey));
            if (JsStr(Get(em, "class")) == "UberEffectEmitterInCertainMode" && IntIs(Get(em, "activeMode"))
                && modeIdx >= 0 && (int)JsNum(Get(em, "activeMode")) != modeIdx) return false;
            if (Truthy(Get(r, "anim")) && JsStr(Get(em, "class")) == "UberAnimationEffectEmitter")
            {
                var anims = Arr(Get(em, "replaceAnims"));
                if (anims.Count == 0) return true;
                bool random = Get(em, "loopTypeName") is string lt ? lt == "RANDOM" : JsNum(Get(em, "loopType")) == 1;
                uint idx = random ? VfxWiring.SeedOf(IdOf(src), nth) : (uint)Math.Max(0, nth);
                return Equals(Get(r, "anim"), anims[(int)(idx % (uint)anims.Count)]);
            }
            return true;
        }

        // ---- 入口：castStart / attack ---------------------------------------------------------------------------------

        public bool CastStart(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind,
            Dictionary<string, object> info = null)
        {
            info = info ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (!_ofx.Active || src == null || _idx == null || CHAIN.Contains(kind)) return false;
            kind = CombatKind(src, tgt, kind, Get(info, "skillOn") is bool so ? so : (bool?)null);
            var sk = _skills.AttackFx(src, tgt, kind, Get(info, "skillOn") is bool so2 ? so2 : (bool?)null);
            var u = UnitOf(src);
            int nth = (int)(_attackN.TryGetValue(K(IdOf(src)), out var n0) ? n0 : 0);
            var set = sk != null && sk.replace ? null
                : AttackSet(u, Mode(u, src, Get(info, "skillOn") is bool so3 ? so3 : (bool?)null), src, tgt, kind, nth);
            bool fun = _funnels.CastStart(src, tgt, kind, info);
            if (set == null && sk == null) return fun;
            if (set != null) Casts(set, src, tgt, "start", info);
            if (sk != null) _skills.Casts(sk, src, tgt, "start", info);
            return true;
        }

        public bool Attack(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind, double time, bool wound = false)
        {
            if (!_ofx.Active || src == null || _idx == null) return false;
            kind = CombatKind(src, tgt, kind, null);
            var u = UnitOf(src);
            var sk = _skills.AttackFx(src, tgt, kind, null);
            object id = IdOf(src);
            bool again = _castFrame.TryGetValue(K(id), out var cf) && cf == _skills.Frame;
            int nth = Math.Max(0, (int)((_attackN.TryGetValue(K(id), out var an) ? an : 0) - (again ? 1 : 0)));
            var set = AttackSet(u, Mode(u, src, null), src, tgt, kind, nth);
            var a = sk != null && sk.replace ? null : set;
            if (tgt != null) _lastTargets[K(id)] = tgt;
            var fun = _funnels.Attack(src, tgt, kind, time, again, wound);
            bool funSkip = fun != null && Truthy(Get(fun, "skipBody"));
            if (a == null && sk == null) return funSkip;
            _castFrame[K(id)] = _skills.Frame;
            string phase = wound ? "strike" : "all";
            if (a != null) Casts(a, src, tgt, phase, D("owner", !again));
            if (sk != null)
            {
                _skills.Casts(sk, src, tgt, phase, D("owner", !again));
                if (!again) _skills.Attacked(sk);
            }
            if (!again) _attackN[K(id)] = nth + 1;
            List<Dictionary<string, object>> KeysOf(List<object> rows)
            {
                var outp = new List<Dictionary<string, object>>();
                foreach (var eRaw in rows)
                {
                    var e = Obj(eRaw);
                    if (e == null) continue;
                    foreach (var k in RowKeys(e, src, nth))
                        outp.Add(D("k", k, "along", Truthy(Get(e, "useOwnerToTargetDirection"))));
                }
                return outp;
            }
            var hits = KeysOf(a != null ? a.hit : new List<object>());
            var modeSet = sk != null && sk.replace ? a : set;
            var pk = sk != null && !string.IsNullOrEmpty(sk.projectile) ? sk.projectile
                : modeSet != null ? modeSet.projectileKey : null;
            var proj = pk != null ? Get(Get(_idx, "projectiles") as Dictionary<string, object>, pk) as Dictionary<string, object> : null;
            bool isShot = !string.IsNullOrEmpty(kind) && kind != "none";
            object tid = tgt != null ? Get(tgt, "id") ?? Get(Get(tgt, "info") as Dictionary<string, object>, "id") : null;
            var rec = new MeleeRec
            {
                hits = hits, src = src, t = time, n = 0, hitT = null, window = MELEE_WINDOW,
                seed = VfxWiring.SeedOf(id, nth),
            };
            if (a != null && a.groups != null)
            {
                rec.modeGroups = a.groups.Select(g => KeysOf(g ?? new List<object>())).ToList();
                rec.modeOpts = a.hitOpts;
            }
            if (sk != null && (Arr(Get(sk.fx, "hit")).Count > 0 || sk.buffs.Count > 0))
            {
                rec.groups = Get(sk.fx, "hit") as List<object>;
                rec.hitOpts = Get(sk.fx, "hitOpts") as Dictionary<string, object>;
                rec.buffs = sk.buffs;
                rec.U = sk.U;
            }
            bool grouped = rec.groups != null || rec.modeGroups != null;
            bool heal = tgt != null && !Truthy(Get(tgt, "isEnemy")) && !Truthy(Get(src, "isEnemy"));
            bool display = !isShot && proj != null && tgt != null && !Truthy(Get(src, "isEnemy"))
                && (sk == null || string.IsNullOrEmpty(sk.projectile))
                && VfxSkillFx.FitsAttack(modeSet != null ? modeSet.shotClass : null, heal, true);
            bool flies = proj != null && tgt != null && (isShot || display);
            if (flies && funSkip) return true;
            if (flies)
            {
                var shot = sk != null && !string.IsNullOrEmpty(sk.projectile) ? sk.shot : modeSet != null ? modeSet.shot : null;
                var mount = ShotMount(shot, id, nth);
                var fo = new FlyOpts { hits = hits };
                if (mount != null) fo.mount = mount;
                if (display) fo.dur = DisplayTime(proj, src, tgt);
                double hitAt = Fly(proj, src, tgt, kind, time, fo);
                if (!again) FollowUps(shot, pk, src, tgt, kind, time, mount);
                _skills.Released(src, tgt, kind, time);
                if (grouped)
                {
                    rec.hits = new List<Dictionary<string, object>>();
                    rec.window = (fo.dur.HasValue ? fo.dur.Value : FlightTime(src, tgt, kind)) + ARRIVAL_WINDOW;
                    _melee[K(tid)] = rec;
                }
                var line = VfxFlight.ProjectileParts(proj).chain;
                if (line != null && tid != null)
                    _chains[K(tid)] = new ChainRec
                    {
                        proj = proj, rows = fo.hits, src = src, line = line,
                        at = _ofx.Time + hitAt, until = _ofx.Time + hitAt + CHAIN_WINDOW,
                    };
                return true;
            }
            if (!isShot && tgt != null)
            {
                _melee[K(tid)] = rec;
                return true;
            }
            if (tgt != null && (hits.Count > 0 || grouped))
            {
                rec.window = FlightTime(src, tgt, kind) + ARRIVAL_WINDOW;
                _melee[K(tid)] = rec;
            }
            return pk == null && Drawable(a, sk, src, nth);
        }

        public bool Drawable(AttackRows a, VfxSkillFxRunner.SkillAttackFx sk, Dictionary<string, object> src, int nth)
        {
            bool has(object k) => k != null && FxKey(JsStr(k), src) != null;
            bool rowHas(object eRaw)
            {
                var e = Obj(eRaw);
                return e != null && RowKeys(e, src, nth).Any(has);
            }
            bool entryHas(Dictionary<string, object> e)
                => e != null && (has(Get(e, "key")) || (Get(e, "slots") is List<object> slots && slots.Any(has)));
            if (a != null)
            {
                foreach (var f in new[] { a.cast, a.castTarget, a.inputTarget, a.hit })
                    if (f.Any(rowHas)) return true;
                if (a.groups != null && a.groups.Any(g => (g ?? new List<object>()).Any(rowHas))) return true;
            }
            if (sk != null)
            {
                foreach (var list in new[] { Arr(Get(sk.fx, "cast")), Arr(Get(sk.fx, "range")), Arr(Get(sk.fx, "aim")) })
                    if (list.Select(Obj).Any(entryHas)) return true;
                if (Arr(Get(sk.fx, "hit")).Select(Obj).Any(g => Arr(g).Select(Obj).Any(entryHas))) return true;
            }
            return false;
        }

        public string CombatKind(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind, bool? skillOn)
        {
            if (string.IsNullOrEmpty(kind) || kind == "none" || CHAIN.Contains(kind) || src == null || tgt == null
                || Truthy(Get(src, "isEnemy")) || !Truthy(Get(tgt, "isEnemy"))) return kind;
            int sf = ToInt32(Get(src, "flags")), tf = ToInt32(Get(tgt, "flags"));
            if ((sf & UF_BLOCKED) == 0 || (tf & UF_BLOCKED) == 0) return kind;
            double reach = (tf & UF_FLYING) != 0 ? BLOCK_REACH_AIR : BLOCK_REACH;
            if (!(FxMath.Hypot(JsNum(Get(tgt, "x")) - JsNum(Get(src, "x")),
                              JsNum(Get(tgt, "y")) - JsNum(Get(src, "y"))) <= reach)) return kind;
            var u = UnitOf(src);
            var m = u != null ? Mode(u, src, skillOn) : null;
            return m != null && Truthy(Get(m, "attack")) && Truthy(Get(m, "combat")) ? "none" : kind;
        }

        public double DisplayTime(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt)
        {
            double sp = JsNum(Get(Get(proj, "movement") as Dictionary<string, object>, "speed"));
            double speed = sp > 0 ? sp : _opts.Speed != null ? _opts.Speed("arrow") : 12;
            return Math.Max(0.04, Math.Min(1.5, FxMath.Hypot(JsNum(Get(tgt, "x")) - JsNum(Get(src, "x")),
                JsNum(Get(tgt, "y")) - JsNum(Get(src, "y"))) / speed));
        }

        object ShotMount(Dictionary<string, object> shot, object id, int nth)
        {
            if (shot == null) return null;
            var g = Get(shot, "mountGroup") as Dictionary<string, object>;
            var mounts = Arr(Get(g, "mounts"));
            if (g != null && mounts.Count > 0)
            {
                uint idx = Truthy(Get(g, "random")) ? VfxWiring.SeedOf(id, nth) : (uint)Math.Max(0, nth);
                return mounts[(int)(idx % (uint)mounts.Count)];
            }
            return Get(shot, "mount");
        }

        void FollowUps(Dictionary<string, object> shot, string pk, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, object mount)
        {
            if (shot == null || !(JsNum(Get(shot, "times")) > 0)) return;
            int times = (int)JsNum(Get(shot, "times"));
            var additional = Arr(Get(shot, "additional"));
            double delta = JsNum(Get(shot, "delta"));
            for (int i = 1; i <= times; i++)
            {
                object key = i - 1 < additional.Count && Truthy(additional[i - 1]) ? additional[i - 1] : pk;
                var proj = key != null ? Get(Get(_idx, "projectiles") as Dictionary<string, object>, JsStr(key)) as Dictionary<string, object> : null;
                if (proj == null) continue;
                var pp = proj;
                Action go = () =>
                {
                    if (tgt != null && !Truthy(Get(tgt, "destroyed")) && !Equals(Get(tgt, "alive"), false)
                        && src != null && !Truthy(Get(src, "destroyed")))
                    {
                        var o = new FlyOpts { later = delta > 0, followUp = true };
                        if (mount != null) o.mount = mount;
                        Fly(pp, src, tgt, kind, _ofx.Time, o);
                    }
                };
                if (!(delta > 0)) go();
                else _ofx.Timers.Add(new TalentFxTimer { At = _ofx.Time + delta * i, Fn = go });
            }
        }

        public double FlightTime(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind)
        {
            double speed = _opts.Speed != null ? _opts.Speed(kind) : 12;
            return Math.Max(0.04, Math.Min(3, FxMath.Hypot(JsNum(Get(tgt, "x")) - JsNum(Get(src, "x")),
                JsNum(Get(tgt, "y")) - JsNum(Get(src, "y"))) / Math.Max(0.1, speed)));
        }

        // ---- 飞行 ----------------------------------------------------------------------------------------------------

        public sealed class FlyOpts
        {
            public object mount;
            public double? dur;
            public List<Dictionary<string, object>> hits;
            public bool later, followUp;
        }

        public double Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, FlyOpts o)
        {
            o = o ?? new FlyOpts();
            Shots++;
            if (o.hits == null) o.hits = null;
            var su = UnitOf(src);
            var tu = UnitOf(tgt);
            var sSkin = SkinFor(src, su, true);
            var tSkin = SkinFor(tgt, tu, true);
            double[] StartAt(double[] outp, bool strike = false)
            {
                var pose = Pose(src);
                pose["strike"] = strike;
                if (IntIs(o.mount))
                    return VfxMounts.MountPoint(sSkin, JsNum(o.mount), pose, outp);
                return VfxMounts.UnitPoint(sSkin, "muzzle", pose, outp);
            }
            var from = StartAt(new double[3], !o.later);
            var to0 = VfxMounts.UnitPoint(tSkin, "hit", Pose(tgt));
            double dur = o.dur.HasValue && o.dur.Value > 0 ? o.dur.Value : FlightTime(src, tgt, kind);
            var mv = Get(proj, "movement") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object id = IdOf(src);
            int seed = (int)VfxWiring.SeedOf(id, _attackN.TryGetValue(K(id), out var an) ? an : 0);
            var arc = VfxFlight.Paracurve(mv, -from[2], -to0[2],
                FxMath.Hypot(to0[0] - from[0], to0[1] - from[1]), seed);
            var wob = VfxFlight.Wobble(mv, seed);
            var parts = VfxFlight.ProjectileParts(proj);
            foreach (var k in Arr(Get(proj, "onStart")))
                PlayOnCore(JsStr(k), src, new WiringPlayOpts { toward = tgt, strike = !o.later });
            bool placed = StartOnTarget(proj, src, tgt);
            var mainKey = FxKey(parts.main, src);
            var ropeKey = FxKey(parts.rope, src);
            double hitAt = dur;
            if (mainKey == null)
            {
                var life = parts.life;
                if (placed && life.HasValue && life.Value > dur && life.Value <= VfxWiring.TIMER_HIT_MAX) hitAt = life.Value;
                if (hitAt > dur && tgt != null) _pendingHit[K(IdOf(tgt))] = _ofx.Time + hitAt;
            }
            double t0 = _ofx.Time;
            var rows = o.hits != null && o.hits.Count > 0 ? o.hits : null;
            if (tgt != null && !o.followUp) Expect(tgt, hitAt);
            if (mainKey == null && ropeKey == null)
            {
                Arrive(proj, tgt, to0, t0 + hitAt, rows, src);
                return hitAt;
            }
            var flight = new Flight
            {
                t = -1, dur = dur, from = from, to = (double[])to0.Clone(), pos = (double[])from.Clone(),
                next = (double[])from.Clone(), done = false, rope = null,
            };
            void Step(double t)
            {
                if (t == flight.t) return;
                if (tgt != null && !Truthy(Get(tgt, "destroyed")) && !Equals(Get(tgt, "alive"), false))
                    VfxMounts.UnitPoint(tSkin, "hit", Pose(tgt), flight.to);
                flight.t = t;
                double k = Math.Min(1, t / flight.dur);
                FlightPoint(flight, arc, wob, k, t, flight.pos);
                FlightPoint(flight, arc, wob, Math.Min(1, k + 0.02), t + 0.02 * flight.dur, flight.next);
            }
            var back = ComeBack(proj, kind);
            void Finish(IWiringHandle fx)
            {
                if (back != null && flight.back == null)
                {
                    Arrive(proj, tgt, flight.to, hitAt > dur ? t0 + hitAt : (double?)null, rows, src);
                    if (!ReferenceEquals(flight.rope, fx) && TurnBack(flight, fx, back, src, sSkin, mv, seed)) return;
                }
                flight.done = true;
                var fxDef = fx.Def as Dictionary<string, object>;
                if (flight.back != null && !(JsNum(Get(fxDef, "delayToFinish")) > 0)) fx.Kill();
                else fx.Stop();
                if (flight.rope != null && !ReferenceEquals(flight.rope, fx)) flight.rope.Stop();
                _flights.Remove(flight);
                if (back == null) Arrive(proj, tgt, flight.to, hitAt > dur ? t0 + hitAt : (double?)null, rows, src);
            }
            var def = mainKey != null ? _ofx.LibDef(mainKey) as Dictionary<string, object> : null;
            bool flipIfLeft = Truthy(Get(def, "flipIfLeft"));
            IWiringHandle handle = mainKey != null
                ? _ofx.Spawn(mainKey, new WiringPlace
                {
                    Pos = (double[])from.Clone(), GroundZ = -TruthyNum(Get(src, "z")), RootRot = ID_ROT,
                }, new WiringSpawnOpts
                {
                    Important = true,
                    Track = fx =>
                    {
                        if (flight.done) return;
                        if (flight.back != null)
                        {
                            if (!StepBack(flight, fx.Time, src, sSkin)) { Finish(fx); return; }
                        }
                        else Step(Math.Min(flight.dur, fx.Time));
                        var p = flight.pos;
                        var q = flight.next;
                        double dx = q[0] - p[0], dy = q[1] - p[1], dz = q[2] - p[2];
                        double horiz = FxMath.Hypot(dx, dy);
                        fx.Anchor[0] = p[0]; fx.Anchor[1] = p[1]; fx.Anchor[2] = p[2];
                        if (flipIfLeft && dx < 0) { fx.Mirror = true; fx.Yaw = FxMath.Atan2(dy, -dx); }
                        else { fx.Mirror = false; fx.Yaw = FxMath.Atan2(dy, dx); }
                        fx.Pitch = horiz > 1e-5 || Math.Abs(dz) > 1e-5 ? FxMath.Atan2(-dz, horiz) : 0;
                        if (flight.back != null ? flight.back.done : fx.Time >= flight.dur) Finish(fx);
                    },
                })
                : null;
            if (ropeKey != null)
            {
                bool drive = handle == null;
                flight.rope = _ofx.Spawn(ropeKey, new WiringPlace
                {
                    Pos = (double[])from.Clone(), GroundZ = -TruthyNum(Get(src, "z")), RootRot = ID_ROT,
                }, new WiringSpawnOpts
                {
                    Important = true,
                    Track = fx =>
                    {
                        if (flight.done) return;
                        Step(Math.Min(flight.dur, fx.Time));
                        fx.LinkLines(StartAt(fx.Anchor), flight.pos);
                        if (fx.Time >= flight.dur) { if (drive) Finish(fx); else fx.Stop(); }
                    },
                });
            }
            if (handle != null || flight.rope != null) _flights.Add(flight);
            else Arrive(proj, tgt, to0, t0 + hitAt, rows, src);
            return hitAt;
        }

        void FlightPoint(Flight f, VfxFlight.Arc arc, VfxFlight.WobbleRec wob, double k, double t, double[] outp)
        {
            var a = f.from;
            var b = f.to;
            outp[0] = a[0] + (b[0] - a[0]) * k;
            outp[1] = a[1] + (b[1] - a[1]) * k;
            outp[2] = arc != null ? -VfxFlight.ArcHeight(arc, k, -b[2]) : a[2] + (b[2] - a[2]) * k;
            if (wob != null)
            {
                double dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
                double tl = (_ofx.CamTilt() ?? 30) * Math.PI / 180;
                double fy = Math.Sin(tl), fz = Math.Cos(tl);
                double px = fy * dz - fz * dy, py = fz * dx, pz = -fy * dx;
                double l = FxMath.Hypot(px, py, pz);
                if (l > 1e-6)
                {
                    double w = wob.amp * Math.Sin(wob.phase + 2 * Math.PI * wob.hz * t) / l;
                    outp[0] += px * w; outp[1] += py * w; outp[2] += pz * w;
                }
            }
        }

        sealed class ComeBackRec { public double speed; }

        ComeBackRec ComeBack(Dictionary<string, object> proj, string kind)
        {
            var mv = Get(proj, "movement") as Dictionary<string, object>;
            if (mv == null || !(JsNum(Get(mv, "comeBack")) > 0)) return null;
            double sim = kind == "boomerang" && _opts.Speed != null ? _opts.Speed("boomerangReturn") : double.NaN;
            double scaleRaw = JsNum(Get(mv, "comeBackSpeedScale"));
            double scale = !double.IsNaN(scaleRaw) && !double.IsInfinity(scaleRaw) ? scaleRaw : 1;
            double own = JsNum(Get(mv, "speed")) * scale;
            double speed = sim > 0 ? sim : own > 0 ? own : 3.75;
            return new ComeBackRec { speed = speed };
        }

        bool TurnBack(Flight flight, IWiringHandle fx, ComeBackRec back, Dictionary<string, object> src,
            Dictionary<string, object> sSkin, Dictionary<string, object> mv, int seed)
        {
            if (src == null || Truthy(Get(src, "destroyed")) || Equals(Get(src, "alive"), false)) return false;
            flight.back = new FlightBack
            {
                last = fx.Time, speed = back.speed, from = (double[])flight.pos.Clone(),
                to = VfxMounts.UnitPoint(sSkin, "hit", Pose(src)), mv = mv, seed = seed ^ 0x3c6ef372,
                arc = null, travelled = 0, done = false,
            };
            StepBack(flight, fx.Time, src, sSkin);
            return true;
        }

        void SyncArc(FlightBack b)
        {
            if (b.mv == null || JsStr(Get(b.mv, "class")) != "ParacurveMovement") { b.arc = null; return; }
            double dist = FxMath.Hypot(b.to[0] - b.from[0], b.to[1] - b.from[1]);
            double hs = -b.from[2], ht = -b.to[2];
            if (b.arc != null && b.hs == hs && b.ht == ht && b.dist == dist) return;
            b.hs = hs; b.ht = ht; b.dist = dist;
            b.arc = VfxFlight.Paracurve(b.mv, hs, ht, dist, b.seed);
        }

        bool StepBack(Flight flight, double t, Dictionary<string, object> src, Dictionary<string, object> sSkin)
        {
            var b = flight.back;
            if (src == null || Truthy(Get(src, "destroyed")) || Equals(Get(src, "alive"), false)) return false;
            VfxMounts.UnitPoint(sSkin, "hit", Pose(src), b.to);
            double dt = Math.Max(0, t - b.last);
            b.last = t;
            double dx = b.to[0] - flight.pos[0], dy = b.to[1] - flight.pos[1];
            double dist = FxMath.Hypot(dx, dy);
            double step = b.speed * dt;
            if (!(dist > 1e-4) || (dt > 0 && step >= dist))
            {
                flight.pos[0] = b.to[0]; flight.pos[1] = b.to[1]; flight.pos[2] = b.to[2];
                flight.next[0] = b.to[0]; flight.next[1] = b.to[1]; flight.next[2] = b.to[2];
                b.done = true;
                return true;
            }
            double ux = dx / dist, uy = dy / dist;
            double moved = dt > 0 ? step : 0;
            flight.pos[0] += ux * moved; flight.pos[1] += uy * moved;
            b.travelled += moved;
            double left = dist - moved;
            double ahead = Math.Min(0.02 * b.speed, Math.Max(left, 1e-4));
            flight.next[0] = flight.pos[0] + ux * ahead; flight.next[1] = flight.pos[1] + uy * ahead;
            if (b.mv != null && JsStr(Get(b.mv, "class")) == "ParacurveMovement")
            {
                SyncArc(b);
                double total = b.travelled + left;
                double k = total > 1e-6 ? b.travelled / total : 1;
                flight.pos[2] = b.arc != null ? -VfxFlight.ArcHeight(b.arc, k, -b.to[2]) : flight.pos[2];
                double kn = Math.Min(1, k + (total > 1e-6 ? ahead / total : 0));
                flight.next[2] = b.arc != null ? -VfxFlight.ArcHeight(b.arc, kn, -b.to[2]) : flight.pos[2];
            }
            else
            {
                if (moved > 0) flight.pos[2] += (b.to[2] - flight.pos[2]) * (moved / dist);
                flight.next[2] = flight.pos[2] + (b.to[2] - flight.pos[2]) * (ahead / left);
            }
            return true;
        }

        bool StartOnTarget(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt)
        {
            var tt = Arr(Get(proj, "toTargetOnStart"));
            var tileList = Arr(Get(proj, "toTileOnStart"));
            if (tgt == null || (tt.Count == 0 && tileList.Count == 0)) return false;
            int n = 0;
            var toward = src != null ? Beyond(src, tgt) : null;
            foreach (var k in tt)
                if (PlayOnCore(JsStr(k), tgt, new WiringPlayOpts { toward = toward, flipFrom = src, stick = true }) != null) n++;
            if (tileList.Count > 0)
            {
                var tile = D(
                    "x", (double)JsRound(JsNum(Get(tgt, "x"))),
                    "y", (double)JsRound(JsNum(Get(tgt, "y"))),
                    "z", TruthyNum(Get(tgt, "z")),
                    "visFacing", Get(tgt, "visFacing") ?? 1.0);
                foreach (var k in tileList)
                    if (PlayOnCore(JsStr(k), tile, new WiringPlayOpts { toward = toward, flipFrom = src }) != null) n++;
            }
            return n > 0;
        }

        void Arrive(Dictionary<string, object> proj, Dictionary<string, object> tgt, double[] at, double? laterAt,
            List<Dictionary<string, object>> rows = null, Dictionary<string, object> src = null)
        {
            Arrivals++;
            void Go()
            {
                double now = _ofx.Time;
                var own = new HashSet<string>(StringComparer.Ordinal);
                foreach (var k in Arr(Get(proj, "onHit")).Concat(Arr(Get(proj, "onStop"))).Concat(Arr(Get(proj, "onReached"))))
                {
                    var l = Lc(k);
                    if (l != null) own.Add(l);
                }
                if (tgt != null && !Truthy(Get(tgt, "destroyed")))
                {
                    foreach (var k in Arr(Get(proj, "onHit")))
                        PlayOnCore(JsStr(k), tgt, new WiringPlayOpts());
                    if (rows != null)
                    {
                        foreach (var h in rows)
                        {
                            if (own.Contains(Lc(Get(h, "k")) ?? "")) continue;
                            PlayOnCore(JsStr(Get(h, "k")), tgt, new WiringPlayOpts
                            {
                                flipFrom = src,
                                toward = Truthy(Get(h, "along")) && src != null ? Beyond(src, tgt) : null,
                            });
                        }
                    }
                    var id = IdOf(tgt);
                    _arrived[K(id)] = now;
                    if (Arr(Get(proj, "onHit")).Any(k => k is string ks && ks.Contains("heal")))
                        _healed[K(id)] = now;
                }
                var movement = Get(proj, "movement") as Dictionary<string, object>;
                if (!Truthy(Get(movement, "comeBack")))
                {
                    foreach (var k in Arr(Get(proj, "onStop")))
                    {
                        var kk = FxKey(JsStr(k), src ?? tgt);
                        if (kk != null) _ofx.Spawn(kk, new WiringPlace { Pos = (double[])at.Clone(), GroundZ = at[2] }, new WiringSpawnOpts());
                    }
                }
                if (src != null && _skills.BindsReached(src, proj)) return;
                foreach (var k in Arr(Get(proj, "onReached")))
                {
                    var kk = FxKey(JsStr(k), src ?? tgt);
                    if (kk != null) _ofx.Spawn(kk, new WiringPlace { Pos = (double[])at.Clone(), GroundZ = at[2] }, new WiringSpawnOpts());
                }
            }
            if (!laterAt.HasValue) Go();
            else _ofx.Timers.Add(new TalentFxTimer { At = _ofx.Time + Math.Max(0, laterAt.Value - _ofx.Time), Fn = Go });
        }

        void Expect(Dictionary<string, object> tgt, double s)
        {
            var id = IdOf(tgt);
            if (id == null) return;
            double now = _ofx.Time, frame = _skills.Frame;
            double at = now + Math.Max(0, s);
            if (!_inAir.TryGetValue(K(id), out var list)) { list = new List<AirHit>(); _inAir[K(id)] = list; }
            var last = list.Count > 0 ? list[list.Count - 1] : null;
            if (last != null && last.frame == frame && !last.t.HasValue)
            {
                last.until = Math.Max(last.until, at + ARRIVAL_WINDOW);
                return;
            }
            list.Add(new AirHit { from = at - CLAIM_LEAD, until = at + ARRIVAL_WINDOW, frame = frame, t = null });
        }

        bool InAir(object id, double time, bool claim = true)
        {
            if (!_inAir.TryGetValue(K(id), out var list)) return false;
            double now = _ofx.Time, frame = _skills.Frame;
            int n = 0;
            for (int i = 0; i < list.Count; i++) { var f = list[i]; if (now <= f.until) list[n++] = f; }
            list.RemoveRange(n, list.Count - n);
            if (n == 0) { _inAir.Remove(K(id)); return false; }
            if (list.Any(f => f.t.HasValue && f.t.Value == time)) return true;
            if (!claim) return false;
            var hit = list.FirstOrDefault(x => !x.t.HasValue && (x.frame == frame || now >= x.from));
            if (hit == null) return false;
            hit.t = time;
            return true;
        }

        MeleeRec Pending(object id, double time)
        {
            if (!_melee.TryGetValue(K(id), out var m)) return null;
            if (time - m.t > m.window || (m.hitT.HasValue && m.hitT.Value != time)) { _melee.Remove(K(id)); return null; }
            return m;
        }

        public bool Damage(Dictionary<string, object> v, string type, Dictionary<string, object> src, double time)
        {
            if (!_ofx.Active || v == null || _idx == null) return false;
            bool hpHit = type == null || HP_TYPES.Contains(type);
            if (hpHit) _skills.Trigger(v);
            var id = IdOf(v);
            var m = Pending(id, time);
            bool fun = hpHit && _funnels.Damage(v, time, type);
            bool drawn = (m != null && hpHit && Landed(m, v, time, type)) || fun;
            bool flying = InAir(id, time, hpHit);
            if (hpHit && _skills.Seen(v, false, m != null || src != null || fun || flying)) return true;
            if (hpHit && _skills.AuraHit(v, m != null || src != null || fun || flying)) return true;
            if (flying) return true;
            if (_arrived.TryGetValue(K(id), out var arr) && _ofx.Time - arr < ARRIVAL_WINDOW) return true;
            if (_pendingHit.TryGetValue(K(id), out var ph) && _ofx.Time <= ph) return true;
            return drawn;
        }

        bool Landed(MeleeRec m, Dictionary<string, object> v, double time, string type)
        {
            double k = m.hitT.HasValue && m.hitT.Value == time ? m.n : 0;
            m.hitT = time;
            m.n = k + 1;
            bool drawn = false;
            void Play(List<Dictionary<string, object>> list)
            {
                foreach (var h in list)
                    if (PlayOnCore(JsStr(Get(h, "k")), v, new WiringPlayOpts
                    {
                        flipFrom = m.src,
                        toward = Truthy(Get(h, "along")) && m.src != null ? Beyond(m.src, v) : null,
                    }) != null) drawn = true;
            }
            Play(m.hits);
            if (m.modeGroups != null)
            {
                var group = VfxSkillFx.PickGroup(m.modeGroups.Cast<object>().ToList(), k, m.modeOpts, m.seed);
                var list = group.Select(Obj).Where(x => x != null).ToList();
                Play(list);
            }
            if (m.groups != null && _skills.Landed(D(
                "groups", m.groups, "hitOpts", m.hitOpts, "seed", m.seed, "buffs", m.buffs, "U", m.U, "src", m.src), v, k))
                drawn = true;
            bool own = m.hits.Count > 0 || (m.modeGroups != null && m.modeGroups.Any(g => g.Count > 0))
                || (m.groups != null && m.groups.Any(g => Arr(g).Count > 0));
            if (!own)
            {
                var g = Get(Get(_idx, "generic") as Dictionary<string, object>, "hit") as Dictionary<string, object>;
                object key = type == "heal" ? Get(g, "heal")
                    : Truthy(Get(m.src, "isEnemy")) ? Get(g, "enemy")
                    : type == "arts" ? Get(g, "arts") : Get(g, "phys");
                if (Truthy(key)) Play(new List<Dictionary<string, object>> { D("k", key, "along", false) });
            }
            return drawn;
        }

        public bool Heal(Dictionary<string, object> v, double time)
        {
            if (!_ofx.Active || v == null || _idx == null) return false;
            var id = IdOf(v);
            var m = !double.IsNaN(time) && !double.IsInfinity(time) ? Pending(id, time) : null;
            if (m != null && Landed(m, v, time, "heal")) return true;
            bool flying = InAir(id, time);
            if (_skills.Seen(v, true, m != null || flying)) return true;
            if (flying) return true;
            double? t = _healed.TryGetValue(K(id), out var hv) ? hv : _arrived.TryGetValue(K(id), out var av) ? av : (double?)null;
            if (t.HasValue && _ofx.Time - t.Value < ARRIVAL_WINDOW) return true;
            var k = Get(Get(Get(_idx, "generic") as Dictionary<string, object>, "hit") as Dictionary<string, object>, "heal");
            return Truthy(k) && PlayOnCore(JsStr(k), v, new WiringPlayOpts()) != null;
        }

        public bool Chain(Dictionary<string, object> prev, Dictionary<string, object> next, string kind, double time)
        {
            if (!_ofx.Active || prev == null || next == null || ReferenceEquals(prev, next) || _idx == null || !CHAIN.Contains(kind))
                return false;
            if (!_chains.TryGetValue(K(IdOf(prev)), out var c) || _ofx.Time > c.until) return false;
            var nid = IdOf(next);
            if (nid != null) _chains[K(nid)] = c;
            double delay = Math.Max(0, c.at - _ofx.Time);
            Expect(next, delay);
            Action go = () => Bounce(c, prev, next);
            if (delay > 0) _ofx.Timers.Add(new TalentFxTimer { At = _ofx.Time + delay, Fn = go });
            else go();
            return true;
        }

        void Bounce(ChainRec c, Dictionary<string, object> prev, Dictionary<string, object> next)
        {
            if (next == null || Truthy(Get(next, "destroyed"))) return;
            var ps = SkinFor(prev);
            var ns = SkinFor(next);
            var a = VfxMounts.UnitPoint(ps, "hit", Pose(prev));
            var b = VfxMounts.UnitPoint(ns, "hit", Pose(next));
            var lineKey = c.line != null ? FxKey(c.line, c.src ?? prev) : null;
            if (lineKey != null)
            {
                var h = _ofx.Spawn(lineKey, new WiringPlace { Pos = (double[])a.Clone(), GroundZ = -TruthyNum(Get(prev, "z")) }, new WiringSpawnOpts
                {
                    Important = true,
                    Track = fx =>
                    {
                        if (!Truthy(Get(prev, "destroyed")) && !Equals(Get(prev, "alive"), false))
                            VfxMounts.UnitPoint(ps, "hit", Pose(prev), a);
                        if (!Truthy(Get(next, "destroyed")) && !Equals(Get(next, "alive"), false))
                            VfxMounts.UnitPoint(ns, "hit", Pose(next), b);
                        fx.Anchor[0] = a[0]; fx.Anchor[1] = a[1]; fx.Anchor[2] = a[2];
                        fx.LinkLines(a, b);
                    },
                });
                if (h != null) _ofx.Timers.Add(new TalentFxTimer { At = _ofx.Time + VfxWiring.CHAIN_LINE_S, Fn = h.Stop });
            }
            Arrive(c.proj, next, b, null, c.rows, c.src ?? prev);
        }

        public bool Status(Dictionary<string, object> v, string name, bool on)
        {
            if (v == null || _idx == null) return false;
            var id = IdOf(v);
            var slot = JsStr(id) + "|" + name;
            _loops.TryGetValue(slot, out var prev);
            if (!on)
            {
                if (prev != null) { prev.Stop(); _loops.Remove(slot); }
                return prev != null;
            }
            if (!_ofx.Active) return false;
            if (prev != null && prev.Alive) return true;
            var key = Get(Get(Get(_idx, "generic") as Dictionary<string, object>, "status") as Dictionary<string, object>, name);
            if (!Truthy(key)) return false;
            _skills.Status(v, Lc(key));
            var h = PlayOnCore(JsStr(key), v, new WiringPlayOpts { follow = true, loop = true, important = true });
            if (h != null) _loops[slot] = h;
            return h != null;
        }

        public void Release(Dictionary<string, object> v)
        {
            var id = IdOf(v);
            foreach (var slot in _loops.Keys.ToList())
            {
                if (!slot.StartsWith(JsStr(id) + "|", StringComparison.Ordinal)) continue;
                _loops[slot].Stop();
                _loops.Remove(slot);
            }
            _skills.Release(v);
            _talents.Release(v);
            _funnels.Release(v);
        }

        public bool Skill(Dictionary<string, object> v, bool on)
        {
            if (v == null || _idx == null) return false;
            bool drew = _skills.Skill(v, on);
            _talents.Skill(v, on);
            _funnels.Skill(v, on);
            return drew;
        }

        public bool EnemyCast(Dictionary<string, object> v, object slot, double dur = 0)
        {
            if (v == null || _idx == null || !IntIs(slot)) return false;
            return _skills.Cast(v, slot, (object)dur);
        }

        public void Sync(List<Dictionary<string, object>> views)
        {
            if (_idx == null) return;
            var list = views ?? new List<Dictionary<string, object>>();
            _skills.Sync(list);
            _talents.Sync(list);
            _funnels.Sync(list);
        }

        public bool SimFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            if (_idx == null) return false;
            if (kind == "duskInkBurst")
            {
                if (!_ofx.Active) return false;
                double z = HeightAt((int)Math.Round(y), (int)Math.Round(x)) ?? 0;
                bool played = false;
                foreach (var key in DuskInkHits)
                    if (_ofx.LibHas(key) && Spawn(key, x, y, z, null, false, true, null) != null) played = true;
                return played;
            }
            bool t = _talents.Fx(kind, extra);
            bool f = _funnels.SimFx(kind, x, y, extra);
            return _skills.SimFx(kind, x, y, extra) || t || f;
        }

        public bool Death(Dictionary<string, object> v)
        {
            if (v == null) return false;
            Release(v);
            if (!_ofx.Active || _idx == null) return false;
            var u = UnitOf(v);
            var m = u != null ? Mode(u, v) : null;
            var g = Get(Get(_idx, "generic") as Dictionary<string, object>, "die") as Dictionary<string, object>;
            var key = Lc(Get(m, "overrideDeadEffect")) ?? Lc(Get(u, "deadEffect"))
                ?? (Truthy(Get(v, "isEnemy")) ? JsStr(Get(g, "enemy")) : JsStr(Get(g, "char")));
            return key != null && PlayOnCore(key, v, new WiringPlayOpts()) != null;
        }

        public bool Deploy(Dictionary<string, object> v)
        {
            if (v == null || _idx == null) return false;
            _skills.Deployed(v);
            _talents.Deployed(v);
            if (!_ofx.Active || Truthy(Get(v, "isEnemy"))) return false;
            var b = _skills.BirthOf(v);
            if (b != null && Truthy(Get(b, "drawn")))
                return Truthy(Get(b, "own")) || Truthy(Get(b, "empty")) || PlayOnCore(JsStr(Get(b, "key")), v, new WiringPlayOpts()) != null;
            var u = UnitOf(v);
            var m = u != null ? Mode(u, v) : null;
            var key = Lc(Get(m, "overrideStartEffect")) ?? Lc(Get(u, "startEffect"))
                ?? JsStr(Get(Get(Get(_idx, "generic") as Dictionary<string, object>, "birth") as Dictionary<string, object>, "char"));
            return key != null && PlayOnCore(key, v, new WiringPlayOpts()) != null;
        }

        public bool Spawned(Dictionary<string, object> v)
        {
            if (v == null || _idx == null) return false;
            return _talents.Deployed(v);
        }

        public void Clear()
        {
            foreach (var wall in _walls) wall.Kill();
            _walls.Clear();
            _flights.Clear();
            _loops.Clear();
            _melee.Clear();
            _arrived.Clear();
            _pendingHit.Clear();
            _healed.Clear();
            _inAir.Clear();
            _chains.Clear();
            _keyCache.Clear();
            _attackN.Clear();
            _castFrame.Clear();
            _skills.Clear();
            _talents.Clear();
            _funnels.Clear();
            _forms.Clear();
            _lastTargets.Clear();
            _picks.Clear();
            _ofx.Timers.Clear();
        }

        public void Tick()
        {
            _skills.AdvanceFrame();
            foreach (var wall in _walls.ToList())
            {
                wall.Update();
                if (!wall.Alive) _walls.Remove(wall);
            }
            var T = _ofx.Timers;
            if (T == null || T.Count == 0) return;
            double now = _ofx.Time;
            int w = 0;
            for (int i = 0; i < T.Count; i++)
            {
                var t = T[i];
                if (now >= t.At)
                {
                    try { t.Fn(); } catch { }
                }
                else T[w++] = t;
            }
            if (w < T.Count) T.RemoveRange(w, T.Count - w);
        }

        // ---- 各接口的 PlayOn 重载 ------------------------------------------------------------------------------------

        public ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, SkillFxPlayOpts o)
            => PlayOnCore(key, v, new WiringPlayOpts
            {
                follow = o.follow, loop = o.loop, important = o.important, toward = o.toward,
                flipFrom = o.flipFrom, skip = o.skip, strike = o.strike,
            });

        public ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, TalentFxPlayOpts o)
            => PlayOnCore(key, v, new WiringPlayOpts
            {
                follow = o.follow, loop = o.loop, important = o.important, toward = o.toward,
                flipFrom = o.flipFrom,
            });

        public IFunnelHandle PlayOn(string key, Dictionary<string, object> v, FunnelPlayOpts o)
            => PlayOnCore(key, v, new WiringPlayOpts
            {
                follow = o.follow, loop = o.loop, important = o.important, skip = o.skip,
                flipFrom = o.flipFrom, track = TrackAdapter(o.track),
            });

        static Action<IWiringHandle> TrackAdapter(Action<FxTrack> track)
        {
            if (track == null) return null;
            return fx =>
            {
                var tr = new FxTrack();
                tr.Anchor = new[] { fx.Anchor[0], fx.Anchor[1], fx.Anchor[2] };
                tr.Mirror = fx.Mirror; tr.Yaw = fx.Yaw; tr.Pitch = fx.Pitch;
                track(tr);
                fx.Anchor[0] = tr.Anchor[0]; fx.Anchor[1] = tr.Anchor[1]; fx.Anchor[2] = tr.Anchor[2];
                fx.Mirror = tr.Mirror; fx.Yaw = tr.Yaw; fx.Pitch = tr.Pitch;
            };
        }

        public void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, object mount)
            => Fly(proj, src, tgt, kind, time, new FlyOpts { mount = mount });

        public void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, double? mount)
            => Fly(proj, src, tgt, kind, time, new FlyOpts { mount = mount });

        public bool SkillOn(Dictionary<string, object> v) => _skills.State(v, null).on;
        public string SkillId(Dictionary<string, object> v) => _skills.Of(v)?.skillId as string;

        public IFunnelHandle SpawnTracked(string key, double[] pos, double groundZ, bool loop, bool important, Action<FxTrack> track)
        {
            if (!_ofx.Active || _idx == null) return null;
            var place = new WiringPlace { Pos = (double[])pos.Clone(), GroundZ = groundZ, RootRot = ID_ROT };
            var opts = new WiringSpawnOpts
            {
                Loop = loop, Important = important, Track = TrackAdapter(track),
            };
            return _ofx.Spawn(key, place, opts);
        }

        public object LibDef(string key) => _ofx.LibDef(key);
        public bool Lite => _ofx.Lite;
        public Dictionary<string, object> FieldRect() => _ofx.FieldRect();
        public double? CamX() => _ofx.CamX();
        public IWiringHandle Spawn(string key, double x, double y, double z, Dictionary<string, object> owner,
            bool loop, bool important, object data)
            => _ofx.Spawn(key, new WiringPlace { Pos = new[] { x - 10, y - 9, -z }, GroundZ = -z },
                new WiringSpawnOpts { Owner = owner, Loop = loop, Important = important, Data = data });
        public Dictionary<string, object> RecordOf(Dictionary<string, object> info)
            => info != null && _opts.Record != null ? _opts.Record(info) : null;
        public bool FunnelsOwns(object key, Dictionary<string, object> b) => _funnels.Owns(key, b);
        public bool TalentLoopsAlive(object id)
        {
            var U = _talents.TryUnit(id);
            return U != null && U.loops.Values.Any(t => t.h != null && t.h.Alive);
        }
        public void Spawn(string key, double x, double y)
        {
            if (_ofx.LibHas(key))
                _ofx.Spawn(key, new WiringPlace { Pos = new[] { x, y, 0.0 }, GroundZ = 0 }, new WiringSpawnOpts());
        }
    }
}
