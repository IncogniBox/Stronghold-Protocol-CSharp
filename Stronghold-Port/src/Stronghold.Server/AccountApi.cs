using System.Text;
using Microsoft.AspNetCore.Http;

namespace Stronghold.Server
{
    /// <summary>
    /// 账号中心 HTTP API（与游戏 WebSocket 协议解耦，不改 <c>hello</c> 的字段表）：
    ///   POST /api/account/register  { username, password, name? } → { token, account }
    ///   POST /api/account/login     { username, password }        → { token, account }
    ///   POST /api/account/logout                                  → { ok: true }
    ///   GET  /api/account/me                                      → { account }
    ///   POST /api/account/profile   { name?, avatar? }            → { account }
    ///   POST /api/account/password  { current, next }             → { ok: true }
    ///   GET  /api/account/prefs                                   → { prefs, updatedAt }
    ///   POST /api/account/prefs     { prefs: { key: value } }     → { ok: true, updatedAt }
    ///   GET  /api/account/records?limit=50                        → { records }
    ///   GET  /api/account/review/avatars                          → { items }（需审核权限）
    ///   POST /api/account/review/avatar { accountId, action }     → { ok: true }（approve / reject，需审核权限）
    ///   GET  /api/account/public/{username}                       → { account }（公开资料，只含已通过审核的头像）
    /// </summary>
    internal sealed class AccountApi
    {
        const int MaxBodyBytes = 3_000_000;
        readonly AccountStore _store;

        public AccountApi(AccountStore store) { _store = store; }

        public static bool Handles(HttpContext ctx)
        {
            string p = ctx.Request.Path.Value;
            return p != null && (p == "/api/account" || p.StartsWith("/api/account/", StringComparison.Ordinal));
        }

        public async Task HandleAsync(HttpContext ctx)
        {
            var req = ctx.Request;
            string path = (req.Path.Value ?? "").TrimEnd('/');
            if (path.Length == 0) path = "/";
            string method = req.Method.ToUpperInvariant();
            string ip = ClientIp(ctx);
            try
            {
                const string publicPrefix = "/api/account/public/";
                if (path.StartsWith(publicPrefix, StringComparison.Ordinal))
                {
                    if (method != "GET" && method != "HEAD") { await MethodNotAllowed(ctx); return; }
                    await PublicProfile(ctx, path.Substring(publicPrefix.Length));
                    return;
                }
                switch (path)
                {
                    case "/api/account/register":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        await Register(ctx, ip);
                        return;
                    case "/api/account/login":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        await Login(ctx, ip);
                        return;
                    case "/api/account/logout":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        _store.Logout(BearerToken(ctx));
                        await Json(ctx, 200, new Dictionary<string, object> { ["ok"] = true });
                        return;
                    case "/api/account/me":
                        if (method != "GET" && method != "HEAD") { await MethodNotAllowed(ctx); return; }
                        await Me(ctx);
                        return;
                    case "/api/account/profile":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        await Profile(ctx);
                        return;
                    case "/api/account/password":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        await Password(ctx);
                        return;
                    case "/api/account/prefs":
                        if (method == "GET" || method == "HEAD") { await GetPrefs(ctx); return; }
                        if (method == "POST") { await PostPrefs(ctx); return; }
                        await MethodNotAllowed(ctx);
                        return;
                    case "/api/account/records":
                        if (method != "GET" && method != "HEAD") { await MethodNotAllowed(ctx); return; }
                        await Records(ctx);
                        return;
                    case "/api/account/review/avatars":
                        if (method != "GET" && method != "HEAD") { await MethodNotAllowed(ctx); return; }
                        await ReviewList(ctx);
                        return;
                    case "/api/account/review/avatar":
                        if (method != "POST") { await MethodNotAllowed(ctx); return; }
                        await ReviewAvatar(ctx);
                        return;
                }
                await Json(ctx, 404, Error("NOT_FOUND"));
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[accounts] api " + path + ": " + e);
                try { await Json(ctx, 500, Error("INTERNAL")); } catch { /* connection gone */ }
            }
        }

        // ---------------------------------------------------------------------------------------------
        // handlers
        // ---------------------------------------------------------------------------------------------

        async Task Register(HttpContext ctx, string ip)
        {
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            string username = StrOf(body, "username");
            string password = StrOf(body, "password");
            object rawName = Wire.Get(body, "name");
            if (rawName != null && !(rawName is string)) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            var res = _store.Register(username, password, rawName as string, ip);
            if (res.Error != null) { await Json(ctx, StatusOf(res.Error), Error(res.Error, res.Message)); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["token"] = res.Token,
                ["account"] = View(res.Account),
            });
        }

        async Task Login(HttpContext ctx, string ip)
        {
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            var res = _store.Login(StrOf(body, "username"), StrOf(body, "password"), ip);
            if (res.Error != null) { await Json(ctx, StatusOf(res.Error), Error(res.Error, res.Message)); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["token"] = res.Token,
                ["account"] = View(res.Account),
            });
        }

        async Task Me(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal) { ["account"] = View(account) });
        }

        async Task Profile(HttpContext ctx)
        {
            string token = BearerToken(ctx);
            var account = _store.ResolveToken(token);
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            bool hasName = body.ContainsKey("name");
            object rawName = Wire.Get(body, "name");
            if (hasName && rawName != null && !(rawName is string)) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            bool setAvatar = body.ContainsKey("avatar");
            string err = _store.UpdateProfile(account.Id, out var updated, hasName ? rawName as string : null, setAvatar, Wire.Get(body, "avatar"));
            if (err != null) { await Json(ctx, StatusOf(err), Error(err)); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal) { ["account"] = View(updated) });
        }

        async Task Password(HttpContext ctx)
        {
            string token = BearerToken(ctx);
            var account = _store.ResolveToken(token);
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            string err = _store.ChangePassword(account.Id, StrOf(body, "current"), StrOf(body, "next"), token);
            if (err != null) { await Json(ctx, StatusOf(err), Error(err)); return; }
            await Json(ctx, 200, new Dictionary<string, object> { ["ok"] = true });
        }

        async Task GetPrefs(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            var prefs = _store.GetPrefs(account.Id) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["prefs"] = prefs,
                ["updatedAt"] = _store.PrefsAt(account.Id),
            });
        }

        async Task PostPrefs(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            if (!(Wire.Get(body, "prefs") is Dictionary<string, object> prefs))
            {
                await Json(ctx, 400, Error("BAD_MSG"));
                return;
            }
            string err = _store.MergePrefs(account.Id, prefs);
            if (err != null) { await Json(ctx, StatusOf(err), Error(err)); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true,
                ["updatedAt"] = _store.PrefsAt(account.Id),
            });
        }

        async Task Records(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            int limit = 50;
            if (int.TryParse(ctx.Request.Query["limit"], out var parsed) && parsed > 0) limit = Math.Min(parsed, 100);
            var rows = _store.ListRecords(account.Id, limit);
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["records"] = rows.Cast<object>().ToList(),
            });
        }

        async Task ReviewList(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            if (!_store.IsAdmin(account)) { await Json(ctx, 403, Error("FORBIDDEN")); return; }
            var items = _store.ListPendingAvatars();
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["items"] = items.Cast<object>().ToList(),
            });
        }

        async Task ReviewAvatar(HttpContext ctx)
        {
            var account = _store.ResolveToken(BearerToken(ctx));
            if (account == null) { await Json(ctx, 401, Error("AUTH_REQUIRED")); return; }
            if (!_store.IsAdmin(account)) { await Json(ctx, 403, Error("FORBIDDEN")); return; }
            var (body, bad) = await ReadBody(ctx);
            if (bad != null) { await Json(ctx, 400, Error("BAD_MSG")); return; }
            string err = _store.ReviewAvatar(account.Id, StrOf(body, "accountId"), StrOf(body, "action"));
            if (err != null) { await Json(ctx, StatusOf(err), Error(err)); return; }
            await Json(ctx, 200, new Dictionary<string, object> { ["ok"] = true });
        }

        async Task PublicProfile(HttpContext ctx, string username)
        {
            var account = _store.FindByUsername(username);
            if (account == null) { await Json(ctx, 404, Error("NOT_FOUND")); return; }
            await Json(ctx, 200, new Dictionary<string, object>(StringComparer.Ordinal) { ["account"] = PublicView(account) });
        }

        // ---------------------------------------------------------------------------------------------
        // helpers
        // ---------------------------------------------------------------------------------------------

        /// <summary>账号本人看到的视图：待审头像在这里可见（仅本人）；另带审核状态与管理权限。</summary>
        Dictionary<string, object> View(AccountEntry a)
        {
            string pending = _store.PendingAvatarData(a.Id);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = a.Id,
                ["username"] = a.Username,
                ["name"] = a.Name,
                ["avatar"] = pending ?? a.Avatar,
                ["avatarStatus"] = a.AvatarStatus ?? "none",
                ["avatarSubmittedAt"] = a.AvatarSubmittedAt,
                ["avatarReviewedAt"] = a.AvatarReviewedAt,
                ["createdAt"] = a.CreatedAt,
                ["updatedAt"] = a.UpdatedAt,
                ["prefsAt"] = a.PrefsAt,
                ["records"] = a.Records != null ? (double)a.Records.Count : 0.0,
                ["playerId"] = a.PlayerId,
                ["admin"] = _store.IsAdmin(a),
            };
        }

        /// <summary>其他人看到的公开资料：头像只取审核通过的那一份，待审 / 被拒绝的永远不会出现在这里。</summary>
        static Dictionary<string, object> PublicView(AccountEntry a)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = a.Id,
                ["username"] = a.Username,
                ["name"] = a.Name,
                ["avatar"] = a.Avatar,
            };
        }

        static Dictionary<string, object> Error(string code, string message = null)
            => new(StringComparer.Ordinal) { ["error"] = code, ["message"] = message ?? AccountText.Message(code) };

        static int StatusOf(string code) => code switch
        {
            "AUTH_REQUIRED" or "BAD_CREDENTIALS" => 401,
            "FORBIDDEN" => 403,
            "NOT_FOUND" => 404,
            "NAME_TAKEN" => 409,
            "RATE" => 429,
            "PREFS_TOO_LARGE" => 413,
            _ => 400,
        };

        static string StrOf(Dictionary<string, object> body, string key)
            => body != null && body.TryGetValue(key, out var v) ? v as string : null;

        static string BearerToken(HttpContext ctx)
        {
            string h = ctx.Request.Headers["Authorization"].ToString();
            const string prefix = "Bearer ";
            if (h.Length > prefix.Length && h.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return h.Substring(prefix.Length).Trim();
            return null;
        }

        static string ClientIp(HttpContext ctx)
        {
            var conn = ctx.Connection.RemoteIpAddress?.ToString() ?? "";
            var fwd = ctx.Request.Headers["CF-Connecting-IP"].LastOrDefault()
                ?? ctx.Request.Headers["X-Real-IP"].LastOrDefault();
            return !string.IsNullOrEmpty(fwd) ? fwd.Trim() : conn;
        }

        static async Task MethodNotAllowed(HttpContext ctx)
        {
            ctx.Response.Headers["Allow"] = "GET, HEAD, POST";
            await Json(ctx, 405, Error("BAD_MSG", "不支持的请求方法"));
        }

        static async Task<(Dictionary<string, object> body, string error)> ReadBody(HttpContext ctx)
        {
            if (ctx.Request.ContentLength is long len && len > MaxBodyBytes) return (null, "TOO_LARGE");
            using var ms = new MemoryStream();
            var buf = new byte[8192];
            int read;
            while ((read = await ctx.Request.Body.ReadAsync(buf, 0, buf.Length)) > 0)
            {
                if (ms.Length + read > MaxBodyBytes) return (null, "TOO_LARGE");
                ms.Write(buf, 0, read);
            }
            try
            {
                var body = Wire.Parse(Encoding.UTF8.GetString(ms.ToArray()));
                return body != null ? (body, null) : (null, "BAD_MSG");
            }
            catch
            {
                return (null, "BAD_MSG");
            }
        }

        static async Task Json(HttpContext ctx, int status, Dictionary<string, object> body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Wire.Stringify(body));
            var res = ctx.Response;
            res.StatusCode = status;
            res.Headers["Cache-Control"] = "no-store";
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength = bytes.Length;
            if (!HttpMethods.IsHead(ctx.Request.Method))
                await res.Body.WriteAsync(bytes, 0, bytes.Length);
        }
    }
}
