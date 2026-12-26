// Stronghold.Sim / VfxAvailable.cs
//
// 逐行移植自 public/js/render/vfx/available.js（官方特效清单）：0.4 只有一份 `data/local-fx.json`，
// 页面级只取一次（结果含 null 也缓存）。
//   * `HasPrefabs(groups)` —— 一个文件表分组里是否点名了效果 prefab（`fx/prefabs` 是非空对象）；
//   * `ListHasEffects(list)` —— `{ groups }` 命中即可；
//   * `AvailableFrom` —— 清单或本地美术清单任一有特效即可；
//   * `FxListState` —— 单例语义：`Reset` 丢缓存；`LoadFxList(read)` 只读一次。
// 取数据（fetch）由宿主注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class VfxAvailable
    {
        public const string FX_LIST_URL = "/data/local-fx.json";

        static object Get(object d, string k)
            => d is Dictionary<string, object> m && m.TryGetValue(k, out var v) ? v : null;

        /// <summary>`hasPrefabs(groups)`：`fx/prefabs` 是非空对象。</summary>
        public static bool HasPrefabs(object groups)
            => Get(groups, "fx/prefabs") is Dictionary<string, object> g && g.Count > 0;

        /// <summary>`listHasEffects(list)`：0.4 只认单表视图（不再有 sources）。</summary>
        public static bool ListHasEffects(object list) => HasPrefabs(Get(list, "groups"));

        /// <summary>`fxAvailable` 的布尔部分：清单或本地美术清单任一有特效。</summary>
        public static bool AvailableFrom(object list, object local)
            => ListHasEffects(list) || ListHasEffects(local);

        /// <summary>页面级清单状态的语义（fetch 由 `read` 注入；同步返回解析结果或 null）。</summary>
        public sealed class FxListState
        {
            object _cached;
            bool _loaded;

            /// <summary>`resetFxList()`：丢掉缓存，下一次 `LoadFxList` 重新读取。</summary>
            public void Reset()
            {
                _cached = null;
                _loaded = false;
            }

            /// <summary>`loadFxList(read)`：只读一次（结果含 null 也缓存）。</summary>
            public object LoadFxList(Func<string, object> read)
            {
                if (_loaded) return _cached;
                object j = read != null ? read(FX_LIST_URL) : null;
                _cached = j is Dictionary<string, object> ? j : null;
                _loaded = true;
                return _cached;
            }
        }
    }
}
