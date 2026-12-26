// Stronghold.Sim / Match/MatchScheduler.cs
//
// 逐行移植自原工程 server/match/scheduler.js —— 可注入的时间源与定时器。
//   · VirtualScheduler：虚拟时钟 + 按 (at, seq) 排序的回调队列（测试 / 工具），纯逻辑、可对拍。
//   · RealScheduler：宿主真实定时器的包装，定时器由 ITimerHost 注入（Unity / Node 各自实现）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>对局引擎用的定时器接口（scheduler.js 的公共接口）。</summary>
    public interface IMatchScheduler
    {
        double Now();
        object SetTimeout(Action fn, double ms);
        void ClearTimeout(object handle);
        object SetInterval(Action fn, double ms);
        void ClearInterval(object handle);
        /// <summary>`virtual` 标志。</summary>
        bool Virtual { get; }
        /// <summary>`instant` 标志：战斗同步跑完。</summary>
        bool Instant { get; }
        void Dispose();
    }

    /// <summary>宿主定时器（RealScheduler 用；Node 的 setTimeout / Unity 的协程或 Mono 计时器各自实现）。</summary>
    public interface ITimerHost
    {
        object SetTimeout(Action fn, double ms);
        void ClearTimeout(object handle);
        object SetInterval(Action fn, double ms);
        void ClearInterval(object handle);
        /// <summary>毫秒时间戳。</summary>
        double Now();
    }

    public static class SchedulerLimits
    {
        public const double MAX_DELAY = 2147483647.0;   // 2^31 − 1

        /// <summary>`clampDelay`：非有限值或 ≤ 0 → 0，否则 min(MAX_DELAY, n)。</summary>
        public static double ClampDelay(double ms)
        {
            if (double.IsNaN(ms) || double.IsInfinity(ms) || ms <= 0) return 0;
            return Math.Min(MAX_DELAY, ms);
        }
    }

    /// <summary>生产用：真实墙钟定时器（`unref` 由宿主决定）。</summary>
    public sealed class RealScheduler : IMatchScheduler
    {
        readonly ITimerHost _host;
        readonly Action<Exception> _onError;
        readonly HashSet<object> _timeouts = new HashSet<object>();
        readonly HashSet<object> _intervals = new HashSet<object>();
        public bool disposed;
        public bool Virtual => false;
        public bool Instant => false;

        public RealScheduler(ITimerHost host, Action<Exception> onError = null)
        {
            _host = host;
            _onError = onError;
        }

        public double Now()
        {
            try
            {
                var n = _host.Now();
                return n == 0 ? 0 : n;   // Number(now) || Date.now()：0 也走宿主（宿主给的就是时钟）
            }
            catch { return 0; }
        }

        Action Wrap(Action fn) => () =>
        {
            try { fn(); }
            catch (Exception e)
            {
                if (_onError != null) _onError(e);
                else Console.Error.WriteLine("[scheduler] callback threw " + e.Message);
            }
        };

        public object SetTimeout(Action fn, double ms)
        {
            if (disposed || fn == null) return null;
            var h = _host.SetTimeout(Wrap(fn), SchedulerLimits.ClampDelay(ms));
            _timeouts.Add(h);
            return h;
        }

        public void ClearTimeout(object handle)
        {
            if (handle == null) return;
            _host.ClearTimeout(handle);
            _timeouts.Remove(handle);
        }

        public object SetInterval(Action fn, double ms)
        {
            if (disposed || fn == null) return null;
            var h = _host.SetInterval(Wrap(fn), Math.Max(1, SchedulerLimits.ClampDelay(ms)));
            _intervals.Add(h);
            return h;
        }

        public void ClearInterval(object handle)
        {
            if (handle == null) return;
            _host.ClearInterval(handle);
            _intervals.Remove(handle);
        }

        public void Dispose()
        {
            disposed = true;
            foreach (var h in _timeouts) _host.ClearTimeout(h);
            foreach (var h in _intervals) _host.ClearInterval(h);
            _timeouts.Clear();
            _intervals.Clear();
        }
    }

    /// <summary>虚拟时钟 + 定时器队列（测试 / 工具；`instant` 默认 true）。</summary>
    public sealed class VirtualScheduler : IMatchScheduler
    {
        public sealed class Timer
        {
            public int id, seq;
            public double at, every;
            public Action fn;
            public bool cancelled;
        }

        public bool Virtual => true;
        public bool instant;
        bool IMatchScheduler.Instant => instant;
        public double t;
        int _seq;
        readonly List<Timer> _q = new List<Timer>();
        readonly Action<Exception> _onError;
        public bool disposed;
        /// <summary>已执行的回调数（诊断）。</summary>
        public int executed;
        /// <summary>回调抛出的异常（测试断言它为空）。</summary>
        public readonly List<Exception> errors = new List<Exception>();

        public VirtualScheduler(double start = 1700000000000.0, bool instantCombat = true, Action<Exception> onError = null)
        {
            instant = instantCombat;
            t = start;
            _onError = onError;
        }

        public double Now() => t;

        Timer Push(Action fn, double ms, double every)
        {
            if (disposed || fn == null) return null;
            var e = new Timer { id = ++_seq, at = t + SchedulerLimits.ClampDelay(ms), seq = _seq, fn = fn, every = every };
            Insert(e);
            return e;
        }

        void Insert(Timer e)
        {
            int lo = 0, hi = _q.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                var o = _q[mid];
                if (o.at < e.at || (o.at == e.at && o.seq < e.seq)) lo = mid + 1;
                else hi = mid;
            }
            _q.Insert(lo, e);
        }

        public object SetTimeout(Action fn, double ms) => Push(fn, ms, 0);
        public void ClearTimeout(object handle) { if (handle is Timer e) e.cancelled = true; }
        public object SetInterval(Action fn, double ms)
        {
            double k = Math.Max(1, SchedulerLimits.ClampDelay(ms));
            return Push(fn, k, k);
        }
        public void ClearInterval(object handle) { if (handle is Timer e) e.cancelled = true; }

        /// <summary>还活着的（未取消）回调数。</summary>
        public int Pending()
        {
            int n = 0;
            foreach (var e in _q) if (!e.cancelled) n++;
            return n;
        }

        /// <summary>下一个活回调的时间；没有返回 null。</summary>
        public double? NextAt()
        {
            while (_q.Count > 0 && _q[0].cancelled) _q.RemoveAt(0);
            return _q.Count > 0 ? _q[0].at : (double?)null;
        }

        /// <summary>跑最早的回调（时钟推进到它）；队列空返回 false。</summary>
        public bool RunNext()
        {
            while (_q.Count > 0 && _q[0].cancelled) _q.RemoveAt(0);
            if (_q.Count == 0) return false;
            var e = _q[0];
            _q.RemoveAt(0);
            if (e.at > t) t = e.at;
            if (e.every > 0)
            {
                // 先重新排上，回调里可以清掉自己
                e.at = t + e.every;
                e.seq = ++_seq;
                Insert(e);
            }
            executed++;
            try { e.fn(); }
            catch (Exception err)
            {
                errors.Add(err);
                if (_onError != null) _onError(err);
                else Console.Error.WriteLine("[virtual scheduler] callback threw " + err.Message);
            }
            return true;
        }

        /// <summary>把时钟推进 `ms`，按顺序跑所有到期的回调。</summary>
        public void Advance(double ms)
        {
            double target = t + Math.Max(0, double.IsNaN(ms) ? 0 : ms);
            for (;;)
            {
                var at = NextAt();
                if (at == null || at > target) break;
                RunNext();
            }
            if (target > t) t = target;
        }

        /// <summary>跑到 `pred()` 为真（每次回调前检查）/ 队列空 / 到上限；返回判定是否成立。</summary>
        public bool RunUntil(Func<bool> pred, double maxSteps = 1e7, double maxTime = double.PositiveInfinity)
        {
            double limitT = t + maxTime;
            for (int i = 0; i < maxSteps; i++)
            {
                if (pred()) return true;
                var at = NextAt();
                if (at == null || at > limitT) return pred();
                RunNext();
            }
            return pred();
        }

        /// <summary>跑到队列空（或 maxSteps）；返回跑掉的回调数。</summary>
        public int RunAll(double maxSteps = 1e7)
        {
            int n = 0;
            while (n < maxSteps && RunNext()) n++;
            return n;
        }

        public void Dispose()
        {
            disposed = true;
            foreach (var e in _q) e.cancelled = true;
            _q.Clear();
        }
    }
}
