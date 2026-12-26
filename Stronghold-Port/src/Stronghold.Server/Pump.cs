using System.Collections.Concurrent;

namespace Stronghold.Server
{
    /// <summary>
    /// One serial worker for every match timer on this process (the JS engine ran on a single event loop;
    /// this preserves that: timer callbacks never run concurrently with each other).
    /// </summary>
    internal sealed class Pump
    {
        readonly BlockingCollection<Action> _queue = new();

        public Pump()
        {
            var thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = "stronghold-match-pump",
            };
            thread.Start();
        }

        public void Post(Action action)
        {
            if (action == null) return;
            try { _queue.Add(action); }
            catch (InvalidOperationException) { /* shutting down */ }
        }

        void Loop()
        {
            foreach (var action in _queue.GetConsumingEnumerable())
            {
                try { action(); }
                catch (Exception e)
                {
                    Console.Error.WriteLine("[pump] " + e);
                }
            }
        }
    }

    /// <summary>
    /// `IMatchScheduler` for a real server: wall clock + System.Threading.Timer that posts to the pump and runs
    /// the callback under the room gate (the same gate every incoming `g.*` is handled under).
    /// </summary>
    internal sealed class PumpScheduler : Stronghold.Sim.IMatchScheduler
    {
        sealed class Handle
        {
            public bool Cancelled;
            public Timer Timer;
        }

        readonly object _gate;
        readonly Pump _pump;
        readonly List<Handle> _handles = new();
        bool _disposed;

        public PumpScheduler(object gate, Pump pump)
        {
            _gate = gate;
            _pump = pump;
        }

        public bool Virtual => false;
        public bool Instant => false;

        public double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public object SetTimeout(Action fn, double ms)
        {
            if (_disposed || fn == null) return null;
            var handle = new Handle();
            int delay = (int)Math.Clamp(double.IsFinite(ms) ? ms : 0, 0, int.MaxValue);
            handle.Timer = new Timer(_ => Fire(handle, fn), null, delay, Timeout.Infinite);
            lock (_handles) _handles.Add(handle);
            return handle;
        }

        public object SetInterval(Action fn, double ms)
        {
            if (_disposed || fn == null) return null;
            var handle = new Handle();
            int period = (int)Math.Clamp(double.IsFinite(ms) ? ms : 1, 1, int.MaxValue);
            handle.Timer = new Timer(_ => Fire(handle, fn), null, period, period);
            lock (_handles) _handles.Add(handle);
            return handle;
        }

        void Fire(Handle handle, Action fn)
        {
            _pump.Post(() =>
            {
                lock (_gate)
                {
                    if (handle.Cancelled || _disposed) return;
                    if (handle.Cancelled || _disposed) return;
                    try { fn(); }
                    catch (Exception e) { Console.Error.WriteLine("[match-timer] " + e); }
                }
            });
        }

        public void ClearTimeout(object handle)
        {
            if (handle is not Handle h) return;
            h.Cancelled = true;
            try { h.Timer?.Dispose(); } catch { /* ignore */ }
            lock (_handles) _handles.Remove(h);
        }

        public void ClearInterval(object handle) => ClearTimeout(handle);

        public void Dispose()
        {
            _disposed = true;
            Handle[] all;
            lock (_handles)
            {
                all = _handles.ToArray();
                _handles.Clear();
            }
            foreach (var h in all)
            {
                h.Cancelled = true;
                try { h.Timer?.Dispose(); } catch { /* ignore */ }
            }
        }
    }
}
