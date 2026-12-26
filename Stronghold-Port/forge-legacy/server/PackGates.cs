using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/workshop.js` 的**装载期声明判据**（一条用不了的声明 ⇒ 拒绝整个包，DESIGN §28.13.3）：
    /// `panelModuleIssues`（`client.panels` / `client.screens` 的模块与样式表）、`assetsIssues`（资源容器 / 清单 /
    /// 旁挂 sha256）、`metaIssues` / `battleIssues` / `roomIssues` / `serverModuleIssues`（四个 server 声明的 `.mjs`）、
    /// `i18nIssues`、`noticesIssues`、`fxManifestIssues`，以及 `playtestUnknownIds`（试玩名单必须点名本包真的有的 chess）。
    ///
    /// 判不到的那几件事（能不能 `import`、有没有导出、跑起来会不会抛）留给装配路径；本层只判**文件在不在、
    /// 形状对不对、容器的字节是不是声明的那份** —— 一条读不到文件却让包照常加载的声明，正是这一层最坏的失败形态
    /// （「装了但没生效」）。
    /// </summary>
    internal static class PackGates
    {
        /// <summary>`assetsIssues` 的结果：问题（空 = 通过）与容器 sha256（没声明 / 没通过时为 null）。</summary>
        public sealed class AssetsGate
        {
            public readonly List<(string Code, string Reason)> Issues = new List<(string, string)>();
            public string Digest;
        }

        /// <summary>
        /// `assetsIssues`：声明的资源容器与清单必须真的在包里，且容器的字节**就是**旁挂 `<container>.<verify>`
        /// 里的摘要（流式 sha256，几百 MB 也不整份读进内存）。任何一条不成立 ⇒ 整包被拒（绝不静默放行）。
        /// </summary>
        public static AssetsGate CheckAssets(Dictionary<string, object> manifest, string dir)
        {
            var result = new AssetsGate();
            if (manifest == null || string.IsNullOrEmpty(dir)) return result;
            if (!(manifest.TryGetValue("assets", out var rawDecl) && rawDecl is Dictionary<string, object> decl)) return result;
            string root = Path.GetFullPath(dir);
            string container = Str(decl, "container") ?? "";
            string manifestRel = Str(decl, "manifest") ?? "";
            string containerAbs = ResolveRel(root, container);
            string manifestAbs = ResolveRel(root, manifestRel);
            bool ContainerOk = containerAbs != null && File.Exists(containerAbs);
            bool ManifestOk = manifestAbs != null && File.Exists(manifestAbs);
            if (!ContainerOk)
                result.Issues.Add(("ASSETS_BAD_CONTAINER",
                    $"assets.container \"{container}\" is declared in pack.json but is not a readable file inside the pack"
                    + (containerAbs == null ? " (or it resolves outside the pack)" : "")));
            if (!ManifestOk)
                result.Issues.Add(("ASSETS_BAD_MANIFEST",
                    $"assets.manifest \"{manifestRel}\" is declared in pack.json but is not a readable file inside the pack"
                    + (manifestAbs == null ? " (or it resolves outside the pack)" : "")));
            if (result.Issues.Count > 0) return result;

            string algorithm = Str(decl, "verify") ?? "sha256";
            string declared = ReadSha256Sidecar(containerAbs, algorithm);
            if (declared == null)
            {
                result.Issues.Add(("ASSETS_VERIFY_UNAVAILABLE",
                    $"assets.verify \"{algorithm}\" was declared but \"{container}.{algorithm}\" is not a readable <{algorithm}> digest next to the container"));
                return result;
            }
            string actual;
            try
            {
                using (var stream = File.OpenRead(containerAbs))
                    actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            }
            catch (Exception e)
            {
                result.Issues.Add(("ASSETS_VERIFY_FAILED",
                    $"assets.container \"{container}\" could not be read for {algorithm} verification: {e.Message}"));
                return result;
            }
            if (actual != declared)
            {
                result.Issues.Add(("ASSETS_VERIFY_FAILED",
                    $"assets.container \"{container}\" does not match its declared {algorithm}: \"{container}.{algorithm}\" says {declared}, the file hashes to {actual}"));
                return result;
            }
            result.Digest = declared;
            return result;
        }

        /// <summary>
        /// `assetsMirrorIssues`：每条镜像声明的 sha256 必须等于**包内容器**算出来的摘要（不等只停用那条镜像，
        /// 不拒包）。服务端一次网络请求都不发 —— 这里只回答「作者声明的镜像是不是在说这一份字节」。
        /// </summary>
        public static List<(string Id, string Code, string Reason)> MirrorIssues(Dictionary<string, object> manifest, string digest)
        {
            var issues = new List<(string, string, string)>();
            if (manifest == null || !(manifest.TryGetValue("assets", out var rawDecl) && rawDecl is Dictionary<string, object> decl)) return issues;
            if (!(decl.TryGetValue("mirrors", out var rawMirrors) && rawMirrors is List<object> mirrors)) return issues;
            string known = digest != null && digest.Length == 64 && digest.All(ch => (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f'))
                ? digest : null;
            foreach (var raw in mirrors)
            {
                if (!(raw is Dictionary<string, object> m)) continue;
                string id = Str(m, "id");
                if (id == null) continue;
                if (known == null)
                {
                    issues.Add((id, "ASSETS_MIRROR_NO_DIGEST",
                        $"assets.mirrors[\"{id}\"] cannot be used: this pack's own container digest was not established, so there is nothing to compare its declared sha256 against"));
                    continue;
                }
                if (!Equals(Str(m, "sha256"), known))
                {
                    issues.Add((id, "ASSETS_MIRROR_DIGEST_MISMATCH",
                        $"assets.mirrors[\"{id}\"].sha256 is {JsStr(Str(m, "sha256"))}, but the container inside the pack hashes to {known} — a mirror may only serve the very bytes this pack ships, so this mirror is disabled"));
                }
            }
            return issues;
        }

        /// <summary>`readSha256Sidecar`：旁挂摘要文件第一段 64 位 hex（找不到 / 不像摘要 ⇒ null）。</summary>
        static string ReadSha256Sidecar(string containerAbs, string algorithm)
        {
            string text;
            try { text = File.ReadAllText(containerAbs + "." + algorithm); }
            catch { return null; }
            var match = System.Text.RegularExpressions.Regex.Match(text, "^\\s*([0-9a-fA-F]{64})(\\s|$)");
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }

        static string JsStr(string s) => s == null ? "undefined" : s;

        /// <summary>返回第一条（或一组）问题；空数组 = 这个包过得了声明判据。</summary>
        public static List<(string Code, string Reason)> Check(Dictionary<string, object> manifest, string dir)
        {
            var issues = new List<(string, string)>();
            if (manifest == null || string.IsNullOrEmpty(dir)) return issues;
            string root = Path.GetFullPath(dir);

            // `playtest.directToHand` 只能点名本包 `chess.json` 里真的有的 id（或 `overrides` 里声明的官方 id）。
            // 排在最前是 `loadWorkshop` 的顺序（试玩名单先于面板 / 资源 / 其余声明判据）。
            if (manifest.TryGetValue("playtest", out var rawPlaytest) && rawPlaytest is Dictionary<string, object> playtest
                && playtest.TryGetValue("directToHand", out var rawHand) && rawHand is List<object> hand)
            {
                var own = new HashSet<string>(StringComparer.Ordinal);
                string chessFile = Path.Combine(root, "chess.json");
                if (File.Exists(chessFile))
                {
                    try
                    {
                        var chess = Stronghold.Sim.Json.Parse(File.ReadAllText(chessFile)) as Dictionary<string, object>;
                        if (chess != null) foreach (var key in chess.Keys) own.Add(key);
                    }
                    catch { /* 读不出来：当成一个都没有 */ }
                }
                var overrides = new HashSet<string>(StringComparer.Ordinal);
                if (manifest.TryGetValue("overrides", out var rawOverrides) && rawOverrides is List<object> overrideList)
                    foreach (var item in overrideList) if (item is string rule) overrides.Add(rule);
                var unknown = new List<string>();
                foreach (var item in hand)
                {
                    if (!(item is string id) || id.Length == 0) continue;
                    if (own.Contains(id) || overrides.Contains("chess:" + id)) continue;
                    if (!unknown.Contains(id)) unknown.Add(id);
                }
                if (unknown.Count > 0)
                {
                    issues.Add(("PLAYTEST_UNKNOWN_CHESS",
                        $"playtest.directToHand may only name a chess record THIS pack ships (or an official id this pack declares in overrides): "
                        + string.Join(", ", unknown.Select(id => "\"" + id + "\""))));
                }
            }

            // `client.panels` / `client.screens`：模块必须真的在包里、是 `.js`；样式表是 `.css`。
            var client = manifest.TryGetValue("client", out var rawClient) ? rawClient as Dictionary<string, object> : null;
            if (client != null)
            {
                foreach (var kind in new[] { ("panels", "panel"), ("screens", "screen") })
                {
                    if (!(client.TryGetValue(kind.Item1, out var rawList) && rawList is List<object> list)) continue;
                    foreach (var raw in list)
                    {
                        if (!(raw is Dictionary<string, object> entry)) continue;
                        string id = Str(entry, "id") ?? "";
                        string module = Str(entry, "module") ?? "";
                        if (FileIssue(root, module, ".js") is { } moduleIssue)
                        {
                            string code = kind.Item2 == "screen" ? "CLIENT_BAD_SCREEN_MODULE" : "CLIENT_BAD_PANEL_MODULE";
                            issues.Add((code, $"client.{kind.Item1}[\"{id}\"].module \"{module}\" {moduleIssue} (this channel serves code, and only the pack's own)"));
                            continue;
                        }
                        if (entry.TryGetValue("styles", out var rawStyles) && rawStyles is List<object> styles)
                        {
                            foreach (var rawStyle in styles)
                            {
                                string style = rawStyle as string ?? "";
                                if (FileIssue(root, style, ".css") is { } styleIssue)
                                {
                                    string code = kind.Item2 == "screen" ? "CLIENT_BAD_SCREEN_STYLE" : "CLIENT_BAD_PANEL_STYLE";
                                    issues.Add((code, $"client.{kind.Item1}[\"{id}\"].styles \"{style}\" {styleIssue} (this channel serves a stylesheet, and only the pack's own)"));
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            // `server.meta` / `server.modules` / `server.battle` / `server.room`：声明的模块必须真的在包里、可读，
            // 而且源码要过**静态确定性扫描**（`PackSourceScans`，逐行移植自四处装载器；扫描必须挡在 import 之前）。
            // 顺序 = `server/index.js` 的装载顺序：meta → server.modules → battle → room（同一个裁剪点，先到先报）。
            var server = manifest.TryGetValue("server", out var rawServer) ? rawServer as Dictionary<string, object> : null;
            if (server != null)
            {
                string packId = Str(manifest, "id") ?? "";
                if (server.TryGetValue("meta", out var rawMetaDecl) && rawMetaDecl is Dictionary<string, object> metaDecl)
                {
                    string module = Str(metaDecl, "module") ?? "";
                    string rel = ResolveRel(root, module);
                    if (rel == null)
                        issues.Add(("META_BAD_PATH", $"server.meta.module \"{module}\" must resolve inside the pack"));
                    else if (!File.Exists(rel))
                        issues.Add(("META_BAD_MODULE", $"server.meta.module \"{module}\" is not a readable file inside the pack"));
                    else
                    {
                        var scan = PackSourceScans.Meta(ReadTextOrNull(rel), packId, module);
                        if (scan != null) issues.Add((scan.Code, scan.Reason));
                    }
                }
                // `server.modules[*].entry`
                if (server.TryGetValue("modules", out var rawModules) && rawModules is List<object> modules)
                {
                    foreach (var raw in modules)
                    {
                        if (!(raw is Dictionary<string, object> mod)) continue;
                        string id = Str(mod, "id") ?? "";
                        string entry = Str(mod, "entry") ?? "";
                        string rel = ResolveRel(root, entry);
                        if (rel == null)
                        {
                            issues.Add(("MODULES_BAD_ENTRY", $"server.modules[\"{id}\"].entry \"{entry}\" must resolve inside the pack"));
                            break;
                        }
                        if (!File.Exists(rel))
                        {
                            issues.Add(("MODULES_BAD_ENTRY", $"server.modules[\"{id}\"].entry \"{entry}\" is not a readable file inside the pack"));
                            break;
                        }
                        var scan = PackSourceScans.Modules(ReadTextOrNull(rel), packId, id);
                        if (scan != null) { issues.Add((scan.Code, scan.Reason)); break; }
                    }
                }
                foreach (var key in new[] { "battle", "room" })
                {
                    if (!(server.TryGetValue(key, out var rawDecl) && rawDecl is Dictionary<string, object> decl)) continue;
                    string module = Str(decl, "module") ?? "";
                    string prefix = key.ToUpperInvariant();
                    string rel = ResolveRel(root, module);
                    if (rel == null)
                    {
                        issues.Add((prefix + "_BAD_PATH", $"server.{key}.module \"{module}\" must resolve inside the pack"));
                        continue;
                    }
                    if (!File.Exists(rel))
                    {
                        issues.Add((prefix + "_BAD_MODULE", $"server.{key}.module \"{module}\" is not a readable file inside the pack"));
                        continue;
                    }
                    var text = ReadTextOrNull(rel);
                    var scan = key == "battle" ? PackSourceScans.Battle(text, packId) : PackSourceScans.Room(text, packId);
                    if (scan != null) issues.Add((scan.Code, scan.Reason));
                }
            }

            // `pack.json.i18n`：每个 `.json` 必须在包里、是对象、值是字符串（键不以 `_` 开头）。
            if (manifest.TryGetValue("i18n", out var rawI18n) && rawI18n is Dictionary<string, object> i18n)
            {
                foreach (var lang in i18n.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    string rel = i18n[lang] as string ?? "";
                    string abs = ResolveRel(root, rel);
                    if (abs == null)
                    {
                        issues.Add(("I18N_BAD_FILE", $"i18n[\"{lang}\"] must resolve inside the pack (got \"{rel}\")"));
                        break;
                    }
                    Dictionary<string, object> entries;
                    try
                    {
                        entries = Stronghold.Sim.Json.Parse(File.ReadAllText(abs)) as Dictionary<string, object>;
                    }
                    catch (Exception e)
                    {
                        issues.Add(("I18N_BAD_FILE", !File.Exists(abs)
                            ? $"i18n[\"{lang}\"] is declared in pack.json but \"{rel}\" is missing from the pack"
                            : $"i18n[\"{lang}\"] (\"{rel}\") is not readable JSON: {e.Message}"));
                        break;
                    }
                    if (entries == null || entries.Any(kv => kv.Key.Length == 0 || kv.Key.StartsWith("_", StringComparison.Ordinal) || !(kv.Value is string)))
                    {
                        issues.Add(("I18N_BAD_VALUE", $"i18n[\"{lang}\"] (\"{rel}\") must map a non-\"_\", non-empty key to a string"));
                        break;
                    }
                }
            }

            // `pack.json.notices`：公告 / 鸣谢声明的 `.json` 必须在包里且是合法 JSON。
            if (manifest.TryGetValue("notices", out var rawNotices) && rawNotices is Dictionary<string, object> notices)
            {
                foreach (var field in new[] { "announcement", "credits" })
                {
                    string rel = Str(notices, field);
                    if (string.IsNullOrEmpty(rel)) continue;
                    string abs = ResolveRel(root, rel);
                    if (abs == null)
                    {
                        issues.Add(("NOTICES_BAD_PATH", $"notices.{field} \"{rel}\" must resolve inside the pack"));
                        break;
                    }
                    try { Stronghold.Sim.Json.Parse(File.ReadAllText(abs)); }
                    catch
                    {
                        issues.Add(("NOTICES_BAD_FILE", File.Exists(abs)
                            ? $"notices.{field} \"{rel}\" is not valid JSON"
                            : $"notices.{field} \"{rel}\" is declared in pack.json but is not a readable file inside the pack"));
                        break;
                    }
                }
            }

            // `pack.json.fx.manifest`：必须在包自己的 `assets/` 下、是带 `groups` 表的 JSON 对象。
            if (manifest.TryGetValue("fx", out var rawFx) && rawFx is Dictionary<string, object> fx)
            {
                string rel = Str(fx, "manifest");
                if (!string.IsNullOrEmpty(rel))
                {
                    string assetsRoot = Path.GetFullPath(Path.Combine(root, "assets"));
                    string abs = ResolveRel(assetsRoot, rel);
                    if (abs == null || abs == assetsRoot)
                    {
                        issues.Add(("FX_BAD_MANIFEST", $"fx.manifest \"{rel}\" must resolve inside the pack's own assets/ folder"));
                    }
                    else if (!File.Exists(abs))
                    {
                        issues.Add(("FX_MANIFEST_BAD", $"fx.manifest is declared in pack.json but \"assets/{rel}\" is missing from the pack"));
                    }
                    else
                    {
                        Dictionary<string, object> doc;
                        try { doc = Stronghold.Sim.Json.Parse(File.ReadAllText(abs)) as Dictionary<string, object>; }
                        catch (Exception e)
                        {
                            issues.Add(("FX_MANIFEST_BAD", $"fx.manifest (\"assets/{rel}\") is not readable JSON: {e.Message}"));
                            doc = null;
                        }
                        if (doc != null && (!doc.TryGetValue("groups", out var rawGroups) || !(rawGroups is Dictionary<string, object>)))
                            issues.Add(("FX_MANIFEST_BAD", $"fx.manifest (\"assets/{rel}\") must be a JSON object with a \"groups\" table — it is the fx file list the client reads"));
                    }
                }
            }

            // `playtest.directToHand` 的成员资格在函数开头判过了（与 `loadWorkshop` 同一个先后）。
            return issues;
        }

        /// <summary>
        /// `preDispatchIssues`：`server.preDispatch` 的模块 / 策略文件必须在包里、策略必须是 JSON **对象**、
        /// `intercepts` 必须是本机协议（`shared/protocol.js C2S` → `ProtocolC2S.C2S`）里的消息类型。
        /// 形状层已经判过 path / 扩展名 / 类型成员资格；这一层是**磁盘与协议收窄**的兜底（一份声明可以比协议活得久）。
        /// 模块能不能 `import`、`validatePolicy` 怎么说，留给装配路径（本服务器不执行包代码）。
        /// </summary>
        public static List<(string Code, string Reason)> CheckPreDispatch(Dictionary<string, object> manifest, string dir)
        {
            var issues = new List<(string, string)>();
            if (manifest == null || string.IsNullOrEmpty(dir)) return issues;
            var server = manifest.TryGetValue("server", out var rawServer) ? rawServer as Dictionary<string, object> : null;
            var pre = server != null && server.TryGetValue("preDispatch", out var rawPre) ? rawPre as Dictionary<string, object> : null;
            if (pre == null) return issues;
            string root = Path.GetFullPath(dir);
            string module = Str(pre, "module") ?? "";
            string policyRel = Str(pre, "policy") ?? "";
            string moduleAbs = ResolveRel(root, module);
            string policyAbs = ResolveRel(root, policyRel);
            if (moduleAbs == null || policyAbs == null)
            {
                issues.Add(("PREDISPATCH_BAD_PATH",
                    $"server.preDispatch paths must resolve inside the pack (module \"{module}\", policy \"{policyRel}\")"));
                return issues;
            }
            if (!File.Exists(moduleAbs))
            {
                issues.Add(("PREDISPATCH_BAD_MODULE", $"server.preDispatch.module \"{module}\" is not a readable file inside the pack"));
                return issues;
            }
            if (!File.Exists(policyAbs))
            {
                issues.Add(("PREDISPATCH_BAD_POLICY", $"server.preDispatch.policy \"{policyRel}\" is not a readable file inside the pack"));
                return issues;
            }
            object parsed;
            try { parsed = Stronghold.Sim.Json.Parse(File.ReadAllText(policyAbs)); }
            catch (Exception e)
            {
                issues.Add(("PREDISPATCH_BAD_POLICY", $"server.preDispatch.policy \"{policyRel}\" is not readable JSON: {e.Message}"));
                return issues;
            }
            if (!(parsed is Dictionary<string, object>))
            {
                issues.Add(("PREDISPATCH_BAD_POLICY", $"server.preDispatch.policy \"{policyRel}\" must be a JSON object (the hook's own data)"));
                return issues;
            }
            var known = new HashSet<string>(Stronghold.Sim.ProtocolC2S.C2S.Keys, StringComparer.Ordinal);
            var intercepts = pre.TryGetValue("intercepts", out var rawIntercepts) && rawIntercepts is List<object> list
                ? list : new List<object>();
            var unknown = intercepts.Where(t => !(t is string ts) || !known.Contains(ts)).ToList();
            if (unknown.Count > 0)
            {
                issues.Add(("PREDISPATCH_UNKNOWN_TYPE",
                    "server.preDispatch.intercepts: " + string.Join(", ", unknown.Select(t => "\"" + JsStr(t as string) + "\""))
                    + " — not a message type of the protocol this server runs (shared/protocol.js C2S)"));
            }
            return issues;
        }

        /// <summary>读一份 UTF-8 文本；读不出来 ⇒ null（调用方只在 `File.Exists` 已过时才用）。</summary>
        static string ReadTextOrNull(string abs)
        {
            try { return File.ReadAllText(abs); }
            catch { return null; }
        }

        /// <summary>包内相对路径 → 绝对路径（不在包内 / 空 / 绝对路径 ⇒ null）。</summary>
        static string ResolveRel(string root, string rel)
        {
            if (string.IsNullOrEmpty(rel) || Path.IsPathRooted(rel)) return null;
            var segments = rel.Split('/');
            if (segments.Any(s => s.Length == 0 || s == "." || s == ".." || s.StartsWith(".", StringComparison.Ordinal))) return null;
            string abs = Path.GetFullPath(Path.Combine(root, string.Join(Path.DirectorySeparatorChar.ToString(), segments)));
            string rootFull = Path.GetFullPath(root);
            return abs == rootFull || abs.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? abs : null;
        }

        /// <summary>声明一个包内文件时的两类问题：形状不对 / 文件不存在。</summary>
        static string FileIssue(string root, string rel, string ext)
        {
            if (string.IsNullOrEmpty(rel) || Path.IsPathRooted(rel) || !rel.EndsWith(ext, StringComparison.Ordinal))
                return $"is not a pack-relative {ext} file inside the pack";
            string abs = ResolveRel(root, rel);
            if (abs == null) return $"is not a pack-relative {ext} file inside the pack";
            return File.Exists(abs) ? null : "is declared in pack.json but is not a readable file inside the pack";
        }

        static string Str(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var raw) ? raw as string : null;
    }
}
