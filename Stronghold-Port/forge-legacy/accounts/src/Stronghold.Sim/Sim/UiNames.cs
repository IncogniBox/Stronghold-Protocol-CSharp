// Stronghold.Sim / UiNames.cs
//
// 逐行移植自 public/js/ui/ownerName.js（兼容垫片：本部署不标记服主）与 ui/matchmaking.js
// （未知的排队人数不显示）。两处都只有一条纯判断 / 一次文本拼接，DOM 与渲染留给宿主。
using System;

namespace Stronghold.Sim
{
    public static class UiNames
    {
        /// <summary>本构建不标记任何人为服主（垫片的 `isOwnerName` 恒 false）。</summary>
        public static bool IsOwnerName(object name) => false;

        /// <summary>`decorateOwnerName(element, name)` 的文本部分：`${name ?? ''}`。</summary>
        public static string DecorateOwnerName(object name) => DecorateOwnerName(name, "");

        /// <summary>
        /// `decorateOwnerName(element, name, suffix)` 的文本：`${name ?? ''}${suffix}`。
        /// name 为 null / undefined 时是空串；suffix 为 null 时按模板字符串是 "null"（省略才是空串）。
        /// </summary>
        public static string DecorateOwnerName(object name, object suffix)
        {
            string n = name == null ? "" : (name is string ns ? ns : DataUtils.JsString(name));
            string s = suffix == null ? "null" : (suffix is string ss ? ss : DataUtils.JsString(suffix));
            return n + s;
        }

        /// <summary>
        /// `MatchmakingCount` 是否画出来：人数必须是安全整数且 ≥ 0（未知 / 负数 / 非整数都不显示）。
        /// </summary>
        public static bool MatchmakingVisible(object count)
        {
            if (!(count is double d)) return false;
            if (double.IsNaN(d) || double.IsInfinity(d)) return false;
            if (Math.Floor(d) != d) return false;
            if (Math.Abs(d) > 9007199254740991) return false;
            return d >= 0;
        }
    }
}
