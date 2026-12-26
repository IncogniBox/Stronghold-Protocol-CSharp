// Stronghold.Sim / Toasts.cs
//
// 逐行移植自 public/js/ui/toasts.js 的 toast 存储：合并重复提示（×N）、栈上限 4、离开动画 200ms。
// 时钟与定时器由宿主注入（JS 用 Date.now / setTimeout / clearTimeout），监听器异常被吞掉。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class ToastStore
    {
        public static readonly string[] TOAST_KINDS = { "info", "success", "warn", "error" };
        public const int MAX_TOASTS = 4;
        public const double MERGE_WINDOW_MS = 2500;
        public const double EXIT_MS = 200;
        public static readonly Dictionary<string, double> DEFAULT_MS = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["info"] = 2600, ["success"] = 2400, ["warn"] = 3200, ["error"] = 3600,
        };

        public sealed class Toast
        {
            public double Id;
            public string Text;
            public string Kind;
            public double Count;
            public double At;
            public double Ttl;
            public bool Leaving;
        }

        readonly List<Toast> toasts = new List<Toast>();
        readonly List<Action<List<Toast>>> listeners = new List<Action<List<Toast>>>();
        readonly Dictionary<double, object> timers = new Dictionary<double, object>();
        double seq;

        /// <summary>`Date.now()`。</summary>
        public Func<double> Now = () => 0;
        /// <summary>`setTimeout`：返回 token，回调到点由宿主调用。</summary>
        public Func<double, Action, object> SetTimer = (ms, cb) => null;
        /// <summary>`clearTimeout`。</summary>
        public Action<object> ClearTimer = token => { };

        public IReadOnlyList<Toast> Toasts => toasts;

        public void AddListener(Action<List<Toast>> fn) => listeners.Add(fn);
        public void RemoveListener(Action<List<Toast>> fn) => listeners.Remove(fn);

        void Emit()
        {
            foreach (var fn in listeners.ToArray())
            {
                try { fn(toasts); } catch { /* 监听器自己的错 */ }
            }
        }

        void Schedule(Toast t)
        {
            if (timers.TryGetValue(t.Id, out var old)) ClearTimer(old);
            double id = t.Id;
            timers[id] = SetTimer(t.Ttl, () => Dismiss(id));
        }

        /// <summary>弹一条提示；空文本返回 -1，同文同类的近期提示合并成 ×N。</summary>
        public double Show(string text, string kind = "info", double ttlOpt = double.NaN)
        {
            string k = Array.IndexOf(TOAST_KINDS, kind) >= 0 ? kind : "info";
            string raw = text ?? "";
            string msg = raw.Substring(0, Math.Min(200, raw.Length)).Trim();
            if (msg.Length == 0) return -1;
            double now = Now();
            double ttl = !double.IsNaN(ttlOpt) && !double.IsInfinity(ttlOpt) && ttlOpt > 0 ? ttlOpt : DEFAULT_MS[k];
            var same = toasts.Find(t => !t.Leaving && t.Text == msg && t.Kind == k && now - t.At < MERGE_WINDOW_MS + t.Ttl);
            if (same != null)
            {
                foreach (var t in toasts)
                {
                    if (t != same) continue;
                    t.Count += 1;
                    t.At = now;
                    t.Ttl = ttl;
                }
                Schedule(same);
                Emit();
                return same.Id;
            }
            var nt = new Toast { Id = ++seq, Text = msg, Kind = k, Count = 1, At = now, Ttl = ttl, Leaving = false };
            toasts.Add(nt);
            while (toasts.Count > MAX_TOASTS)
            {
                var old = toasts[0];
                if (timers.TryGetValue(old.Id, out var tok)) { ClearTimer(tok); timers.Remove(old.Id); }
                toasts.RemoveAt(0);
            }
            Schedule(nt);
            Emit();
            return nt.Id;
        }

        /// <summary>收起一条提示：先播离开动画，200ms 后移除。</summary>
        public void Dismiss(double id)
        {
            var t = toasts.Find(x => x.Id == id);
            if (t == null) return;
            if (timers.TryGetValue(id, out var tok)) ClearTimer(tok);
            if (t.Leaving) return;
            t.Leaving = true;
            Emit();
            timers[id] = SetTimer(EXIT_MS, () =>
            {
                timers.Remove(id);
                toasts.RemoveAll(x => x.Id == id);
                Emit();
            });
        }

        /// <summary>快照（对拍 / 宿主渲染用）。</summary>
        public List<Dictionary<string, object>> Snapshot()
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var t in toasts)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = t.Id, ["text"] = t.Text, ["kind"] = t.Kind, ["count"] = t.Count,
                    ["at"] = t.At, ["ttl"] = t.Ttl, ["leaving"] = t.Leaving,
                });
            return outp;
        }
    }
}
