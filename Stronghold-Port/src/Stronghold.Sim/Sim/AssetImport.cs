// Stronghold.Sim / AssetImport.cs
//
// 逐行移植自 public/js/ui/assetImport.js 的 `importStatus`：导入流程的一句话状态。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class AssetImport
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string T(Func<object, object, string> t, object id) => (t ?? I18n.T)(id, null);

        /// <summary>`{ phase, error }` → 状态文案（未知阶段空串）。</summary>
        public static string ImportStatus(Dictionary<string, object> state, Func<object, object, string> t = null)
        {
            object phase = Get(state, "phase");
            object error = Get(state, "error");
            if (Equals(phase, "reading")) return T(t, "正在读取素材包…");
            if (Equals(phase, "importing")) return T(t, "正在校验并写入…");
            if (Equals(phase, "complete")) return T(t, "导入完成");
            if (Equals(phase, "partial")) return T(t, "导入结束，有文件未通过校验");
            if (Equals(phase, "empty")) return T(t, "没有找到与服务器清单一致的素材。");
            if (Equals(phase, "cancelled")) return T(t, "导入已取消");
            if (Equals(phase, "error") && Equals(error, "bad-zip")) return T(t, "素材包不是有效的 zip。");
            if (Equals(phase, "error") && Equals(error, "manifest")) return T(t, "无法读取素材清单，导入已停止。");
            if (Equals(phase, "error")) return T(t, "导入失败。");
            return "";
        }
    }
}
