// Stronghold.Sim / Sdk.cs
//
// 逐行移植自原工程 shared/plugins/sdk.js 的**常量面**：模块 id 与 createSDK(plugin) 交给插件的成员名。
// createSDK 本体绑定 JS 脚本域（把 JS 函数/对象交给 Extensions），属于宿主运行期装配，不在数据面移植范围内。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Sdk
    {
        /// <summary>插件的代码 import 的模块 id（冻结的 API 表，docs/PLUGIN-API.md）。</summary>
        public const string SDK_ID = "sp:sdk@1";

        /// <summary>createSDK(plugin) 作为 sp 交给插件 setup 的东西 —— 每项都是冻结 API 表的一行。</summary>
        public static readonly List<object> SDK_MEMBERS = new List<object>
        {
            "constants", "content.register", "dir", "enemies.register", "kit", "kits.register", "log",
            "math", "meta.register", "settings", "targeting",
        };
    }
}
