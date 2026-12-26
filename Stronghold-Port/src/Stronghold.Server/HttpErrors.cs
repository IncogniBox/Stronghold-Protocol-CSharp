using System.Text;
using Microsoft.AspNetCore.Http;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/common.js` 的 `errorPage` / `sendError`：**逐字节**照抄的双语错误页。
    /// 404 / 403 / 414 / 400 / 405 / 500 都走这里 —— 头是 `text/html; charset=utf-8` + `Content-Length` +
    /// `Cache-Control: no-store`，HEAD 只发头（`res.end(req.method === 'HEAD' ? undefined : body)`）。
    /// </summary>
    internal static class HttpErrors
    {
        public const string TitleNotFound = "页面不存在 · Not found";
        public const string TitleForbidden = "禁止访问 · Forbidden";
        public const string TitleTooLong = "请求地址过长 · URI too long";
        public const string TitleBadRequest = "请求地址无效 · Bad request";
        public const string TitleMethodNotAllowed = "不支持的请求方法 · Method not allowed";
        public const string TitleInternal = "服务器内部错误 · Internal error";

        /// <summary>`common.js escapeHtml`：`&amp; &lt; &gt; &quot; &#39;` 五个实体，其余原样。</summary>
        internal static string EscapeHtml(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>`common.js errorPage`：模板逐字（含换行位置）；`status` 原样插入，`title` / `detail` 转义。</summary>
        internal static string Page(int status, string title, string detail)
        {
            string detailBlock = string.IsNullOrEmpty(detail)
                ? ""
                : "<p style=\"opacity:.6\">" + EscapeHtml(detail) + "</p>";
            return "<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">\n"
                + "<title>" + status + " · 卫戍协议：盟约</title><style>\n"
                + ":root{color-scheme:dark}body{margin:0;min-height:100vh;display:grid;place-items:center;background:#111614;color:#d8e3de;font:16px/1.6 \"Noto Sans SC\",system-ui,sans-serif}\n"
                + "main{border:1px solid #2c3a35;padding:32px 40px;max-width:520px;text-align:center}h1{margin:0;color:#4ed8af;font-size:56px;letter-spacing:4px}\n"
                + "p{margin:8px 0}a{color:#4ed8af}</style></head><body><main><h1>" + status + "</h1><p>" + EscapeHtml(title) + "</p>\n"
                + detailBlock + "<p><a href=\"/\">返回首页 · Back to home</a></p></main></body></html>";
        }

        /// <summary>`static.js` 的 `decoded.length &lt;= 200 ? decoded : ''`：404 的 detail 只在路径不太长时回显。</summary>
        internal static string DetailOrNull(string decoded)
            => decoded != null && decoded.Length <= 200 ? decoded : null;

        /// <summary>`common.js sendError`。</summary>
        public static async Task WriteAsync(HttpContext ctx, int status, string title, string detail = null, string allow = null)
        {
            var res = ctx.Response;
            if (res.HasStarted) return;
            var body = Encoding.UTF8.GetBytes(Page(status, title, detail));
            res.StatusCode = status;
            if (allow != null) res.Headers["Allow"] = allow;
            res.ContentType = "text/html; charset=utf-8";
            res.ContentLength = body.Length;
            res.Headers["Cache-Control"] = "no-store";
            if (!HttpMethods.IsHead(ctx.Request.Method)) await res.Body.WriteAsync(body, 0, body.Length);
        }
    }
}
