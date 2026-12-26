using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>`server/plugins/contentSet.js` 的 C1 产物（一个内容集的不可变快照 + 它送出的字节）。</summary>
    internal sealed class ContentSet
    {
        public string Cs;
        public bool Vanilla;
        /// <summary>`[{ id, version, hash }]`（加载顺序）。</summary>
        public List<object> Plugins = new();
        public Dictionary<string, object> Data;
        /// <summary>相对路径 → `{ sha256, bytes }`。</summary>
        public Dictionary<string, object> Files = new(StringComparer.Ordinal);
        public List<object> Modes = new();
        public List<object> Warnings = new();
        public Dictionary<string, object> Index;
        public Dictionary<string, object> Settings = new(StringComparer.Ordinal);
        public Dictionary<string, object> Bounds;
        public List<object> Kitted = new();
        public List<object> Offers;
        public Dictionary<string, object> Rules;
        public Dictionary<string, object> HashInput;
        /// <summary>`contentSetFiles`：相对路径 → 真实字节（index.json、data/…、i18n/…、bounds/…）。</summary>
        public Dictionary<string, byte[]> Served = new(StringComparer.Ordinal);
        public long DataBytes;
    }

    internal sealed class ContentBuild
    {
        public ContentSet Set;
        public List<object> Problems = new();
    }

    /// <summary>
    /// `server/plugins/contentSet.js`（C1）：把一组内容插件按加载顺序合并到一个不可变内容集里，命名用内容哈希 `cs`，
    /// 并留下它要送出的每个文件。失败只返回 `{ problems }`，永远不给可用的 cs / data。
    /// </summary>
    internal sealed class ContentSetBuilder
    {
        static readonly HashSet<string> PRESENTATION_DATA = new HashSet<string>(StringComparer.Ordinal)
        { "assets", "local-assets", "local-fx", "emotes" };
        static readonly Regex I18N_FILE = new Regex("^[A-Za-z0-9-]+\\.json$", RegexOptions.Compiled);
        static readonly Regex ROUTES_SECTION = new Regex("^i18n/([A-Za-z0-9-]+)\\.json$", RegexOptions.Compiled);

        sealed class Base
        {
            public Dictionary<string, object> Data;
            public Dictionary<string, object> I18n;
            /// <summary>`rel → 原始字节`（`data/&lt;file&gt;`、`i18n/&lt;file&gt;`），插入顺序 = 读入顺序。</summary>
            public Dictionary<string, byte[]> Files = new(StringComparer.Ordinal);
            public List<string> FileOrder = new();
            public Dictionary<string, object> Index;
            /// <summary>未改动的文件从这里取（默认版本 `/data/`，官方版本 `/data/versions/&lt;slug&gt;/`）。</summary>
            public string DataUrl = "/data/";
            /// <summary>非默认官方版本 id（默认版本 null）。</summary>
            public string Version;
        }

        readonly PackIndex _registry;
        readonly string _appDir;
        readonly string _dataDir;
        readonly SimContent _vanilla;
        readonly string _appVersion;
        readonly string _sharedDir;
        readonly string _runtimeDigest;
        readonly VersionSets _versions;
        Base _base;
        readonly Dictionary<string, Base> _versionBases = new(StringComparer.Ordinal);
        readonly Dictionary<string, ContentSet> _cache = new(StringComparer.Ordinal);
        readonly List<string> _cacheOrder = new();

        public ContentSetBuilder(PackIndex registry, string appDir, SimContent vanilla, string appVersion,
            string sharedDir, VersionSets versions = null)
        {
            _registry = registry;
            _appDir = appDir;
            _dataDir = Path.Combine(appDir, "data");
            _vanilla = vanilla;
            _appVersion = appVersion;
            _sharedDir = sharedDir;
            _versions = versions;
            try
            {
                var runtime = File.ReadAllBytes(Path.Combine(appDir, "public", "js", "battle", "operatorTraits.js"));
                _runtimeDigest = Sha256.Sha256Hex(runtime);
            }
            catch { _runtimeDigest = ""; }
        }

        /// <summary>同一个安装（原生内容、data/、版本），换一个注册表面：forge 的验证视图。</summary>
        public ContentSetBuilder WithRegistry(PackIndex registry)
            => new ContentSetBuilder(registry, _appDir, _vanilla, _appVersion, _sharedDir, _versions);

        Base BaseFor(string version = null)
        {
            bool versioned = !string.IsNullOrEmpty(version) && version != OfficialVersions.DefaultVersion;
            if (versioned)
            {
                if (_versionBases.TryGetValue(version, out var known)) return known;
                string dir = _versions?.DataDirOf(version);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    throw new InvalidDataException("no data for official version: " + version);
                var vb = ReadBase(dir);
                vb.Index = _versions.IndexBodyOf(version) ?? _vanilla.IndexBody();
                vb.DataUrl = _versions.DataUrlOf(version) ?? "/data/versions/";
                vb.Version = version;
                _versionBases[version] = vb;
                return vb;
            }
            if (_base != null) return _base;
            var b = ReadBase(_dataDir);
            b.Index = _vanilla.IndexBody();
            _base = b;
            return b;
        }

        /// <summary>一个数据目录的顶层 json / i18n：默认版本与官方版本共用同一读取规则。</summary>
        Base ReadBase(string dir)
        {
            var data = new Dictionary<string, object>(StringComparer.Ordinal);
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var order = new List<string>();
            if (Directory.Exists(dir))
                foreach (var file in Directory.EnumerateFiles(dir, "*.json", SearchOption.TopDirectoryOnly)
                    .Select(f => new FileInfo(f)).Where(f => !PRESENTATION_DATA.Contains(Path.GetFileNameWithoutExtension(f.Name)))
                    .OrderBy(f => Path.GetFileNameWithoutExtension(f.Name), StringComparer.Ordinal))
                {
                    string name = Path.GetFileNameWithoutExtension(file.Name);
                    var body = File.ReadAllBytes(file.FullName);
                    data[name] = Json.Parse(Encoding.UTF8.GetString(body));
                    string rel = "data/" + file.Name;
                    files[rel] = body;
                    order.Add(rel);
                }
            var i18n = new Dictionary<string, object>(StringComparer.Ordinal);
            string langDir = Path.Combine(dir, "i18n");
            if (Directory.Exists(langDir))
                foreach (var file in Directory.EnumerateFiles(langDir).Select(f => new FileInfo(f))
                    .Where(f => I18N_FILE.IsMatch(f.Name)).OrderBy(f => f.Name, StringComparer.Ordinal))
                {
                    var body = File.ReadAllBytes(file.FullName);
                    i18n[Path.GetFileNameWithoutExtension(file.Name)] = Json.Parse(Encoding.UTF8.GetString(body));
                    string rel = "i18n/" + file.Name;
                    files[rel] = body;
                    order.Add(rel);
                }
            return new Base { Data = data, I18n = i18n, Files = files, FileOrder = order };
        }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>`pluginSupportsVersion`：玩法插件清单的 `versions`（缺省 = 只支持默认版本）；外观插件不限。</summary>
        static bool PluginSupportsVersion(PackIndex.PluginInfo p, string version)
        {
            if (p.Class != "content" && p.Class != "script" && p.Class != "trusted") return true;
            string want = string.IsNullOrEmpty(version) ? OfficialVersions.DefaultVersion : version;
            var list = Get(p.Manifest, "versions") as List<object>;
            if (list == null) return want == OfficialVersions.DefaultVersion;
            return list.OfType<string>().Contains(want);
        }

        PackIndex.PluginInfo Usable(string id, IReadOnlyDictionary<string, PackIndex.PluginInfo> overrides = null)
        {
            if (overrides != null && overrides.TryGetValue(id, out var given)) return given;
            var p = _registry.Plugin(id);
            if (p == null || p.Status != "loaded") return null;
            if (!(Get(p.Manifest, "scope") is List<object> scope) || !scope.Contains("room")) return null;
            bool contentClass = p.Class == "content" || p.Class == "script" || p.Class == "trusted";
            if (contentClass && !Equals(Get(p.Manifest, "compatible"), false) && p.Content != null) return p;
            if (p.Class == "cosmetic" && p.Visual != null) return p;
            return null;
        }

        /// <summary>`C1`。`ids` 的元素是 id 字符串或 `{ id, settings }`。`checkDataOnly` 走到组合完数据就收
        /// （工坊的严格检查）；`overrides` 让候选目录里的插件顶替注册表里的同名条目。</summary>
        public ContentBuild Build(List<object> ids, bool checkDataOnly = false,
            IReadOnlyDictionary<string, PackIndex.PluginInfo> overrides = null, string version = null)
        {
            var result = new ContentBuild();
            var problems = result.Problems;
            if (_registry == null || ids == null)
            {
                problems.Add(DataUtils.Problem("PLUGIN_CONTENT_FORMAT", "ids", "registry and plugin ids required"));
                return result;
            }
            Base b;
            try { b = BaseFor(version); }
            catch (Exception e) { problems.Add(DataUtils.Problem("PLUGIN_CONTENT_FILE", "data", e.Message)); return result; }

            var selected = ids.Select(v => v is string s ? KitShared.M("id", s) : v as Dictionary<string, object>).ToList();
            var resolved = PluginOrder.ResolvePluginOrder(
                selected.Select(v => Get(v, "id")).ToList(),
                id => Usable(id as string, overrides) is PackIndex.PluginInfo p
                    ? new Dictionary<string, object>(p.Manifest, StringComparer.Ordinal) { ["id"] = p.Id } : null);
            if (resolved.ContainsKey("error"))
            {
                problems.Add(DataUtils.Problem((string)Get(resolved, "error"), "ids", (string)Get(resolved, "detail")));
                return result;
            }
            var order = (List<object>)Get(resolved, "order");
            var collisions = DataUtils.NamespaceCollisions(order);
            if (collisions.Count > 0) { problems.AddRange(collisions); return result; }

            var plugins = order.Select(id => Usable(id as string, overrides)).Where(p => p != null
                && (p.Class == "content" || p.Class == "script" || p.Class == "trusted")).ToList();
            // 另一官方版本的内容集：每个玩法插件都必须声明支持它（旧清单 = 只支持默认版本）。
            var unsupported = plugins.FirstOrDefault(p => !PluginSupportsVersion(p, version));
            if (unsupported != null)
            {
                problems.Add(DataUtils.Problem("VERSION_UNSUPPORTED", "versions",
                    unsupported.Id + " does not support " + (version ?? OfficialVersions.DefaultVersion)));
                return result;
            }
            var settings = new Dictionary<string, object>(StringComparer.Ordinal);
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            var writes = new Dictionary<string, string>(StringComparer.Ordinal);
            var warnings = new List<object>();
            var prepById = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var data = b.Data;
            OfficialBounds.Remember(b.Data);

            foreach (var p in plugins)
            {
                var sel = selected.FirstOrDefault(v => Equals(Get(v, "id"), p.Id));
                var defs = Get(p.Manifest, "settings") as Dictionary<string, object>;
                var own = Get(sel, "settings") as Dictionary<string, object>;
                settings[p.Id] = Patch.NormalizeSettings(defs, own);
                var before = data;
                foreach (var part in new[] { "data", "operators", "enemies", "modes", "stages" })
                {
                    foreach (var relObj in PartFiles(p.Manifest, part))
                    {
                        if (!(relObj is string rel)) continue;
                        if (!p.Content.Documents.TryGetValue(rel, out var docObj)) continue;
                        var doc = docObj as Dictionary<string, object>;
                        Dictionary<string, object> r;
                        if (part == "data" && Equals(Get(doc, "patch"), 1.0))
                        {
                            var ops = Get(doc, "ops") as List<object> ?? new List<object>();
                            // `data.dsl` 只在所有普通补丁之后挂上；补丁不能写这张保留表。
                            if (ops.Any(op => Equals(Get(op, "file"), "dsl")))
                            {
                                problems.Add(WithPlugin(DataUtils.Problem("PLUGIN_DSL_PLUGIN_ID", rel,
                                    "data patches cannot write the reserved dsl table"), p.Id));
                                continue;
                            }
                            var permissions = Get(p.Manifest, "permissions") as List<object> ?? new List<object>();
                            if (ops.Any(op => !permissions.Contains(Equals(Get(op, "op"), "add") ? "data.add" : "data.patch")))
                            {
                                problems.Add(DataUtils.Problem("PLUGIN_CONTENT_PERMISSION", rel, "patch operation lacks permission"));
                                continue;
                            }
                            foreach (var op in ops)
                            {
                                var atParts = new List<string>();
                                foreach (var v in new[] { Get(op, "file"), Get(op, "id") }.Concat(Get(op, "path") as List<object> ?? new List<object>()))
                                    if (v != null) atParts.Add(DataUtils.JsString(v));
                                string at = string.Join(".", atParts);
                                if (writes.TryGetValue(at, out var prev) && prev != p.Id)
                                    warnings.Add(KitShared.M("code", "PLUGIN_PATCH_OVERRIDE", "path", at,
                                        "plugins", new List<object> { prev, p.Id }));
                                writes[at] = p.Id;
                            }
                            var patchResult = Patch.ApplyPatches(data, ops, KitShared.M("pluginId", p.Id, "settings", settings[p.Id]));
                            r = patchResult;
                            ((List<object>)r["problems"]).AddRange(PluginTraits.OperatorTraitPatchProblems(data, r["data"]));
                        }
                        else
                        {
                            var permissions = Get(p.Manifest, "permissions") as List<object> ?? new List<object>();
                            if (!permissions.Contains("data.add"))
                            {
                                problems.Add(DataUtils.Problem("PLUGIN_CONTENT_PERMISSION", rel, "records require data.add"));
                                continue;
                            }
                            var entries = part == "data"
                                ? Get(doc, "entries") as List<object> ?? new List<object>()
                                : (docObj is List<object> list ? list : new List<object> { docObj })
                                    .Select(v =>
                                    {
                                        if (part == "operators") return v;
                                        var copy = v is Dictionary<string, object> vd
                                            ? new Dictionary<string, object>(vd, StringComparer.Ordinal)
                                            : new Dictionary<string, object>(StringComparer.Ordinal);
                                        copy["file"] = part;
                                        return (object)copy;
                                    }).ToList();
                            var opts = KitShared.M("pluginId", p.Id, "permissions", permissions,
                                "validateDsl", (object)DslValidator);
                            r = PluginTraitRecords.ExpandTraitRecords(data, entries, opts,
                                (d, rs, o) => PluginFxRecords.ExpandFxRecords(d, rs, o, PluginGameplayRecords.ExpandGameplayRecords),
                                _runtimeDigest);
                        }
                        foreach (var problemRaw in (List<object>)r["problems"])
                        {
                            var pr = problemRaw as Dictionary<string, object>
                                ?? DataUtils.Problem("PLUGIN_CONTENT_FORMAT", rel, Convert.ToString(problemRaw));
                            var copy = new Dictionary<string, object>(pr, StringComparer.Ordinal) { ["plugin"] = p.Id, ["file"] = rel };
                            problems.Add(copy);
                        }
                        data = (Dictionary<string, object>)r["data"];
                    }
                }
                problems.AddRange(WritesAllowed(before, data, p, owners));
                problems.AddRange(DslWriterProblems(before, data, p, owners));
                problems.AddRange(PotDownProblems(before, data, p));
                var prep = PrepSpecs(p);
                foreach (var pr in prep.problems)
                    problems.Add(new Dictionary<string, object>((Dictionary<string, object>)pr, StringComparer.Ordinal) { ["plugin"] = p.Id });
                if (prep.specs.Count > 0) prepById[p.Id] = prep.specs;
            }
            if (problems.Count > 0) return result;

            if (prepById.Count > 0)
            {
                var table = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in prepById)
                {
                    foreach (var spec in kv.Value)
                    {
                        var checkedSpec = DslValidate.ValidatePrepSpec(spec as Dictionary<string, object>, kv.Key);
                        if (!checkedSpec.ok)
                            foreach (var item in checkedSpec.problems)
                                problems.Add(DataUtils.Problem(item.code,
                                    string.IsNullOrEmpty(item.path) ? "dsl." + kv.Key : "dsl." + kv.Key + "." + item.path, item.zh));
                    }
                    table[kv.Key] = kv.Value;
                }
                if (problems.Count > 0) return result;
                // dsl-only 插件从不克隆；base.data 已冻结，只在普通补丁之后挂私有表。
                if (ReferenceEquals(data, b.Data)) data = (Dictionary<string, object>)DataUtils.Clone(data);
                data["dsl"] = table;
            }

            if (plugins.Count > 0)
            {
                data = PluginGameplayRecords.ReconcilePluginTokens(PluginGameplayRecords.ReconcilePluginBonds(data));
                // 交互窗口的引用要对着**合成后**的房间快照再查一次（`contentSet.js` 的同一条）：官方那一份里有的记录，
                // 在合成体里被删掉 / 换成 DIY 占位符时，静态授予不能把它绑到玩家的编队上。
                foreach (var p in plugins)
                    if (p.Offers != null && p.Offers.Count > 0)
                        problems.AddRange(OfferData.OfferReferenceProblems(p.Offers, p.Manifest, p.Content.Documents, b.Data, data));
                problems.AddRange(PluginGameplayRecords.ValidateGameplayData(data, new ValidateOptions
                {
                    kitExists = reference => Stronghold.Sim.Content.OfficialKit(reference as string) != null,
                    vanilla = b.Data,
                    owners = path => owners.TryGetValue(path, out var owner) ? owner : null,
                    validateDsl = DslValidator,
                }));
                if (problems.Count > 0) return result;
                warnings.AddRange(StageWarnings.BossCentreWarnings(data));
                var stages = new Dictionary<string, object>(Get(data, "stages") as Dictionary<string, object> ?? new(), StringComparer.Ordinal);
                data = new Dictionary<string, object>(data, StringComparer.Ordinal) { ["stages"] = stages };
                var routes = new List<Dictionary<string, object>>();
                foreach (var wRaw in (Get(data, "waves") as Dictionary<string, object> ?? new()).Values)
                {
                    if (!(wRaw is Dictionary<string, object> w)) continue;
                    foreach (var key in new[] { "routes", "extraRoutes" })
                        foreach (var routeRaw in Get(w, key) as List<object> ?? new List<object>())
                            if (routeRaw is Dictionary<string, object> route) routes.Add(route);
                }
                var changedWaves = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in Get(data, "waves") as Dictionary<string, object> ?? new())
                    if (RoutesChanged(Get(Get(b.Data, "waves"), kv.Key) as Dictionary<string, object>, kv.Value as Dictionary<string, object>))
                        changedWaves.Add(kv.Key);
                var stagesFromWaves = new HashSet<string>(StringComparer.Ordinal);
                if (changedWaves.Count > 0)
                    foreach (var mRaw in (Get(Get(data, "config"), "modes") as Dictionary<string, object> ?? new()).Values)
                        if (WavesUsedByMode(mRaw).Any(changedWaves.Contains))
                            foreach (var sid in Get(mRaw, "stages") as List<object> ?? new List<object>())
                                if (sid is string s) stagesFromWaves.Add(s);
                foreach (var kv in (Get(data, "stages") as Dictionary<string, object> ?? new()).ToList())
                {
                    var stage = kv.Value as Dictionary<string, object>;
                    if (stage == null) continue;
                    bool stageChanged = Identity.CanonicalJson(stage)
                        != Identity.CanonicalJson(Get(Get(b.Data, "stages"), kv.Key) ?? null);
                    var ground = GroundPaths.Compute(stage, routes);
                    var updated = new Dictionary<string, object>(stage, StringComparer.Ordinal)
                    {
                        ["groundPaths"] = PathsSnap(ground.paths),
                        ["groundPathsWithDevices"] = PathsSnap(ground.withDevices),
                    };
                    // 只改路线时保留关卡自己的 deployTiles（[ASSUMED] 机器人读新路径；部署表仍是关卡的）。
                    if (stageChanged) updated["deployTiles"] = GroundPaths.ComputeDeployTiles(stage);
                    else if (!stagesFromWaves.Contains(kv.Key)) continue;
                    stages[kv.Key] = updated;
                }
            }

            var tr = Translations(data, b.I18n, plugins);
            if (tr.problems.Count > 0) { problems.AddRange(tr.problems); return result; }
            // 只查数据：不再生成文件 / 哈希（工坊 `checkDataOnly`）。
            if (checkDataOnly) return result;

            var bodies = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var bodyOrder = new List<string>();
            foreach (var rel in b.FileOrder)
            {
                if (!bodies.ContainsKey(rel)) bodyOrder.Add(rel);
                bodies[rel] = b.Files[rel];
            }
            var hashes = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in data)
            {
                string rel = "data/" + kv.Key + ".json";
                bool changed = !b.Data.ContainsKey(kv.Key)
                    || Identity.CanonicalJson(kv.Value) != Identity.CanonicalJson(b.Data[kv.Key]);
                if (changed)
                {
                    if (!bodies.ContainsKey(rel)) bodyOrder.Add(rel);
                    bodies[rel] = Encoding.UTF8.GetBytes(JsJson.Stringify(kv.Value));
                }
                hashes[kv.Key] = Sha256.Sha256Hex(bodies[rel]);
            }
            foreach (var kv in tr.Out)
            {
                string rel = "i18n/" + kv.Key + ".json";
                if (Identity.CanonicalJson(kv.Value) != Identity.CanonicalJson(b.I18n.TryGetValue(kv.Key, out var old) ? old : null))
                {
                    if (!bodies.ContainsKey(rel)) bodyOrder.Add(rel);
                    bodies[rel] = Encoding.UTF8.GetBytes(JsJson.Stringify(kv.Value));
                }
            }
            var boundsSnap = OfficialBounds.Export(OfficialBounds.Remember(b.Data));
            if (plugins.Count > 0)
            {
                bodies["bounds/official.json"] = Encoding.UTF8.GetBytes(Identity.CanonicalJson(boundsSnap));
                bodyOrder.Add("bounds/official.json");
            }
            // 公告与个人主题值不是玩法：有它们与没有它们的清单是同一个规范快照。
            var noticeFree = new Dictionary<string, (string source, string hash)>(StringComparer.Ordinal);
            foreach (var p in plugins)
            {
                string source = null;
                if (p.Content != null && p.Content.Documents.TryGetValue("plugin.json", out var manDoc))
                    source = Stronghold.Sim.Notices.ManifestTextWithoutNotices(manDoc);
                if (source != null)
                    noticeFree[p.Id] = (source, Sha256.Sha256Hex(Encoding.UTF8.GetBytes(source)));
            }
            if (bodies.Values.Sum(body => (long)body.Length) > 300L * 1024 * 1024)
            {
                problems.Add(DataUtils.Problem("PLUGIN_DATA_LIMIT", "content", "set exceeds 300 MB"));
                return result;
            }
            // `scripts`：script / trusted 插件的描述符（`composeContentSet` 的 scripts 段）。描述符本身进 `files`
            // 与 `cs`（`parts[].files['@script']`）；可信脚本的浏览器源码只做 `/cs/…/scripts/<id>/<rel>` 路由，不进
            // 哈希表（与原版一致：`files` 在加 per-file 路由之前就结算了）。
            var scripts = new List<object>();
            var scriptHashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in plugins.Where(x => x.Script != null))
            {
                var sc = p.Script;
                string execution = Truthy(Get(sc, "execution")) ? Wire.Str(Get(sc, "execution")) : "trusted";
                string hash;
                if (noticeFree.TryGetValue(p.Id, out var nf))
                {
                    var forHash = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (p.Content != null) foreach (var kv in p.Content.Files) forHash[kv.Key] = kv.Value;
                    forHash["plugin.json"] = nf.hash;
                    hash = Sha256.Sha256Hex(Encoding.UTF8.GetBytes(Identity.CanonicalJson(forHash)));
                }
                else hash = Get(sc, "lockHash") as string;
                var desc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = p.Id,
                    ["version"] = Get(p.Manifest, "version"),
                    ["class"] = p.Class,
                    ["execution"] = execution,
                    ["hash"] = hash,
                };
                // `manifest.permissions` / `authors` 缺失时原版是 undefined（JSON 整键丢掉）。
                if (Get(p.Manifest, "permissions") != null) desc["permissions"] = Get(p.Manifest, "permissions");
                if (Get(p.Manifest, "authors") != null) desc["authors"] = Get(p.Manifest, "authors");
                desc["manifestSource"] = noticeFree.TryGetValue(p.Id, out var nf2) ? nf2.source : Get(sc, "manifestSource");
                desc["sources"] = Get(sc, "sources");
                scripts.Add(desc);
            }
            // [ASSUMED] 只要有一个 trusted，整份组合按原生执行（沙箱模式不能启用 trusted 类）。
            if (scripts.Any(x => Equals(Get(x, "class"), "trusted")))
                foreach (var x in scripts) ((Dictionary<string, object>)x)["execution"] = "trusted";
            string scriptExecution = scripts.Count > 0 ? Wire.Str(Get(scripts[0], "execution")) : null;
            foreach (var x in scripts)
            {
                var desc = (Dictionary<string, object>)x;
                if (Equals(Get(desc, "execution"), "trusted"))
                    desc["browserSources"] = ScriptLoad.BrowserScriptSources(desc);
                string rel = "scripts/" + Wire.Str(Get(desc, "id")) + ".json";
                if (!bodies.ContainsKey(rel)) bodyOrder.Add(rel);
                bodies[rel] = Encoding.UTF8.GetBytes(JsJson.Stringify(desc));
                scriptHashes[Wire.Str(Get(desc, "id"))] = Sha256.Sha256Hex(bodies[rel]);
            }
            var parts = plugins.Select(p =>
            {
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                if (p.Content != null) foreach (var kv in p.Content.Files) files[kv.Key] = kv.Value;
                if (noticeFree.TryGetValue(p.Id, out var nf)) files["plugin.json"] = nf.hash;
                if (scriptHashes.TryGetValue(p.Id, out var scriptHash)) files["@script"] = scriptHash;
                return (object)KitShared.M("id", p.Id, "version", Get(p.Manifest, "version"), "files", files);
            }).ToList();
            var i18nHashes = new Dictionary<string, object>(StringComparer.Ordinal);
            if (plugins.Count > 0)
                foreach (var kv in bodies)
                {
                    var m = ROUTES_SECTION.Match(kv.Key);
                    if (m.Success) i18nHashes[m.Groups[1].Value] = Sha256.Sha256Hex(kv.Value);
                }
            var composed = Rules.ComposeRules(plugins.Select(p => (object)KitShared.M("id", p.Id, "rules", Get(p.Manifest, "rules"))).ToList());
            if (((List<object>)composed["problems"]).Count > 0) { problems.AddRange((List<object>)composed["problems"]); return result; }
            var rules = composed["rules"] as Dictionary<string, object>;
            var hashInput = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["app"] = _appVersion,
                ["sim"] = _vanilla.Sim,
                ["data"] = hashes,
                ["plugins"] = parts,
                ["settings"] = settings,
            };
            if (b.Version != null) hashInput["version"] = b.Version;
            if (i18nHashes.Count > 0) hashInput["i18n"] = i18nHashes;
            if (rules != null) hashInput["rules"] = rules;
            string cs = Identity.ContentHashOf(hashInput);
            if (_cache.TryGetValue(cs, out var cached)) { result.Set = cached; return result; }

            var fileTable = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var rel in bodyOrder.Distinct())
            {
                var body = bodies[rel];
                fileTable[rel] = KitShared.M("sha256", Sha256.Sha256Hex(body), "bytes", (double)body.Length);
            }
            bool vanilla = plugins.Count == 0;
            var index = new Dictionary<string, object>(b.Index, StringComparer.Ordinal);
            if (!vanilla)
            {
                index["cs"] = cs;
                index["vanilla"] = false;
                index["plugins"] = parts;
                index["settings"] = settings;
                index["data"] = new Dictionary<string, object>(StringComparer.Ordinal);
                index["i18n"] = new Dictionary<string, object>(StringComparer.Ordinal);
                index["bounds"] = new Dictionary<string, object>(StringComparer.Ordinal);
                if (scripts.Count > 0)
                {
                    index["scripts"] = new Dictionary<string, object>(StringComparer.Ordinal);
                    index["execution"] = scriptExecution;
                }
                if (rules != null) index["rules"] = rules;
                foreach (var kv in fileTable)
                {
                    string rel = kv.Key;
                    var f = (Dictionary<string, object>)kv.Value;
                    bool same = b.Files.TryGetValue(rel, out var baseBytes) && baseBytes.SequenceEqual(bodies[rel]);
                    string relPath = rel.StartsWith("data/", StringComparison.Ordinal) ? rel.Substring("data/".Length) : rel;
                    string url = same
                        ? b.DataUrl + relPath + "?v=" + ((string)f["sha256"]).Substring(0, 8)
                        : "/cs/" + cs.Substring(0, 16) + "/" + rel;
                    var bits = rel.Split('/');
                    string section = bits[0];
                    string name = bits[1].EndsWith(".json", StringComparison.Ordinal) ? bits[1].Substring(0, bits[1].Length - 5) : bits[1];
                    var sectionTable = index.TryGetValue(section, out var st) && st is Dictionary<string, object> std
                        ? std : new Dictionary<string, object>(StringComparer.Ordinal);
                    var entry = new Dictionary<string, object>(StringComparer.Ordinal) { ["url"] = url };
                    foreach (var fkv in f) entry[fkv.Key] = fkv.Value;
                    sectionTable[name] = entry;
                    index[section] = sectionTable;
                }
            }
            // 集合声明的交互窗口（PLUGIN API v2）：按插件的加载顺序，每个窗口带上声明它的插件。
            var setOffers = new List<object>();
            foreach (var p in plugins)
                foreach (var offerRaw in p.Offers ?? new List<object>())
                {
                    if (!(offerRaw is Dictionary<string, object> offer)) continue;
                    var tag = new Dictionary<string, object>(offer, StringComparer.Ordinal) { ["pluginId"] = p.Id };
                    setOffers.Add(tag);
                }
            var set = new ContentSet
            {
                Cs = cs, Vanilla = vanilla, Plugins = plugins.Select(p => (object)KitShared.M(
                    "id", p.Id, "version", Get(p.Manifest, "version"), "hash", p.Content?.Hash)).ToList(),
                Data = data, Files = fileTable, Warnings = ConvertWarnings(warnings),
                Index = index, Settings = settings, Bounds = boundsSnap,
                Kitted = KittedFor(data, b.Data), Offers = setOffers.Count > 0 ? setOffers : null,
                Rules = rules, HashInput = hashInput,
                Modes = PluginModes(data, b.Data),
            };
            foreach (var rel in bodyOrder.Distinct()) set.Served[rel] = bodies[rel];
            // 可信脚本的浏览器源码：只做可执行路由（`/cs/<cs16>/scripts/<id>/<rel>`），不进 `files` 哈希表。
            if (scriptExecution == "trusted")
                foreach (var x in scripts)
                {
                    var desc = (Dictionary<string, object>)x;
                    string id = Wire.Str(Get(desc, "id"));
                    var manifest = Json.Parse(Wire.Str(Get(desc, "manifestSource")) ?? "{}") as Dictionary<string, object>;
                    var entry = Get(manifest, "entry") as Dictionary<string, object>;
                    var browser = Get(desc, "browserSources") as Dictionary<string, object>;
                    var rels = new List<object>();
                    foreach (var key in new[] { "sim", "meta", "client" })
                    {
                        var rel = entry != null && entry.TryGetValue(key, out var r) ? r : null;
                        if (Truthy(rel) && !rels.Contains(rel)) rels.Add(rel);
                    }
                    foreach (var relObj in rels)
                    {
                        string rel = Wire.Str(relObj);
                        string source = browser != null && browser.TryGetValue(rel, out var src) ? src as string : null;
                        set.Served["scripts/" + id + "/" + rel] = Encoding.UTF8.GetBytes(source ?? "");
                    }
                }
            set.Served["index.json"] = Encoding.UTF8.GetBytes(Wire.Stringify(index));
            long dataBytes = 0;
            foreach (var sectionName in new[] { "data", "i18n" })
                if (index.TryGetValue(sectionName, out var sectionRaw) && sectionRaw is Dictionary<string, object> section)
                    foreach (var fRaw in section.Values)
                        if (fRaw is Dictionary<string, object> f && f.TryGetValue("url", out var urlRaw)
                            && urlRaw is string url && url.StartsWith("/cs/", StringComparison.Ordinal))
                            dataBytes += Convert.ToInt64(Convert.ToDouble(f.TryGetValue("bytes", out var bytesRaw) ? bytesRaw : 0.0));
            set.DataBytes = dataBytes;
            _cache[cs] = set;
            _cacheOrder.Add(cs);
            // [ASSUMED] 每个 registry 保留最近构造的 32 个集合。
            while (_cacheOrder.Count > 32) { _cache.Remove(_cacheOrder[0]); _cacheOrder.RemoveAt(0); }
            result.Set = set;
            return result;
        }

        static Dictionary<string, object> DslValidator(object spec, Dictionary<string, object> opts)
        {
            bool bounds = opts != null && Truthy(Get(opts, "bounds"));
            var (ok, problems) = DslValidate.Validate(spec as Dictionary<string, object>, bounds);
            return KitShared.M("ok", ok, "problems",
                problems.Select(p => (object)KitShared.M("code", p.code, "path", p.path, "zh", p.zh)).ToList());
        }

        static List<object> PartFiles(Dictionary<string, object> manifest, string part)
            => Get(Get(Get(manifest, "parts"), part), "files") as List<object> ?? new List<object>();

        static Dictionary<string, object> WithPlugin(Dictionary<string, object> problem, string pluginId)
            => new Dictionary<string, object>(problem, StringComparer.Ordinal) { ["plugin"] = pluginId };

        static Dictionary<string, object> PathsSnap(Dictionary<string, List<Cell>> paths)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in paths)
                outp[kv.Key] = kv.Value.Select(c => (object)KitShared.L((double)c.r, (double)c.c)).ToList();
            return outp;
        }

        static Dictionary<string, object> Maps(Dictionary<string, object> data)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in DataUtils.RECORD_MAPS) outp[kv.Key] = Get(data, kv.Key);
            outp["bonds"] = Get(data, "bonds");
            outp["modes"] = Get(Get(data, "config"), "modes");
            outp["units"] = Get(Get(data, "backups"), "units");
            outp["operators"] = Get(Get(Get(data, "backups"), "diy"), "operators");
            return outp;
        }

        static readonly Dictionary<string, string> PREFIXES = BuildPrefixes();

        static Dictionary<string, string> BuildPrefixes()
        {
            var outp = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in DataUtils.RECORD_MAPS)
                outp[kv.Key] = ((List<object>)kv.Value)[0] as string;
            outp["bonds"] = "bond_x";
            outp["modes"] = "mode_x";
            outp["units"] = "char_x";
            outp["operators"] = "char_x";
            return outp;
        }

        /// <summary>所有映射替换也要检查，根的合并绕不过新增 / 依赖 / 删除规则。</summary>
        static List<object> WritesAllowed(Dictionary<string, object> before, Dictionary<string, object> after, PackIndex.PluginInfo plugin, Dictionary<string, string> owners)
        {
            var problems = new List<object>();
            var prev = Maps(before);
            var next = Maps(after);
            var requires = Get(plugin.Manifest, "requires") as Dictionary<string, object> ?? new Dictionary<string, object>();
            foreach (var kv in prev)
            {
                var map = kv.Value as Dictionary<string, object>;
                if (map == null) continue;
                foreach (var key in map.Keys)
                {
                    var nextMap = next[kv.Key] as Dictionary<string, object>;
                    var nextRec = Get(nextMap, key);
                    string ownerKey = kv.Key + "." + key;
                    if (nextRec == null || !IsObj(nextRec))
                        problems.Add(DataUtils.Problem("PLUGIN_RECORD_DELETE", ownerKey, "records cannot be deleted"));
                    else if (owners.TryGetValue(ownerKey, out var owner) && owner != plugin.Id
                        && Identity.CanonicalJson(map[key]) != Identity.CanonicalJson(nextRec)
                        && !requires.ContainsKey(owner))
                        problems.Add(DataUtils.Problem("PLUGIN_DEPENDENCY", ownerKey,
                            "requires must declare the plugin whose record is changed"));
                }
                foreach (var key in (next[kv.Key] as Dictionary<string, object> ?? new()).Keys)
                {
                    if (map.ContainsKey(key)) continue;
                    if (!PREFIXES.TryGetValue(kv.Key, out var prefix) || !DataUtils.RecordId(key, plugin.Id, prefix))
                        problems.Add(DataUtils.Problem("PLUGIN_RECORD_ID", kv.Key + "." + key, "new record is outside this plugin namespace"));
                    else owners[kv.Key + "." + key] = plugin.Id;
                }
            }
            return problems;
        }

        /// <summary>黑板里的 dsl / pluginId 叶子（potDown 那套），官方未改动的叶子不报。</summary>
        static Dictionary<string, string> PotDownSites(Dictionary<string, object> data)
        {
            var outp = new Dictionary<string, string>(StringComparer.Ordinal);
            void Walk(object node, string path)
            {
                if (!(node is Dictionary<string, object> obj)) return;
                if (Get(obj, "potDown") is Dictionary<string, object> pot)
                    foreach (var rank in pot)
                        if (rank.Value is Dictionary<string, object> step)
                            foreach (var leaf in step)
                                if (leaf.Key.Split('.').Any(seg => seg == "dsl" || seg == "pluginId"))
                                    outp[path + ".potDown." + rank.Key + "." + leaf.Key] = Identity.CanonicalJson(leaf.Value);
                foreach (var kv in obj)
                {
                    if (kv.Key == "potDown" || !IsObj(kv.Value)) continue;
                    Walk(kv.Value, path.Length == 0 ? kv.Key : path + "." + kv.Key);
                }
            }
            Walk(data, "");
            return outp;
        }

        static List<object> PotDownProblems(Dictionary<string, object> before, Dictionary<string, object> after, PackIndex.PluginInfo plugin)
        {
            var prev = PotDownSites(before);
            var next = PotDownSites(after);
            var problems = new List<object>();
            void Bad(string path) => problems.Add(WithPlugin(DataUtils.Problem("PLUGIN_DSL_PLUGIN_ID", path,
                "potDown cannot write dsl or pluginId"), plugin.Id));
            foreach (var kv in next) if (!prev.TryGetValue(kv.Key, out var old) || old != kv.Value) Bad(kv.Key);
            foreach (var key in prev.Keys) if (!next.ContainsKey(key)) Bad(key);
            return problems;
        }

        static Dictionary<string, object> DslSites(Dictionary<string, object> data)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            void Put(string path, string owner, object value)
            {
                if (value != null) outp[path] = KitShared.M("owner", owner, "json", Identity.CanonicalJson(value));
            }
            foreach (var kv in Get(data, "chess") as Dictionary<string, object> ?? new())
                if (Get(kv.Value, "dsl") != null) Put("chess." + kv.Key + ".dsl", "chess." + kv.Key, Get(kv.Value, "dsl"));
            foreach (var kv in Get(Get(data, "backups"), "units") as Dictionary<string, object> ?? new())
            {
                var rec = kv.Value;
                if (!IsObj(rec)) continue;
                if (Get(rec, "dsl") != null) Put("units." + kv.Key + ".dsl", "units." + kv.Key, Get(rec, "dsl"));
                foreach (var fkv in Get(rec, "forms") as Dictionary<string, object> ?? new())
                    if (Get(fkv.Value, "dsl") != null)
                        Put("units." + kv.Key + ".forms." + fkv.Key + ".dsl", "units." + kv.Key, Get(fkv.Value, "dsl"));
            }
            return outp;
        }

        static List<object> DslWriterProblems(Dictionary<string, object> before, Dictionary<string, object> after, PackIndex.PluginInfo plugin, Dictionary<string, string> owners)
        {
            var problems = new List<object>();
            var prev = DslSites(before);
            var next = DslSites(after);
            var permissions = Get(plugin.Manifest, "permissions") as List<object> ?? new List<object>();
            bool has = permissions.Contains("dsl");
            foreach (var path in prev.Keys.Union(next.Keys, StringComparer.Ordinal))
            {
                prev.TryGetValue(path, out var a);
                next.TryGetValue(path, out var b);
                if (a != null && b != null && Equals(Get(a, "json"), Get(b, "json"))) continue;
                string ownerKey = (string)Get(b ?? a, "owner");
                if (!has)
                    problems.Add(WithPlugin(DataUtils.Problem("PLUGIN_CONTENT_PERMISSION", path, "DSL requires the dsl permission"), plugin.Id));
                if (!owners.TryGetValue(ownerKey, out var owner) || owner != plugin.Id)
                    problems.Add(WithPlugin(DataUtils.Problem("PLUGIN_DSL_PLUGIN_ID", path, "only the record owner may write its DSL"), plugin.Id));
            }
            return problems;
        }

        static (List<object> problems, List<object> specs) PrepSpecs(PackIndex.PluginInfo p)
        {
            var problems = new List<object>();
            var specs = new List<object>();
            foreach (var relObj in PartFiles(p.Manifest, "dsl"))
            {
                if (!(relObj is string rel)) continue;
                var permissions = Get(p.Manifest, "permissions") as List<object> ?? new List<object>();
                if (!permissions.Contains("dsl"))
                {
                    problems.Add(DataUtils.Problem("PLUGIN_CONTENT_PERMISSION", rel, "dsl files require the dsl permission"));
                    continue;
                }
                if (!p.Content.Documents.TryGetValue(rel, out var doc)) continue;
                var checkedSpec = DslValidate.ValidatePrepSpec(doc as Dictionary<string, object>, p.Id);
                if (!checkedSpec.ok)
                {
                    foreach (var item in checkedSpec.problems)
                        problems.Add(DataUtils.Problem(item.code,
                            string.IsNullOrEmpty(item.path) ? rel : rel + "." + item.path, item.zh));
                    continue;
                }
                specs.Add(doc);
            }
            return (problems, specs);
        }

        static bool RoutesChanged(Dictionary<string, object> before, Dictionary<string, object> after)
        {
            if (before == null || after == null) return true;
            return Identity.CanonicalJson(Get(before, "routes") ?? new List<object>())
                    != Identity.CanonicalJson(Get(after, "routes") ?? new List<object>())
                || Identity.CanonicalJson(Get(before, "extraRoutes") ?? new List<object>())
                    != Identity.CanonicalJson(Get(after, "extraRoutes") ?? new List<object>());
        }

        static List<string> WavesUsedByMode(object mode)
        {
            var ids = new List<string>();
            foreach (var rdRaw in Get(mode, "rounds") as Dictionary<string, object> ?? new())
            {
                var rd = rdRaw.Value as Dictionary<string, object>;
                if (Get(rd, "template") is string t) ids.Add(t);
                foreach (var boss in Get(rd, "bossTemplates") as Dictionary<string, object> ?? new())
                    if (boss.Value is string b) ids.Add(b);
            }
            return ids;
        }

        sealed class TranslationsResult
        {
            public Dictionary<string, object> Out;
            public List<object> problems = new List<object>();
        }

        /// <summary>`translations(data, initial, plugins)`：保留仍有效的官方叶子，再套插件译文并重建全部来源哈希。</summary>
        static TranslationsResult Translations(Dictionary<string, object> data, Dictionary<string, object> initial, List<PackIndex.PluginInfo> plugins)
        {
            var outp = (Dictionary<string, object>)DataUtils.Clone(initial);
            var problems = new List<object>();
            foreach (var p in plugins)
            {
                var langs = Get(Get(Get(p.Manifest, "parts"), "i18n"), "langs") as Dictionary<string, object>;
                if (langs == null) continue;
                foreach (var langKv in langs)
                {
                    string lang = langKv.Key;
                    string rel = langKv.Value as string;
                    if (rel == null || !p.Content.Documents.TryGetValue(rel, out var docRaw)) continue;
                    var doc = docRaw as Dictionary<string, object>;
                    if (!Equals(Get(doc, "version"), 1.0) || !Equals(Get(doc, "lang"), lang) || !IsObj(Get(doc, "files")))
                    {
                        problems.Add(DataUtils.Problem("PLUGIN_I18N", rel, "version:1, matching lang and files required"));
                        continue;
                    }
                    if (!outp.TryGetValue(lang, out var destRaw) || !(destRaw is Dictionary<string, object> dest))
                    {
                        dest = KitShared.M("version", 1.0, "lang", lang,
                            "names", new Dictionary<string, object>(StringComparer.Ordinal),
                            "files", new Dictionary<string, object>(StringComparer.Ordinal));
                        outp[lang] = dest;
                    }
                    var destFiles = (Dictionary<string, object>)dest["files"];
                    var destNames = (Dictionary<string, object>)dest["names"];
                    foreach (var fileKv in (Dictionary<string, object>)Get(doc, "files"))
                    {
                        string file = fileKv.Key;
                        foreach (var recKv in fileKv.Value as Dictionary<string, object> ?? new Dictionary<string, object>())
                        {
                            string id = recKv.Key;
                            object overlay = recKv.Value;
                            var baseRec = Get(Get(data, file), id);
                            if (baseRec == null)
                            {
                                problems.Add(DataUtils.Problem("PLUGIN_I18N", file + "." + id, "translation target does not exist"));
                                continue;
                            }
                            var leaves = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
                            var old = Get(Get(destFiles, file), id);
                            if (old != null)
                            {
                                var applied = I18nData.ApplyRecordOverlay(baseRec, old)["value"];
                                var oldOv = baseRec is string ? Get(old as Dictionary<string, object>, "_s") : old;
                                I18nData.WalkOverlay(oldOv, (path, en) =>
                                {
                                    var zh = I18nData.GetPath(baseRec, path);
                                    if (zh is string zhText && Equals(I18nData.GetPath(applied, path), en))
                                        leaves[JsPathKey(path)] = KitShared.M("path", new List<object>(path), "zh", zhText, "en", en);
                                });
                            }
                            var incoming = baseRec is string
                                ? Get(overlay as Dictionary<string, object>, "_s") ?? overlay
                                : overlay;
                            I18nData.WalkOverlay(incoming, (path, en) =>
                            {
                                var zh = I18nData.GetPath(baseRec, path);
                                if (!(zh is string zhText))
                                    problems.Add(DataUtils.Problem("PLUGIN_I18N", file + "." + id + "." + string.Join(".", path.Select(DataUtils.JsString)),
                                        "overlay may replace existing text only"));
                                else
                                {
                                    leaves[JsPathKey(path)] = KitShared.M("path", new List<object>(path), "zh", zhText, "en", en);
                                    if (path.Count > 0 && Equals(path[path.Count - 1], "name")) destNames[zhText] = en;
                                }
                            });
                            if (!destFiles.TryGetValue(file, out var fileTableRaw) || !(fileTableRaw is Dictionary<string, object> fileTable))
                            {
                                fileTable = new Dictionary<string, object>(StringComparer.Ordinal);
                                destFiles[file] = fileTable;
                            }
                            fileTable[id] = I18nData.BuildRecordOverlay(leaves.Values.Cast<object>().ToList());
                        }
                    }
                }
            }
            foreach (var gRaw in (Get(data, "garrisons") as Dictionary<string, object> ?? new()).Values)
            {
                var translations = Get(Get(gRaw, "operatorTrait"), "translations") as Dictionary<string, object>;
                if (translations == null) continue;
                foreach (var kv in translations)
                {
                    if (!outp.TryGetValue(kv.Key, out var destRaw) || !(destRaw is Dictionary<string, object> dest))
                    {
                        dest = KitShared.M("version", 1.0, "lang", kv.Key,
                            "names", new Dictionary<string, object>(StringComparer.Ordinal),
                            "files", new Dictionary<string, object>(StringComparer.Ordinal));
                        outp[kv.Key] = dest;
                    }
                    var destFiles = (Dictionary<string, object>)dest["files"];
                    if (!(destFiles.TryGetValue("garrisons", out var gFileRaw) && gFileRaw is Dictionary<string, object> gFile))
                    {
                        gFile = new Dictionary<string, object>(StringComparer.Ordinal);
                        destFiles["garrisons"] = gFile;
                    }
                    var leaves = new List<object>
                    {
                        KitShared.M("path", new List<object> { "desc" }, "zh", Get(gRaw, "desc"), "en", kv.Value),
                        KitShared.M("path", new List<object> { "descRaw" }, "zh", Get(gRaw, "descRaw"), "en", kv.Value),
                    };
                    gFile[DataUtils.JsString(Get(gRaw, "garrisonId"))] = I18nData.BuildRecordOverlay(leaves);
                }
            }
            return new TranslationsResult { Out = outp, problems = problems };
        }

        static string JsPathKey(List<object> path) => string.Join("\u0001", path.Select(DataUtils.JsString));

        /// <summary>`pluginModes`：集合新增的模式（官方 config.modes 没有的那些）。</summary>
        static List<object> PluginModes(Dictionary<string, object> data, Dictionary<string, object> baseData)
        {
            var config = Get(data, "config") as Dictionary<string, object>;
            // 与上游 `pluginModes(modes, vanillaData)` 一致：官方表取**未合并**的基座数据。
            var official = Get(Get(baseData, "config"), "modes") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var outp = new List<object>();
            var modesTable = config != null && config.TryGetValue("modes", out var modesRaw) && modesRaw is Dictionary<string, object> modes
                ? (IEnumerable<object>)modes.Values : new List<object>();
            foreach (var mRaw in modesTable)
            {
                if (!(mRaw is Dictionary<string, object> m) || !(Get(m, "modeId") is string modeId)
                    || official.ContainsKey(modeId)) continue;
                string name = Get(m, "name") as string;
                string difficulty = Get(m, "difficulty") as string;
                outp.Add(KitShared.M(
                    "id", modeId,
                    "name", name == null ? modeId : (name.Length > 40 ? name.Substring(0, 40) : name),
                    "roomMode", Equals(Get(m, "type"), "SINGLE") ? "solo" : "coop",
                    "difficulty", difficulty != null && ProtocolC2S.DIFFICULTIES.Contains(difficulty) ? difficulty : null));
            }
            return outp;
        }

        static List<object> KittedFor(Dictionary<string, object> data, Dictionary<string, object> baseData)
        {
            var outp = Kitted.Chars.Select(c => (object)c).ToList();
            foreach (var id in (Get(Get(data, "backups"), "units") as Dictionary<string, object> ?? new()).Keys)
                if (!(Get(Get(baseData, "backups"), "units") as Dictionary<string, object> ?? new()).ContainsKey(id))
                    outp.Add(id);
            return outp;
        }

        /// <summary>`adopt` 的警告改写：补丁覆盖成 `override`，其余原样进 params。</summary>
        static List<object> ConvertWarnings(List<object> warnings)
        {
            var outp = new List<object>();
            foreach (var wRaw in warnings)
            {
                if (wRaw is Dictionary<string, object> w && Equals(Get(w, "code"), "PLUGIN_PATCH_OVERRIDE"))
                    outp.Add(KitShared.M("code", "override", "params", KitShared.M("path", "data:" + Get(w, "path"),
                        "plugins", Get(w, "plugins") ?? new List<object>())));
                else if (wRaw is Dictionary<string, object> issue)
                    outp.Add(KitShared.M("code", Convert.ToString(Get(issue, "code") ?? "warning"), "params", issue));
                else outp.Add(KitShared.M("code", "warning", "params", KitShared.M()));
            }
            return outp;
        }
    }
}
