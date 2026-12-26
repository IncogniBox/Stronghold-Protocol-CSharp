using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/contentData.js readContentData`：扫一次就把一个 content 类插件的玩法 JSON 读成**不可变快照**
    /// （`documents` / `files` / `gameplayFiles` / `hash`），之后内容集永远用这一份，不重读磁盘上已改过的文件。
    ///
    ///   * 声明过的每个 JSON：留在插件文件夹内（符号链接一律拒绝）、≤ 8 MB、`jsonProblems` 通过；
    ///   * `operatorTrait` 是编译器的保留键，数据补丁不能伪造归属 / 运行期钉 / 特质代码；
    ///   * `dsl` 部分：DSL 校验通过、必须有 `meta`、`pluginId` 与宿主一致；`data` 部分：`patch:1/ops` 或 `records:1/entries`；
    ///   * 干员记录：`fx` 形状、元数据、`kit.spec` 指向的 JSON、`trait.dsl`（`server/plugins/operatorTraits.js` 的扩展）；
    ///   * `offers` 的传递 `options.source` 也读进来（它同样进 `files`，所以也进 `cs`）；
    ///   * 含 `kind:"plugin"` 的效果 DSL 在快照里被编译成既有的 `fx(kind,{id,skill,dur})`，但文件哈希仍是原始字节。
    ///
    /// `hash` = `sha256(JSON.stringify(gameplayFiles))`，键序是读入顺序（plugin.json 永远是第一个）。
    /// </summary>
    internal sealed class ContentData
    {
        static readonly Regex ReservedTrait = new Regex("\"operatorTrait\"\\s*:", RegexOptions.Compiled);
        static readonly Regex KindPlugin = new Regex("\"kind\"\\s*:\\s*\"plugin\"", RegexOptions.Compiled);

        public sealed class Snapshot
        {
            /// <summary>`documents`：相对路径 → 解析后的文档（插入顺序 = 读入顺序）。</summary>
            public readonly Dictionary<string, object> Documents = new(StringComparer.Ordinal);
            /// <summary>`files`：相对路径 → 原始字节的 sha256（插入顺序 = 读入顺序）。</summary>
            public readonly List<KeyValuePair<string, string>> FileOrder = new();
            public readonly Dictionary<string, object> Files = new(StringComparer.Ordinal);
            /// <summary>`gameplayFiles`：去掉公告 / 主题后的 plugin.json 哈希替换掉清单原始哈希。</summary>
            public readonly Dictionary<string, object> GameplayFiles = new(StringComparer.Ordinal);
            public string Hash;
            /// <summary>`manifestTextWithoutNotices(plugin.json)`（规范 JSON 文本）；取不到时是 null。</summary>
            public string ManifestSource;
        }

        public sealed class Result
        {
            public Snapshot Content;
            public readonly List<Dictionary<string, object>> Problems = new();
        }

        public static Result Read(string dir, Dictionary<string, object> manifest)
        {
            var documents = new Dictionary<string, object>(StringComparer.Ordinal);
            var fileOrder = new List<KeyValuePair<string, string>>();
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            var problems = new List<Dictionary<string, object>>();
            string pluginId = Wire.Str(Wire.Get(manifest, "id"));
            string root = RealDir(dir);

            object ReadFile(string rel)
            {
                if (documents.TryGetValue(rel, out var known)) return known;
                if (!Manifests.IsPackPath(rel) || !string.Equals(Path.GetExtension(rel), ".json", StringComparison.OrdinalIgnoreCase))
                    throw new PluginSpecError("PLUGIN_CONTENT_FILE", rel, "declared JSON path required");
                string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                string real = RealFile(abs);
                if (!real.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || IsSymlink(abs))
                    throw new PluginSpecError("PLUGIN_CONTENT_FILE", rel, "file escapes plugin directory");
                var bytes = File.ReadAllBytes(abs);
                if (bytes.LongLength > Convert.ToDouble(Manifests.PLUGIN_LIMITS["jsonBytes"]))
                    throw new PluginSpecError("PLUGIN_DATA_LIMIT", rel, "JSON exceeds 8 MB");
                var doc = Json.Parse(Encoding.UTF8.GetString(bytes));
                // 编译标记只属于宿主：数据补丁不能伪造归属 / 运行期钉 / 特质代码。
                if (ReservedTrait.IsMatch(JsJson.Stringify(doc)))
                    throw new PluginSpecError("PLUGIN_DSL_SHAPE", rel, "operatorTrait is reserved for the content builder");
                var errors = DataUtils.JsonProblems(doc, rel);
                if (errors.Count > 0) throw FromProblem(errors[0]);
                string sha = Sha256.Sha256Hex(bytes);
                files[rel] = sha;
                fileOrder.Add(new KeyValuePair<string, string>(rel, sha));
                documents[rel] = doc;
                return doc;
            }

            void ResolveSpec(object rObj)
            {
                var fx = Wire.Get(rObj as Dictionary<string, object>, "fx") as Dictionary<string, object>;
                var fxErrors = VfxPluginFormat.OperatorFxProblems(fx);
                if (fxErrors.Count > 0) throw new PluginSpecError("PLUGIN_RECORD_TYPE", "fx", fxErrors[0]);
                var metadata = Records.OperatorMetadataProblems(rObj, pluginId, null);
                if (metadata.Count > 0) throw FromProblem(metadata[0]);
                if (rObj is Dictionary<string, object> r && Wire.Get(r, "kit") is Dictionary<string, object> kit
                    && kit.TryGetValue("spec", out var specRel) && specRel is string specPath)
                    kit["spec"] = ReadFile(specPath);
                if (!PluginTraits.HasOperatorTrait(rObj)) return;
                var traits = new List<object> { Wire.Get(rObj as Dictionary<string, object>, "trait") };
                if (Wire.Get(rObj as Dictionary<string, object>, "forms") is Dictionary<string, object> forms)
                    traits.AddRange(forms.Values.Select(f => Wire.Get(f as Dictionary<string, object>, "trait")));
                foreach (var trObj in traits)
                {
                    if (!(trObj is Dictionary<string, object> tr) || !tr.ContainsKey("dsl")) continue;
                    if (tr["dsl"] is string dslRel) tr["dsl"] = ReadFile(dslRel);
                    // 形状不对时 ValidateTraitSpec 自己抛 PLUGIN_DSL_SHAPE（与原工程一致）。
                    PluginTraits.ValidateTraitSpec(tr["dsl"] as Dictionary<string, object>, pluginId);
                }
            }

            var result = new Result();
            try
            {
                ReadFile("plugin.json");
                foreach (var part in new[] { "data", "operators", "enemies", "modes", "stages", "dsl" })
                {
                    foreach (var relObj in PartFiles(manifest, part))
                    {
                        if (!(relObj is string rel)) continue;
                        var doc = ReadFile(rel);
                        if (part == "dsl")
                        {
                            var checkedResult = DslValidate.Validate(doc as Dictionary<string, object>);
                            if (!checkedResult.ok)
                            {
                                var p = checkedResult.problems[0];
                                throw new PluginSpecError(p.code, string.IsNullOrEmpty(p.path) ? rel : rel + "." + p.path, p.zh);
                            }
                            var dslDoc = (Dictionary<string, object>)doc;
                            // [ASSUMED] 清单的 dsl 文件是备战规格，必须带 meta；战斗 kit 在干员记录上。
                            if (Wire.Get(dslDoc, "meta") == null)
                                throw new PluginSpecError("PLUGIN_DSL_META", rel, "prep DSL file needs a meta block");
                            if (dslDoc.TryGetValue("pluginId", out var docPid) && docPid != null && !Equals(docPid, pluginId))
                                throw new PluginSpecError("PLUGIN_DSL_PLUGIN_ID", rel, "spec pluginId must match the host plugin");
                        }
                        if (part == "data")
                        {
                            var dataDoc = doc as Dictionary<string, object>;
                            bool ok = dataDoc != null
                                && ((Equals(Wire.Get(dataDoc, "patch"), 1.0) && Wire.Get(dataDoc, "ops") is List<object>)
                                    || (Equals(Wire.Get(dataDoc, "records"), 1.0) && Wire.Get(dataDoc, "entries") is List<object>));
                            if (!ok) throw new PluginSpecError("PLUGIN_CONTENT_FORMAT", rel, "expected patch:1/ops or records:1/entries");
                        }
                    }
                }
                if (KitShared.Get(KitShared.Get(KitShared.Get(manifest, "parts"), "i18n"), "langs") is Dictionary<string, object> langs)
                    foreach (var kv in langs)
                        if (kv.Value is string rel) ReadFile(rel);
                // 交互窗口与它们的传递来源也是不可变、带哈希的 JSON，和 kit.spec 一样。
                foreach (var relObj in PartFiles(manifest, "offers"))
                {
                    if (!(relObj is string rel)) continue;
                    var doc = ReadFile(rel);
                    if (KitShared.Get(KitShared.Get(doc, "options"), "source") is string offerSource)
                        ReadFile(offerSource);
                }
                foreach (var relObj in PartFiles(manifest, "operators"))
                {
                    if (!(relObj is string rel)) continue;
                    var doc = documents[rel];
                    foreach (var r in doc is List<object> list ? list : new List<object> { doc }) ResolveSpec(r);
                }
                foreach (var relObj in PartFiles(manifest, "data"))
                {
                    if (!(relObj is string rel)) continue;
                    if (Wire.Get(documents[rel] as Dictionary<string, object>, "entries") is List<object> entries)
                        foreach (var r in entries) ResolveSpec(r);
                }
                // 只保留原始文件哈希；只有新的 fx 动作会改变内容集真正送出的编译数据。
                foreach (var rel in documents.Keys.ToList())
                {
                    if (rel == "plugin.json") continue;
                    if (KindPlugin.IsMatch(JsJson.Stringify(documents[rel])))
                        documents[rel] = PluginFxRecords.CompilePluginFxDsl(documents[rel], pluginId);
                }
            }
            catch (PluginSpecError e) { problems.Add(e.Problem); }
            catch (Exception e) { problems.Add(DataUtils.Problem("PLUGIN_CONTENT_FILE", dir, e.Message)); }

            if (problems.Count > 0)
            {
                result.Problems.AddRange(problems);
                return result;
            }

            var snapshot = new Snapshot { Hash = null };
            foreach (var kv in documents) snapshot.Documents[kv.Key] = kv.Value;
            foreach (var kv in fileOrder)
            {
                snapshot.FileOrder.Add(kv);
                snapshot.Files[kv.Key] = kv.Value;
                snapshot.GameplayFiles[kv.Key] = kv.Value;
            }
            var source = Stronghold.Sim.Notices.ManifestTextWithoutNotices(documents["plugin.json"]);
            if (source != null)
            {
                string sourceHash = Sha256.Sha256Hex(Encoding.UTF8.GetBytes(source));
                snapshot.ManifestSource = source;
                snapshot.GameplayFiles["plugin.json"] = sourceHash;
            }
            snapshot.Hash = Sha256.Sha256Hex(Encoding.UTF8.GetBytes(JsJson.Stringify(snapshot.GameplayFiles)));
            result.Content = snapshot;
            return result;
        }

        static PluginSpecError FromProblem(object problemRaw)
        {
            var p = (Dictionary<string, object>)problemRaw;
            return new PluginSpecError(Wire.Str(Wire.Get(p, "code")), Wire.Get(p, "path"), Wire.Str(Wire.Get(p, "message")));
        }

        static List<object> PartFiles(Dictionary<string, object> manifest, string part)
            => KitShared.Get(KitShared.Get(KitShared.Get(manifest, "parts"), part), "files") as List<object> ?? new List<object>();

        static bool IsSymlink(string abs)
        {
            try { return new FileInfo(abs).LinkTarget != null; }
            catch { return false; }
        }

        static string RealDir(string dir)
        {
            try
            {
                var target = Directory.ResolveLinkTarget(dir, true);
                return Path.GetFullPath(target?.FullName ?? dir);
            }
            catch { return Path.GetFullPath(dir); }
        }

        static string RealFile(string abs)
        {
            try
            {
                var target = File.ResolveLinkTarget(abs, true);
                return Path.GetFullPath(target?.FullName ?? abs);
            }
            catch { return Path.GetFullPath(abs); }
        }
    }
}
