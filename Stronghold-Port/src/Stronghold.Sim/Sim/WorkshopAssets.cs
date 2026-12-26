// Stronghold.Sim / WorkshopAssets.cs
//
// 逐行移植自原工程 server/workshop.js 的**资源声明校验**（DESIGN §28.13.3 / §28.40）：
//   * `readSha256Sidecar(containerAbs, verify)` —— 容器旁挂的 `<container>.<verify>` 摘要（一行 `<64 hex><空白>`）；
//   * `assetsIssues(pack, packDir)` —— 声明了 `assets` 的包：两个路径必须**解析在包内**、都是可读文件，
//     且容器的字节必须等于旁挂摘要；任何一条不过都拒绝整个包（绝不「校验失败但照旧服务」）。
//   * `assetsMirrorIssues(pack, digest)` —— `assets.mirrors[]` 里摘要对不上的**只禁用那个镜像**（包本身是完整的）。
// 文件系统以 IWorkshopAssetsFs 注入（存在性 / 读文本 / 哈希）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public interface IWorkshopAssetsFs
    {
        /// <summary>`fs.statSync(abs).isFile()`（不存在 / 抛错都算 false）。</summary>
        bool IsFile(string abs);

        /// <summary>`fs.readFileSync(abs, 'utf8')`；读不到时返回 null。</summary>
        string ReadText(string abs);

        /// <summary>`sha256FileSync(abs)`（小写十六进制）；读不出来时抛异常。</summary>
        string HashFile(string abs);

        /// <summary>`fs.readdirSync(dir)` 的**名字**列表（不带路径）；目录不在 / 抛错时返回空表。</summary>
        List<string> ListDirectory(string abs);

        /// <summary>`fs.statSync(abs).isDirectory()`（不存在 / 抛错都算 false）。</summary>
        bool IsDirectory(string abs);
    }

    public static class WorkshopAssets
    {
        static readonly Regex SIDECAR_RE = new Regex("^\\s*([0-9a-fA-F]{64})(\\s|$)", RegexOptions.CultureInvariant);
        static readonly Regex DIGEST_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// `path.join(packDir, ...rel.split('/'))` 再判「还在包里吗」：等于包目录或不在 `packDir/` 之下 ⇒ null。
        /// 纯词法归一（`..` 弹出），与 Node 的 POSIX join 同义。
        /// </summary>
        public static string ResolveInsidePack(string packDir, string rel)
        {
            if (string.IsNullOrEmpty(packDir)) return null;
            string dir = Normalize(packDir);
            string abs = Normalize(dir + "/" + (rel ?? "undefined"));
            if (abs == dir) return null;
            if (!abs.StartsWith(dir + "/", StringComparison.Ordinal)) return null;
            return abs;
        }

        /// <summary>`readSha256Sidecar(containerAbs, verify)`：读不到 / 不是摘要开头 ⇒ null。</summary>
        public static string ReadSha256Sidecar(IWorkshopAssetsFs fs, string containerAbs, string verify)
        {
            if (fs == null || containerAbs == null) return null;
            string text = fs.ReadText(containerAbs + "." + (verify ?? "sha256"));
            if (text == null) return null;
            var m = SIDECAR_RE.Match(text);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        public sealed class AssetsResult
        {
            public List<object> Issues = new List<object>();
            public string Digest;
            public string ContainerAbs;
            public string ManifestAbs;
        }

        /// <summary>`assetsIssues(pack, packDir)`。</summary>
        public static AssetsResult AssetsIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
        {
            var res = new AssetsResult();
            object declRaw = pack != null && pack.TryGetValue("assets", out var a) ? a : null;
            if (declRaw == null || ReferenceEquals(declRaw, JsJson.Undefined)) return res;
            var decl = declRaw as Dictionary<string, object>;
            if (decl == null) return res;
            if (string.IsNullOrEmpty(packDir)) return res;

            string containerRel = RelString(decl, "container");
            string manifestRel = RelString(decl, "manifest");
            string containerAbs = ResolveInsidePack(packDir, containerRel);
            string manifestAbs = ResolveInsidePack(packDir, manifestRel);
            res.ContainerAbs = containerAbs;
            res.ManifestAbs = manifestAbs;

            if (fs == null || !fs.IsFile(containerAbs ?? ""))
            {
                res.Issues.Add(Issue(Code("CONTAINER"),
                    "assets.container \"" + containerRel + "\" is declared in pack.json but is not a readable file inside the pack"
                    + (containerAbs == null ? " (or it resolves outside the pack)" : "")));
            }
            if (fs == null || !fs.IsFile(manifestAbs ?? ""))
            {
                res.Issues.Add(Issue(Code("MANIFEST"),
                    "assets.manifest \"" + manifestRel + "\" is declared in pack.json but is not a readable file inside the pack"
                    + (manifestAbs == null ? " (or it resolves outside the pack)" : "")));
            }
            if (res.Issues.Count > 0) return res;

            var verifyRaw = decl.TryGetValue("verify", out var vr) ? vr : null;
            string algorithm = verifyRaw is string vs && vs.Length > 0 ? vs : "sha256";
            string declared = ReadSha256Sidecar(fs, containerAbs, algorithm);
            if (declared == null)
            {
                res.Issues.Add(Issue(Code("VERIFY_UNAVAILABLE"),
                    "assets.verify \"" + algorithm + "\" was declared but \"" + containerRel + "." + algorithm +
                    "\" is not a readable <" + algorithm + "> digest next to the container"));
                return res;
            }
            string actual;
            try { actual = fs.HashFile(containerAbs); }
            catch (Exception err)
            {
                res.Issues.Add(Issue(Code("VERIFY_FAILED"),
                    "assets.container \"" + containerRel + "\" could not be read for " + algorithm +
                    " verification: " + err.Message));
                return res;
            }
            if (actual != declared)
            {
                res.Issues.Add(Issue(Code("VERIFY_FAILED"),
                    "assets.container \"" + containerRel + "\" does not match its declared " + algorithm + ": \"" +
                    containerRel + "." + algorithm + "\" says " + declared + ", the file hashes to " + actual));
                return res;
            }
            res.Digest = declared;
            return res;
        }

        /// <summary>`assetsMirrorIssues(pack, digest)`：一条镜像一个 issue（包本身不受影响）。</summary>
        public static List<object> AssetsMirrorIssues(Dictionary<string, object> pack, string digest)
        {
            var outp = new List<object>();
            var assets = pack != null && pack.TryGetValue("assets", out var a) ? a as Dictionary<string, object> : null;
            var mirrors = assets != null && assets.TryGetValue("mirrors", out var m) ? m as List<object> : null;
            if (mirrors == null || mirrors.Count == 0) return outp;
            string known = digest != null && DIGEST_RE.IsMatch(digest) ? digest : null;
            foreach (var raw in mirrors)
            {
                var mirror = raw as Dictionary<string, object>;
                if (mirror == null) continue;
                if (!(mirror.TryGetValue("id", out var idv) && idv is string id)) continue;
                if (known == null)
                {
                    outp.Add(MirrorIssue(id, "ASSETS_MIRROR_NO_DIGEST",
                        "assets.mirrors[\"" + id + "\"] cannot be used: this pack's own container digest was not established, " +
                        "so there is nothing to compare its declared sha256 against"));
                    continue;
                }
                object sha = mirror.TryGetValue("sha256", out var sv) ? sv : null;
                if (!(sha is string shaStr)) shaStr = null;
                if (shaStr != known)
                {
                    outp.Add(MirrorIssue(id, "ASSETS_MIRROR_DIGEST_MISMATCH",
                        "assets.mirrors[\"" + id + "\"].sha256 is " + JsString(sha) + ", but the container inside the pack hashes to " +
                        known + " — a mirror may only serve the very bytes this pack ships, so this mirror is disabled"));
                }
            }
            return outp;
        }

        static Dictionary<string, object> Issue(string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["reason"] = reason };

        static Dictionary<string, object> MirrorIssue(string id, string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id, ["code"] = code, ["reason"] = reason };

        static string Code(string name)
            => WorkshopExtras.ASSETS_FILE_CODES.TryGetValue(name, out var v) && v is string s ? s : name;

        static string RelString(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out var v)) return "undefined";
            return JsString(v);
        }

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        /// <summary>POSIX 词法归一：去掉空段与 `.`，`..` 弹出上一段（根处忽略）。</summary>
        static string Normalize(string p)
        {
            bool abs = p.StartsWith("/", StringComparison.Ordinal);
            var parts = new List<string>();
            foreach (var seg in p.Split('/'))
            {
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..")
                {
                    if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                parts.Add(seg);
            }
            string body = string.Join("/", parts);
            return abs ? "/" + body : body;
        }
    }
}
