// Stronghold.Sim / ResumeMatch.cs
//
// 逐行移植自 ui/resumeMatch.js 的判定与恢复步骤：有可恢复的对局才画按钮；成功后依次
// 标记已进入、写 store、关连接、改名字、重连。网络与 store 由宿主注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ResumeMatch
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>提示文案（服务器重启 / 对局过期 / 被别的窗口占用）。</summary>
        public const string FAIL_TEXT = "此对局仍在其他窗口中，或当前浏览器无法安全恢复。请关闭原窗口后重试。";

        /// <summary>`items.length`：有可恢复的对局才画入口。</summary>
        public static bool Visible(object items)
            => items is List<object> list && list.Count > 0;

        /// <summary>对话框的关闭门：`!busy`。</summary>
        public static bool CanClose(bool busy) => !busy;

        /// <summary>
        /// 恢复成功后的动作序列（按源码顺序）：先 `identity.setEntered(true)` + store 的 session.entered，
        /// 再 `net.close()` → `net.setName(item.name)` → `net.connect()`。返回 `[(op, value)...]`。
        /// </summary>
        public static List<object> ResumeSteps(object item)
        {
            var name = Get(item, "name");
            return new List<object>
            {
                new List<object> { "entered", true },
                new List<object> { "patchSession", true },
                new List<object> { "close", null },
                new List<object> { "setName", name },
                new List<object> { "connect", null },
            };
        }

        /// <summary>兜底名字：列表里 `item.name || t('博士')` 与 `item.code || '—'` 的拼接。</summary>
        public static string RowLabel(object item)
        {
            object name = Get(item, "name");
            object code = Get(item, "code");
            string n = Json.Truthy(name) ? DataUtils.JsString(name) : "博士";
            string c = Json.Truthy(code) ? DataUtils.JsString(code) : "—";
            return n + " · 同盟 " + c;
        }
    }
}
