// Stronghold.Sim / Sim/Render/VfxTalentFx.cs
//
// public/js/render/vfx/talentfx.js：把 talents.js 的 binding 播到视野信号上（TalentFx 类；接线由外部 host 提供）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    /// <summary>一次 playOn 返回的句柄。</summary>
    public interface ITalentFxHandle
    {
        bool Alive { get; }
        void Stop();
    }

    /// <summary>playOn 的选项（键总是齐全；未给的为 null）。</summary>
    public sealed class TalentFxPlayOpts
    {
        public object follow, loop, important, toward, flipFrom;
    }

    /// <summary>一个待触发的延时（wiring 的 ofx.timers）。</summary>
    public sealed class TalentFxTimer
    {
        public double At;
        public Action Fn;
    }

    /// <summary>talentfx 需要的接线面。</summary>
    public interface ITalentFxWiring
    {
        bool Active { get; }
        Dictionary<string, object> Idx { get; }
        object UnitKeyOf(Dictionary<string, object> v);
        Dictionary<string, object> RecordOf(Dictionary<string, object> info);
        bool FunnelsOwns(object key, Dictionary<string, object> b);
        ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, TalentFxPlayOpts opts);
        double Time { get; }
        List<TalentFxTimer> Timers { get; }
        object LibDef(string key);
        int DirIndex(object directionType, Dictionary<string, object> v);
        Dictionary<string, object> UnitOf(Dictionary<string, object> v);
        Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v);
        double Frame { get; }
        Dictionary<string, object> ViewOf(object id);
        object LastTarget(object id);
    }

    public sealed class VfxTalentFx
    {
        /// <summary>LibDef 里「缺失」的记号（JS undefined）。</summary>
        public static readonly object MissingDef = new object();

        public const double TALENT_CAST_S = 0.6;
        public const double TRIGGER_HOLD_S = 3;

        static readonly HashSet<string> KO_FORMS = new HashSet<string>(StringComparer.Ordinal) { "reborn", "stone" };
        static readonly HashSet<string> UP_FORMS = new HashSet<string>(StringComparer.Ordinal) { "form2", "fly" };
        static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };
        static readonly HashSet<string> LAYER_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "ON_BUFF_START", "ON_BUFF_TRIGGER",
        };

        static readonly Regex POST_RE = new Regex(@"^[A-Za-z0-9_]*RebornTalent\._buffs\b", RegexOptions.CultureInvariant);
        static readonly Regex SHIELD_RE = new Regex("shield|barrier", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex CREATE_BUFF_RE = new Regex("^CreateBuffs?$", RegexOptions.CultureInvariant);

        public sealed class TalentLoop
        {
            public ITalentFxHandle h;
            public Dictionary<string, object> e;
        }

        public sealed class TalentUnit
        {
            public object id, key, modeName;
            public Dictionary<string, object> v, rec;
            public List<object> binds = new List<object>();
            public bool standing, born, broken;
            public double modeAt = double.NaN;
            public Dictionary<string, TalentLoop> loops = new Dictionary<string, TalentLoop>(StringComparer.Ordinal);
            public Dictionary<string, bool> act = new Dictionary<string, bool>(StringComparer.Ordinal);
            public Dictionary<string, Dictionary<string, object>> mem =
                new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public List<ITalentFxHandle> held = new List<ITalentFxHandle>();
            public List<Dictionary<string, object>> post = new List<Dictionary<string, object>>();
            public Dictionary<string, object> inv;
            public Dictionary<string, int> layerN;
        }

        sealed class RefComparer : IEqualityComparer<object>
        {
            public static readonly RefComparer Instance = new RefComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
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

        static string JsStrOr(object v, string dflt) => Truthy(v) ? JsStr(v) : dflt;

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

        static object IdOf(Dictionary<string, object> v)
        {
            var info = Get(v, "info") as Dictionary<string, object>;
            var id = Get(info, "id");
            return id ?? Get(v, "id");
        }

        static List<object> Uniq(IEnumerable<object> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<object>();
            foreach (var eRaw in list)
            {
                var e = Obj(eRaw);
                var k = JsStr(Get(e, "key")) + "|" + JsStr(Get(e, "at")) + "|" + JsStr(Get(e, "hold"));
                if (!seen.Add(k)) continue;
                outp.Add(eRaw);
            }
            return outp;
        }

        static bool IsPost(Dictionary<string, object> e)
            => POST_RE.IsMatch(JsStrOr(Get(e, "from"), ""));

        readonly ITalentFxWiring _w;
        readonly Dictionary<object, TalentUnit> _units = new Dictionary<object, TalentUnit>();
        readonly Dictionary<object, object> _layerOrders = new Dictionary<object, object>(RefComparer.Instance);
        bool _wasActive;

        public VfxTalentFx(ITalentFxWiring w)
        {
            _w = w;
        }

        public bool Active() => _w.Active && _w.Idx != null;

        /// <summary>按战斗 id 取单位的 talentfx 记录（可能为 null）。</summary>
        public TalentUnit TryUnit(object id) => id != null && _units.TryGetValue(id, out var u) ? u : null;

        public void Clear()
        {
            foreach (var U in _units.Values) if (U != null) StopAll(U);
            _units.Clear();
        }

        // ---- 解析 ----------------------------------------------------------------------------------------------------

        /// <summary>单位的记录（天赋/能力 binding），或 null（没有能播的）。</summary>
        public TalentUnit Of(Dictionary<string, object> v)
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
                    var key = _w.UnitKeyOf(v);
                    Dictionary<string, object> rec = null;
                    try { rec = _w.RecordOf(info); } catch { rec = null; }
                    var all = Truthy(key) ? VfxTalents.TalentBindings(_w.Idx, key, info, rec) : new List<object>();
                    var binds = new List<object>();
                    foreach (var bRaw in all)
                    {
                        var b = Obj(bRaw);
                        var bind = VfxTalents.Bindable(b);
                        if (!((bool)Get(bind, "ok") || Equals(Get(b, "when"), "attack"))) continue;
                        if (_w.FunnelsOwns(key, b)) continue;
                        binds.Add(bRaw);
                    }
                    if (binds.Count > 0)
                        U = new TalentUnit { id = id, key = key, v = v, binds = binds, rec = rec };
                }
                _units[id] = U;
            }
            if (U != null) U.v = v;
            return U;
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

        sealed class PlayOpts
        {
            public object loop, toward, flipFrom, fxOwner, holdS;
            public bool attacks = true;
        }

        ITalentFxHandle Play(Dictionary<string, object> e, Dictionary<string, object> v, PlayOpts o = null)
        {
            o = o ?? new PlayOpts();
            if (v == null) return null;
            var k = KeyOf(e, v);
            if (!Truthy(k)) return null;
            bool loop = Truthy(o.loop);
            var h = _w.PlayOn(JsStr(k), v, new TalentFxPlayOpts
            {
                follow = loop || Equals(Get(e, "hold"), "cast"),
                loop = loop,
                important = loop || Equals(Get(e, "hold"), "cast"),
                toward = o.toward,
                flipFrom = o.flipFrom,
            });
            if (h != null && !loop && (Equals(Get(e, "hold"), "cast") || Truthy(Get(e, "loop"))))
            {
                var holdS = o.holdS ?? (object)TALENT_CAST_S;
                Later(JsNum(holdS), () => h.Stop());
            }
            return h;
        }

        void Later(double s, Action fn)
            => _w.Timers.Add(new TalentFxTimer { At = _w.Time + Math.Max(0, s), Fn = fn });

        bool Shots(Dictionary<string, object> b, Dictionary<string, object> v, bool attacks = true)
        {
            bool drew = false;
            var plan = Get(b, "plan") as Dictionary<string, object>;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(plan, "start")));
            rows.AddRange(Arr(Get(plan, "range")));
            rows = rows.Where(e => !Equals(Get(Obj(e), "hold"), "skill") && !IsPost(Obj(e))).ToList();
            if (attacks)
                foreach (var aRaw in Arr(Get(plan, "attacks")))
                {
                    var a = Obj(aRaw);
                    rows.AddRange(Arr(Get(a, "cast")));
                    rows.AddRange(Arr(Get(a, "range")));
                }
            foreach (var e in Uniq(rows)) if (Play(Obj(e), v) != null) drew = true;
            return drew;
        }

        List<object> LoopsOf(Dictionary<string, object> b)
        {
            var plan = Get(b, "plan") as Dictionary<string, object>;
            var rows = new List<object>();
            rows.AddRange(Arr(Get(plan, "loop")));
            rows.AddRange(Arr(Get(plan, "start")));
            rows.AddRange(Arr(Get(plan, "range")));
            return rows.Where(e =>
            {
                var eo = Obj(e);
                return Equals(Get(eo, "hold"), "skill") && !IsPost(eo);
            }).ToList();
        }

        /// <summary>分层的（PauseAnotherEffect）循环键序；null = 不分层；缺 prefab 时本帧返回 null 且不缓存。</summary>
        List<object> LayerOrder(Dictionary<string, object> b, List<object> loops)
        {
            if (_layerOrders.TryGetValue(b, out var cached)) return cached as List<object>;
            var keys = new List<object>();
            foreach (var e in loops)
            {
                var eo = Obj(e);
                if (!CREATE_BUFF_RE.IsMatch(JsStrOr(Get(eo, "action"), ""))) continue;
                if (!LAYER_EVENTS.Contains(JsStrOr(Get(eo, "event"), ""))) continue;
                var k = Get(eo, "key");
                if (!keys.Any(x => Equals(x, k))) keys.Add(k);
            }
            if (keys.Count < 2) { _layerOrders[b] = null; return null; }
            var defs = keys.Select(k => _w.LibDef(JsStr(k))).ToList();
            if (defs.Any(d => ReferenceEquals(d, MissingDef))) return null;
            var pauses = defs.Select(d =>
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                foreach (var qRaw in Arr(Get(Obj(d), "pauses")))
                {
                    var qk = Get(Obj(qRaw), "key");
                    if (keys.Any(x => Equals(x, qk))) set.Add(JsStr(qk));
                }
                return set;
            }).ToList();
            if (!pauses.Any(p => p.Count > 0)) { _layerOrders[b] = null; return null; }
            var order = keys.Select((k, i) => new { k, n = pauses[i].Count })
                .OrderBy(x => x.n).Select(x => x.k).ToList();
            _layerOrders[b] = order;
            return order;
        }

        List<object> LayerLoops(TalentUnit U, Dictionary<string, object> b, Dictionary<string, object> v, List<object> loops)
        {
            var order = LayerOrder(b, loops);
            if (order == null || Truthy(Get(v, "isEnemy")) || Equals(Get(Get(v, "info") as Dictionary<string, object>, "side"), "enemy"))
                return loops;
            int n = Math.Max(0, ToInt32(Get(v, "layers")));
            var mem = U.layerN ?? (U.layerN = new Dictionary<string, int>(StringComparer.Ordinal));
            var id = JsStr(Get(b, "id"));
            bool had = mem.TryGetValue(id, out var was);
            mem[id] = n;
            if (had && n > was) Shots(b, v, false);
            var keep = new HashSet<string>(order.Take(n).Select(JsStr), StringComparer.Ordinal);
            return loops.Where(e =>
            {
                var k = Get(Obj(e), "key");
                return !order.Any(x => Equals(x, k)) || keep.Contains(JsStr(k));
            }).ToList();
        }

        void StopAll(TalentUnit U)
        {
            foreach (var t in U.loops.Values) t.h.Stop();
            U.loops.Clear();
            foreach (var h in U.held) h.Stop();
            U.held.Clear();
            U.post.Clear();
            U.inv = null;
            U.act.Clear();
            U.layerN?.Clear();
        }

        // ---- 信号 ----------------------------------------------------------------------------------------------------

        /// <summary>'deploy' / 'spawn'：单位站住；部署 binding 的一次性行与 'born' 触发（每条命一次）。</summary>
        public bool Deployed(Dictionary<string, object> v)
        {
            var U = Of(v);
            if (U == null) return false;
            bool first = !U.born;
            U.standing = true;
            U.born = true;
            if (!first || !Active()) return false;
            bool drew = false;
            foreach (var bRaw in U.binds)
            {
                var b = Obj(bRaw);
                if (Equals(Get(b, "when"), "deploy") && ModeOk(U, b, false))
                {
                    if (Shots(b, v)) drew = true;
                    U.act[JsStr(Get(b, "id"))] = true;
                }
                else if (VfxTalents.TriggerKinds(b).Contains("born") && Fire(U, b, v)) drew = true;
            }
            return drew;
        }

        /// <summary>死亡 / 漏怪 / 撤退：单位的所有循环停止；下次部署是新的一条命。</summary>
        public void Release(Dictionary<string, object> v)
        {
            var id = IdOf(v);
            TalentUnit U = null;
            if (id != null) _units.TryGetValue(id, out U);
            if (U == null) return;
            StopAll(U);
            U.standing = false;
            U.born = false;
        }

        bool Fire(TalentUnit U, Dictionary<string, object> b, Dictionary<string, object> v)
        {
            bool drew = Shots(b, v);
            foreach (var e in Uniq(LoopsOf(b)))
            {
                var h = Play(Obj(e), v, new PlayOpts { loop = true });
                if (h != null)
                {
                    drew = true;
                    Later(TRIGGER_HOLD_S, () => h.Stop());
                }
            }
            return drew;
        }

        /// <summary>命名了单位的 kit fx：模板触发的节点，或天赋追加的攻击（'extraAttack'）。</summary>
        public bool Fx(string kind, Dictionary<string, object> extra)
        {
            if (!Active() || extra == null || Get(extra, "id") == null) return false;
            var id = Get(extra, "id");
            TalentUnit U = null;
            _units.TryGetValue(id, out U);
            if (U == null)
            {
                var view = _w.ViewOf(id);
                if (view != null) U = Of(view);
            }
            if (U == null || U.v == null) return false;
            if (kind == "shieldBreak") { U.broken = true; return false; }
            if (kind == "phase" && Equals(Get(extra, "kind"), "artsBarrier")) { U.broken = false; return false; }
            bool drew = false;
            if (kind == "extraAttack")
            {
                var tgt = _w.LastTarget(U.id);
                foreach (var bRaw in U.binds)
                {
                    var b = Obj(bRaw);
                    if (!Equals(Get(b, "when"), "attack") || !ModeOk(U, b, false)) continue;
                    foreach (var aRaw in Arr(Get(Get(b, "plan") as Dictionary<string, object>, "attacks")))
                    {
                        var a = Obj(aRaw);
                        var rowList = new List<object>();
                        rowList.AddRange(Arr(Get(a, "cast")));
                        rowList.AddRange(Arr(Get(a, "range")));
                        foreach (var e in Uniq(rowList))
                            if (Play(Obj(e), U.v, new PlayOpts { toward = tgt }) != null) drew = true;
                        if (tgt != null)
                        {
                            var hit0 = Arr(Get(a, "hit"));
                            foreach (var e in Uniq(hit0.Count > 0 ? Arr(hit0[0]) : new List<object>()))
                                if (Play(Obj(e), Obj(tgt), new PlayOpts { flipFrom = U.v }) != null) drew = true;
                        }
                    }
                }
                return drew;
            }
            foreach (var bRaw in U.binds)
            {
                var b = Obj(bRaw);
                if (VfxTalents.TriggerKinds(b).Contains(kind) && ModeOk(U, b, true) && Fire(U, b, U.v)) drew = true;
            }
            return drew;
        }

        /// <summary>主人的技能打开：它的 ON_SKILL_START 触发。</summary>
        public bool Skill(Dictionary<string, object> v, bool on)
        {
            var U = on ? Of(v) : null;
            if (U == null || !Active()) return false;
            bool drew = false;
            foreach (var bRaw in U.binds)
            {
                var b = Obj(bRaw);
                if (VfxTalents.TriggerKinds(b).Contains("skill") && Fire(U, b, v)) drew = true;
            }
            return drew;
        }

        /// <summary>sim 形态 fx：重生击倒/站起，以及 husk 的复活。</summary>
        public bool Form(Dictionary<string, object> v, object formRaw, Dictionary<string, object> extra = null)
        {
            var U = Of(v);
            if (U == null || !(formRaw is string form)) return false;
            var reborn = U.binds.Select(Obj).Where(b => Equals(Get(b, "when"), "reborn")).ToList();
            if (reborn.Count == 0 || !Active()) return false;
            bool drew = false;
            if (KO_FORMS.Contains(form))
            {
                foreach (var h in U.held) h.Stop();
                U.held.Clear();
                foreach (var b in reborn)
                {
                    var cls = Get(b, "class");
                    if (Equals(cls, "ManualTriggerRebornTalent") || Equals(cls, "RallyPointRebornTalent")) continue;
                    var plan = Get(b, "plan") as Dictionary<string, object>;
                    var rows = new List<object>();
                    rows.AddRange(Arr(Get(plan, "start")));
                    rows.AddRange(Arr(Get(plan, "range")));
                    rows.AddRange(Arr(Get(plan, "loop")));
                    foreach (var eRaw in Uniq(rows.Where(x => !IsPost(Obj(x)))))
                    {
                        var e = Obj(eRaw);
                        var life = Get(e, "life") as Dictionary<string, object>;
                        bool held = !Equals(Get(life, "type"), "IMMEDIATELY")
                            && (Equals(Get(e, "hold"), "cast") || Equals(Get(e, "hold"), "skill") || Truthy(Get(e, "loop")));
                        var copy = new Dictionary<string, object>(e, StringComparer.Ordinal);
                        copy["hold"] = held ? (object)null : Get(e, "hold");
                        var h = Play(copy, v, new PlayOpts { loop = held });
                        if (h == null) continue;
                        drew = true;
                        if (held) U.held.Add(h);
                    }
                }
                var dur = JsNum(Get(extra, "dur"));
                var heldCopy = U.held.ToList();
                if (heldCopy.Count > 0)
                    Later(dur > 0 ? dur + 1 : 10, () => { foreach (var h in heldCopy) h.Stop(); });
                return drew;
            }
            if (UP_FORMS.Contains(form) || form == "revived")
            {
                foreach (var h in U.held) h.Stop();
                U.held.Clear();
                var now = _w.Time;
                foreach (var b in reborn)
                {
                    bool manual = Equals(Get(b, "class"), "ManualTriggerRebornTalent");
                    if ((form == "revived") != manual || Equals(Get(b, "class"), "RallyPointRebornTalent")) continue;
                    if (manual)
                    {
                        if (Shots(b, v, false)) drew = true;
                        continue;
                    }
                    var plan = Get(b, "plan") as Dictionary<string, object>;
                    foreach (var e in Uniq(Arr(Get(plan, "end")))) if (Play(Obj(e), v) != null) drew = true;
                    var rows = new List<object>();
                    rows.AddRange(Arr(Get(plan, "loop")));
                    rows.AddRange(Arr(Get(plan, "start")));
                    rows.AddRange(Arr(Get(plan, "range")));
                    var talents = Get(U.rec, "talents") as Dictionary<string, object>;
                    var bb = Get(talents, "bb") as Dictionary<string, object>;
                    var prefix = Get(b, "bb") as string;
                    foreach (var eRaw in Uniq(rows.Where(x => IsPost(Obj(x)))))
                    {
                        var e = Obj(eRaw);
                        var life = VfxSkillPlan.LifeOf(Get(e, "life"), bb, prefix);
                        if (life != null && Truthy(Get(life, "once")))
                        {
                            var copy = new Dictionary<string, object>(e, StringComparer.Ordinal) { ["hold"] = (object)null };
                            if (Play(copy, v) != null) drew = true;
                        }
                        else if (life != null && Get(life, "s") is double s && s > 0)
                        {
                            U.inv = U.inv ?? D("until", 0.0, "entries", new List<object>());
                            U.inv["until"] = Math.Max(JsNum(Get(U.inv, "until")), now + s);
                            ((List<object>)U.inv["entries"]).Add(eRaw);
                            drew = true;
                        }
                        else if ((life != null && Truthy(Get(life, "skill"))) || Get(e, "life") == null)
                        {
                            U.post.Add(e);
                            drew = true;
                        }
                    }
                }
                return drew;
            }
            return false;
        }

        // ---- 每帧 ----------------------------------------------------------------------------------------------------

        /// <summary>单位此刻的攻击模式名（每帧一次）。</summary>
        object ModeName(TalentUnit U)
        {
            if (U.modeAt == _w.Frame) return U.modeName;
            var u = _w.UnitOf(U.v);
            var m = u != null ? _w.ModeOf(u, U.v) : null;
            U.modeAt = _w.Frame;
            U.modeName = m != null ? Get(m, "name") : null;
            return U.modeName;
        }

        bool ModeOk(TalentUnit U, Dictionary<string, object> b, bool triggered)
        {
            var mode = Get(b, "mode");
            var modes = Get(b, "modes") as List<object>;
            if (!Truthy(mode) && modes == null) return true;
            if (triggered) return true;
            var name = ModeName(U);
            return modes != null ? modes.Any(x => Equals(x, name)) : Equals(mode, name);
        }

        bool InForce(TalentUnit U, Dictionary<string, object> b, Dictionary<string, object> v, double now)
        {
            if (U.broken && SHIELD_RE.IsMatch(JsStrOr(Get(b, "key"), ""))) return false;
            var when = Get(b, "when");
            if (Equals(when, "passive") || Equals(when, "deploy")) return ModeOk(U, b, false);
            if (Equals(when, "toggle"))
            {
                if (!ModeOk(U, b, false)) return false;
                var id = JsStr(Get(b, "id"));
                if (!U.mem.TryGetValue(id, out var mem))
                {
                    mem = new Dictionary<string, object>(StringComparer.Ordinal);
                    U.mem[id] = mem;
                }
                var talents = Get(U.rec, "talents") as Dictionary<string, object>;
                var bbs = D("bb", Get(talents, "bb"), "prefix", Get(b, "bb"));
                return VfxTalents.ToggleOn(b, v, mem, now, bbs, Snapshot.UF.BLOCKED, Snapshot.UF.STEALTH) == true;
            }
            return false;
        }

        public void Sync(List<Dictionary<string, object>> views)
        {
            bool active = Active();
            if (!active)
            {
                if (_wasActive)
                    foreach (var U in _units.Values)
                        if (U != null)
                        {
                            foreach (var t in U.loops.Values) t.h.Stop();
                            U.loops.Clear();
                        }
                _wasActive = false;
                return;
            }
            _wasActive = true;
            var now = _w.Time;
            foreach (var v in views)
            {
                var U = Of(v);
                if (U == null) continue;
                bool up = !Equals(Get(v, "alive"), false) && !Truthy(Get(v, "destroyed")) && !Truthy(Get(v, "down"));
                if (!up)
                {
                    if (U.standing || U.loops.Count > 0) Release(v);
                    continue;
                }
                if (!U.standing) { U.standing = true; U.born = true; }
                var wantKeys = new List<string>();
                var want = new Dictionary<string, object>(StringComparer.Ordinal);
                void Want(Dictionary<string, object> e)
                {
                    var k = JsStr(Get(e, "key")) + "|" + JsStr(Get(e, "at"));
                    if (!want.ContainsKey(k)) wantKeys.Add(k);
                    want[k] = e;
                }
                foreach (var bRaw in U.binds)
                {
                    var b = Obj(bRaw);
                    bool on = InForce(U, b, v, now);
                    var id = JsStr(Get(b, "id"));
                    bool was = U.act.TryGetValue(id, out var w) && w;
                    var plan = Get(b, "plan") as Dictionary<string, object>;
                    if (on && !was && !Equals(Get(b, "when"), "deploy")) Shots(b, v, false);
                    if (!on && was)
                        foreach (var e in Uniq(Arr(Get(plan, "end")))) Play(Obj(e), v);
                    U.act[id] = on;
                    if (!on) continue;
                    foreach (var e in LayerLoops(U, b, v, LoopsOf(b))) Want(Obj(e));
                }
                foreach (var e in U.post) Want(e);
                var until = U.inv != null ? JsNum(Get(U.inv, "until")) : double.NaN;
                if (U.inv != null && now < until)
                    foreach (var eRaw in Arr(Get(U.inv, "entries"))) Want(Obj(eRaw));
                else if (U.inv != null) U.inv = null;
                foreach (var k in U.loops.Keys.ToList())
                {
                    var t = U.loops[k];
                    if (!want.ContainsKey(k) || (!t.h.Alive && Truthy(Get(t.e, "loop"))))
                    {
                        if (!want.ContainsKey(k)) t.h.Stop();
                        U.loops.Remove(k);
                    }
                }
                foreach (var k in wantKeys)
                {
                    if (U.loops.ContainsKey(k)) continue;
                    var e = Obj(want[k]);
                    var h = Play(e, v, new PlayOpts { loop = true });
                    if (h != null) U.loops[k] = new TalentLoop { h = h, e = e };
                }
            }
        }

        /// <summary>这场战斗里单位天赋/能力能播的每个键（预载）。</summary>
        public List<object> Keys(List<Dictionary<string, object>> views)
        {
            var outp = new List<object>();
            foreach (var v in views)
            {
                var U = Of(v);
                if (U == null) continue;
                foreach (var bRaw in U.binds)
                    foreach (var k in VfxTalents.BindingKeys(Obj(bRaw)))
                        if (!outp.Contains(k)) outp.Add(k);
            }
            return outp;
        }
    }
}
