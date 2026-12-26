// Stronghold.Sim / AssetDownloadView.cs
//
// 逐行移植自 ui/assetDownload.js 的显示逻辑：按钮文案、对话框状态行、进度与失败清单的取舍。
// 真正的下载队列在 ../assetDownload.js（快照里没有），这里只吃它的 state 快照。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class AssetDownloadView
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        static string PhaseOf(object state) => Get(state, "phase") as string ?? "";

        /// <summary>`['preparing', 'downloading'].includes(state.phase)`。</summary>
        public static bool Busy(object state)
        {
            string p = PhaseOf(state);
            return p == "preparing" || p == "downloading";
        }

        /// <summary>对话框里的状态行。</summary>
        public static string Status(object state)
        {
            string p = PhaseOf(state);
            if (p == "complete") return "本次素材下载完成";
            if (p == "preparing") return "正在读取素材清单…";
            if (p == "paused") return "素材下载已暂停";
            if (p == "error") return "无法读取素材清单，请检查网络后重试。";
            if (p == "partial")
            {
                var failures = Get(state, "failures") as List<object>;
                return "有 " + GameLogicShared.JsNum(failures?.Count ?? 0) + " 个素材下载失败";
            }
            return "正在下载素材…";
        }

        /// <summary>入口按钮的文案。</summary>
        public static string Label(object state)
        {
            string p = PhaseOf(state);
            if (p == "complete") return "素材已下载";
            if (p == "paused") return "继续下载素材";
            return "下载完整素材";
        }

        /// <summary>非下载中时，右侧动作按钮的文案。</summary>
        public static string ActionLabel(object state)
        {
            string p = PhaseOf(state);
            if (p == "complete") return "重新检查";
            if (p == "paused") return "继续下载素材";
            return "重试下载";
        }

        /// <summary>JS 的 `(n / 1048576).toFixed(1)`。</summary>
        static string ToFixed1(double v)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsPositiveInfinity(v)) return "Infinity";
            if (double.IsNegativeInfinity(v)) return "-Infinity";
            double scaled = Math.Floor(v * 10 + 0.5);
            long n = (long)scaled;
            if (n == 0) return v < 0 ? "-0.0" : "0.0";
            long ip = n / 10, fp = Math.Abs(n % 10);
            return ip.ToString(CultureInfo.InvariantCulture) + "." + fp.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 进度区的派生量：已就绪 / 缺少多少、已读 MB（`bytes` 缺失时是 `NaN`，与 JS 一致）、
        /// 失败行（最多 30 条）、以及三个「要不要画」的开关。
        /// </summary>
        public static Dictionary<string, object> Counts(object state)
        {
            object cached = Get(state, "cached");
            double ready = Truthy(cached) && cached is double cd ? cd : 0;
            object totalObj = Get(state, "total");
            double total = Truthy(totalObj) && totalObj is double td ? td : 0;
            double missing = Math.Max(0, total - ready);
            object bytes = Get(state, "bytes");
            double bytesNum = bytes is double bd ? bd : double.NaN;
            var failures = Get(state, "failures") as List<object> ?? new List<object>();
            var rows = new List<object>();
            for (int i = 0; i < failures.Count && i < 30; i++)
            {
                var f = failures[i];
                rows.Add(KitShared.M("url", Get(f, "url"), "status", Get(f, "status")));
            }
            return KitShared.M(
                "ready", ready,
                "missing", missing,
                "sizeText", ToFixed1(bytesNum / 1048576.0),
                "showMissing", total > 0,
                "showLocalMissing", Truthy(Get(state, "localMissing")),
                "showFailures", failures.Count > 0,
                "failureRows", rows,
                "progressMax", Truthy(totalObj) ? totalObj : 1.0,
                "done", Get(state, "done"));
        }
    }
}
