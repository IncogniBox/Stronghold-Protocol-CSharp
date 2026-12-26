// Stronghold.Sim / ServerDataStore.cs
//
// 逐行移植自原工程 server/data.js 的**进程级单例**那一半（文件的枚举与解析在 ServerDataLoad，深冻结是 JS 的可变性问题）：
//   * `getData(opts)` —— 第一次调用才装载（此后的选项一律忽略）；装载后把原版数据交给官方上限缓存
//     （`rememberOfficialBounds` ⇒ C# 的 `OfficialBounds.EnsureFrom`）；
//   * `resetData()` —— 丢掉单例并 forget 官方上限（测试 / 热重载）；下一次 `getData` 重新装载；
//   * `setData(data)` —— 把 `data` 直接装成单例（对局宿主的子进程用内容集替换原版文件）。
//     **不** remember 官方上限：插件不能借这个口抬自己的上限，内容集的快照由宿主另装（applyContentBounds）。
// 装载函数由宿主注入（`ServerDataLoad.LoadData` + 解析器 + 工坊覆盖层）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ServerDataStore
    {
        static Dictionary<string, object> _singleton;

        /// <summary>当前单例（未装载时 null）；宿主只读。</summary>
        public static Dictionary<string, object> Data => _singleton;

        /// <summary>`getData(opts)`：只在单例为空时调用 `load`；装载后 remember 官方上限一次。</summary>
        public static Dictionary<string, object> GetData(Func<Dictionary<string, object>> load)
        {
            if (_singleton == null)
            {
                _singleton = load != null ? load() : null;
                if (_singleton != null) OfficialBounds.EnsureFrom(_singleton);
            }
            return _singleton;
        }

        /// <summary>`resetData()`：单例与官方上限缓存一起丢掉。</summary>
        public static void Reset()
        {
            _singleton = null;
            OfficialBounds.Forget();
        }

        /// <summary>`setData(data)`：非「对象」即抛（消息与原版 TypeError 一致）；**不** remember 官方上限。</summary>
        public static Dictionary<string, object> SetData(object data)
        {
            if (!(data is Dictionary<string, object> d))
                throw new ArgumentException("setData: a data object { <file>: record map } is required");
            _singleton = d;
            return _singleton;
        }
    }
}
