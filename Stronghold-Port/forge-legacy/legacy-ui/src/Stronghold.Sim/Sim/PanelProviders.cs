// Stronghold.Sim / PanelProviders.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `registerAppearance` / `registerSources`：面板模块可以导出
// `appearance(ctx)`（立绘解析链）或 `sources(ctx)`（素材加载源排序面），两条**逐条同构**：
//   * 不导出 → 不是失败（Skip）；
//   * **最多一个**提供者：已经有别的面板注册过 → 点名 `*_TAKEN`；
//   * 抛错 → `*_THREW`；返回值没有 `lookup` / `order` 成员 → `*_BAD_SHAPE`（文案里带实际类型）；
//   * 链自己拒绝（第二次注册 / 形状被链拒）→ `*_TAKEN`。
// 链的注册本身由宿主完成（返回值以 `setOk` 告知）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelProviders
    {
        public enum ProviderAction
        {
            /// <summary>模块没有这个导出：不是失败。</summary>
            Skip,
            /// <summary>交给链注册。</summary>
            Register,
            RefuseTaken,
            RefuseThrew,
            RefuseBadShape,
        }

        public sealed class ProviderResult
        {
            public ProviderAction Action;
            public string Code;
            public string Detail;
        }

        static string TypeName(object v)
            => v == null ? "null" : v is string ? "string" : v is bool ? "boolean" : v is double ? "number" : "object";

        static string Str(Dictionary<string, object> rec, string k)
            => rec != null && rec.TryGetValue(k, out var v) && v is string s ? s : null;

        /// <summary>`registerAppearance(rec, mod)` 的判据。</summary>
        public static ProviderResult RegisterAppearance(Dictionary<string, object> rec, bool hasExport,
            string currentProvider, bool threw, string error, bool hasLookup, object provided, bool setOk)
        {
            if (!hasExport) return new ProviderResult { Action = ProviderAction.Skip };
            string key = Str(rec, "key");
            if (!string.IsNullOrEmpty(currentProvider))
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseTaken,
                    Code = "CLIENT_APPEARANCE_TAKEN",
                    Detail = "panel \"" + key + "\" exports appearance(ctx) but \"" + currentProvider +
                             "\" already provides one — at most ONE appearance provider may be active (which operator's art it answers must not depend on import order)",
                };
            }
            if (threw)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseThrew,
                    Code = "CLIENT_APPEARANCE_THREW",
                    Detail = "panel \"" + key + "\" threw in appearance(ctx): " + (error ?? ""),
                };
            }
            if (!hasLookup)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseBadShape,
                    Code = "CLIENT_APPEARANCE_BAD_SHAPE",
                    Detail = "panel \"" + key + "\" appearance(ctx) must return { lookup(kind, charId, id) } (got " +
                             TypeName(provided) + ")",
                };
            }
            if (!setOk)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseTaken,
                    Code = "CLIENT_APPEARANCE_TAKEN",
                    Detail = "panel \"" + key + "\" could not register its appearance provider",
                };
            }
            return new ProviderResult { Action = ProviderAction.Register };
        }

        /// <summary>`registerSources(rec, mod)` 的判据（与外观逐条同构）。</summary>
        public static ProviderResult RegisterSources(Dictionary<string, object> rec, bool hasExport,
            string currentProvider, bool threw, string error, bool hasOrder, object provided, bool setOk)
        {
            if (!hasExport) return new ProviderResult { Action = ProviderAction.Skip };
            string key = Str(rec, "key");
            if (!string.IsNullOrEmpty(currentProvider))
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseTaken,
                    Code = "CLIENT_SOURCES_TAKEN",
                    Detail = "panel \"" + key + "\" exports sources(ctx) but \"" + currentProvider +
                             "\" already provides one — at most ONE load-source provider may be active (which mirror speaks first must not depend on import order)",
                };
            }
            if (threw)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseThrew,
                    Code = "CLIENT_SOURCES_THREW",
                    Detail = "panel \"" + key + "\" threw in sources(ctx): " + (error ?? ""),
                };
            }
            if (!hasOrder)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseBadShape,
                    Code = "CLIENT_SOURCES_BAD_SHAPE",
                    Detail = "panel \"" + key + "\" sources(ctx) must return { order(mirrors) } (got " + TypeName(provided) +
                             ") — the mirrors themselves are declared in pack.json, never here",
                };
            }
            if (!setOk)
            {
                return new ProviderResult
                {
                    Action = ProviderAction.RefuseTaken,
                    Code = "CLIENT_SOURCES_TAKEN",
                    Detail = "panel \"" + key + "\" could not register its load-source provider",
                };
            }
            return new ProviderResult { Action = ProviderAction.Register };
        }
    }
}
