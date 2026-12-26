// Stronghold.Sim / ClipboardPlan.cs
//
// 逐行移植自 ui/clipboard.js 的纯部分：临时 textarea 的样式、宿主选择、以及复制前对选中范围的核对。
using System;

namespace Stronghold.Sim
{
    public static class ClipboardPlan
    {
        /// <summary>临时域的样式（fixed 到屏外、16 px 防 iOS 缩放）。</summary>
        public const string TEMP_STYLE = "position:fixed;left:-9999px;top:0;opacity:0;font-size:16px";

        /// <summary>
        /// 临时域挂在哪：焦点在对话框 / 引导页里时挂进它（保住焦点陷阱），否则挂 body。
        /// </summary>
        public static bool HostIsPrev(bool prevPresent, bool prevClosestDialog) => prevPresent && prevClosestDialog;

        /// <summary>
        /// 复制前的核对：焦点在临时域上、且选中的正好是 [0, value.length]（iOS Safari 只 select() 不够）。
        /// </summary>
        public static bool SelectionOk(bool activeIsTextarea, double selectionStart, double selectionEnd, double valueLength)
            => activeIsTextarea && selectionStart == 0 && selectionEnd == valueLength;
    }
}
