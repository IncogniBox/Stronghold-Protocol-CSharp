// Stronghold.Sim / PanelFlush.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `flush()` 主循环里两段纯判据：
//   * 面板级预检 —— 浏览器能力（`requires`）不满足 → `CLIENT_REQUIRES_UNSUPPORTED` + 一行玩家提示；`gate` 路径
//     不是 store 的路径 → `CLIENT_PANEL_GATE_UNKNOWN`；`gate` 值为假 → 这一轮先不装（下一次 store 变化再试）；
//   * `mountOne` 的模块判定 —— import 失败 → `CLIENT_PANEL_IMPORT_FAILED`；没有 `mount` / `default` 导出时，
//     只提供外观 / 加载源的模块不是错误（跳过），其余一律 `CLIENT_PANEL_NO_MOUNT`。
// 装配与异步 import 由宿主完成，这里只回「该做什么 / 该点名什么」。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelFlush
    {
        public enum PrecheckAction
        {
            /// <summary>继续走后面的挂载判定。</summary>
            Proceed,
            /// <summary>条件还没成立（`gate` 为假）：不记任何东西，下一次变化再试。</summary>
            SkipForNow,
            /// <summary>点名拒绝并把这个面板记进 `blockedPanels`。</summary>
            Blocked,
        }

        public sealed class PrecheckResult
        {
            public PrecheckAction Action;
            public string Code;
            public string Detail;
            /// <summary>需要冒给玩家的一句（`notify(text, 'error')`），没有时为 null。</summary>
            public string NotifyText;
        }

        /// <summary>`capabilityIssues` + `readGate` 的逐行判据。</summary>
        public static PrecheckResult Precheck(Dictionary<string, object> rec, Dictionary<string, object> env,
            object storeState, Func<object, object, Dictionary<string, object>> readGate)
        {
            string recKey = Str(rec, "key");
            var requires = rec != null && rec.TryGetValue("requires", out var r) ? r : null;
            var missing = UiPanelDecls.CapabilityIssues(requires, env);
            if (missing.Count > 0)
            {
                var names = new List<string>();
                foreach (var m in missing) names.Add(DataUtils.JsString(m));
                string joined = string.Join(", ", names);
                string pack = Str(rec, "pack");
                return new PrecheckResult
                {
                    Action = PrecheckAction.Blocked,
                    Code = "CLIENT_REQUIRES_UNSUPPORTED",
                    Detail = "panel \"" + recKey + "\" requires " + joined + ", which this browser does not provide",
                    NotifyText = I18n.T("{0} 需要浏览器支持 {1}，当前浏览器不支持 —— 这个包的面板不会挂载",
                        new List<object> { pack, joined }),
                };
            }
            object gatePath = rec != null && rec.TryGetValue("gate", out var g) ? g : null;
            if (gatePath != null && Json.Truthy(gatePath))
            {
                var gate = readGate != null ? readGate(storeState, gatePath) : null;
                bool ok = gate != null && gate.TryGetValue("ok", out var okv) && Json.Truthy(okv);
                if (!ok)
                {
                    return new PrecheckResult
                    {
                        Action = PrecheckAction.Blocked,
                        Code = "CLIENT_PANEL_GATE_UNKNOWN",
                        Detail = "panel \"" + recKey + "\" gates on " + JsJson.Stringify(gatePath) +
                                 ", which is not a path of the client store",
                    };
                }
                if (!Json.Truthy(gate.TryGetValue("value", out var val) ? val : null))
                    return new PrecheckResult { Action = PrecheckAction.SkipForNow };
            }
            return new PrecheckResult { Action = PrecheckAction.Proceed };
        }

        public enum MountAction
        {
            /// <summary>模块可用：调用 `mount(ctx)` / default 导出。</summary>
            Mount,
            /// <summary>只提供外观 / 加载源、没有挂载导出：不是错误，什么都不挂。</summary>
            SkipNoFactory,
            /// <summary>import 失败：点名 + 记进 `blocked`（不再重试）。</summary>
            RefuseImport,
            /// <summary>声明了要挂却没有挂载导出：点名 + 记进 `blocked`。</summary>
            RefuseNoMount,
        }

        public sealed class MountResult
        {
            public MountAction Action;
            public string Code;
            public string Detail;
        }

        /// <summary>`mountOne` 的模块 / factory 判定（import 的结果与外观 / 加载源提供者由宿主告知）。</summary>
        public static MountResult DecideMount(Dictionary<string, object> rec, bool importFailed, string importError,
            bool hasMountExport, bool hasDefaultExport, bool appearanceIsThisPanel, bool sourcesIsThisPanel)
        {
            string recKey = Str(rec, "key");
            string url = Str(rec, "url");
            if (importFailed)
            {
                return new MountResult
                {
                    Action = MountAction.RefuseImport,
                    Code = "CLIENT_PANEL_IMPORT_FAILED",
                    Detail = "panel \"" + recKey + "\" failed to import " + url + ": " + (importError ?? ""),
                };
            }
            bool hasFactory = hasMountExport || hasDefaultExport;
            if (!hasFactory)
            {
                if (appearanceIsThisPanel || sourcesIsThisPanel)
                    return new MountResult { Action = MountAction.SkipNoFactory };
                return new MountResult
                {
                    Action = MountAction.RefuseNoMount,
                    Code = "CLIENT_PANEL_NO_MOUNT",
                    Detail = "panel \"" + recKey + "\" (" + url + ") must export mount(ctx) (or default-export that function)",
                };
            }
            return new MountResult { Action = MountAction.Mount };
        }

        /// <summary>`factory(ctx)` 抛错时的点名（调用方随后把这一条从 `mounted` 删掉、`blocked` 记上）。</summary>
        public static MountResult MountThrew(Dictionary<string, object> rec, string message)
            => new MountResult
            {
                Action = MountAction.RefuseNoMount,
                Code = "CLIENT_PANEL_MOUNT_FAILED",
                Detail = "panel \"" + Str(rec, "key") + "\" threw while mounting: " + (message ?? ""),
            };

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : null;
    }
}
