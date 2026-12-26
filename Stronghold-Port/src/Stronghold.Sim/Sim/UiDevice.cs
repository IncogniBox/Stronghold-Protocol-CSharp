// Stronghold.Sim / UiDevice.cs
//
// 逐行移植自 public/js/ui/device.js 的纯部分：`screenLandscape`（屏幕是否横屏，未知给 null）、
// `detectFeatures`（这台设备的特性面）、`featureClasses`（<html> 上的类）与 `reducedMotion`。
// 浏览器窗口由宿主提供的 DeviceWindow 面描述，这里不碰 DOM。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>`win` 的纯数据面（matchMedia 用委托，其余是检测结果）。</summary>
    public sealed class DeviceWindow
    {
        /// <summary>`screen.orientation.type`（没有就 null）。</summary>
        public string screenOrientationType;
        /// <summary>`window.orientation`（缺失是 null；存在时按数处理）。</summary>
        public object orientation;
        /// <summary>`win.matchMedia(q)?.matches`。</summary>
        public Func<string, bool> matchMedia;
        public double maxTouchPoints;
        /// <summary>`'ontouchstart' in win`。</summary>
        public bool hasTouchStart;
        public bool fullscreenEnabled;
        public bool hasRequestFullscreen;
        /// <summary>`HTMLScriptElement.supports('importmap') === true`。</summary>
        public bool supportsImportMap;
        public bool navigatorStandalone;
        public bool hasBroadcastChannel, hasPointerEvent, hasGestureEvent, hasVisualViewport;
    }

    public static class UiDevice
    {
        /// <summary>按住这么久不动 = 详情（contextmenu）。</summary>
        public const double LONG_PRESS_MS = 520;

        /// <summary>按住容差（像素）。</summary>
        public const double LONG_PRESS_SLOP = 10;

        static bool Mq(DeviceWindow win, string q)
        {
            try { return win?.matchMedia != null && win.matchMedia(q); } catch { return false; }
        }

        /// <summary>屏幕（不是视口）是否横屏；未知 null。</summary>
        public static bool? ScreenLandscape(DeviceWindow win)
        {
            string t = win?.screenOrientationType;
            if (!string.IsNullOrEmpty(t)) return t.StartsWith("landscape", StringComparison.Ordinal);
            object o = win?.orientation;
            if (o != null)
            {
                double n = TestDock.JsNumber(o);
                if (!double.IsNaN(n) && !double.IsInfinity(n)) return Math.Abs(n) == 90;
            }
            return null;
        }

        /// <summary>这台浏览器 / 设备的特性面。</summary>
        public static Dictionary<string, object> DetectFeatures(DeviceWindow win)
        {
            win = win ?? new DeviceWindow();
            double touchPoints = win.maxTouchPoints;      // Number(nav.maxTouchPoints) || 0
            if (double.IsNaN(touchPoints)) touchPoints = 0;
            bool coarse = Mq(win, "(any-pointer: coarse)") || Mq(win, "(pointer: coarse)");
            bool fine = Mq(win, "(any-pointer: fine)");
            bool hover = Mq(win, "(any-hover: hover)") || Mq(win, "(hover: hover)");
            bool fsEnabled = win.fullscreenEnabled && win.hasRequestFullscreen;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["touch"] = touchPoints > 0 || coarse || win.hasTouchStart,
                ["coarse"] = coarse,
                ["fine"] = fine,
                ["hover"] = hover,
                ["fullscreen"] = fsEnabled,
                ["standalone"] = Mq(win, "(display-mode: standalone)") || Mq(win, "(display-mode: fullscreen)")
                    || win.navigatorStandalone,
                ["reducedMotion"] = Mq(win, "(prefers-reduced-motion: reduce)"),
                ["screenLandscape"] = ScreenLandscape(win),
                ["importMaps"] = win.supportsImportMap,
                ["broadcastChannel"] = win.hasBroadcastChannel,
                ["pointerEvents"] = win.hasPointerEvent,
                ["gestureEvents"] = win.hasGestureEvent,
                ["visualViewport"] = win.hasVisualViewport,
            };
        }

        /// <summary>installDeviceSupport 写到 <html> 上的类（顺序同原对象）。</summary>
        public static Dictionary<string, object> FeatureClasses(Dictionary<string, object> f)
        {
            bool Get(string k) => Json.Truthy(f != null && f.TryGetValue(k, out var v) ? v : null);
            object sl = f != null && f.TryGetValue("screenLandscape", out var s) ? s : null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sp-touch"] = Get("touch"),
                ["sp-coarse"] = Get("coarse"),
                ["sp-hover"] = Get("hover"),
                ["sp-no-hover"] = !Get("hover"),
                ["sp-fs"] = Get("fullscreen"),
                ["sp-standalone"] = Get("standalone"),
                ["sp-reduced-motion"] = Get("reducedMotion"),
                ["sp-rotatable"] = Get("coarse") && !(sl is bool b && b),
            };
        }

        /// <summary>prefers-reduced-motion: reduce。</summary>
        public static bool ReducedMotion(DeviceWindow win) => Mq(win, "(prefers-reduced-motion: reduce)");
    }
}
