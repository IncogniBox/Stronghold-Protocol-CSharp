// Stronghold.Sim / Sim/Render/VfxSkillFxRunner.cs
//
// public/js/render/vfx/skillfx.js 的 SkillFx 本体：技能开关、自身施放、kit 命中窗口、敌人技能窗口、
// 充能、[eff_cond]、每帧 sync、kit fx 绑定（FX_BINDINGS / FX_COVER / ENEMY_FX_BINDINGS）与预载。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    /// <summary>_play 的选项（键总是齐全；未给的为 null）。</summary>
    public sealed class SkillFxPlayOpts
    {
        public object follow, loop, important, toward, flipFrom, skip, strike;
    }

    /// <summary>SkillFx 需要的接线面。</summary>
    public interface ISkillFxWiring
    {
        bool Active { get; }
        Dictionary<string, object> Idx { get; }
        double Time { get; }
        List<TalentFxTimer> Timers { get; }
        bool LibHas(string key);
        object Tier { get; }
        double? HeightAt(int row, int col);
        void Spawn(string key, double x, double y);
        object UnitKeyOf(Dictionary<string, object> v);
        Dictionary<string, object> RecordOf(Dictionary<string, object> info);
        object SkinOf(Dictionary<string, object> info);
        ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, SkillFxPlayOpts opts);
        int DirIndex(object directionType, Dictionary<string, object> v);
        Dictionary<string, object> UnitOf(Dictionary<string, object> v);
        Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v);
        Dictionary<string, object> ViewOf(object id);
        Dictionary<string, object> LastTarget(object id);
        object FormOf(Dictionary<string, object> v);
        Dictionary<string, object> FormMap(object unitKey);
        double Frame { get; }
        bool StatusShows(Dictionary<string, object> v, string key);
        string FxKey(string key, Dictionary<string, object> v);
        void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, object mount);
        bool TalentLoopsAlive(object id);
        List<object> RowKeys(Dictionary<string, object> row, Dictionary<string, object> v, int n);
    }

    public sealed class VfxSkillFxRunner
    {
        public sealed class SkillUnit
        {
            public object id, key, skillId, modeName;
            public Dictionary<string, object> v, plan, charge, srec;
            public object buffS;
            public List<object> tHit = new List<object>();
            public bool drawsStart, byFlag, loopsOn, readyOn, passiveOn, passiveShots, passiveDraws, passiveDone, timed;
            public bool? on;
            public double startFrame = -1, offAt = double.NegativeInfinity, atkN;
            public bool attacked, quiet;
            public List<ITalentFxHandle> loops = new List<ITalentFxHandle>(), ready = new List<ITalentFxHandle>();
            public double energy, guardUntil = double.NegativeInfinity;
            public double trigFrame = -1;
            public double seen;
            public List<object> enemy = new List<object>();
            public double enemySlots, prevAnim;
            public EnemyWin ewin;
            public Dictionary<string, Dictionary<string, object>> modePlans =
                new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public List<List<ITalentFxHandle>> slotLoops = new List<List<ITalentFxHandle>>();
            public Dictionary<string, CondLoop> cond;
            public bool? unitOk, planOk;
            public bool charged;
            public double? instPending;
            public double? castFrame;
            public string castKey;
        }

        public sealed class EnemyWin
        {
            public Dictionary<string, object> plan;
            public double slot, at, until, startFrame;
            public List<ITalentFxHandle> loops = new List<ITalentFxHandle>();
            public bool draws, shown, attackRoot, byAnim, fired;
        }

        public sealed class CondLoop
        {
            public ITalentFxHandle h;
            public Dictionary<string, object> e;
        }

        sealed class TLoop
        {
            public ITalentFxHandle h;
            public double until;
            public SkillUnit U;
            public Dictionary<string, object> tgt;
            public bool bySkill;
        }

        sealed class ALoop
        {
            public ITalentFxHandle h;
            public double until;
            public Dictionary<string, object> v;
        }

        sealed class FxMark
        {
            public object owner;
            public double r, c, until;
            public ITalentFxHandle h;
            public List<object> cover;
        }

        sealed class BornInfo
        {
            public double frame;
            public bool own;
        }

        sealed class HitEntry
        {
            public Dictionary<string, object> v;
            public bool heal, claimed;
            public int seq;
        }

        sealed class HitWindow
        {
            public SkillUnit U;
            public Dictionary<string, object> a;
            public bool inst;
            public double frame;
            public Dictionary<object, double> n = new Dictionary<object, double>();
            public bool sawHeal, sawDmg;
        }

        sealed class GoneInfo
        {
            public double frame;
            public object key;
            public double x, y;
        }

        public sealed class AuraWin
        {
            public double frame, x, y, r;
            public Dictionary<string, object> src;
            public Dictionary<string, object> tg;
            public HashSet<object> took;
        }

        sealed class ModeLoopsWin
        {
            public List<ITalentFxHandle> hs;
            public int seq;
        }

        /// <summary>attackFx 的结果（skills.js attackFx + 是否替换 mode 行）。</summary>
        public sealed class SkillAttackFx
        {
            public SkillUnit U;
            public Dictionary<string, object> fx;
            public bool replace, late;
            public string projectile;
            public Dictionary<string, object> shot;
            public List<object> buffs = new List<object>();
        }

        // ---- 常量 ----------------------------------------------------------------------------------------------------

        static readonly HashSet<string> ARRIVAL = new HashSet<string>(StringComparer.Ordinal)
        {
            "summonBurst", "summonStun", "radiantSword", "paperDoll", "obelisk",
        };

        static readonly HashSet<string> FUNNEL_KINDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "drone", "drones", "droneLock", "overload",
        };

        static readonly HashSet<string> NOT_PULSE = new HashSet<string>(StringComparer.Ordinal)
        {
            "none", "dp", "coin", "lp", "crate", "down", "reticle", "mark", "summon", "vanish", "blink", "move",
            "sleep", "lift", "dodge", "crit", "telegraph", "zone", "wall", "shell",
        };

        static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };

        const double ON_UNIT = 0.75;
        const double COVER_AFTER_S = 1;
        const double AURA_HOLD_S = 1.25;
        const double SKILL_CAST_S = 0.6;
        const double ENEMY_GRACE = 0.3;
        const double RELEASE_GUARD_S = 0.35;

        const int UF_SKILL = 16;
        const int ANIM_SKILL = 3;

        static readonly HashSet<string> FLASH = VfxSkillFx.FLASH;

        // ---- 状态 ----------------------------------------------------------------------------------------------------

        readonly ISkillFxWiring _w;
        readonly Dictionary<object, SkillUnit> _units = new Dictionary<object, SkillUnit>();
        readonly Dictionary<string, TLoop> _tloops = new Dictionary<string, TLoop>(StringComparer.Ordinal);
        List<FxMark> _marks = new List<FxMark>();
        readonly Dictionary<object, BornInfo> _born = new Dictionary<object, BornInfo>();
        double _frame;
        int _sweep;
        object _tier;
        bool _wasActive;
        int _seq;
        List<HitEntry> _hitLog = new List<HitEntry>();
        double _hitFrame = -1;
        List<HitWindow> _windows = new List<HitWindow>();
        readonly Dictionary<object, GoneInfo> _gone = new Dictionary<object, GoneInfo>();
        List<AuraWin> _auraWins = new List<AuraWin>();
        readonly Dictionary<string, ALoop> _aloops = new Dictionary<string, ALoop>(StringComparer.Ordinal);
        List<Dictionary<string, object>> _viewList = new List<Dictionary<string, object>>();
        readonly Dictionary<object, ModeLoopsWin> _modeWins = new Dictionary<object, ModeLoopsWin>();
        int _modeSeq;

        public VfxSkillFxRunner(ISkillFxWiring w)
        {
            _w = w;
        }

        public double Frame => _frame;

        /// <summary>wiring.tick 的帧号推进。</summary>
        public void AdvanceFrame() => _frame++;

        public bool Active() => _w.Active && _w.Idx != null;

        // ---- 工具 ----------------------------------------------------------------------------------------------------

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static readonly object NullKey = new object();

        static Dictionary<string, object> BindTable(string sid)
            => sid != null && VfxSkillPlan.FX_BINDINGS.TryGetValue(sid, out var t) ? t : null;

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

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static object IdOf(Dictionary<string, object> v)
        {
            var info = Get(v, "info") as Dictionary<string, object>;
            var id = Get(info, "id");
            return id ?? Get(v, "id");
        }

        static Dictionary<string, object> PerAttack(Dictionary<string, object> plan)
        {
            var attacks = Arr(Get(plan, "attacks"));
            bool any = attacks.Any(a => Truthy(Get(Obj(a), "when")));
            if (!any) return plan;
            var copy = new Dictionary<string, object>(plan, StringComparer.Ordinal);
            copy["attacks"] = attacks.Where(a => !Truthy(Get(Obj(a), "when"))).ToList();
            return copy;
        }

        static Dictionary<string, object> Beyond(Dictionary<string, object> a, Dictionary<string, object> b)
            => D("x", JsNum(Get(b, "x")) + (JsNum(Get(b, "x")) - JsNum(Get(a, "x"))),
                "y", JsNum(Get(b, "y")) + (JsNum(Get(b, "y")) - JsNum(Get(a, "y"))));

        static Dictionary<string, object> At(string id, double x, double y, double z)
            => D("id", id, "x", x, "y", y, "z", z);

        void Later(double s, Action fn) => VfxSkillFx.Later(_w.Timers, _w.Time, s, fn);

        // ---- 解析 ----------------------------------------------------------------------------------------------------

        public Dictionary<string, object> RecordOfInfo(Dictionary<string, object> info)
        {
            try { return _w.RecordOf(info); } catch { return null; }
        }

        /// <summary>单位的记录（每场战斗 id 只解析一次），没有官方内容时 null。</summary>
        public SkillUnit Of(Dictionary<string, object> v)
        {
            if (v == null || _w.Idx == null) return null;
            var id = IdOf(v);
            if (id == null) return null;
            if (!_units.TryGetValue(id, out var U))
            {
                U = null;
                var info = Get(v, "info") as Dictionary<string, object>;
                if (info != null && !Equals(Get(info, "kind"), "device") && !Equals(Get(info, "kind"), "item"))
                {
                    var unitKey = _w.UnitKeyOf(v);
                    var rec = RecordOfInfo(info);
                    var r = Truthy(unitKey) ? VfxSkillPlan.PlanFor(_w.Idx, new VfxSkills.ResolveOpts
                    {
                        info = info, rec = rec, unitKey = StrKey(unitKey),
                    }) : null;
                    bool hasR = r != null && (Truthy(Get(r, "plan")) || Truthy(Get(r, "charge"))
                        || Arr(Get(r, "enemy")).Count > 0);
                    if (hasR) U = Record(id, r, rec);
                }
                _units[id] = U;
            }
            if (U != null) U.v = v;
            return U;
        }

        SkillUnit Record(object id, Dictionary<string, object> r, Dictionary<string, object> rec)
        {
            var idx = _w.Idx;
            var plan = Get(r, "plan") as Dictionary<string, object>;
            bool Has(object k) => Truthy(k) && _w.LibHas(JsStr(k));
            bool draws = false;
            if (plan != null)
            {
                draws = Arr(Get(plan, "start")).Concat(Arr(Get(plan, "loop"))).Concat(Arr(Get(plan, "range")))
                    .Any(e => Has(Get(Obj(e), "key")) || Arr(Get(Obj(e), "slots")).Any(Has))
                    || Arr(Get(plan, "attacks")).Any(a => Arr(Get(Obj(a), "cast")).Concat(Arr(Get(Obj(a), "range"))).Any(e => Has(Get(Obj(e), "key"))));
                var modeName = Get(plan, "modeName");
                var unitKey = Get(r, "unitKey");
                var unit = Get(Get(idx, "units") as Dictionary<string, object>, StrKey(unitKey)) as Dictionary<string, object>;
                var mode = Truthy(modeName)
                    ? Arr(Get(unit, "modes")).Select(Obj).FirstOrDefault(m => Equals(Get(m, "name"), modeName))
                    : null;
                var a = Get(mode, "attack") as Dictionary<string, object>;
                if (a != null && (Arr(Get(a, "cast")).Count > 0 || Arr(Get(a, "hit")).Count > 0 || Truthy(Get(a, "projectileKey"))))
                    draws = true;
            }
            return new SkillUnit
            {
                id = id, v = null, key = Get(r, "unitKey"), skillId = Get(r, "skillId"), plan = plan,
                charge = Get(r, "charge") as Dictionary<string, object>, srec = Get(r, "srec") as Dictionary<string, object>,
                buffS = VfxSkillPlan.BuffDuration(Get(r, "srec") as Dictionary<string, object>),
                tHit = plan != null ? VfxSkillPlan.TargetsOf(idx, plan)["hit"] as List<object> ?? new List<object>() : new List<object>(),
                drawsStart = draws,
                enemy = Arr(Get(r, "enemy")),
                enemySlots = rec != null && rec.TryGetValue("skills", out var sk) && sk is List<object> sl ? sl.Count : 0,
            };
        }

        /// <summary>技能此刻是否开着，以及它的计划。</summary>
        public (SkillUnit U, bool on, Dictionary<string, object> plan) State(Dictionary<string, object> v, bool? skillOn)
        {
            var U = Of(v);
            if (U != null && U.ewin != null && !U.ewin.fired) return (U, true, U.ewin.plan);
            bool on = skillOn.HasValue ? skillOn.Value
                : U != null && U.on.HasValue ? U.on.Value
                : (ToInt32(Get(v, "flags")) & UF_SKILL) != 0;
            if (U != null && Passive0(U)) on = !Equals(Get(v, "alive"), false);
            return (U, on, U != null ? U.plan : null);
        }

        static bool Passive0(SkillUnit U) => Equals(Get(U.plan, "kind"), "passive") && !U.timed;

        bool IsOn(SkillUnit U)
        {
            if (U == null) return false;
            if (U.ewin != null) return true;
            if (Passive0(U)) return !Equals(Get(U.v, "alive"), false);
            if (U.on.HasValue) return U.on.Value;
            return (ToInt32(Get(U.v, "flags")) & UF_SKILL) != 0;
        }

        // ---- 播放 ----------------------------------------------------------------------------------------------------

        object KeyOf(Dictionary<string, object> e, Dictionary<string, object> v)
        {
            var dt = Get(e, "directionType");
            var slots = Get(e, "slots") as List<object>;
            if (!Truthy(dt) || slots == null || !slots.Any(Truthy)) return Get(e, "key");
            var i = _w.DirIndex(dt, v);
            object dir = i >= 0 && i < DIRS.Length ? DIRS[i] : null;
            return VfxSkillPlan.SlotKey(e, dir);
        }

        ITalentFxHandle Play(Dictionary<string, object> e, Dictionary<string, object> v, SkillFxPlayOpts o = null)
        {
            o = o ?? new SkillFxPlayOpts();
            if (v == null) return null;
            var k = KeyOf(e, v);
            if (!Truthy(k)) return null;
            bool held = Equals(Get(e, "hold"), "skill") || Equals(Get(e, "hold"), "ready")
                || Equals(Get(e, "hold"), "cast");
            bool loop = (Equals(Get(e, "hold"), "skill") || Equals(Get(e, "hold"), "ready"))
                && !Equals(Get(e, "loop"), false);
            return _w.PlayOn(JsStr(k), v, new SkillFxPlayOpts
            {
                follow = held, loop = loop, important = held || Truthy(o.important),
                toward = o.toward, flipFrom = o.flipFrom, skip = o.skip,
                strike = Truthy(o.strike),
            });
        }

        void Keep(SkillUnit U, Dictionary<string, object> e, ITalentFxHandle h, double castS = SKILL_CAST_S)
        {
            if (h == null) return;
            if (Equals(Get(e, "hold"), "skill")) U.loops.Add(h);
            else if (Equals(Get(e, "hold"), "ready")) U.ready.Add(h);
            else if (Equals(Get(e, "hold"), "cast") || Truthy(Get(e, "loop"))) Later(castS, () => h.Stop());
        }

        void StopLoops(SkillUnit U)
        {
            foreach (var h in U.loops) h.Stop();
            U.loops = new List<ITalentFxHandle>();
            U.loopsOn = false;
            U.byFlag = false;
        }

        void StartReady(SkillUnit U, Dictionary<string, object> v)
        {
            U.readyOn = true;
            foreach (var e in VfxSkillFx.Uniq(Arr(Get(U.plan, "ready")))) Keep(U, Obj(e), Play(Obj(e), v));
        }

        void StopReady(SkillUnit U)
        {
            foreach (var h in U.ready) h.Stop();
            U.ready = new List<ITalentFxHandle>();
            U.readyOn = false;
        }

        void LoopsOnly(SkillUnit U, Dictionary<string, object> v, bool byFlag)
        {
            U.loopsOn = true;
            U.byFlag = byFlag;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(U.plan, "start")));
            rows.AddRange(Arr(Get(U.plan, "range")));
            rows.AddRange(Arr(Get(U.plan, "loop")));
            foreach (var e in VfxSkillFx.Uniq(rows))
            {
                var eo = Obj(e);
                if (IsLoop(eo) && !Truthy(Get(eo, "birth"))) Keep(U, eo, Play(eo, v));
            }
        }

        static bool IsLoop(Dictionary<string, object> e)
            => Equals(Get(e, "hold"), "skill") && !Equals(Get(e, "loop"), false);

        bool Passive(SkillUnit U, Dictionary<string, object> v, bool shots)
        {
            bool drew = false;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(U.plan, "start")));
            rows.AddRange(Arr(Get(U.plan, "range")));
            rows.AddRange(Arr(Get(U.plan, "loop")));
            if (!U.passiveOn)
            {
                U.passiveOn = true;
                U.loopsOn = true;
                foreach (var e in VfxSkillFx.Uniq(rows))
                {
                    var eo = Obj(e);
                    if (!IsLoop(eo)) continue;
                    var h = Play(eo, v);
                    if (h != null) { drew = true; Keep(U, eo, h); }
                }
            }
            if (shots && !U.passiveShots)
            {
                U.passiveShots = true;
                foreach (var e in VfxSkillFx.Uniq(rows))
                {
                    var eo = Obj(e);
                    if (IsLoop(eo)) continue;
                    var h = Play(eo, v);
                    if (h != null) { drew = true; Keep(U, eo, h); }
                }
                if (CastOnce(U, v, "start")) drew = true;
            }
            U.passiveDraws = U.passiveDraws || drew || U.drawsStart;
            return U.passiveDraws;
        }

        // ---- 技能事件 ------------------------------------------------------------------------------------------------

        /// <summary>b.ev ['skill', id, on]。</summary>
        public bool Skill(Dictionary<string, object> v, bool on)
        {
            var U = Of(v);
            if (U == null || U.plan == null) return false;
            bool live = Active();
            if (Equals(Get(U.plan, "kind"), "passive"))
            {
                U.on = on;
                if (on)
                {
                    U.passiveDone = false;
                    return live ? (Passive(U, v, true) || NoBurst(U)) : false;
                }
                if (U.timed)
                {
                    U.passiveDone = true;
                    U.passiveOn = false;
                    if (live)
                    {
                        StopLoops(U);
                        foreach (var e in VfxSkillFx.Uniq(Arr(Get(U.plan, "end"))))
                            Keep(U, Obj(e), Play(Obj(e), v));
                    }
                }
                return live && U.passiveDraws;
            }
            if (on)
            {
                U.on = true;
                U.startFrame = _frame;
                U.atkN = 0;
                U.attacked = false;
                if (!live) return false;
                StopReady(U);
                StopLoops(U);
                bool drew = false;
                if (U.plan != null)
                {
                    var rows = new List<object>();
                    rows.AddRange(Arr(Get(U.plan, "start")));
                    rows.AddRange(Arr(Get(U.plan, "range")));
                    rows.AddRange(Arr(Get(U.plan, "loop")));
                    foreach (var e in VfxSkillFx.Uniq(rows))
                    {
                        var eo = Obj(e);
                        if (Truthy(Get(eo, "birth"))) continue;
                        var h = Play(eo, v);
                        if (h != null) { drew = true; Keep(U, eo, h); }
                    }
                }
                if (U.plan != null && CastOnce(U, v, "start")) drew = true;
                if (Equals(Get(U.plan, "kind"), "instant") && Arr(Get(PerAttack(U.plan), "attacks")).Count > 0)
                    Open(U, null, true);
                U.loopsOn = true;
                return drew || U.drawsStart || (U.plan != null && NoBurst(U));
            }
            bool was = U.on == true;
            U.on = false;
            U.offAt = _w.Time;
            if (!live) return false;
            if (was && U.plan != null && !U.attacked && U.startFrame == _frame
                && Arr(Get(PerAttack(U.plan), "attacks")).Count > 0)
            {
                if (Regex.IsMatch(JsStrOr(Get(U.plan, "rootClass"), ""), "^ReplacementSkill"))
                    U.instPending = _frame;
                else
                {
                    InstCast(U, v, null);
                    _windows = _windows.Where(w => !(w.inst && ReferenceEquals(w.U, U))).ToList();
                }
            }
            if (was && U.plan != null) EndCast(U, v);
            StopLoops(U);
            if (U.plan != null)
                foreach (var e in VfxSkillFx.Uniq(Arr(Get(U.plan, "end"))))
                    Keep(U, Obj(e), Play(Obj(e), v));
            return U.drawsStart;
        }

        // ---- 自身施放与 kit 命中 --------------------------------------------------------------------------------------

        int Mark()
        {
            if (_hitFrame != _frame)
            {
                _hitLog = new List<HitEntry>();
                _hitFrame = _frame;
                _windows = _windows.Where(w => w.frame == _frame).ToList();
            }
            return ++_seq;
        }

        void Open(SkillUnit U, Dictionary<string, object> a, bool inst = false)
        {
            Mark();
            _windows.Add(new HitWindow { U = U, a = a, inst = inst, frame = _frame });
        }

        /// <summary>b.ev 'dmg' / 'heal'：本帧 kit 命中窗口的一次命中。</summary>
        public bool Seen(Dictionary<string, object> v, bool heal, bool claimed)
        {
            if (v == null) return false;
            var seq = Mark();
            _hitLog.Add(new HitEntry { v = v, heal = heal, claimed = claimed, seq = seq });
            if (claimed || _windows.Count == 0 || !Active()) return false;
            bool drew = false;
            foreach (var win in _windows)
            {
                if (win.inst && win.U.attacked) continue;
                var a = win.a ?? InstAttack(win.U, heal);
                if (a == null || Regex.IsMatch(JsStrOr(Get(a, "ability"), ""), "Heal") != heal) continue;
                var r = KitHit(win, a, v);
                if (r == null) continue;
                if (heal) win.sawHeal = true; else win.sawDmg = true;
                if (r.Value) drew = true;
            }
            return drew;
        }

        Dictionary<string, object> InstAttack(SkillUnit U, bool heal)
        {
            var att = Arr(Get(PerAttack(U.plan), "attacks")).Select(Obj).ToList();
            return heal
                ? att.FirstOrDefault(x => Regex.IsMatch(JsStrOr(Get(x, "ability"), ""), "Heal"))
                : att.FirstOrDefault(x => !Regex.IsMatch(JsStrOr(Get(x, "ability"), ""), "Heal"));
        }

        bool? KitHit(HitWindow win, Dictionary<string, object> a, Dictionary<string, object> t)
        {
            var U = win.U;
            var own = U.v;
            bool heal = Regex.IsMatch(JsStrOr(Get(a, "ability"), ""), "Heal");
            if (own == null || t == null || ReferenceEquals(t, own) || Truthy(Get(t, "destroyed"))
                || (Truthy(Get(t, "isEnemy")) == Truthy(Get(own, "isEnemy"))) != heal) return null;
            var id = IdOf(t);
            var nid = id ?? NullKey;
            var k = win.n.TryGetValue(nid, out var kv) ? kv : 0;
            win.n[nid] = k + 1;
            bool drew = false;
            if (k == 0)
            {
                foreach (var e in VfxSkillFx.Uniq(Arr(Get(a, "aim")).Cast<object>().ToList()))
                {
                    var eo = Obj(e);
                    var h = Play(eo, t, new SkillFxPlayOpts { toward = Beyond(own, t), flipFrom = own });
                    if (h != null)
                    {
                        drew = true;
                        if (Equals(Get(eo, "hold"), "cast") || Truthy(Get(eo, "loop")))
                            Later(SKILL_CAST_S, () => h.Stop());
                    }
                }
                foreach (var e in VfxSkillFx.Uniq(U.tHit.Where(x =>
                             Get(Obj(x), "node") == null || Equals(Get(Obj(x), "node"), Get(a, "node"))).ToList()))
                    if (TargetLoop(U, Obj(e), t) != null) drew = true;
            }
            foreach (var e in VfxSkillFx.Uniq(VfxSkillFx.PickGroup(Arr(Get(a, "hit")), k,
                         Get(a, "hitOpts") as Dictionary<string, object>, U.atkN)))
                if (Play(Obj(e), t, new SkillFxPlayOpts { flipFrom = own }) != null) drew = true;
            return drew;
        }

        bool CastOnce(SkillUnit U, Dictionary<string, object> v, string when)
        {
            bool drew = false;
            foreach (var aRaw in Arr(Get(U.plan, "attacks")))
            {
                var a = Obj(aRaw);
                if (!Equals(Get(a, "when"), when)) continue;
                var rows = new List<object>();
                rows.AddRange(Arr(Get(a, "cast")));
                rows.AddRange(Arr(Get(a, "range")));
                foreach (var e in VfxSkillFx.Uniq(rows))
                {
                    var h = Play(Obj(e), v);
                    if (h != null) { drew = true; Keep(U, Obj(e), h); }
                }
                if (when == "start" && (Arr(Get(a, "hit")).Any(g => Arr(g).Count > 0)
                    || Arr(Get(a, "aim")).Count > 0 || U.tHit.Count > 0)) Open(U, a);
            }
            return drew;
        }

        void EndCast(SkillUnit U, Dictionary<string, object> v)
        {
            foreach (var aRaw in Arr(Get(U.plan, "attacks")))
            {
                var a = Obj(aRaw);
                if (!Equals(Get(a, "when"), "end")) continue;
                var rows = new List<object>();
                rows.AddRange(Arr(Get(a, "cast")));
                rows.AddRange(Arr(Get(a, "range")));
                foreach (var e in VfxSkillFx.Uniq(rows))
                {
                    var eo = Obj(e);
                    Keep(U, eo, Play(eo, v));
                }
                if (_hitFrame != _frame) continue;
                var win = new HitWindow { U = U };
                bool heal = Regex.IsMatch(JsStrOr(Get(a, "ability"), ""), "Heal");
                foreach (var h in _hitLog)
                    if (!h.claimed && h.heal == heal) KitHit(win, a, h.v);
            }
        }

        void InstCast(SkillUnit U, Dictionary<string, object> v, HitWindow win = null)
        {
            win = win ?? _windows.FirstOrDefault(w => w.inst && ReferenceEquals(w.U, U));
            var att = Arr(Get(PerAttack(U.plan), "attacks")).Select(Obj).ToList();
            if (att.Count == 0) return;
            var a = (win != null && win.sawDmg ? InstAttack(U, false)
                : win != null && win.sawHeal ? InstAttack(U, true) : null) ?? att[0];
            var rows = new List<object>();
            rows.AddRange(Arr(Get(a, "cast")));
            rows.AddRange(Arr(Get(a, "range")));
            foreach (var e in VfxSkillFx.Uniq(rows))
            {
                var eo = Obj(e);
                Keep(U, eo, Play(eo, v));
            }
        }

        bool NoBurst(SkillUnit U)
        {
            var p = U.plan;
            if (Arr(Get(p, "start")).Count > 0 || Arr(Get(p, "loop")).Count > 0 || Arr(Get(p, "range")).Count > 0
                || Arr(Get(p, "attacks")).Any(a => Arr(Get(Obj(a), "cast")).Count > 0
                    || Arr(Get(Obj(a), "range")).Count > 0)) return false;
            if (!U.unitOk.HasValue)
            {
                var u = Get(Get(_w.Idx, "units") as Dictionary<string, object>, StrKey(U.key)) as Dictionary<string, object>;
                var ks = new List<object>(VfxSkills.PlanKeys(p));
                var uskills = Get(u, "skills") as Dictionary<string, object>;
                var skill = Get(uskills, StrKey(U.skillId)) as Dictionary<string, object>;
                foreach (var k in Arr(Get(skill, "effects"))) AddKey(ks, Lc(k));
                foreach (var mRaw in Arr(Get(u, "modes")))
                {
                    var m = Obj(mRaw);
                    var attack = Get(m, "attack") as Dictionary<string, object>;
                    foreach (var rRaw in Arr(Get(attack, "cast")).Concat(Arr(Get(attack, "hit"))))
                        foreach (var k in Arr(Get(Obj(rRaw), "effects"))) AddKey(ks, Lc(k));
                }
                foreach (var k in Arr(Get(u, "refs"))) AddKey(ks, Lc(k));
                AddKey(ks, Lc(Get(u, "startEffect")));
                U.unitOk = ks.Any(k => Truthy(k) && _w.LibHas(JsStr(k)));
            }
            return U.unitOk.Value;
        }

        static void AddKey(List<object> ks, object k)
        {
            if (!ks.Any(x => Equals(x, k))) ks.Add(k);
        }

        bool PlanDrawn(SkillUnit U)
        {
            if (!U.planOk.HasValue)
            {
                bool Drawn(Dictionary<string, object> p) => p != null
                    && VfxSkills.PlanKeys(p).Any(k => _w.LibHas(JsStr(k)));
                U.planOk = Drawn(U.plan);
            }
            return U.planOk.Value;
        }

        bool Lasts(SkillUnit U)
        {
            if (U == null || U.plan == null) return false;
            var now = _w.Time;
            return IsOn(U) || U.startFrame == _frame || now - U.offAt <= COVER_AFTER_S
                || _marks.Any(m => Equals(m.owner, U.id) && m.until > now);
        }

        // ---- 部署 / 出生 ---------------------------------------------------------------------------------------------

        public Dictionary<string, object> BirthOf(Dictionary<string, object> v)
        {
            var U = Of(v);
            var e = U != null && U.plan != null
                ? Arr(Get(U.plan, "start")).Select(Obj).FirstOrDefault(x => Truthy(Get(x, "birth")))
                : null;
            if (e == null) return null;
            var key = KeyOf(e, v);
            bool empty = Equals(key, "common_empty");
            return D("key", key, "entry", e, "drawn", empty || (Truthy(key) && _w.LibHas(JsStr(key))),
                "own", Equals(Get(U.plan, "kind"), "passive"), "empty", empty);
        }

        void Birth(Dictionary<string, object> v)
        {
            if (!Active() || v == null || Truthy(Get(v, "isEnemy"))) return;
            var u = _w.UnitOf(v);
            var m = u != null ? _w.ModeOf(u, v) : null;
            var birth = BirthOf(v);
            var own = Get(birth, "key") ?? Lc(Get(m, "overrideStartEffect")) ?? Lc(Get(u, "startEffect"));
            var generic = Get(Get(Get(_w.Idx, "generic") as Dictionary<string, object>, "birth") as Dictionary<string, object>, "char");
            var key = own ?? Lc(generic);
            if (key != null && _w.LibHas(JsStr(key)))
                _born[IdOf(v)] = new BornInfo
                {
                    frame = _frame,
                    own = Truthy(own) && Equals(key, own),
                };
        }

        /// <summary>b.ev 'deploy'：被动的循环和起手一次性行；重新部署的秘术师能量清零。</summary>
        public bool Deployed(Dictionary<string, object> v)
        {
            Birth(v);
            var U = Of(v);
            if (U == null) return false;
            U.energy = 0;
            if (U.plan == null || !Equals(Get(U.plan, "kind"), "passive")) return false;
            U.passiveDone = false;
            if (!Active() || (U.timed && !(U.on ?? false))) return false;
            return Passive(U, v, true);
        }

        // ---- 敌人技能（index v2） ------------------------------------------------------------------------------------

        public bool Cast(Dictionary<string, object> v, object slot, object dur = null)
        {
            var U = Of(v);
            var entry = U?.enemy.Select(Obj).FirstOrDefault(x => Equals(Get(x, "slot"), slot));
            if (entry != null)
            {
                U.castFrame = _frame;
                U.castKey = Lc(Get(entry, "prefabKey"));
            }
            if (entry == null || !Active()) return false;
            var now = _w.Time;
            var d = JsNum(dur);
            double hold = Math.Max(ENEMY_GRACE, d > 0 ? d : 0);
            if (U.ewin != null && U.ewin.byAnim && Equals(U.ewin.slot, Get(entry, "slot")) && now - U.ewin.at < 0.25)
            {
                U.ewin.byAnim = false;
                U.ewin.until = Math.Max(U.ewin.until, now + hold);
                return U.ewin.draws;
            }
            return EnemyCast(U, v, entry, hold);
        }

        Dictionary<string, object> EnemyPlan(SkillUnit U, Dictionary<string, object> entry, Dictionary<string, object> v)
        {
            var unit = Get(Get(_w.Idx, "units") as Dictionary<string, object>, StrKey(U.key)) as Dictionary<string, object>;
            var mode = VfxSkillFx.FormMode(unit, _w.FormOf(v), _w.FormMap(U.key)) ?? "Default";
            if (mode == "Default") return Get(entry, "plan") as Dictionary<string, object>;
            var key = JsStr(Get(entry, "slot")) + "|" + mode;
            if (!U.modePlans.TryGetValue(key, out var p))
            {
                p = VfxSkillPlan.SkillPlan(_w.Idx, U.key, Get(entry, "prefabKey"), new VfxSkillPlan.SkillPlanOpts
                {
                    hasMode = true, mode = mode,
                });
                U.modePlans[key] = p;
            }
            return p;
        }

        bool EnemyCast(SkillUnit U, Dictionary<string, object> v, Dictionary<string, object> entry, double hold)
        {
            if (U.ewin != null) EnemyEnd(U, v);
            var plan = EnemyPlan(U, entry, v);
            var at = _w.Time;
            var unit = Get(Get(_w.Idx, "units") as Dictionary<string, object>, StrKey(U.key)) as Dictionary<string, object>;
            var skill = Get(Get(unit, "skills") as Dictionary<string, object>, StrKey(Get(entry, "prefabKey"))) as Dictionary<string, object>;
            bool attackRoot = Regex.IsMatch(JsStrOr(Get(skill, "rootAbility"), ""), "Attack$");
            var win = new EnemyWin
            {
                plan = plan, slot = JsNum(Get(entry, "slot")), at = at, until = at + hold,
                startFrame = _frame, attackRoot = attackRoot,
            };
            U.ewin = win;
            U.startFrame = _frame;
            U.atkN = 0;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(plan, "start")));
            rows.AddRange(Arr(Get(plan, "range")));
            rows.AddRange(Arr(Get(plan, "loop")));
            foreach (var e in VfxSkillFx.Uniq(rows))
            {
                var eo = Obj(e);
                var h = Play(eo, v);
                if (h == null) continue;
                win.draws = true;
                if (Equals(Get(eo, "hold"), "skill")) win.loops.Add(h);
                else Keep(U, eo, h);
            }
            return win.draws;
        }

        void EnemyEnd(SkillUnit U, Dictionary<string, object> v)
        {
            var win = U.ewin;
            if (win == null) return;
            U.ewin = null;
            foreach (var h in win.loops) h.Stop();
            if (v != null && Active())
                foreach (var e in VfxSkillFx.Uniq(Arr(Get(win.plan, "end"))))
                {
                    var eo = Obj(e);
                    Keep(U, eo, Play(eo, v));
                }
        }

        // ---- 释放 ----------------------------------------------------------------------------------------------------

        public void Release(Dictionary<string, object> v)
        {
            var id = IdOf(v);
            SkillUnit U = null;
            if (id != null) _units.TryGetValue(id, out U);
            if (U != null) ReleaseU(U);
            foreach (var slot in _tloops.Keys.ToList())
            {
                var t = _tloops[slot];
                if (Equals(IdOf(t.tgt), id)) { t.h.Stop(); _tloops.Remove(slot); }
            }
            foreach (var slot in _aloops.Keys.ToList())
            {
                var t = _aloops[slot];
                if (Equals(IdOf(t.v), id)) { t.h.Stop(); _aloops.Remove(slot); }
            }
            ModeEnd(v);
            if (id != null && v != null && Finite(Get(v, "x")) && Finite(Get(v, "y")))
                _gone[id] = new GoneInfo { frame = _frame, key = _w.UnitKeyOf(v), x = JsNum(Get(v, "x")), y = JsNum(Get(v, "y")) };
        }

        void ReleaseU(SkillUnit U)
        {
            if (U.ewin != null)
            {
                foreach (var h in U.ewin.loops) h.Stop();
                U.ewin = null;
            }
            StopCond(U);
            StopLoops(U);
            StopReady(U);
            foreach (var hs in U.slotLoops) if (hs != null) foreach (var h in hs) h.Stop();
            U.slotLoops = new List<List<ITalentFxHandle>>();
            U.energy = 0;
            U.passiveOn = false;
            U.passiveShots = false;
            U.passiveDone = false;
            U.on = null;
        }

        public void Status(Dictionary<string, object> v, string key)
        {
            var slot = JsStr(IdOf(v)) + "|" + key;
            if (_tloops.TryGetValue(slot, out var t))
            {
                t.h.Stop();
                _tloops.Remove(slot);
            }
        }

        // ---- 攻击 ----------------------------------------------------------------------------------------------------

        /// <summary>技能在 src 对 tgt 的一次攻击里的部分（attackFx）。</summary>
        public SkillAttackFx AttackFx(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind, bool? skillOn)
        {
            var st = State(src, skillOn);
            var U = st.U;
            bool inst = U != null && U.ewin == null && Equals(Get(U.plan, "kind"), "instant") && U.startFrame == _frame;
            if (!st.on && inst && !U.attacked && U.instPending == _frame) st.on = true;
            if (!st.on || st.plan == null) return null;
            bool ranged = !string.IsNullOrEmpty(kind) && kind != "none";
            bool heal = tgt != null && !Truthy(Get(tgt, "isEnemy")) && !Truthy(Get(src, "isEnemy"));
            var fx = VfxSkillPlan.AttackFx(PerAttack(st.plan), heal, ranged);
            var ability = Get(fx, "ability");
            bool fits = Truthy(ability) && VfxSkillFx.FitsAttack(ability, heal, ranged);
            bool forced = !fits && inst && Truthy(ability)
                && Regex.IsMatch(JsStr(ability), "Heal") == heal;
            bool ownHit = Arr(Get(fx, "hit")).Count > 0;
            bool enemyHit = Truthy(Get(src, "isEnemy")) && ownHit;
            bool replace = fits || forced || enemyHit;
            if (Truthy(ability) && !replace)
            {
                fx["cast"] = Arr(Get(fx, "cast")).Where(e => !Equals(Get(Obj(e), "ability"), ability)).ToList();
                fx["range"] = new List<object>();
                fx["aim"] = new List<object>();
                var each = Get(st.plan, "each") as Dictionary<string, object>;
                var eachHit = Arr(Get(each, "hit"));
                fx["hit"] = eachHit.Count > 0 && Arr(eachHit[0]).Count > 0
                    ? new List<object> { Arr(eachHit[0]) }
                    : new List<object>();
            }
            string projectile = null;
            if (fits && ranged)
            {
                var p = Get(fx, "projectile");
                projectile = Truthy(p) ? JsStr(p) : VfxSkillPlan.SkillProjectile(st.plan);
            }
            if (!replace && Arr(Get(fx, "cast")).Count == 0 && Arr(Get(fx, "hit")).Count == 0
                && st.U.tHit.Count == 0) return null;
            var buffs = st.U.tHit;
            return new SkillAttackFx
            {
                U = st.U, fx = fx, replace = replace,
                projectile = projectile,
                shot = replace ? Get(fx, "shot") as Dictionary<string, object> : null,
                buffs = buffs, late = forced,
            };
        }

        /// <summary>一次攻击的 cast / range / aim 行（FxWiring._casts）。</summary>
        public void Casts(SkillAttackFx sk, Dictionary<string, object> src, Dictionary<string, object> tgt, string phase,
            Dictionary<string, object> info = null)
        {
            info = info ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int nth = (int)sk.U.atkN;
            if (sk.late && phase == "strike") phase = "all";
            var groups = new[]
            {
                (rows: Arr(Get(sk.fx, "cast")), onTarget: false),
                (rows: Arr(Get(sk.fx, "range")), onTarget: false),
                (rows: Arr(Get(sk.fx, "aim")), onTarget: true),
            };
            foreach (var (rows, onTarget) in groups)
            {
                if (!onTarget && Equals(Get(info, "owner"), false)) continue;
                foreach (var eRaw in VfxSkillFx.Uniq(rows))
                {
                    var e = Obj(eRaw);
                    bool first = VfxSkillFx.CastPhase(e) == "start";
                    if ((phase == "start" && !first) || (phase == "strike" && first) || (onTarget && tgt == null)) continue;
                    if ((Truthy(Get(e, "firstOnly")) && nth > 0) || (Truthy(Get(e, "afterFirst")) && nth == 0)) continue;
                    var skip = phase == "start" ? Get(info, "skip") : null;
                    var h = onTarget
                        ? Play(e, tgt, new SkillFxPlayOpts { toward = Beyond(src, tgt), flipFrom = src, skip = skip })
                        : Play(e, src, new SkillFxPlayOpts { toward = tgt, skip = skip, strike = phase != "start" });
                    if (h != null && (Equals(Get(e, "hold"), "cast") || Truthy(Get(e, "loop"))))
                    {
                        var left = JsNum(Get(info, "left"));
                        Later(phase == "start" && left > 0 ? Math.Min(3, left) : SKILL_CAST_S, () => h.Stop());
                    }
                }
            }
        }

        public void Attacked(SkillAttackFx sk)
        {
            sk.U.atkN++;
            sk.U.attacked = true;
        }

        /// <summary>一次技能攻击落地的第 k 次命中（landed）。</summary>
        public bool Landed(Dictionary<string, object> m, Dictionary<string, object> v, object kRaw)
        {
            bool drew = false;
            var U = Get(m, "U") as SkillUnit;
            foreach (var e in VfxSkillFx.Uniq(VfxSkillFx.PickGroup(Arr(Get(m, "groups")), kRaw,
                         Get(m, "hitOpts") as Dictionary<string, object>, JsNum(Get(m, "seed")))))
                if (Play(Obj(e), v, new SkillFxPlayOpts
                    {
                        flipFrom = Get(m, "src") as Dictionary<string, object>,
                    }) != null) drew = true;
            if ((IntOf(kRaw) ?? 0) == 0)
                foreach (var e in VfxSkillFx.Uniq(Arr(Get(m, "buffs"))))
                    if (TargetLoop(U, Obj(e), v) != null) drew = true;
            return drew;
        }

        ITalentFxHandle TargetLoop(SkillUnit U, Dictionary<string, object> e, Dictionary<string, object> v)
        {
            var key = KeyOf(e, v);
            if (!Truthy(key) || _w.StatusShows(v, JsStr(key))) return null;
            var life = VfxSkillPlan.LifeOf(Get(e, "life"), U.srec != null ? Get(U.srec, "bb") as Dictionary<string, object> : null);
            if (life != null && Truthy(Get(life, "once")))
            {
                var copy = new Dictionary<string, object>(e, StringComparer.Ordinal) { ["hold"] = (object)null };
                var h1 = Play(copy, v, new SkillFxPlayOpts { flipFrom = U.v });
                if (h1 != null && Truthy(Get(e, "loop"))) Later(SKILL_CAST_S, () => h1.Stop());
                return h1;
            }
            bool lasting = Equals(Get(U.plan, "kind"), "lasting") || Equals(Get(U.plan, "kind"), "ammo");
            object durObj;
            var lifeS = life != null && Get(life, "s") is double sd ? sd : double.NaN;
            if (lifeS > 0) durObj = lifeS;
            else if (life != null && Truthy(Get(life, "skill"))) durObj = 0.0;
            else durObj = U.buffS;
            double dur = JsNum(durObj);
            bool hasDur = durObj is double;
            bool lifeSkill = life != null && Truthy(Get(life, "skill"));
            if (!(hasDur && dur > 0) && !lasting && !lifeSkill) return null;
            var slot = JsStr(IdOf(v)) + "|" + JsStr(key);
            var until = hasDur && dur > 0 ? _w.Time + dur : double.PositiveInfinity;
            if (_tloops.TryGetValue(slot, out var t) && t.h.Alive)
            {
                t.until = Math.Max(t.until, until);
                t.U = U;
                return t.h;
            }
            var h = _w.PlayOn(JsStr(key), v, new SkillFxPlayOpts
            {
                follow = true, loop = true, important = true, flipFrom = U.v,
            });
            if (h != null)
                _tloops[slot] = new TLoop { h = h, until = until, U = U, tgt = v, bySkill = !(hasDur && dur > 0) };
            return h;
        }

        /// <summary>b.ev 'dmg'：技能在时的一帧一次 trigger。</summary>
        public bool Trigger(Dictionary<string, object> v)
        {
            var id = IdOf(v);
            SkillUnit U = null;
            if (id != null) _units.TryGetValue(id, out U);
            if (U == null || U.plan == null || Arr(Get(U.plan, "trigger")).Count == 0 || !Active()
                || !IsOn(U) || U.trigFrame == _frame) return false;
            U.trigFrame = _frame;
            bool drew = false;
            foreach (var e in VfxSkillFx.Uniq(Arr(Get(U.plan, "trigger"))))
            {
                var eo = Obj(e);
                var h = Play(eo, v);
                if (h != null) { drew = true; Keep(U, eo, h); }
            }
            return drew;
        }

        // ---- 秘术师 充能 ---------------------------------------------------------------------------------------------

        public int Released(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind, double time)
        {
            var U = Of(src);
            if (U == null || U.charge == null || !(U.energy > 0) || tgt == null || !Active()) return 0;
            int n = (int)U.energy;
            var rel = Get(U.charge, "onRelease") as Dictionary<string, object>;
            var mode = _w.ModeOf(_w.UnitOf(src), src);
            var projectiles = Get(rel, "projectiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var modeName = Get(mode, "name") as string;
            object pk = null;
            if (modeName != null && projectiles.TryGetValue(modeName, out var p1)) pk = p1;
            if (!Truthy(pk) && modeName != null)
            {
                var stripped = Regex.Replace(modeName, "_T\\d+$", "");
                if (projectiles.TryGetValue(stripped, out var p2)) pk = p2;
            }
            if (!Truthy(pk) && projectiles.TryGetValue("Default", out var p3)) pk = p3;
            var proj = Truthy(pk)
                ? Get(Get(_w.Idx, "projectiles") as Dictionary<string, object>, JsStr(pk)) as Dictionary<string, object>
                : null;
            var mountTypes = Get(rel, "mountTypes") as List<object>;
            int flown = 0;
            for (int i = 0; i < n; i++)
            {
                if (proj != null && !string.IsNullOrEmpty(kind) && kind != "none")
                {
                    _w.Fly(proj, src, tgt, kind, time,
                        mountTypes != null && i < mountTypes.Count ? mountTypes[i] : null);
                    flown++;
                }
                if (i < U.slotLoops.Count && U.slotLoops[i] != null)
                    foreach (var h in U.slotLoops[i]) h.Stop();
                if (i < U.slotLoops.Count) U.slotLoops[i] = null;
            }
            U.energy = 0;
            U.guardUntil = _w.Time + RELEASE_GUARD_S;
            return flown;
        }

        void Charge(SkillUnit U, Dictionary<string, object> v, double n)
        {
            if (n == U.energy) return;
            if (n > U.energy && _w.Time < U.guardUntil) return;
            var st = VfxSkillPlan.ChargeStep(U.charge, U.energy, n);
            U.energy = n;
            if (!U.quiet)
                foreach (var k in Arr(Get(st, "gain")))
                    _w.PlayOn(JsStr(k), v, new SkillFxPlayOpts { follow = true });
            var slots = Arr(Get(U.charge, "slots"));
            foreach (var iRaw in Arr(Get(st, "light")))
            {
                int i = (int)JsNum(iRaw);
                while (U.slotLoops.Count <= i) U.slotLoops.Add(null);
                if (U.slotLoops[i] != null) foreach (var h in U.slotLoops[i]) h.Stop();
                var slot = Obj(slots[i]);
                var hs = new List<ITalentFxHandle>();
                foreach (var k in Arr(Get(slot, "hold")))
                {
                    var h = _w.PlayOn(JsStr(k), v, new SkillFxPlayOpts { follow = true, loop = true, important = true });
                    if (h != null) hs.Add(h);
                }
                U.slotLoops[i] = hs;
            }
            foreach (var iRaw in Arr(Get(st, "dim")))
            {
                int i = (int)JsNum(iRaw);
                while (U.slotLoops.Count <= i) U.slotLoops.Add(null);
                if (U.slotLoops[i] != null) foreach (var h in U.slotLoops[i]) h.Stop();
                U.slotLoops[i] = null;
            }
        }

        // ---- 每帧 ----------------------------------------------------------------------------------------------------

        public void Sync(List<Dictionary<string, object>> views)
        {
            bool active = Active();
            var tier = _w.Tier;
            if (_tier == null) { _tier = tier; _wasActive = active; }
            if (!Equals(tier, _tier) || active != _wasActive)
            {
                foreach (var U in _units.Values)
                {
                    if (U == null) continue;
                    foreach (var h in U.loops.Concat(U.ready)
                                 .Concat(U.slotLoops.Where(x => x != null).SelectMany(x => x))
                                 .Concat(U.ewin != null ? U.ewin.loops : new List<ITalentFxHandle>())) h.Stop();
                    StopCond(U);
                    U.loops = new List<ITalentFxHandle>();
                    U.ready = new List<ITalentFxHandle>();
                    U.slotLoops = new List<List<ITalentFxHandle>>();
                    U.loopsOn = false;
                    U.readyOn = false;
                    U.passiveOn = false;
                    U.energy = 0;
                    U.quiet = true;
                    U.ewin = null;
                }
                foreach (var t in _tloops.Values) t.h.Stop();
                _tloops.Clear();
                foreach (var t in _aloops.Values) t.h.Stop();
                _aloops.Clear();
                _tier = tier;
                _wasActive = active;
            }
            _viewList = views ?? new List<Dictionary<string, object>>();
            _gone.Clear();
            _auraWins.Clear();
            var wins = _windows;
            _windows = new List<HitWindow>();
            if (!active) return;
            foreach (var win in wins)
            {
                if (!win.inst || win.frame != _frame) continue;
                if (win.U.instPending == _frame && !win.U.attacked && win.U.v != null)
                    InstCast(win.U, win.U.v, win);
                win.U.instPending = -1;
            }
            var sweep = ++_sweep;
            var now = _w.Time;
            foreach (var v in _viewList)
            {
                var U = Of(v);
                if (U == null) continue;
                U.seen = sweep;
                bool up = !Equals(Get(v, "alive"), false) && !Truthy(Get(v, "destroyed")) && !Truthy(Get(v, "down"));
                if (!up)
                {
                    if (U.loopsOn || U.readyOn || U.passiveOn || U.energy > 0 || U.ewin != null) ReleaseU(U);
                    continue;
                }
                if (U.enemy.Count > 0)
                {
                    int anim = ToInt32(Get(v, "anim"));
                    if (anim == ANIM_SKILL && U.prevAnim != ANIM_SKILL && U.ewin == null
                        && U.enemySlots == 1 && U.enemy.Count == 1)
                    {
                        EnemyCast(U, v, Obj(U.enemy[0]), ENEMY_GRACE);
                        if (U.ewin != null) U.ewin.byAnim = true;
                    }
                    else if (U.ewin != null && anim != ANIM_SKILL && now > U.ewin.until) EnemyEnd(U, v);
                    var win = U.ewin;
                    if (win != null && !win.shown && _frame > win.startFrame)
                    {
                        win.shown = true;
                        var attacks = Arr(Get(win.plan, "attacks"));
                        var a = attacks.Count > 0 ? Obj(attacks[0]) : null;
                        if (a != null && !win.draws)
                        {
                            var rows = new List<object>();
                            rows.AddRange(Arr(Get(a, "cast")));
                            rows.AddRange(Arr(Get(a, "range")));
                            foreach (var e in VfxSkillFx.Uniq(rows))
                            {
                                var eo = Obj(e);
                                var h = Play(eo, v);
                                if (h != null) Keep(U, eo, h);
                            }
                        }
                    }
                    U.prevAnim = anim;
                }
                if (U.plan != null)
                {
                    bool flag = (ToInt32(Get(v, "flags")) & UF_SKILL) != 0;
                    if (Equals(Get(U.plan, "kind"), "passive"))
                    {
                        if (flag) U.timed = true;
                        if (!U.passiveOn && !U.passiveDone && (!U.timed || (U.on ?? flag))) Passive(U, v, false);
                    }
                    else
                    {
                        bool on = U.on ?? flag;
                        if (on && !U.loopsOn) LoopsOnly(U, v, U.on == null);
                        else if (!on && U.loopsOn && U.byFlag) StopLoops(U);
                        double spMax = JsNum(Get(v, "spMax"));
                        bool ready = Arr(Get(U.plan, "ready")).Count > 0 && !on && !flag
                            && spMax > 0 && JsNum(Get(v, "sp")) >= spMax - 1e-3;
                        if (ready != U.readyOn) { if (ready) StartReady(U, v); else StopReady(U); }
                    }
                }
                if (U.charge != null)
                {
                    var energy = Get(v, "energy") as List<object>;
                    double n = energy != null && energy.Count > 0 ? Math.Max(0, Math.Floor(JsNum(energy[0]))) : 0;
                    Charge(U, v, n);
                }
                if (U.plan != null && Arr(Get(U.plan, "cond")).Count > 0) Cond(U, v);
                U.quiet = false;
            }
            foreach (var U in _units.Values)
                if (U != null && U.seen != sweep
                    && (U.loopsOn || U.readyOn || U.passiveOn || U.energy > 0 || U.ewin != null)) ReleaseU(U);
            foreach (var slot in _tloops.Keys.ToList())
            {
                var t = _tloops[slot];
                var tv = t.tgt;
                if (tv == null || Truthy(Get(tv, "destroyed")) || Equals(Get(tv, "alive"), false)
                    || now >= t.until || (t.bySkill && !IsOn(t.U)) || !t.h.Alive)
                {
                    t.h.Stop();
                    _tloops.Remove(slot);
                }
            }
            foreach (var slot in _aloops.Keys.ToList())
            {
                var t = _aloops[slot];
                var tv = t.v;
                if (tv == null || Truthy(Get(tv, "destroyed")) || Equals(Get(tv, "alive"), false)
                    || now >= t.until || !t.h.Alive)
                {
                    t.h.Stop();
                    _aloops.Remove(slot);
                }
            }
            if (_marks.Count > 0) _marks = _marks.Where(m => m.until > now).ToList();
        }

        /// <summary>[eff_cond] 的循环（COND_BUFFS / condState）。</summary>
        void Cond(SkillUnit U, Dictionary<string, object> v)
        {
            bool on = IsOn(U);
            if (!on) U.charged = false;
            var st = VfxSkillPlan.CondState(on, U.charged, Get(v, "charges"));
            var want = new List<string>();
            var wantMap = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (st != null)
                foreach (var eRaw in Arr(Get(U.plan, "cond")))
                {
                    var e = Obj(eRaw);
                    var cond = GetCond(JsStrOr(Get(e, "buff"), "")) as Dictionary<string, List<object>>;
                    if (cond != null && cond.TryGetValue(st, out var list) && list.Any(x => Equals(x, Get(e, "key"))))
                    {
                        var k = JsStr(Get(e, "key"));
                        if (!wantMap.ContainsKey(k)) { wantMap[k] = e; want.Add(k); }
                    }
                }
            var map = U.cond ?? (U.cond = new Dictionary<string, CondLoop>(StringComparer.Ordinal));
            foreach (var k in map.Keys.ToList())
            {
                var t = map[k];
                if (!wantMap.ContainsKey(k) || (!t.h.Alive && Truthy(Get(t.e, "loop"))))
                {
                    if (!wantMap.ContainsKey(k)) t.h.Stop();
                    map.Remove(k);
                }
            }
            foreach (var k in want)
            {
                if (map.ContainsKey(k)) continue;
                var e = wantMap[k];
                var h = _w.PlayOn(k, v, new SkillFxPlayOpts
                {
                    follow = true, loop = !Equals(Get(e, "loop"), false), important = true,
                });
                if (h != null) map[k] = new CondLoop { h = h, e = e };
            }
        }

        static object GetCond(string k)
            => VfxSkillPlan.COND_BUFF_STATES.TryGetValue(k, out var v) ? v : null;

        void StopCond(SkillUnit U)
        {
            if (U.cond == null) return;
            foreach (var t in U.cond.Values) t.h.Stop();
            U.cond.Clear();
        }

        // ---- kit fx --------------------------------------------------------------------------------------------------

        public bool SimFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            if (!Active() || extra == null || kind == null) return false;
            var now = _w.Time;
            if (Equals(Get(extra, "charged"), true) && Get(extra, "id") != null)
            {
                _units.TryGetValue(Get(extra, "id"), out var C);
                if (C != null) C.charged = true;
            }
            if (EnemyFx(kind, x, y, extra)) return true;
            foreach (var m in _marks)
                if (m.until > now && m.cover != null && m.cover.Any(c => Equals(c, kind))
                    && Equals(Get(extra, "id"), m.owner)
                    && JsRound(y) == m.r && JsRound(x) == m.c) return true;
            foreach (var field in new[] { "src", "id" })
            {
                SkillUnit U = null;
                if (Get(extra, field) != null) _units.TryGetValue(Get(extra, field), out U);
                var hit = U != null ? BindOf(U, kind) : null;
                var hb = hit != null ? Obj(Get(hit, "bind")) : null;
                if (hb != null && Equals(Get(hb, "owner"), field) && (!Truthy(Get(hb, "during")) || Lasts(U)))
                    return BoundSheet(U, hit, x, y, extra);
            }
            if (VfxSkillPlan.BOUND_BY_SKILL.TryGetValue(kind, out var sids))
                foreach (var sidObj in sids)
                {
                    var sid = JsStr(sidObj);
                    foreach (var Uo in _units.Values)
                    {
                        if (Uo == null || Uo.v == null) continue;
                        var hit = BindOf(Uo, kind);
                        var hb2 = hit != null ? Obj(Get(hit, "bind")) : null;
                        if (hb2 == null || !Equals(Get(hb2, "owner"), "skill")
                            || !Equals(Get(hit, "sid"), sid)
                            || (Truthy(Get(hb2, "during")) && !Lasts(Uo))) continue;
                        return BoundSheet(Uo, hit, x, y, extra);
                    }
                }
            if (Get(extra, "id") != null && !FUNNEL_KINDS.Contains(kind)
                && (ARRIVAL.Contains(kind) || JsStr(Get(FxKinds.FxSpec(kind, extra), "a")) == "summon"))
            {
                var key0 = Get(extra, "id");
                if (_born.TryGetValue(key0, out var b) && b.frame == _frame && (b.own || !ARRIVAL.Contains(kind)))
                    return true;
            }
            var idOrSrc = Get(extra, "id") ?? Get(extra, "src");
            SkillUnit Ux = null;
            if (idOrSrc != null) _units.TryGetValue(idOrSrc, out Ux);
            if (Ux == null || Ux.v == null || (Ux.plan == null && Ux.ewin == null)) return Covered(kind, extra);
            var plan = Ux.ewin != null ? Ux.ewin.plan : Ux.plan;
            var v = Ux.v;
            var a = JsStr(Get(FxKinds.FxSpec(kind, extra), "a"));
            bool near = !Finite(x) || !Finite(y)
                || DetMath.Hypot(JsNum(Get(v, "x")) - x, JsNum(Get(v, "y")) - y) <= ON_UNIT;
            bool on = IsOn(Ux);
            if (Get(extra, "skill") != null && on && Arr(Get(plan, "pulse")).Count > 0 && !NOT_PULSE.Contains(a))
            {
                var list = Arr(Get(plan, "pulse")).Select(Obj)
                    .Where(e => Equals(Get(e, "at"), "owner") == near).Cast<object>().ToList();
                if (list.Count > 0)
                {
                    Dictionary<string, object> at;
                    if (near) at = v;
                    else
                    {
                        var targetId = Get(extra, "target") ?? Get(extra, "to");
                        at = (targetId != null ? _w.ViewOf(targetId) : null) ?? At("fx:point", x, y, 0);
                    }
                    bool drew = false;
                    foreach (var eRaw in VfxSkillFx.Uniq(list))
                    {
                        var e = Obj(eRaw);
                        var h = Play(e, at, new SkillFxPlayOpts { flipFrom = near ? null : v });
                        if (h != null) { drew = true; Keep(Ux, e, h); }
                    }
                    if (drew) return true;
                }
            }
            if (Covered(kind, extra)) return true;
            if (!near || !FLASH.Contains(a)) return false;
            if (Ux.startFrame == _frame && (Ux.ewin != null ? Ux.ewin.draws : Ux.drawsStart)) return true;
            return Get(extra, "skill") != null && on
                && (Ux.loops.Any(h => h.Alive) || (Ux.ewin != null && Ux.ewin.loops.Any(h => h.Alive)));
        }

        Dictionary<string, object> BindOf(SkillUnit U, string kind)
        {
            if (U == null) return null;
            var own = BindTable(Lc(U.skillId));
            var ownBind = Get(own, kind) as Dictionary<string, object>;
            return ownBind != null ? D("bind", ownBind, "sid", U.skillId, "fx", null) : null;
        }

        bool BoundSheet(SkillUnit U, Dictionary<string, object> hit, double x, double y, Dictionary<string, object> extra)
        {
            var bind = Obj(Get(hit, "bind"));
            if (Truthy(Get(bind, "attack")))
                return BoundAttack(U, bind, U.plan);
            return Bound(U, bind, x, y, extra);
        }

        bool BoundAttack(SkillUnit U, Dictionary<string, object> bind, Dictionary<string, object> plan)
        {
            var a = Arr(Get(plan, "attacks")).Select(Obj)
                .FirstOrDefault(x => Equals(Get(x, "node"), Get(bind, "attack")));
            var v = U.v;
            if (a == null || v == null) return false;
            bool drew = false;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(a, "cast")));
            rows.AddRange(Arr(Get(a, "range")));
            foreach (var e in VfxSkillFx.Uniq(rows))
            {
                var eo = Obj(e);
                var h = Play(eo, v);
                if (h != null) { drew = true; Keep(U, eo, h); }
            }
            if (Arr(Get(a, "hit")).Any(g => Arr(g).Count > 0) || Arr(Get(a, "aim")).Count > 0 || U.tHit.Count > 0)
                Open(U, a);
            return drew;
        }

        bool Covered(string kind, Dictionary<string, object> extra)
        {
            foreach (var field in new[] { "src", "id" })
            {
                SkillUnit U = null;
                if (Get(extra, field) != null) _units.TryGetValue(Get(extra, field), out U);
                string sid = null;
                if (U != null && U.v != null)
                {
                    if (VfxSkillPlan.CoverOf(U.skillId, kind)) sid = JsStr(U.skillId);
                }
                if (sid != null && Lasts(U) && PlanDrawn(U)) return true;
            }
            return false;
        }

        string BindingKey(string key, SkillUnit U)
        {
            return _w.FxKey(key, U.v);
        }

        bool Bound(SkillUnit U, Dictionary<string, object> bind, double x, double y, Dictionary<string, object> extra)
        {
            var keys = VfxSkillPlan.BindingEffects(_w.Idx, bind)
                .Select(k => BindingKey(JsStr(k), U)).Where(k => k != null).ToList();
            if (keys.Count == 0) return false;
            if (Equals(Get(bind, "at"), "target"))
            {
                var targetField = Get(bind, "target") ?? "target";
                var targetId = Get(extra, JsStr(targetField));
                var tv = (targetId != null ? _w.ViewOf(targetId) : null) ?? At("fx:point", x, y, 0);
                bool drew = false;
                foreach (var k in keys)
                    if (_w.PlayOn(k, tv, new SkillFxPlayOpts { flipFrom = U.v }) != null) drew = true;
                return drew;
            }
            var targetView = _w.ViewOf(Get(extra, "id"));
            var at = Equals(Get(bind, "at"), "point") || targetView == null ? Ground(x, y, targetView) : targetView;
            if (Truthy(Get(bind, "oneshot")))
            {
                bool drew = false;
                foreach (var k in keys)
                    if (_w.PlayOn(k, at, new SkillFxPlayOpts { important = true }) != null) drew = true;
                return drew;
            }
            var bb = U.srec != null ? Get(U.srec, "bb") as Dictionary<string, object> : null;
            double? fxS = Get(extra, "duration") is double dd ? dd
                : Get(extra, "dur") is double du ? du
                : Get(extra, "hold") is double ho ? ho : (double?)null;
            var holdKey = JsStr(Get(bind, "hold"));
            var bbVal = bb != null && bb.TryGetValue(holdKey, out var bv) ? JsNum(bv) : double.NaN;
            double holdS;
            if (Equals(Get(bind, "hold"), "fx"))
                holdS = fxS.HasValue && fxS.Value > 0
                    ? fxS.Value
                    : Truthy(Get(bind, "holdS")) ? JsNum(Get(bind, "holdS")) : SKILL_CAST_S;
            else
                holdS = bbVal > 0
                    ? bbVal
                    : Truthy(Get(bind, "holdS")) ? JsNum(Get(bind, "holdS")) : SKILL_CAST_S;
            bool drew2 = false;
            foreach (var k in keys)
            {
                var h = _w.PlayOn(k, at, new SkillFxPlayOpts { loop = true, important = true });
                if (h == null) continue;
                drew2 = true;
                Later(holdS, () => h.Stop());
                _marks.Add(new FxMark
                {
                    owner = U.id, r = JsRound(y), c = JsRound(x), until = _w.Time + holdS, h = h,
                    cover = Get(bind, "cover") as List<object> ?? new List<object>(),
                });
            }
            return drew2;
        }

        /// <summary>射手的技能绑定是否把 proj 的 reached 效果放在点上（bindsReached）。</summary>
        public bool BindsReached(Dictionary<string, object> src, Dictionary<string, object> proj)
        {
            SkillUnit U = null;
            if (proj != null) _units.TryGetValue(IdOf(src), out U);
            if (U == null) return false;
            var sids = new[] { JsStr(U.skillId) };
            foreach (var sid in sids)
            {
                var binds = BindTable(sid);
                if (binds == null) continue;
                foreach (var bRaw in binds.Values)
                {
                    var b = Obj(bRaw);
                    if (!Equals(Get(b, "at"), "point") || !Truthy(Get(b, "projectile"))) continue;
                    var p = Get(Get(_w.Idx, "projectiles") as Dictionary<string, object>, Lc(Get(b, "projectile")));
                    if (!ReferenceEquals(p, proj)) continue;
                    if (!Truthy(Get(b, "during")) || Lasts(U)) return true;
                }
            }
            return false;
        }

        Dictionary<string, object> Ground(double x, double y, Dictionary<string, object> tv = null)
        {
            double h = double.NaN;
            if (Finite(x) && Finite(y))
            {
                var got = _w.HeightAt((int)JsRound(y), (int)JsRound(x));
                if (got.HasValue) h = got.Value;
            }
            double z;
            if (!double.IsNaN(h) && !double.IsInfinity(h)) z = Math.Max(0, h);
            else if (tv != null) z = JsNum(Get(tv, "z"));
            else z = 0;
            return At("fx:point", x, y, z);
        }

        // ---- 敌人的区域 ----------------------------------------------------------------------------------------------

        bool EnemyFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            if (!VfxSkillPlan.ENEMY_FX_KINDS.TryGetValue(kind, out var cands)) return false;
            var rows = new List<(string key, Dictionary<string, object> bind, object owner, double rank)>();
            foreach (var keyObj in cands)
            {
                var key = JsStr(keyObj);
                var bind = Obj(Get(VfxSkillPlan.ENEMY_FX_BINDINGS[key], kind));
                if (bind == null) continue;
                if (Truthy(Get(bind, "xkind")) && !Equals(Get(extra, "kind"), Get(bind, "xkind"))) continue;
                var owner = EnemyOwner(key, bind, x, y, extra);
                if (owner == null) continue;
                rows.Add((key, bind, owner, FxRank(bind, owner, extra)));
            }
            var sorted = rows.OrderBy(r => r.rank).ToList();
            foreach (var row in sorted)
            {
                if (Truthy(Get(row.bind, "endMode"))) { ModeEnd(row.owner); return false; }
                bool drew = Truthy(Get(row.bind, "modeLoops"))
                    ? ModeWin(row.owner, row.key, row.bind)
                    : Truthy(Get(row.bind, "talent")) ? Aura(row.owner, row.key, row.bind, x, y, extra)
                    : Zone(row.bind, x, y, extra);
                if (!drew) continue;
                object oid = !Equals(row.owner, true) ? IdOf(Obj(row.owner)) : null;
                EnemyWin W = null;
                if (oid != null && _units.TryGetValue(oid, out var Uo) && Uo != null) W = Uo.ewin;
                if (W != null && W.attackRoot) W.fired = true;
                return true;
            }
            return false;
        }

        double FxRank(Dictionary<string, object> bind, object owner, Dictionary<string, object> extra)
        {
            object oid = owner != null && !Equals(owner, true) ? IdOf(Obj(owner)) : null;
            if (Equals(Get(bind, "owner"), "id")
                || (Get(extra, "id") != null && oid != null && Equals(oid, Get(extra, "id")))) return 0;
            if (Equals(Get(bind, "owner"), "died")) return 1;
            if (Equals(Get(bind, "owner"), "cast")) return 2;
            if (Equals(Get(bind, "owner"), "near")) return 3;
            return 4;
        }

        object EnemyOwner(string key, Dictionary<string, object> bind, double x, double y, Dictionary<string, object> extra)
        {
            bool Near(Dictionary<string, object> p) => Finite(x) && Finite(y)
                && DetMath.Hypot(JsNum(Get(p, "x")) - x, JsNum(Get(p, "y")) - y) <= 1;
            switch (Get(bind, "owner") as string)
            {
                case "id":
                {
                    var v = _w.ViewOf(Get(extra, "id"));
                    return v != null && Equals(_w.UnitKeyOf(v), key) ? v : null;
                }
                case "died":
                    foreach (var kv in _gone)
                    {
                        var g = kv.Value;
                        if (g.frame == _frame && Equals(g.key, key) && Near(D("x", g.x, "y", g.y)))
                            return _w.ViewOf(kv.Key) ?? At(JsStr(kv.Key), g.x, g.y, 0);
                    }
                    return null;
                case "cast":
                    foreach (var U in _units.Values)
                        if (U != null && Equals(U.key, key) && U.castFrame == _frame && Equals(U.castKey, Get(bind, "skill")))
                            return U.v ?? (object)U;
                    return null;
                case "near":
                {
                    Dictionary<string, object> best = null;
                    double bd = double.PositiveInfinity;
                    foreach (var v in _viewList)
                    {
                        if (v == null || Truthy(Get(v, "destroyed")) || Equals(Get(v, "alive"), false)
                            || !Equals(_w.UnitKeyOf(v), key)) continue;
                        var d = DetMath.Hypot(JsNum(Get(v, "x")) - x, JsNum(Get(v, "y")) - y);
                        if (d <= 1 && d < bd) { bd = d; best = v; }
                    }
                    return best;
                }
                case "any":
                    return true;
                default:
                    return null;
            }
        }

        bool Zone(Dictionary<string, object> bind, double x, double y, Dictionary<string, object> extra)
        {
            var keys = VfxSkillPlan.BindingEffects(_w.Idx, bind).Where(k => _w.LibHas(JsStr(k))).ToList();
            if (keys.Count == 0) return false;
            var at = Ground(x, y);
            double? fxS = Get(extra, "duration") is double dd ? dd
                : Get(extra, "dur") is double du ? du
                : Get(extra, "hold") is double ho ? ho : (double?)null;
            double holdS = Equals(Get(bind, "hold"), "fx") && fxS.HasValue && fxS.Value > 0
                ? fxS.Value
                : Truthy(Get(bind, "holdS")) ? JsNum(Get(bind, "holdS")) : SKILL_CAST_S;
            bool drew = false;
            foreach (var k in keys)
            {
                var opts = Truthy(Get(bind, "once"))
                    ? new SkillFxPlayOpts { important = true }
                    : new SkillFxPlayOpts { loop = true, important = true };
                var h = _w.PlayOn(JsStr(k), at, opts);
                if (h == null) continue;
                drew = true;
                if (!Truthy(Get(bind, "once"))) Later(holdS, () => h.Stop());
            }
            return drew;
        }

        bool Aura(object ownerRaw, string key, Dictionary<string, object> bind, double x, double y,
            Dictionary<string, object> extra)
        {
            var v = Obj(ownerRaw);
            if (!_w.TalentLoopsAlive(IdOf(v))) return false;
            var r = Get(extra, "r") ?? Get(extra, "radius");
            var rn = JsNum(r);
            _auraWins.Add(new AuraWin
            {
                frame = _frame, x = x, y = y, r = rn > 0 ? rn : 1, src = v,
                tg = VfxSkillPlan.AuraTargets(_w.Idx, key, Get(bind, "talent")),
            });
            return true;
        }

        bool ModeWin(object ownerRaw, string key, Dictionary<string, object> bind)
        {
            var v = Obj(ownerRaw);
            var keys = VfxSkillPlan.ModeLoopKeys(_w.Idx, key, Get(bind, "modeLoops"))
                .Where(k => _w.LibHas(JsStr(k))).ToList();
            if (keys.Count == 0) return false;
            ModeEnd(v);
            var hs = new List<ITalentFxHandle>();
            foreach (var k in keys)
            {
                var h = _w.PlayOn(JsStr(k), v, new SkillFxPlayOpts { follow = true, loop = true, important = true });
                if (h != null) hs.Add(h);
            }
            if (hs.Count == 0) return false;
            var id = IdOf(v);
            var rec = RecordOfInfo(Get(v, "info") as Dictionary<string, object>);
            var talents = Get(rec, "talents") as Dictionary<string, object>;
            var bb = Get(talents, "bb") as Dictionary<string, object>;
            var bbKey = JsStr(Get(bind, "bbKey"));
            var s = bb != null && bb.TryGetValue(bbKey, out var sv) ? JsNum(sv) : double.NaN;
            int seq = ++_modeSeq;
            _modeWins[id] = new ModeLoopsWin { hs = hs, seq = seq };
            var hold = s > 0 ? s : JsNum(Get(bind, "holdS"));
            Later(hold, () =>
            {
                if (_modeWins.TryGetValue(id, out var m) && m.seq == seq) ModeEnd(v);
            });
            return true;
        }

        void ModeEnd(object ownerRaw)
        {
            var v = Obj(ownerRaw);
            var id = IdOf(v);
            if (id == null || !_modeWins.TryGetValue(id, out var m)) return;
            _modeWins.Remove(id);
            foreach (var h in m.hs) h.Stop();
        }

        /// <summary>本帧无主 HP 命中：落在光环范围内就播光环 buff 的效果（auraHit）。</summary>
        public bool AuraHit(Dictionary<string, object> v, bool claimed)
        {
            if (claimed || _auraWins.Count == 0 || v == null || Truthy(Get(v, "isEnemy"))) return false;
            var now = _w.Time;
            var id = IdOf(v);
            bool any = false;
            foreach (var a in _auraWins)
            {
                if (a.frame != _frame || ReferenceEquals(a.src, v)
                    || !(DetMath.Hypot(JsNum(Get(v, "x")) - a.x, JsNum(Get(v, "y")) - a.y) <= a.r)) continue;
                a.took = a.took ?? new HashSet<object>();
                if (id != null && a.took.Contains(id)) continue;
                bool drew = false;
                foreach (var k in Arr(Get(a.tg, "shots")))
                    if (_w.PlayOn(JsStr(k), v, new SkillFxPlayOpts { flipFrom = a.src }) != null) drew = true;
                foreach (var k in Arr(Get(a.tg, "loops")))
                {
                    var slot = JsStr(id) + "|" + JsStr(k);
                    if (_aloops.TryGetValue(slot, out var t) && t.h.Alive)
                    {
                        t.until = now + AURA_HOLD_S;
                        drew = true;
                        continue;
                    }
                    var h = _w.PlayOn(JsStr(k), v, new SkillFxPlayOpts { follow = true, loop = true, important = true });
                    if (h != null)
                    {
                        _aloops[slot] = new ALoop { h = h, until = now + AURA_HOLD_S, v = v };
                        drew = true;
                    }
                }
                if (!drew) continue;
                if (id != null) a.took.Add(id);
                any = true;
            }
            return any;
        }

        // ---- 预载 ----------------------------------------------------------------------------------------------------

        /// <summary>这场战斗里技能 / 充能 / 绑定能播的每个键（预载）。</summary>
        public List<object> Keys(List<Dictionary<string, object>> views)
        {
            var idx = _w.Idx;
            var outp = new List<object>();
            void Add(object k) { if (k != null && !outp.Contains(k)) outp.Add(k); }
            void Proj(object pk)
            {
                if (!Truthy(pk)) return;
                var p = Get(Get(idx, "projectiles") as Dictionary<string, object>, StrKey(pk)) as Dictionary<string, object>;
                if (p != null)
                    foreach (var k in Arr(Get(p, "effects"))) Add(JsStr(k).ToLowerInvariant());
            }
            foreach (var v in views)
            {
                foreach (var k in VfxSkillPlan.EnemyBindingKeys(idx, _w.UnitKeyOf(v))) Add(k);
                var U = Of(v);
                if (U == null) continue;
                if (U.plan != null)
                {
                    foreach (var k in VfxSkills.PlanKeys(U.plan)) Add(k);
                    foreach (var pk in Arr(Get(U.plan, "projectiles"))) Proj(pk);
                    foreach (var k in VfxSkillPlan.BindingKeysOfSkill(idx, U.skillId)) Add(k);
                }
                foreach (var enRaw in U.enemy)
                {
                    var en = Obj(enRaw);
                    var enPlan = Get(en, "plan") as Dictionary<string, object>;
                    foreach (var k in VfxSkills.PlanKeys(enPlan)) Add(k);
                    foreach (var pk in Arr(Get(enPlan, "projectiles"))) Proj(pk);
                    var unit = Get(Get(idx, "units") as Dictionary<string, object>, StrKey(U.key)) as Dictionary<string, object>;
                    var skill = Get(Get(unit, "skills") as Dictionary<string, object>, StrKey(Get(en, "prefabKey"))) as Dictionary<string, object>;
                    var modes = new List<object>();
                    foreach (var x in Arr(Get(skill, "uses")))
                    {
                        var m = Get(Obj(x), "mode");
                        if (m is string ms && ms != "Default" && !modes.Contains(ms)) modes.Add(ms);
                    }
                    foreach (var m in modes)
                        foreach (var k in VfxSkills.PlanKeys(VfxSkillPlan.SkillPlan(idx, U.key, Get(en, "prefabKey"),
                                     new VfxSkillPlan.SkillPlanOpts { hasMode = true, mode = JsStr(m) }))) Add(k);
                }
                if (U.charge != null)
                {
                    foreach (var k in VfxSkillPlan.ChargeKeys(U.charge)) Add(k);
                    var onRelease = Get(U.charge, "onRelease") as Dictionary<string, object>;
                    foreach (var pk in (Get(onRelease, "projectiles") as Dictionary<string, object>
                                        ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values) Proj(pk);
                }
            }
            return outp;
        }

        /// <summary>战斗重置：忘掉所有单位（特效本身由 OfficialFx.clear 清）。</summary>
        public void Clear()
        {
            _units.Clear();
            _tloops.Clear();
            _marks = new List<FxMark>();
            _hitLog = new List<HitEntry>();
            _windows = new List<HitWindow>();
            _born.Clear();
            _gone.Clear();
            _auraWins = new List<AuraWin>();
            _aloops.Clear();
            _viewList = new List<Dictionary<string, object>>();
            foreach (var m in _modeWins.Values) foreach (var h in m.hs) h.Stop();
            _modeWins.Clear();
        }
    }
}
