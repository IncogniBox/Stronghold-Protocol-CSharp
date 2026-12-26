// Stronghold.Sim / PanelDataCloud.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `panelContext` 里两格门面：
//   * `ctx.data.get(name)` / `ctx.data.tables()` —— 只读数据表：没声明的表点名拒绝（整次调用），
//     同一个包多次读到的是**同一份**冻结深拷贝（按表名缓存；原始值第一次读时就定下）；
//   * `ctx.cloud.read()` / `ctx.cloud.apply(patch)` —— 云配置面：没注入 / 抛错 / 返回值不成形时点名
//     `CLIENT_CLOUD_UNAVAILABLE`，不抛、不编造。
// data 层 / 云配置面都以委托注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelDataCloud
    {
        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        /// <summary>
        /// `ctx.data.get(name)`：非字符串 / 空名 → null（不点名）；没在 `rec.data` 里声明 → `CLIENT_DATA_UNDECLARED`；
        /// 否则返回该表**冻结深拷贝**（首次读时造一次，之后共享；原始值 undefined / null 都记成 null）。
        /// </summary>
        public static object DataGet(string recKey, string recId, bool isScreen, List<object> declared, object name,
            Func<string, object> dataGet, Dictionary<string, object> cache, List<object> rejected)
        {
            if (!(name is string table) || table.Length == 0) return null;
            bool found = false;
            if (declared != null)
                foreach (var d in declared)
                    if (d is string ds && ds == table) { found = true; break; }
            if (!found)
            {
                var names = new List<string>();
                if (declared != null)
                    foreach (var d in declared) names.Add(DataUtils.JsString(d));
                string declaredText = names.Count > 0 ? string.Join(", ", names) : "none";
                Refuse(rejected, "CLIENT_DATA_UNDECLARED",
                    "panel \"" + recKey + "\" reads the data table \"" + table + "\" without declaring it — add it to " +
                    (isScreen ? "client.screens" : "client.panels") + "[\"" + recId + "\"].data (declared: " + declaredText + ")");
                return null;
            }
            if (cache == null || !cache.ContainsKey(table))
            {
                object raw = null;
                try { raw = dataGet != null ? dataGet(table) : null; } catch { raw = null; }
                object snap = raw == null || IsUndefined(raw) ? null : UiPanelDecls.ReadonlySnapshot(raw);
                if (cache != null) cache[table] = snap;
                else return snap;
            }
            return cache[table];
        }

        /// <summary>`ctx.data.tables()`：这个面板声明过、可以读的表名（副本）。</summary>
        public static List<object> DataTables(List<object> declared)
            => declared == null ? new List<object>() : new List<object>(declared);

        /// <summary>
        /// `ctx.cloud.read()`：没有注入面 / 注入面抛错 → `CLIENT_CLOUD_UNAVAILABLE` + null；
        /// 返回值不是对象（数组也算对象）→ null（不点名）。
        /// </summary>
        public static object CloudRead(string recKey, bool hasSurface, Func<object> read, List<object> rejected)
        {
            if (!hasSurface)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_CLOUD_UNAVAILABLE,
                    "panel \"" + recKey + "\" cloud.read() — this page injected no cloud preference surface, so the reading is null instead of invented (main.js passes `cloud: { read, apply }`; a Node harness or a minimal host passes nothing)");
                return null;
            }
            object snap;
            try { snap = read != null ? read() : null; }
            catch (Exception err)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_CLOUD_UNAVAILABLE,
                    "panel \"" + recKey + "\" cloud.read() — the injected cloud preference surface threw: " + err.Message + " (nothing is invented here)");
                return null;
            }
            if (snap is Dictionary<string, object> || snap is List<object>) return snap;
            return null;
        }

        /// <summary>
        /// `ctx.cloud.apply(patch)`：没有注入面 / 抛错 → `CLIENT_CLOUD_UNAVAILABLE` + false；返回值原样交回
        /// （`{ applied, reload }` 或 false，判据在 cloudPrefs 那一侧）。
        /// </summary>
        public static object CloudApply(string recKey, bool hasSurface, Func<object, Action<string, string>, object> apply,
            object patch, List<object> rejected)
        {
            if (!hasSurface)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_CLOUD_UNAVAILABLE,
                    "panel \"" + recKey + "\" cloud.apply(...) — this page injected no cloud preference surface, so the write is refused by name instead of silently doing nothing");
                return false;
            }
            try { return apply != null ? apply(patch, (code, detail) => Refuse(rejected, code, detail)) : (object)false; }
            catch (Exception err)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_CLOUD_UNAVAILABLE,
                    "panel \"" + recKey + "\" cloud.apply(...) — the injected cloud preference surface threw: " + err.Message + " (nothing was written by this cell)");
                return false;
            }
        }
    }
}
