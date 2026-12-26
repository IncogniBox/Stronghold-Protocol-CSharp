// Stronghold.Sim / RenderAppBits.cs
//
// render/app 里剩下的两个纯助手（各自只服务一个宿主入口）：
//   * `playback.js advanceEffectClock` —— 关掉官方特效 0.25 秒的**单帧上限**：按 0.25 秒一段推进整段 delta，
//     让作者控制的步进拿到完整时长；非正 / 非有限值只推 0；
//   * `pick.js pieceDirOf` —— 准备阶段棋子存下来的朝向（棋盘棋子带 `dir`，备战席没有）：只认四个方向的大写形式，
//     其余（含大小写混写以外的拼写）⇒ 未定义。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RenderPlayback
    {
        /// <summary>`advanceEffectClock(effects, seconds)`：0.25 秒一段，非正 / 非有限 → 只推 0。</summary>
        public static void AdvanceEffectClock(Action<double> update, object seconds)
        {
            double s = seconds is double d ? d : double.NaN;
            if (!(s > 0) || double.IsNaN(s) || double.IsInfinity(s))
            {
                update(0);
                return;
            }
            while (s > 0.25)
            {
                update(0.25);
                s -= 0.25;
            }
            update(s);
        }
    }

    public static class PieceDirs
    {
        static readonly HashSet<string> DIRS = new HashSet<string>(StringComparer.Ordinal) { "UP", "RIGHT", "DOWN", "LEFT" };

        /// <summary>`pieceDirOf(piece)`：`dir` 是字符串且大写后属于四方向 ⇒ 大写方向，否则 null（JS undefined）。</summary>
        public static object Of(Dictionary<string, object> piece)
        {
            if (!(piece != null && piece.TryGetValue("dir", out var v)) || !(v is string s)) return null;
            string u = s.ToUpperInvariant();
            return DIRS.Contains(u) ? u : null;
        }
    }
}
