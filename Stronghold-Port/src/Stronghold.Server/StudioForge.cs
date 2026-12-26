// Stronghold.Server / StudioForge.cs
//
// 逐行移植自原工程 server/plugins/forgeImport.js 的 `importForge(source, opts)` 与
// server/studio/index.js 的 forge 路由（第 670 批）：
//   * 上传形状：`{ zip: base64 }` / `{ files: [{ name, data }] }`（不接受服务器路径）；
//   * 计划 → allocateIds → buildProducts → 暂存目录写文件 → 每个产品 pack + 严格检查 → 写 IMPORT-REPORT.md → 提交；
//   * 安全码（PLUGIN_FORGE_INPUT / ZIP / JSON / ID / EXISTS）由路由转成 HTTP 400；检查失败留在报告的 issues 里（HTTP 200）。
// 与原版的差异（已知）：
//   * 本移植没有 acorn：计划层的 kits / 面板走“parse 不可用”的同一路径；
//   * `openValidationView` 的“视图”用 `PackIndex.Scan` 的多插件目录（安装的 + 暂存的）实现，不建 junction 临时目录；
//     外观产品走 `ResolveVisualSet`，内容产品走整份 `buildContentSet`（problems 取第一处、warnings 条数也判失败）。
//   * 失败时的临时目录清理与回滚按原版的语义（只删本次创建的目标目录）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Http;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal sealed partial class Studio
    {
        static readonly HashSet<string> ForgeSafety = new HashSet<string>(StringComparer.Ordinal)
        { "PLUGIN_FORGE_INPUT", "PLUGIN_FORGE_ZIP", "PLUGIN_FORGE_JSON", "PLUGIN_FORGE_ID", "PLUGIN_FORGE_EXISTS" };

        static bool ForgeTruthy(object v) => Json.Truthy(v);

        static object FGet(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static string ForgeStr(object v) => Wire.Str(v);

        /// <summary>`forgeUpload(body)`：`{ zip }` 或 `{ files }`，否则 400。</summary>
        ForgeFiles ForgeUpload(Dictionary<string, object> body)
        {
            object zip = Get(body, "zip");
            if (zip is string zipText && zipText.Length > 0)
            {
                byte[] buf;
                try { buf = Convert.FromBase64String(zipText); }
                catch (FormatException) { buf = Array.Empty<byte>(); }
                if (buf.Length == 0)
                    throw new StudioError("PLUGIN_FORGE_INPUT", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "empty zip" }, "empty zip");
                double cap = Manifests.PLUGIN_MAX_BYTES;
                string capText = "zip is larger than " + GameLogicShared.JsNum(cap / 1048576.0) + " MB";
                if (buf.Length > cap)
                    throw new StudioError("PLUGIN_FORGE_ZIP", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = capText }, capText);
                return ForgeImport.ReadUntrustedZip(buf);
            }
            if (Get(body, "files") is List<object> list)
            {
                if (list.Count == 0)
                    throw new StudioError("PLUGIN_FORGE_INPUT", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "no files" }, "no files");
                double fileCap = (double)Manifests.PLUGIN_LIMITS["files"];
                if (list.Count > fileCap)
                    throw new StudioError("PLUGIN_FORGE_ZIP", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "more than " + ForgeStr(fileCap) + " files" },
                        "more than " + ForgeStr(fileCap) + " files");
                var map = new ForgeFiles();
                long total = 0;
                double byteCap = Manifests.PLUGIN_MAX_BYTES;
                string byteCapText = "files are larger than " + GameLogicShared.JsNum(byteCap / 1048576.0) + " MB";
                foreach (var fRaw in list)
                {
                    string name = FGet(fRaw, "name") is string n ? n.Replace('\\', '/') : "";
                    object data = FGet(fRaw, "data");
                    if (name.Length == 0 || !(data is string dataText))
                        throw new StudioError("PLUGIN_FORGE_INPUT", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "each file needs a name and base64 data" },
                            "each file needs a name and base64 data");
                    byte[] bytes;
                    try { bytes = Convert.FromBase64String(dataText); }
                    catch (FormatException)
                    {
                        throw new StudioError("PLUGIN_FORGE_INPUT", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "each file needs a name and base64 data" },
                            "each file needs a name and base64 data");
                    }
                    total += bytes.Length;
                    if (bytes.Length > byteCap || total > byteCap)
                        throw new StudioError("PLUGIN_FORGE_ZIP", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = byteCapText },
                            byteCapText);
                    if (map.Has(name))
                        throw new StudioError("PLUGIN_FORGE_ZIP", 400,
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = Slice80(name) + ": duplicate name" },
                            Slice80(name) + ": duplicate name");
                    map.Set(name, bytes);
                }
                return map;
            }
            throw new StudioError("PLUGIN_FORGE_INPUT", 400,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "send a zip or a file list, not a path on the server" },
                "send a zip or a file list, not a path on the server");
        }

        static string Slice80(string s) => s.Length > 80 ? s.Substring(0, 80) : s;

        /// <summary>`issues.push({ code: 'PLUGIN_INVALID', detail: `${id}: ${text}` })`（同一条只留一次）。</summary>
        static void ForgeAddIssue(List<object> issues, string id, object row)
        {
            string text = row is string s ? s
                : FGet(row, "message") as string ?? FGet(row, "code") as string ?? ForgeStr(row);
            string detail = id + ": " + text;
            if (issues.Any(i => Equals(FGet(i, "detail"), detail))) return;
            issues.Add(KitShared.M("code", "PLUGIN_INVALID", "detail", detail));
        }

        /// <summary>`importForge(source, opts)`：返回 `{ ok, wrote, dryRun, issues, report, markdown }`。</summary>
        Dictionary<string, object> ForgeRun(Dictionary<string, object> body, bool dryRun)
        {
            var issues = new List<object>();
            string dataDir = Path.Combine(_root, "data");

            Dictionary<string, object> Empty(string check, string markdown)
            {
                var report = ForgeImport.StableJson(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["assumed"] = new List<object>(), ["check"] = check, ["dryRun"] = dryRun, ["issues"] = issues,
                    ["markdown"] = "", ["ok"] = false,
                    ["pack"] = KitShared.M("id", "", "name", "", "version", ""),
                    ["primary"] = null, ["products"] = new List<object>(), ["skipped"] = new List<object>(), ["wrote"] = false,
                }) as Dictionary<string, object>;
                report["markdown"] = markdown;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = false, ["wrote"] = false, ["dryRun"] = dryRun, ["issues"] = issues,
                    ["report"] = report, ["markdown"] = markdown,
                };
            }

            try
            {
                var files = ForgeUpload(body);
                var planOpts = new ForgePlanOptions
                {
                    Id = Get(body, "id") is string idText && idText.Length > 0
                        ? (object)(idText.Length > 64 ? idText.Substring(0, 64) : idText) : null,
                    ContentId = null,
                    DataDir = dataDir,
                    Vanilla = _registry != null
                        ? (object)_registry.VanillaAssets() : null,
                    Scripts = !Equals(Get(body, "noScripts"), true),
                    Parse = false,
                };
                var planned = ForgeImport.PlanForgeImport(files, planOpts);
                var meta = planned.meta;
                if (Get(meta, "officialNeeded") is List<object> officialNeeded && officialNeeded.Count > 0)
                {
                    // 原版 ensureOfficialTables：名册外的官方干员要六张本地表；缺表时（非离线）按需下载后重新计划，
                    // 抓取结果进报告的 officialTables，失败原因追加到「tables unavailable」那条 skipped 的 en 文案。
                    bool offline = Equals(Get(body, "offline"), true);
                    var neededIds = officialNeeded.Select(ForgeStr).ToList();
                    string reason = "Forge import needs official operators outside the roster (" + string.Join(", ", neededIds) + ")";
                    var prepared = OfficialTables.Ensure(Path.GetFullPath(Path.Combine(dataDir, "..")), reason, offline, neededIds);
                    planned = ForgeImport.PlanForgeImport(files, planOpts);
                    meta = planned.meta;
                    meta["officialTables"] = prepared.lines.Cast<object>().ToList();
                    if (prepared.failures.Count > 0)
                        foreach (var rowRaw in Get(meta, "skipped") as List<object> ?? new List<object>())
                            if (rowRaw is Dictionary<string, object> row && ForgeStr(Get(row, "en")).Contains("tables unavailable"))
                                row["en"] = ForgeStr(Get(row, "en")) + " Download unavailable: " + string.Join("; ", prepared.failures);
                }
                if (planned.roles.Count == 0)
                {
                    bool manual = (Get(meta, "manualPanels") is List<object> mp && mp.Count > 0)
                        || (Get(meta, "manualReasons") is List<object> mr && mr.Count > 0);
                    var report = ForgeImport.PublicReport(meta, new List<Dictionary<string, object>>(), null,
                        false, dryRun,
                        manual ? "需要人工适配 · needs manual adaptation（见原因、面板及建议插槽）。" : "没有可导入的内容。",
                        new List<object>());
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ok"] = true, ["wrote"] = false, ["dryRun"] = dryRun, ["issues"] = new List<object>(),
                        ["report"] = ForgeImport.StableJson(report), ["markdown"] = Get(report, "markdown"),
                    };
                }
                var alloc = ForgeImport.AllocateIds((string)Get(meta, "base"), planned.roles, null);
                if (alloc.error != null || alloc.ids == null)
                    throw new ForgeImportError("PLUGIN_FORGE_ID", alloc.error ?? "no id");
                var built = ForgeImport.BuildProducts(meta, alloc.ids, alloc.primary);
                foreach (var p in built)
                {
                    string id = (string)p["id"];
                    if (Directory.Exists(Path.Combine(_pluginsDir, id)) || File.Exists(Path.Combine(_pluginsDir, id)))
                        throw new ForgeImportError("PLUGIN_FORGE_EXISTS", id);
                }
                if (!dryRun) Directory.CreateDirectory(_pluginsDir);
                string stage = dryRun
                    ? Directory.CreateTempSubdirectory("forge-import-").FullName
                    : Path.Combine(_pluginsDir, ".forge-import-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(stage);
                var created = new List<string>();
                try
                {
                    foreach (var p in built)
                    {
                        string id = (string)p["id"];
                        string dir = Path.Combine(stage, id);
                        ForgeWriteTree(dir, (Dictionary<string, object>)p["files"], (Dictionary<string, object>)p["manifest"]);
                        if (Equals(p["class"], "cosmetic")) ForgeDropUnreadableModels(dir, meta);
                        // `packPlugin(dir)` + `checkPluginFolder(dir)`：pack 的 problems 与 check 的 problems/warnings
                        // 都是 PLUGIN_INVALID；外观 / 内容的集合复核在整批写完之后走 openValidationView。
                        var packed = _pack.PackDir(dir);
                        var buildProblems = FGet(FGet(packed, "build"), "problems") as List<object> ?? new List<object>();
                        foreach (var row in buildProblems) ForgeAddIssue(issues, id, row);
                        if (!Equals(FGet(packed, "wrote"), true) && buildProblems.Count == 0)
                            ForgeAddIssue(issues, id, "pack wrote nothing");
                        var checkedFolder = _check.Check(dir, "plugins/" + id + "/");
                        foreach (var row in (FGet(checkedFolder, "problems") as List<object> ?? new List<object>())
                            .Concat(FGet(checkedFolder, "warnings") as List<object> ?? new List<object>()))
                            ForgeAddIssue(issues, id, row);
                    }
                    if (issues.Count == 0)
                    {
                        // 原版 `openValidationView`（forgeImport.js 3270–3287）：把「已安装插件 + 暂存产品」都当成插件的
                        // 临时注册表；外观产品走 visual set（resolve 的 error 与 warnings 都算失败），内容产品整份 buildContentSet
                        // （第一处 problem 的 code 当 issue code，warning 条数也判失败）。
                        var view = PackIndex.Scan(_root, Manifests.PLUGIN_APP_VERSION, null, "0.0.0.0",
                            Environment.GetEnvironmentVariable("SP_PLUGIN_SCRIPTS"),
                            new List<string> { _pluginsDir, stage });
                        foreach (var p in built)
                        {
                            string id = (string)p["id"];
                            if (Equals(p["class"], "cosmetic"))
                            {
                                var manifest = p["manifest"] as Dictionary<string, object>;
                                string scope = FGet(manifest, "scope") is List<object> scopes && scopes.Any(x => Equals(x, "room"))
                                    ? "room" : "personal";
                                var got = view.ResolveVisualSet(new List<string> { id }, scope);
                                if (!Equals(FGet(got, "ok"), true))
                                {
                                    string detail = (id + ": visual set " + ForgeStr(FGet(got, "error") ?? "") + " "
                                        + ForgeStr(FGet(got, "detail") ?? "")).Trim();
                                    issues.Add(KitShared.M("code", "PLUGIN_INVALID", "detail", detail));
                                }
                                else
                                {
                                    var set = FGet(got, "set") as Dictionary<string, object>;
                                    int problems = (FGet(set, "problems") as List<object>)?.Count ?? 0;
                                    int warnings = (FGet(set, "warnings") as List<object>)?.Count ?? 0;
                                    if (problems > 0 || warnings > 0)
                                        issues.Add(KitShared.M("code", "PLUGIN_INVALID", "detail",
                                            id + ": visual set " + problems.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                            + " problems, " + warnings.ToString(System.Globalization.CultureInfo.InvariantCulture) + " warnings"));
                                }
                            }
                            if (Equals(p["class"], "content"))
                            {
                                // 原版 `buildContentSet` 的 try/catch：组合里抛出的错误也是一条 PLUGIN_CONTENT_FORMAT。
                                ContentBuild set;
                                try { set = _gameplay.BuildContentSetFor(view, id); }
                                catch (Exception e)
                                {
                                    issues.Add(KitShared.M("code", "PLUGIN_CONTENT_FORMAT", "detail", id + ": " + e.Message));
                                    continue;
                                }
                                if (set == null || set.Problems.Count > 0)
                                {
                                    var first = set?.Problems.FirstOrDefault() as Dictionary<string, object>;
                                    object code = FGet(first, "code") ?? "PLUGIN_INVALID";
                                    object message = FGet(first, "message") ?? FGet(first, "code") ?? "content set failed";
                                    issues.Add(KitShared.M("code", code, "detail", id + ": " + ForgeStr(message)));
                                }
                                else if (set.Set != null && set.Set.Warnings.Count > 0)
                                {
                                    issues.Add(KitShared.M("code", "PLUGIN_INVALID", "detail",
                                        id + ": content set " + set.Set.Warnings.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " warnings"));
                                }
                            }
                        }
                    }
                    if (issues.Count > 0)
                    {
                        string checkText = string.Join("\n", issues.Select(i => ForgeStr(FGet(i, "code")) + ": " + ForgeStr(FGet(i, "detail"))));
                        var failed = ForgeImport.PublicReport(meta, built, alloc.ids[alloc.primary], false, dryRun, checkText, issues);
                        return new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["ok"] = false, ["wrote"] = false, ["dryRun"] = dryRun, ["issues"] = issues,
                            ["report"] = ForgeImport.StableJson(failed), ["markdown"] = Get(failed, "markdown"),
                        };
                    }
                    var primary = built.FirstOrDefault(p => Equals(p["role"], alloc.primary)) ?? built[0];
                    var report = ForgeImport.PublicReport(meta, built, (string)primary["id"], !dryRun, dryRun,
                        "check --strict 与 pack 通过；外观走 visual set，数据走 content set。", new List<object>());
                    string markdown = (string)Get(report, "markdown");
                    if (!dryRun)
                    {
                        string primaryId = (string)primary["id"];
                        File.WriteAllText(Path.Combine(stage, primaryId, "IMPORT-REPORT.md"), markdown, new UTF8Encoding(false));
                        if (Equals(primary["class"], "script"))
                        {
                            var again = _pack.PackDir(Path.Combine(stage, primaryId));
                            if (!Equals(Get(again, "wrote"), true))
                                throw new ForgeImportError("PLUGIN_FORGE_ZIP", primaryId + ": the lock could not be written again");
                        }
                        try
                        {
                            foreach (var p in built)
                            {
                                string id = (string)p["id"];
                                string dest = Path.Combine(_pluginsDir, id);
                                if (Directory.Exists(dest) || File.Exists(dest))
                                {
                                    var err = new ForgeImportError("PLUGIN_FORGE_ZIP", "the import could not be written (EEXIST)");
                                    throw err;
                                }
                                Directory.Move(Path.Combine(stage, id), dest);
                                created.Add(dest);
                            }
                        }
                        catch (Exception e)
                        {
                            foreach (var dest in Enumerable.Reverse(created))
                            {
                                try { Directory.Delete(dest, true); } catch { /* 报告写盘的错误 */ }
                            }
                            if (e is ForgeImportError) throw;
                            throw new ForgeImportError("PLUGIN_FORGE_ZIP", "the import could not be written (error)");
                        }
                    }
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ok"] = true, ["wrote"] = !dryRun, ["dryRun"] = dryRun, ["issues"] = new List<object>(),
                        ["report"] = ForgeImport.StableJson(report), ["markdown"] = markdown,
                    };
                }
                finally
                {
                    try { Directory.Delete(stage, true); } catch { }
                }
            }
            catch (ForgeImportError e)
            {
                issues.Add(KitShared.M("code", e.Code, "detail", e.Detail));
                string check = e.Code + ": " + e.Detail;
                string markdown = "# 导入报告 IMPORT-REPORT\n\n没有写入。\n\n- " + e.Code + "：" + e.Detail + "\n";
                return Empty(check, markdown);
            }
            catch (IOException)
            {
                string detail = "the import could not be written (error)";
                issues.Add(KitShared.M("code", "PLUGIN_FORGE_ZIP", "detail", detail));
                return Empty("PLUGIN_FORGE_ZIP: " + detail,
                    "# 导入报告 IMPORT-REPORT\n\n没有写入。\n\n- PLUGIN_FORGE_ZIP：" + detail + "\n");
            }
        }

        /// <summary>
        /// `dropUnreadableModels(dir)`（原工程 forgeImport.js 3129–3161）：暂存的外观插件里每个 Spine 模型按 pack 的方式
        /// 读一次骨架；读不了 / 没有动画就只把这个模型从 assets.json 删掉并在报告里点名，其余照常。
        /// 返回的行追加到 meta.skipped（原版同样 push 进 planned.meta.skipped）。
        /// </summary>
        static void ForgeDropUnreadableModels(string dir, Dictionary<string, object> meta)
        {
            string assetsPath = Path.Combine(dir, "assets.json");
            if (!File.Exists(assetsPath)) return;
            object assets;
            try { assets = Json.Parse(File.ReadAllText(assetsPath)); }
            catch { return; }
            bool Has(string rel)
            {
                try { return File.Exists(Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar))); }
                catch { return false; }
            }
            var ctx = KitShared.M(
                "has", (Func<string, bool>)Has,
                "permissions", new List<object> { "assets.add", "assets.override" });
            var ov = Visual.ReadAssetOverlay(assets, ctx);
            var models = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var opRaw in FGet(ov, "ops") as List<object> ?? new List<object>())
            {
                var spine = FGet(opRaw, "spine") as Dictionary<string, object>;
                string skel = spine != null ? FGet(spine, "skel") as string : null;
                if (string.IsNullOrEmpty(skel) || !seen.Add(skel)) continue;
                string atlas = FGet(spine, "atlas") as string;
                if (string.IsNullOrEmpty(atlas))
                    atlas = System.Text.RegularExpressions.Regex.Replace(skel, "\\.skel$", ".atlas",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                models.Add(new KeyValuePair<string, string>(skel, atlas));
            }
            var skippedRows = FGet(meta, "skipped") as List<object>;
            bool changed = false;
            foreach (var model in models)
            {
                string skel = model.Key;
                string why = null;
                try
                {
                    var info = SpineAtlas.Info(File.ReadAllText(Path.Combine(dir, model.Value.Replace('/', Path.DirectorySeparatorChar))));
                    var regions = new HashSet<string>(
                        (FGet(info, "regions") as List<object> ?? new List<object>()).Select(ForgeStr), StringComparer.Ordinal);
                    var parsed = SpineSkel.Parse(
                        File.ReadAllBytes(Path.Combine(dir, skel.Replace('/', Path.DirectorySeparatorChar))), regions);
                    if (parsed.Animations.Count == 0) why = skel + ": the skeleton has no animations";
                }
                catch (Exception e)
                {
                    string text = e.Message;
                    if (text.Length > 120) text = text.Substring(0, 120);
                    why = skel + ": not a Spine 3.8 skeleton the client can read (" + text + ")";
                }
                if (why == null) continue;
                ForgeImport.RemoveSpineValue(assets, skel);
                changed = true;
                skippedRows?.Add(KitShared.M(
                    "path", skel,
                    "zh", "读不了骨架 " + skel + "（" + why + "），只丢掉这个模型，其余照常导入。",
                    "en", "Could not read skeleton " + skel + " (" + why + "); only this model was dropped."));
            }
            if (!changed) return;
            ForgeImport.PruneEmptyObjects(assets);
            File.WriteAllText(assetsPath, JsJson.StringifyIndent(assets) + "\n", new UTF8Encoding(false));
        }

        /// <summary>`writeTree(dir, files, manifest)`：plugin.json 两空格 + 每个文件（字符串按 UTF-8）。</summary>
        static void ForgeWriteTree(string dir, Dictionary<string, object> files, Dictionary<string, object> manifest)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "plugin.json"), JsJson.StringifyIndent(manifest) + "\n", new UTF8Encoding(false));
            foreach (var kv in files)
            {
                string rel = kv.Key;
                var parts = rel.Split('/');
                if (parts.Any(s => s.Length == 0 || s == "." || s == ".."))
                    throw new ForgeImportError("PLUGIN_FORGE_ZIP", rel);
                string abs = Path.Combine(dir, Path.Combine(parts));
                Directory.CreateDirectory(Path.GetDirectoryName(abs));
                if (kv.Value is byte[] bytes) File.WriteAllBytes(abs, bytes);
                else File.WriteAllText(abs, ForgeStr(kv.Value), new UTF8Encoding(false));
            }
        }
    }
}
