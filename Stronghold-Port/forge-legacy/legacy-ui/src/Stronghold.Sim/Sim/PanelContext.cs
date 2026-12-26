// Stronghold.Sim / PanelContext.cs
//
// 逐行移植自 public/js/ui/extensions.js `panelContext(rec, host, hostKey, extra)`（852–1639 行）的**装配**部分：
//   * 固定十二格：`id` / `pack` / `slot` / `order` / `gate` / `host` / `hostKey` / `session` / `net` / `data` / `log`；
//   * 普通面板补 `battle`，整屏补 `screen` / `actions` / `ui` 三面显式门面（整屏**没有** battle —— 它能替换对局屏，
//     给它战斗读数就是让它同时握住「怎么画」与「算出来是什么」）；
//   * 两种都补 `me`（只读会话态）与 `cloud`（闭白名单偏好口）；
//   * `extra` 最后展开：组件级改写（DESIGN §28.19）靠它加 `component` / `props`，形状与面板同一份。
// 各门面本身由已移植的纯层构造（PanelSessionWrites / PanelSessionSend / PanelReads / PanelDataCloud /
// PanelScreenActions），这里只决定**哪些格存在、以什么次序出现**。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>装配一份面板注入面所需的零件（门面对象由宿主按已移植的纯层建好）。</summary>
    public sealed class PanelContextParts
    {
        public Dictionary<string, object> Rec;
        public object Host;
        public object HostKey;
        public object Session;
        public object Net;
        public object Data;
        public object Log;
        public object Me;
        public object Cloud;
        public object Battle;
        public object Screen;
        public object Actions;
        public object Ui;
        /// <summary>组件级改写那两个格（`component` / `props`），没有时 null。</summary>
        public Dictionary<string, object> Extra;
    }

    public static class PanelContext
    {
        /// <summary>两种模块共有的格子（次序即 JS 对象的插入次序）。</summary>
        public static readonly List<string> BASE_KEYS = new List<string>
        {
            "id", "pack", "slot", "order", "gate", "host", "hostKey", "session", "net", "data", "log",
        };

        /// <summary>`panelContext(...)`。返回的字典保持 JS 的键次序。</summary>
        public static Dictionary<string, object> Build(PanelContextParts parts)
        {
            var rec = parts != null ? parts.Rec : null;
            bool isScreen = Str(rec, "kind") == "screen";
            var ctx = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = Get(rec, "id"),
                ["pack"] = Get(rec, "pack"),
                ["slot"] = Get(rec, "slot"),
                ["order"] = Get(rec, "order"),
                ["gate"] = Get(rec, "gate"),
                ["host"] = parts != null ? parts.Host : null,
                ["hostKey"] = parts != null ? parts.HostKey : null,
                ["session"] = parts != null ? parts.Session : null,
                ["net"] = parts != null ? parts.Net : null,
                ["data"] = parts != null ? parts.Data : null,
                ["log"] = parts != null ? parts.Log : null,
            };
            if (isScreen)
            {
                ctx["screen"] = parts.Screen;
                ctx["actions"] = parts.Actions;
                ctx["ui"] = parts.Ui;
            }
            else
            {
                ctx["battle"] = parts != null ? parts.Battle : null;
            }
            ctx["me"] = parts != null ? parts.Me : null;
            ctx["cloud"] = parts != null ? parts.Cloud : null;
            if (parts != null && parts.Extra != null)
                foreach (var kv in parts.Extra) ctx[kv.Key] = kv.Value;
            return ctx;
        }

        /// <summary>`Object.entries(ctx)`：键序 + 值（对拍用）。</summary>
        public static List<object> Entries(Dictionary<string, object> ctx)
        {
            var list = new List<object>();
            if (ctx == null) return list;
            foreach (var kv in ctx) list.Add(new List<object> { kv.Key, kv.Value });
            return list;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : null;
    }
}
