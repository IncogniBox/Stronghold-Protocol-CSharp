// Stronghold.Sim / TestAudit.cs
//
// 逐行移植自 public/js/ui/gameLogic/../ui/testAudit.js：测试指令审计行的宿主格式（DESIGN §36.8）。
// 纯逻辑、无 DOM：调度器时钟、倒序、拒绝原因（detail 的 `kind|{json}`）、拒绝文案与一行审计。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stronghold.Sim
{
    public static class TestAudit
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 String(v)（null → "undefined"，与缺失属性一致）。</summary>
        static string JsText(object v)
        {
            if (v == null) return "undefined";
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return GameLogicShared.JsNum(d);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        /// <summary>JS 的 Number(v)。</summary>
        static double Num(object v)
        {
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>调度器毫秒 → HH:MM:SS；坏值按 00:00:00。</summary>
        public static string MatchClock(object ms)
        {
            double n = Num(ms);
            double s = !double.IsNaN(n) && !double.IsInfinity(n) && n > 0 ? Math.Floor(n / 1000) : 0;
            string hh = Math.Floor(s / 3600).ToString("0", CultureInfo.InvariantCulture).PadLeft(2, '0');
            string mm = (Math.Floor(s / 60) % 60).ToString("0", CultureInfo.InvariantCulture).PadLeft(2, '0');
            string ss = (s % 60).ToString("0", CultureInfo.InvariantCulture).PadLeft(2, '0');
            return hh + ":" + mm + ":" + ss;
        }

        /// <summary>最新的行在前（不改输入数组）。</summary>
        public static List<object> NewestFirst(object log)
        {
            if (!(log is List<object> arr)) return new List<object>();
            var outp = new List<object>(arr);
            outp.Reverse();
            return outp;
        }

        /// <summary>
        /// 测试拒绝 detail 里的玩家可读原因。`shop|{chess,item}` 与 `round|{hi}` 带上服务端检查过的数字。
        /// </summary>
        public static string ExplainTestDetail(object detail)
        {
            if (!(detail is string d) || d.Length == 0) return "";
            int bar = d.IndexOf('|');
            string kind = bar < 0 ? d : d.Substring(0, bar);
            object prms = new Dictionary<string, object>(StringComparer.Ordinal);
            if (bar >= 0)
            {
                try { prms = Json.Parse(d.Substring(bar + 1)); } catch { prms = new Dictionary<string, object>(StringComparer.Ordinal); }
            }
            if (!(prms is Dictionary<string, object>) && !(prms is List<object>))
                prms = new Dictionary<string, object>(StringComparer.Ordinal);
            switch (kind)
            {
                case "shop": return I18n.T("这一级商店要 {chess} 个干员和 {item} 个装备", prms);
                case "round": return I18n.T("回合只能是 1 到 {hi}", prms);
                case "layers": return I18n.T("层数不能减少");
                case "timers": return I18n.T("作战进行中不能开关计时");
                case "bond": return I18n.T("这个盟约不能在本模式使用");
                default: return "";
            }
        }

        /// <summary>
        /// 被拒绝的测试指令的 toast 文案：已知 detail 就是原因本身；否则用错误码的文案（ERR_TEXT），
        /// 再否则用错误自己的 message；「无效的目标」只是真正的坏目标或两者都没有时的兜底。
        /// </summary>
        public static string TestRefusalText(Dictionary<string, object> err)
        {
            string why = ExplainTestDetail(Get(err, "detail"));
            if (why.Length > 0) return why;
            string code = Get(err, "code") as string;
            if (err != null && !string.IsNullOrEmpty(code) && ErrText.Has(code)) return I18n.T(ErrText.Text(code));
            if (Get(err, "message") is string msg && msg.Length > 0) return I18n.T(msg);
            return I18n.T("无效的目标");
        }

        /// <summary>一行审计：序号、操作者名字、时钟、指令、翻译后的结果。</summary>
        public static string FormatAuditLine(Dictionary<string, object> entry, string name)
        {
            var e = entry ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object whoRaw = !string.IsNullOrEmpty(name) ? name : Get(e, "playerId");
            string who = whoRaw is string ws && ws.Length > 0 ? ws : (whoRaw == null ? "" : JsText(whoRaw));
            string code = Get(e, "code") as string;
            string result;
            if (Json.Truthy(Get(e, "ok"))) result = I18n.T("成功");
            else
            {
                string why = ExplainTestDetail(Get(e, "detail"));
                if (why.Length > 0) result = why;
                else if (!string.IsNullOrEmpty(code) && ErrText.Has(code)) result = I18n.T(ErrText.Text(code));
                else result = code ?? "";
            }
            var sb = new StringBuilder();
            sb.Append(JsText(Get(e, "seq"))).Append(' ')
              .Append(who).Append(' ')
              .Append(MatchClock(Get(e, "at"))).Append(' ')
              .Append(JsText(Get(e, "cmd"))).Append(' ')
              .Append(result);
            return sb.ToString();
        }
    }
}
