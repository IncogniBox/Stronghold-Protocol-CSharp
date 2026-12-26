// Stronghold.Sim / PanelScreenMount.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `syncActiveScreen` 里**不涉及异步**的两段：
//   * 建整屏宿主 `<div class="mod-screen-host">` —— 三个 data 属性 + 六个固定内联样式（固定定位、全屏、最高
//     z-index、背景、初始隐藏），再挂到 screen 宿主上；造不出元素返回 null（调用方点名 `CLIENT_SCREEN_NO_HOST`）；
//   * 整屏挂载的失败出口 —— 六种阶段各自的拒绝码与文案（都保留原生界面可见）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelScreenMount
    {
        /// <summary>整屏宿主的固定内联样式（顺序与 JS 的 `Object.assign` 一致）。</summary>
        public static readonly List<KeyValuePair<string, string>> HOST_STYLE = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("position", "fixed"),
            new KeyValuePair<string, string>("inset", "0"),
            new KeyValuePair<string, string>("zIndex", "2147483000"),
            new KeyValuePair<string, string>("overflow", "auto"),
            new KeyValuePair<string, string>("background", "var(--screen-background, #080d12)"),
            new KeyValuePair<string, string>("visibility", "hidden"),
        };

        /// <summary>
        /// 造并挂上整屏宿主。返回 null = 造不出元素（宿主不支持 `createElement`）。
        /// </summary>
        public static object CreateHost(IPanelDom dom, object parent, Dictionary<string, object> rec)
        {
            if (dom == null) return null;
            object host = dom.CreateElement("div");
            if (host == null) return null;
            dom.SetProperty(host, "className", "mod-screen-host");
            dom.SetAttribute(host, "data-mod-screen-host", Str(rec, "screenRoute"));
            dom.SetAttribute(host, "data-mod-screen-pack", Str(rec, "pack"));
            dom.SetAttribute(host, "data-mod-screen-id", Str(rec, "id"));
            foreach (var kv in HOST_STYLE) dom.SetStyle(host, kv.Key, kv.Value);
            dom.AppendChild(parent, host);
            return host;
        }

        public sealed class ScreenFailure
        {
            public string Code;
            public string Detail;
        }

        /// <summary>
        /// 整屏挂载的失败出口。`stage` 是 `noHost` / `create` / `style` / `styleHost` / `import` / `noMount` /
        /// `mount`；`url` 与 `message` 只被用到的那几种阶段读取。
        /// </summary>
        public static ScreenFailure Fail(string recKey, string stage, string url = null, string message = null)
        {
            string prefix = "screen \"" + recKey + "\" ";
            switch (stage)
            {
                case "noHost":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_NO_HOST",
                        Detail = prefix + "cannot replace a route because no screen host/root is available",
                    };
                case "create":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_NO_HOST",
                        Detail = prefix + "could not create the full-screen host; native screen remains visible",
                    };
                case "style":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_STYLE_FAILED",
                        Detail = prefix + "could not inject its declared stylesheets; native screen remains visible",
                    };
                case "styleHost":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_STYLE_HOST",
                        Detail = prefix + "cannot install the native-screen fallback style",
                    };
                case "import":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_IMPORT_FAILED",
                        Detail = prefix + "could not import " + (url ?? "") + ": " + (message ?? "") + "; native screen remains visible",
                    };
                case "noMount":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_NO_MOUNT",
                        Detail = prefix + "module must export mountScreen(ctx) or a default function; native screen remains visible",
                    };
                case "mount":
                    return new ScreenFailure
                    {
                        Code = "CLIENT_SCREEN_MOUNT_FAILED",
                        Detail = prefix + "mountScreen(ctx) threw: " + (message ?? "") + "; native screen remains visible",
                    };
                default:
                    return null;
            }
        }

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : null;
    }
}
