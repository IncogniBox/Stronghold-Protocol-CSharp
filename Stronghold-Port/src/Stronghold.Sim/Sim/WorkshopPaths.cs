// Stronghold.Sim / WorkshopPaths.cs
//
// 逐行移植自原工程 shared/workshop.js 的路径判据与 `assets` 声明解析：`isSafeAssetPath` / `isSafeRelativePath` /
// `isSafeModulePath` / `isSafeServerModulePath`、`parseAssetsDecl`、`parseAssetsMirrors`、`stableStringList`。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopPaths
    {
        static readonly Regex DRIVE_RE = new Regex("^[A-Za-z]:", RegexOptions.CultureInvariant);
        static readonly Regex SCHEME_RE = new Regex("^[a-z][a-z0-9+.-]*:", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static readonly List<string> ASSETS_FIELDS =
            new List<string> { "container", "manifest", "serverPolicy", "verify", "mirrors" };
        public const string SPRESOURCES_EXT = ".spresources";
        public const int ASSETS_MIRROR_BASE_MAX = 512;

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        /// <summary>包内素材路径：相对、在包自己的 assets/ 下、无穿越。</summary>
        public static bool IsSafeAssetPath(object p)
        {
            if (!(p is string s) || s.Length == 0) return false;
            if (s.StartsWith("/", StringComparison.Ordinal) || s.Contains("\\")) return false;
            if (s.Split('/').Any(seg => seg == ".." || seg == ".")) return false;
            return !DRIVE_RE.IsMatch(s);
        }

        /// <summary>包内相对路径（assets/ 之外的那些）。</summary>
        public static bool IsSafeRelativePath(object p, int max = 200)
            => p is string s && s.Length > 0 && s.Length <= max && IsSafeAssetPath(s);

        /// <summary>面板模块：包内相对 `.js`，目录段不以 `.` 开头，且不是 URL。</summary>
        public static bool IsSafeModulePath(object p)
            => p is string s && IsSafeRelativePath(s) && s.EndsWith(".js", StringComparison.Ordinal)
               && s.Length > 3 && !s.Split('/').Any(seg => seg.StartsWith(".", StringComparison.Ordinal))
               && !SCHEME_RE.IsMatch(s);

        /// <summary>服务端模块：同一条规则，扩展名换 `.mjs`。</summary>
        public static bool IsSafeServerModulePath(object p)
            => p is string s && IsSafeRelativePath(s) && s.EndsWith(".mjs", StringComparison.Ordinal)
               && s.Length > 4 && !s.Split('/').Any(seg => seg.StartsWith(".", StringComparison.Ordinal))
               && !SCHEME_RE.IsMatch(s);

        /// <summary>去重（只留非空字符串）并按字典序排序。</summary>
        public static List<object> StableStringList(object v)
            => v is List<object> list
                ? list.Where(x => x is string s && s.Length > 0).Distinct().Select(x => (object)x)
                    .OrderBy(x => (string)x, StringComparer.Ordinal).ToList()
                : new List<object>();

        /// <summary>`pack.json.assets` 的形状（容器 / 清单 / 服务策略 / 校验算法 / 镜像）。</summary>
        public static Dictionary<string, object> ParseAssetsDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("ASSETS_DECL_BAD_SHAPE", "assets must be an object: { container, manifest, serverPolicy?, verify? }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
            {
                if (!ASSETS_FIELDS.Contains(key))
                    return Fail("ASSETS_UNKNOWN_FIELD", "assets: \"" + key + "\" is not a declared field ("
                        + string.Join(", ", ASSETS_FIELDS) + ")");
            }
            var container = Json.Get(d, "container");
            if (!IsSafeRelativePath(container))
                return Fail("ASSETS_BAD_CONTAINER", "assets.container must be a relative path inside the pack (no absolute paths, no \"..\")");
            var cs = (string)container;
            if (!cs.EndsWith(SPRESOURCES_EXT, StringComparison.Ordinal) || cs.Length <= SPRESOURCES_EXT.Length)
                return Fail("ASSETS_BAD_CONTAINER", "assets.container must name a \"" + SPRESOURCES_EXT
                    + "\" file (e.g. \"packs/resources-0.1.0" + SPRESOURCES_EXT + "\")");
            var manifest = Json.Get(d, "manifest");
            if (!IsSafeRelativePath(manifest))
                return Fail("ASSETS_BAD_MANIFEST", "assets.manifest must be a relative path inside the pack (no absolute paths, no \"..\")");
            if (!((string)manifest).EndsWith(".json", StringComparison.Ordinal))
                return Fail("ASSETS_BAD_MANIFEST", "assets.manifest must name a .json file — it is the flat file table the client validates");
            object serverPolicy = d.ContainsKey("serverPolicy") ? d["serverPolicy"] : "serve";
            if (!WorkshopDecls.ASSETS_SERVER_POLICIES.Contains(serverPolicy))
                return Fail("ASSETS_BAD_SERVER_POLICY", "assets.serverPolicy must be one of: "
                    + string.Join(", ", WorkshopDecls.ASSETS_SERVER_POLICIES));
            object verify = d.ContainsKey("verify") ? d["verify"] : "sha256";
            if (!WorkshopDecls.ASSETS_VERIFY_ALGORITHMS.Contains(verify))
                return Fail("ASSETS_BAD_VERIFY", "assets.verify must be one of: "
                    + string.Join(", ", WorkshopDecls.ASSETS_VERIFY_ALGORITHMS));
            var mirrorsParsed = d.ContainsKey("mirrors") ? ParseAssetsMirrors(d["mirrors"]) : null;
            if (mirrorsParsed != null && !(mirrorsParsed["ok"] is bool ok && ok)) return mirrorsParsed;
            var decl = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["container"] = container, ["manifest"] = manifest, ["serverPolicy"] = serverPolicy, ["verify"] = verify,
            };
            if (mirrorsParsed != null) decl["mirrors"] = mirrorsParsed["decl"];
            return KitShared.M("ok", true, "decl", decl);
        }

        /// <summary>`assets.mirrors[]`：作者自备 CDN 承载本包自己的容器。</summary>
        public static Dictionary<string, object> ParseAssetsMirrors(object raw)
        {
            if (!(raw is List<object> list) || list.Count == 0)
                return Fail("ASSETS_MIRROR_BAD_SHAPE", "assets.mirrors must be a non-empty array of { id, base, sha256 } (drop the key instead of sending [])");
            if (list.Count > WorkshopDecls.ASSETS_MIRROR_MAX)
                return Fail("ASSETS_MIRROR_TOO_MANY", "assets.mirrors declares " + list.Count + " mirrors; at most "
                    + WorkshopDecls.ASSETS_MIRROR_MAX + " — the loader tries them in order, so a fifth one only ever costs time");
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                var at = "assets.mirrors[" + i + "]";
                var entryObj = list[i];
                if (!IsPlainObj(entryObj))
                    return Fail("ASSETS_MIRROR_BAD_SHAPE", at + " must be an object: { id, base, sha256 }");
                var entry = (Dictionary<string, object>)entryObj;
                foreach (var key in entry.Keys)
                {
                    if (!WorkshopDecls.ASSETS_MIRROR_FIELDS.Contains(key))
                        return Fail("ASSETS_MIRROR_UNKNOWN_FIELD", at + ": \"" + key + "\" is not a field of a mirror entry ("
                            + string.Join(", ", WorkshopDecls.ASSETS_MIRROR_FIELDS) + ")");
                }
                var id = Json.Get(entry, "id");
                if (!(id is string ids) || !WorkshopDecls.ASSETS_MIRROR_ID_RE.IsMatch(ids))
                    return Fail("ASSETS_MIRROR_BAD_ID", at + ".id must be a short lowercase id (a letter first, then a-z 0-9 _ -, at most 32) — it is the only name sources(ctx) is allowed to talk about");
                if (seen.Contains(ids))
                    return Fail("ASSETS_MIRROR_DUPLICATE_ID", at + ".id \"" + ids + "\" is declared twice (one id, one mirror: the second one is unreachable and the ordering would be ambiguous)");
                seen.Add(ids);
                var baseObj = Json.Get(entry, "base");
                if (!(baseObj is string bs) || bs.Length > ASSETS_MIRROR_BASE_MAX || !bs.EndsWith("/", StringComparison.Ordinal))
                    return Fail("ASSETS_MIRROR_BAD_BASE", at + ".base must be a string of at most " + ASSETS_MIRROR_BASE_MAX
                        + " characters ending in \"/\" — the container is fetched as <base><its file name inside the pack>, so a missing slash builds an address that looks right and never resolves");
                if (!IsAbsoluteHttps(bs, allowQuery: false, allowFragment: false))
                    return Fail("ASSETS_MIRROR_BAD_BASE", at + ".base must be an absolute \"https://\" URL with a host, no credentials, no query and no fragment — this channel fetches from the AUTHOR's own CDN, and https is the only protocol it will speak (http: / data: / file: / protocol-relative all refuse)");
                var sha = Json.Get(entry, "sha256");
                if (!(sha is string ss) || !WorkshopExtras.ASSETS_MIRROR_SHA256_RE.IsMatch(ss))
                    return Fail("ASSETS_MIRROR_BAD_DIGEST", at + ".sha256 must be a 64-character lowercase hex sha256 of the container bytes that base serves — the loader compares it with the digest it computed from the pack's own container and drops any mirror that does not match");
                outp.Add(KitShared.M("id", ids, "base", bs, "sha256", ss));
            }
            return KitShared.M("ok", true, "decl", outp);
        }

        /// <summary>JS `new URL(url)` 的 https 判据：绝对、https、有 host、无凭据（可选不允许 query / fragment）。</summary>
        public static bool IsAbsoluteHttps(string url, bool allowQuery = true, bool allowFragment = true)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            if (string.IsNullOrEmpty(uri.Host)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
            if (!allowQuery && !string.IsNullOrEmpty(uri.Query)) return false;
            if (!allowFragment && !string.IsNullOrEmpty(uri.Fragment)) return false;
            return true;
        }
    }
}
