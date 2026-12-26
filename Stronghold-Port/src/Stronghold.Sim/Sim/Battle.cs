// Stronghold.Sim / Battle.cs
//
// 逐行移植自原工程 server/sim/Battle.js 与它的方法模块。C# 没有 JS 的 prototype 拼装，因此按
// “一个 mixin 一个 partial 文件” 拆开，与原工程的 battle/*.js 一一对应：
//   Battle.cs           ← battle/hooks.js（hook 总线 / 计时器 / 回调隔离 / 调用预算）+ battle/util.js
//                         + battle/events.js 的 _ev + battle/status.js 的 _removeBuffAt
//   （后续）Battle.Players / Lifecycle / Spawns / Deploy / Blocking / Status / Combat / Queries /
//   Summons / Tiles / Displacement / Economy / Events
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条 hook。</summary>
    public sealed class Hook
    {
        public string name;
        public Action<object, Battle> fn;
        public double priority;
        public object owner;
        public string pack;
        public int seq;
        public bool removed;
        public bool once;
    }

    /// <summary>一个计时器（after / every）。</summary>
    public sealed class Sched
    {
        public double due;
        public Action<Battle, Sched> fn;
        public object owner;
        public string pack;
        public double interval;
        public int seq;
        public bool cancelled;
        public bool holdsBattle;
        public double count;

        public void Cancel() => cancelled = true;
    }

    public sealed class PackBudget
    {
        public double max;
    }

    public sealed partial class Battle
    {
        static int hookSeq;
        static int schedSeq;

        public double time;
        public bool recordEvents = true;
        public List<object> _evq = new List<object>();
        public List<Unit> units = new List<Unit>();
        public double _emitDepth;
        public string[] _frameName = new string[Constants.MAX_HOOK_DEPTH];
        public object[] _frameOwner = new object[Constants.MAX_HOOK_DEPTH];
        public object[] _frameCtx = new object[Constants.MAX_HOOK_DEPTH];
        public Dictionary<string, List<Hook>> _hooks = new Dictionary<string, List<Hook>>(StringComparer.Ordinal);
        public List<Sched> _sched = new List<Sched>();
        public Dictionary<string, PackBudget> _packBudget = new Dictionary<string, PackBudget>(StringComparer.Ordinal);
        public Dictionary<string, double> _packUsed = new Dictionary<string, double>(StringComparer.Ordinal);
        public HashSet<string> _packRolled = new HashSet<string>(StringComparer.Ordinal);
        public string _packScope;
        public List<Dictionary<string, object>> errors = new List<Dictionary<string, object>>();
        public double errorCount;
        public double internalErrorCount;
        public HashSet<string> _errKeys = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> opts = new Dictionary<string, object>(StringComparer.Ordinal);
        public Action<string> logError;
        public bool finished;
        /// <summary>内容集的 DSL 故障（contentFault）：{ layer, code, message }；非 null 时 SetupUnitKit 不回落通用 kit。</summary>
        public Dictionary<string, object> contentFault;
        public bool _forcing;
        public bool _stepping;
        public string _endReq;
        public Action<string> forceEndHandler;

        public Battle() { projectiles = new ProjectileSystem(this); }

        // =============================================================================================================
        // hook 总线

        public Hook On(string name, Action<object, Battle> fn, double priority = 0, object owner = null, string pack = null, bool once = false)
        {
            if (fn == null) return null;
            var h = new Hook
            {
                name = name, fn = fn, priority = priority, owner = owner,
                pack = pack ?? _packScope, seq = ++hookSeq, removed = false, once = once,
            };
            if (!_hooks.TryGetValue(name, out var list)) { list = new List<Hook>(); _hooks[name] = list; }
            int i = list.Count;
            while (i > 0 && list[i - 1].priority < h.priority) i--;
            list.Insert(i, h);
            return h;
        }

        public void Off(Hook h)
        {
            if (h == null) return;
            h.removed = true;
            if (_hooks.TryGetValue(h.name, out var list))
            {
                int i = list.IndexOf(h);
                if (i >= 0) list.RemoveAt(i);
                if (list.Count == 0) _hooks.Remove(h.name);
            }
        }

        public void Off(string name, Action<object, Battle> fn = null)
        {
            if (!_hooks.TryGetValue(name, out var list)) return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (fn == null || list[i].fn == fn) { list[i].removed = true; list.RemoveAt(i); }
            if (list.Count == 0) _hooks.Remove(name);
        }

        /// <summary>撤掉这个 owner 的全部 hook 与计时器。</summary>
        public void OffOwner(object owner)
        {
            foreach (var name in _hooks.Keys.ToList())
            {
                var list = _hooks[name];
                for (int i = list.Count - 1; i >= 0; i--)
                    if (ReferenceEquals(list[i].owner, owner) || Equals(list[i].owner, owner)) { list[i].removed = true; list.RemoveAt(i); }
                if (list.Count == 0) _hooks.Remove(name);
            }
            foreach (var s in _sched) if (ReferenceEquals(s.owner, owner) || Equals(s.owner, owner)) s.cancelled = true;
        }

        public bool HasHook(string name) => _hooks.ContainsKey(name);

        public object Emit(string name, object ctx)
        {
            if (!_hooks.TryGetValue(name, out var list)) return ctx;
            if (_emitDepth >= Constants.MAX_HOOK_DEPTH)
            {
                HandlerError("hookDepth:" + name, null,
                    new Exception("hook nesting deeper than " + Constants.MAX_HOOK_DEPTH + "; handlers skipped — " + Chain(name)));
                return ctx;
            }
            var arr = list.Count == 1 ? new List<Hook> { list[0] } : new List<Hook>(list);
            int d = (int)_emitDepth++;
            _frameCtx[d] = ctx;
            try
            {
                foreach (var h in arr)
                {
                    if (h.removed) continue;
                    if (h.pack != null && !ChargePackCall(h.pack)) continue;
                    _frameName[d] = name;
                    _frameOwner[d] = h.owner;
                    string prevPack = _packScope;
                    if (h.pack != null) _packScope = h.pack;
                    try { h.fn(ctx, this); }
                    catch (Exception e) { HandlerError("hook:" + name, h.owner, e); }
                    finally { _packScope = prevPack; }
                    if (h.once) Off(h);
                    if (ctx is Dictionary<string, object> cd && cd.TryGetValue("stopPropagation", out var sp) && Json.Truthy(sp)) break;
                    if (ctx is IStoppableCtx stopCtx && stopCtx.stopPropagation) break;
                }
            }
            finally { _emitDepth--; }
            return ctx;
        }

        /// <summary>当前打开的 hook/回调帧（最外层在前）。</summary>
        string Chain(string last)
        {
            string Id(object u)
            {
                if (u == null) return "";
                if (u is Unit unit) return unit.defId ?? unit.name ?? "?";
                return Convert.ToString(u, System.Globalization.CultureInfo.InvariantCulture);
            }
            string Lab(int i)
            {
                object o = _frameOwner[i];
                string who = Id(o);
                var c = _frameCtx[i];
                if (who.Length == 0 && c is Dictionary<string, object> cd)
                {
                    object a = CtxGet(cd, "source") ?? CtxGet(cd, "attacker") ?? CtxGet(cd, "killer");
                    object t = CtxGet(cd, "target") ?? CtxGet(cd, "unit") ?? CtxGet(cd, "victim") ?? CtxGet(cd, "enemy");
                    who = a != null || t != null ? Id(a) + "→" + Id(t) : "";
                }
                return _frameName[i] + (who.Length > 0 ? "(" + who + ")" : "");
            }
            int n = (int)_emitDepth;
            var parts = new List<string>();
            for (int i = 0; i < Math.Min(n, 4); i++) parts.Add(Lab(i));
            if (n > 12) parts.Add("…");
            for (int i = Math.Max(4, n - 8); i < n; i++) parts.Add(Lab(i));
            parts.Add(last);
            return "chain: " + string.Join(" > ", parts);
        }

        static object CtxGet(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        // =============================================================================================================
        // 计时器

        public Sched After(double seconds, Action<Battle, Sched> fn, object owner = null, string pack = null, bool holdsBattle = false)
        {
            var s = new Sched
            {
                due = time + Math.Max(0, BattleUtil.Fin(seconds, 0)), fn = fn, owner = owner,
                pack = pack ?? _packScope, interval = 0, seq = ++schedSeq, cancelled = false, holdsBattle = holdsBattle,
            };
            _sched.Add(s);
            return s;
        }

        public Sched Every(double seconds, Action<Battle, Sched> fn, object owner = null, string pack = null, bool immediate = false)
        {
            double iv = Math.Max(Constants.TICK, BattleUtil.Fin(seconds, Constants.TICK));
            var s = new Sched
            {
                due = time + (immediate ? 0 : iv), fn = fn, owner = owner, pack = pack ?? _packScope,
                interval = iv, seq = ++schedSeq, cancelled = false, count = 0, holdsBattle = false,
            };
            _sched.Add(s);
            return s;
        }

        public void RunScheduled()
        {
            if (_sched.Count == 0) return;
            double now = time + 1e-9;
            var due = _sched.Where(s => !s.cancelled && s.due <= now).ToList();
            if (due.Count == 0)
            {
                if (_sched.Any(s => s.cancelled)) _sched = _sched.Where(s => !s.cancelled).ToList();
                return;
            }
            due.Sort((a, b) => a.due != b.due ? a.due.CompareTo(b.due) : a.seq.CompareTo(b.seq));
            foreach (var s in due)
            {
                if (s.cancelled) continue;
                if (s.interval > 0)
                {
                    int n = 0;
                    while (s.due <= now && !s.cancelled && n++ < 8)
                    {
                        s.count++;
                        Safe(() => { s.fn(this, s); return null; }, "every", s.owner, s.pack);
                        s.due += s.interval;
                    }
                    if (s.due <= now) s.due = time + s.interval;
                }
                else
                {
                    s.cancelled = true;
                    Safe(() => { s.fn(this, s); return null; }, "after", s.owner, s.pack);
                }
            }
            _sched = _sched.Where(s => !s.cancelled).ToList();
        }

        // =============================================================================================================
        // 每局每插件的调用预算

        public PackBudget DeclarePackBudget(string packId, double max)
        {
            if (string.IsNullOrEmpty(packId)) return null;
            if (double.IsNaN(max) || double.IsInfinity(max) || Math.Floor(max) != max || max < 1) return null;
            var entry = new PackBudget { max = max };
            _packBudget[packId] = entry;
            return entry;
        }

        public T WithPackScope<T>(string packId, Func<T> fn)
        {
            string prev = _packScope;
            _packScope = packId;
            try { return fn(); }
            finally { _packScope = prev; }
        }

        /// <summary>记账：这一次调用放不放行；false = 不放行且这个包已被整体回滚。</summary>
        public bool ChargePackCall(string packId)
        {
            if (!_packBudget.TryGetValue(packId, out var entry)) return true;
            if (_packRolled.Contains(packId)) return false;
            if (!CallBudget.PackCallAllowed(_packUsed.TryGetValue(packId, out var used) ? used : 0, entry.max))
            {
                RollbackPack(packId, entry);
                return false;
            }
            _packUsed[packId] = (_packUsed.TryGetValue(packId, out var u2) ? u2 : 0) + 1;
            return true;
        }

        /// <summary>回滚一个包：撤掉它的全部 hook / 计时器 / 标了它的 buff，并记一笔点名到插件 id 的错。</summary>
        public void RollbackPack(string packId, PackBudget entry)
        {
            if (_packRolled.Contains(packId)) return;
            _packRolled.Add(packId);
            foreach (var name in _hooks.Keys.ToList())
            {
                var list = _hooks[name];
                for (int i = list.Count - 1; i >= 0; i--)
                    if (list[i].pack == packId) { list[i].removed = true; list.RemoveAt(i); }
                if (list.Count == 0) _hooks.Remove(name);
            }
            foreach (var s in _sched) if (s.pack == packId) s.cancelled = true;
            foreach (var u in units)
            {
                if (u == null || u.buffs == null || u.buffs.Count == 0) continue;
                for (int i = u.buffs.Count - 1; i >= 0; i--)
                    if (u.buffs[i].pack == packId) RemoveBuffAt(u, i, false);
            }
            HandlerError(CallBudget.CallBudgetOwner(packId), null,
                new Exception(CallBudget.CallBudgetExhaustedReason(packId, entry.max)));
        }

        // =============================================================================================================
        // 回调隔离与错误

        public object Safe(Func<object> fn, string label, object owner = null, string pack = null)
        {
            string p = pack ?? _packScope;
            if (p != null && !ChargePackCall(p)) return null;
            if (_emitDepth >= Constants.MAX_HOOK_DEPTH)
            {
                HandlerError("hookDepth:" + label, owner,
                    new Exception("callback nesting deeper than " + Constants.MAX_HOOK_DEPTH + "; skipped — " + Chain(label)));
                return null;
            }
            int d = (int)_emitDepth++;
            _frameName[d] = label;
            _frameOwner[d] = owner;
            _frameCtx[d] = null;
            string prevPack = _packScope;
            if (p != null) _packScope = p;
            try { return fn(); }
            catch (Exception e) { HandlerError(label, owner, e); return null; }
            finally { _emitDepth--; _packScope = prevPack; }
        }

        public void HandlerError(string label, object owner, Exception e, bool isInternal = false)
        {
            errorCount++;
            string who = owner is Unit u ? (u.defId ?? u.name ?? "") : "";
            string message = e?.Message != null ? e.Message : "";
            string key = label + "|" + who + "|" + message;
            if (!_errKeys.Contains(key))
            {
                _errKeys.Add(key);
                if (errors.Count < 100)
                    errors.Add(new Dictionary<string, object>
                    {
                        ["label"] = label, ["who"] = who, ["message"] = message, ["stack"] = e?.StackTrace,
                    });
                bool quiet = opts.TryGetValue("quiet", out var q) && Json.Truthy(q);
                if (!quiet)
                {
                    string first = e?.StackTrace != null ? string.Join(" | ", e.StackTrace.Split('\n').Take(3)) : "";
                    logError?.Invoke("[sim] " + label + (who.Length > 0 ? " (" + who + ")" : "") + " failed: " + first);
                }
            }
            if (isInternal)
            {
                internalErrorCount++;
                if (internalErrorCount > Constants.MAX_INTERNAL_ERRORS && !finished && !_forcing)
                {
                    _forcing = true;
                    forceEndHandler?.Invoke("timeout");
                }
            }
        }

        public void InternalError(string label, Exception e) => HandlerError("internal:" + label, null, e, true);

        // =============================================================================================================
        // events.js 的 _ev / status.js 的 _removeBuffAt（hooks 回滚要用）

        public void Ev(List<object> tuple)
        {
            if (!recordEvents) return;
            _evq.Add(tuple);
            if (_evq.Count > Constants.EVENT_BUFFER_CAP)
                _evq.RemoveRange(0, _evq.Count - Constants.EVENT_BUFFER_CAP / 2);
        }

        public List<object> DrainEvents()
        {
            var ev = _evq;
            _evq = new List<object>();
            return ev;
        }

        public void RemoveBuffAt(Unit unit, int i, bool callRemove = true)
        {
            if (unit == null || i < 0 || i >= unit.buffs.Count) return;
            var b = unit.buffs[i];
            if (b == null) return;
            unit.buffs.RemoveAt(i);
            unit.MarkDirty();
            if (Json.Truthy(b.visible) || b.status != null)
            {
                string key = b.status ?? b.key;
                if (!unit.buffs.Any(x => (x.status ?? x.key) == key))
                    Ev(new List<object> { "status", (double)unit.id, key, 0.0 });
            }
            if (callRemove && b.onRemove != null)
                Safe(() => { b.onRemove(b, this, unit); return null; }, "buff.onRemove", unit, b.pack);
        }
    }
}
