// Stronghold.Sim / Render/FramePacer.cs
//
// 逐行移植自原工程 public/js/render/framePacer.js：决定「这一次动画帧回调要不要出一张画面」。
// 输入是回调时间戳（毫秒），输出是该画面的帧间隔 dt（第一张为 0），不出画面时为 null。
// 纯逻辑（无 PIXI / Unity 依赖），因此可以和 JS 逐位对拍。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class FramePacer
    {
        /// <summary>中位数取样环长度。</summary>
        const int RING = 21;
        /// <summary>小于它的间隔不算显示器周期（回调被调用两次 / 零间隔）。</summary>
        const double MIN_INTERVAL = 1;
        /// <summary>大于它的间隔是卡顿或后台标签页，不是显示器周期。</summary>
        const double MAX_INTERVAL = 100;
        /// <summary>样本不足时不知道显示器周期：每次回调都画。</summary>
        const int SAMPLE_MIN = 5;
        /// <summary>r 距整数多近算「目标帧率整除显示器帧率」。</summary>
        const double NEAR = 0.06;
        /// <summary>r 不大于它：显示器不比目标快，每次回调都画。</summary>
        const double NOT_FASTER = 1.06;
        /// <summary>距上一张画面超过这么多个目标间隔：卡顿 / 重新开始，而不是节奏。</summary>
        const double STALL_INTERVALS = 3;

        readonly List<double> _ints = new List<double>();
        double? _ts;
        double? _pictureTs;
        double _next;

        public double targetFps { get; private set; }
        double _interval;

        /// <param name="targetFps">30 / 60 / 120，0 表示跟随屏幕（每次回调都画）。</param>
        public FramePacer(double targetFps = 60)
        {
            SetTarget(targetFps);
        }

        /// <summary>设置目标帧率（0 或非正数 = 跟随屏幕）。</summary>
        public void SetTarget(double fps)
        {
            targetFps = !double.IsNaN(fps) && !double.IsInfinity(fps) && fps > 0 ? fps : 0;
            _interval = targetFps > 0 ? 1000.0 / targetFps : 0;
        }

        /// <summary>
        /// 一次动画帧回调：记录时间戳并决定是否出画面。
        /// </summary>
        /// <returns>画面的帧时间（毫秒；第一张为 0），不出画面时为 null。</returns>
        public double? Frame(double ts)
        {
            double? prev = _ts;
            _ts = ts;
            if (prev.HasValue)
            {
                double gap = ts - prev.Value;
                if (gap >= MIN_INTERVAL && gap <= MAX_INTERVAL)
                {
                    _ints.Add(gap);
                    if (_ints.Count > RING) _ints.RemoveAt(0);
                }
            }
            if (_interval == 0) return Show(ts);                                     // 跟随屏幕
            if (_pictureTs == null || ts - _pictureTs.Value > STALL_INTERVALS * _interval)
            {
                _next = ts + _interval;                                             // 第一张 / 卡顿：重新起节奏
                return Show(ts);
            }
            double P = Period();
            if (P == 0) return Show(ts);                                            // 还不知道显示器周期
            double r = _interval / P;
            if (r <= NOT_FASTER) return Show(ts);                                   // 显示器不比目标快
            if (Math.Abs(r - Math.Round(r)) <= NEAR)                                // 目标帧率整除显示器帧率
                return ts - _pictureTs.Value >= (Math.Round(r) - 0.5) * P ? Show(ts) : (double?)null;
            double tau = Math.Min(P, _interval) / 2;                                // 60 在 144Hz 之类
            if (ts < _next - tau) return null;
            double? dt = Show(ts);
            _next = Math.Max(_next + _interval, ts + _interval - tau);
            return dt;
        }

        /// <summary>显示器自身周期：已记录间隔的中位数；样本不足时返回 0。</summary>
        double Period()
        {
            int n = _ints.Count;
            if (n < SAMPLE_MIN) return 0;
            var a = new List<double>(_ints);
            a.Sort();
            int m = n >> 1;
            return (n & 1) == 1 ? a[m] : (a[m - 1] + a[m]) / 2;
        }

        /// <summary>把 ts 记为一张画面并返回帧间隔。</summary>
        double Show(double ts)
        {
            double dt = _pictureTs == null ? 0 : ts - _pictureTs.Value;
            _pictureTs = ts;
            return dt;
        }
    }
}
