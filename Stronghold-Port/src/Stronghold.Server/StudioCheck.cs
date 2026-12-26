using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/pack.js checkPluginFolder`：注册表的规则（`readPluginFolder`，含 cosmetic 的素材覆盖）加每个
    /// JSON 文件的内容（合法、嵌套 ≤ 64、数字在 ±1e9），以及内容类插件的引用 / 元数据 / 补丁上限。
    /// </summary>
    internal sealed class StudioCheck
    {
        const long MaxJsonBytes = 8L * 1024 * 1024;

        readonly PackIndex _registry;
        readonly StudioFiles _files;
        readonly string _root;
        ContentSetBuilder _sets;

        public StudioCheck(PackIndex registry, StudioFiles files, string root)
        {
            _registry = registry;
            _files = files;
            _root = root;
        }

        /// <summary>`buildContentSet({checkDataOnly})`：Program 造好内容集之后接上（`operators` 带 DS 特性时要用）。</summary>
        public void AttachContentSets(ContentSetBuilder sets) => _sets = sets;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>`checkPluginFolder(dir, where, { vanilla, dataDir })`：`{ where, plugin, problems, warnings, issues }`。</summary>
        public Dictionary<string, object> Check(string dir, string where)
        {
            var r = _registry.CheckFolder(dir);
            var list = PluginErrors.NewIssueList();
            list.Take(r);

            // 每个 JSON 文件的内容：合法、嵌套 ≤ 64、数字在 ±1e9。
            if (File.Exists(Path.Combine(dir, "plugin.json")))
            {
                foreach (var fRaw in PluginFileWalk.List(dir, out _))
                {
                    var f = Obj(fRaw);
                    string rel = Wire.Str(Get(f, "rel"));
                    if (Equals(Get(f, "link"), true) || Manifests.ExtOf(rel) != ".json"
                        || (Get(f, "bytes") is double bytes && bytes > MaxJsonBytes)) continue;
                    string abs = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
                    object json;
                    try { json = Json.Parse(File.ReadAllText(abs)); }
                    catch (Exception e)
                    {
                        string why = e is FormatException ? e.Message : e.GetType().Name;
                        list.Problem("PLUGIN_JSON", rel + ": not valid JSON (" + why + ")",
                            KitShared.M("file", rel, "detail", why));
                        continue;
                    }
                    string bad = Manifests.CheckJsonLimits(json);
                    if (bad != null)
                        list.Problem("PLUGIN_JSON_LIMIT", rel + ": " + bad, KitShared.M("file", rel, "detail", bad));
                }
            }

            var p = Get(r, "plugin") as PackIndex.Loaded;
            // 内容类插件：引用本地效果索引、干员元数据、补丁的官方上限。
            if (p != null && p.Content != null)
            {
                var index = ReadLocalFxIndex();
                var refs = new SortedSet<string>(StringComparer.Ordinal);
                void WalkFx(object v)
                {
                    if (!(v is Dictionary<string, object> d)) return;
                    if (Get(d, "fx") is Dictionary<string, object> fx && Get(fx, "unit") is string unit) refs.Add(unit);
                    foreach (var kv in d) WalkFx(kv.Value);
                }
                foreach (var doc in p.Content.Documents.Values) WalkFx(doc);
                var units = Obj(Get(index, "units")) ?? new Dictionary<string, object>();
                foreach (var id in refs)
                    if (!units.ContainsKey(id))
                        list.Warning("PLUGIN_ASSET_IGNORED",
                            "Official effects " + id + " are absent locally; setup --local can extract them.",
                            KitShared.M("at", KitShared.L("fx"), "detail", id));
            }

            var operators = new List<Dictionary<string, object>>();
            if (p != null)
            {
                var parts = Obj(Get(p.Manifest, "parts"));
                foreach (var key in new[] { "operators", "data" })
                {
                    var files = Arr(Get(Obj(Get(parts, key)), "files")) ?? new List<object>();
                    foreach (var relRaw in files)
                    {
                        string rel = Wire.Str(relRaw);
                        if (rel == null || p.Content == null || !p.Content.Documents.TryGetValue(rel, out var doc)) continue;
                        if (doc is List<object> arr) operators.AddRange(arr.OfType<Dictionary<string, object>>());
                        else if (doc is Dictionary<string, object> dd && dd.TryGetValue("entries", out var entries) && entries is List<object> es)
                            operators.AddRange(es.OfType<Dictionary<string, object>>());
                        else if (doc is Dictionary<string, object> one) operators.Add(one);
                    }
                }
            }
            if (list.problems.Count == 0 && operators.Any(op => Json.Truthy(Get(op, "origin"))) && p != null)
            {
                var official = StudioData.Read(Path.Combine(_root, "data"));
                foreach (var op in operators)
                    foreach (var eRaw in Records.OperatorMetadataProblems(op, p.Id, official))
                        if (eRaw is Dictionary<string, object> e)
                            list.Problem(Wire.Str(Get(e, "code")), Wire.Str(Get(e, "message")),
                                KitShared.M("where", Get(e, "path"), "detail", Get(e, "message")));
            }
            // `operators.some(hasOperatorTrait)`：整份内容集只查数据（checkDataOnly）。依赖插件按「这个文件夹旁边的
            // 兄弟目录」解析（原版 registry.plugin 里 readPluginFolder(sibling)）；本插件用已经读好的这一份顶替。
            if (list.problems.Count == 0 && _sets != null && p != null && operators.Any(op => PluginTraits.HasOperatorTrait(op)))
            {
                var overrides = new Dictionary<string, PackIndex.PluginInfo>(StringComparer.Ordinal)
                {
                    [p.Id] = new PackIndex.PluginInfo
                    {
                        Id = p.Id, Class = p.Class, Status = p.Status, Source = p.Source, Manifest = p.Manifest,
                        Content = p.Content, Visual = p.Visual, Offers = p.Offers, Ui = p.Ui,
                    },
                };
                string parent = Path.GetDirectoryName(Path.GetFullPath(
                    dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                PackIndex siblings = null;
                try
                {
                    if (!string.IsNullOrEmpty(parent))
                        siblings = PackIndex.Scan(_root, Stronghold.Sim.Manifests.PLUGIN_APP_VERSION,
                            pluginDirs: new List<string> { parent });
                }
                catch (Exception) { siblings = null; }
                var build = (siblings != null ? _sets.WithRegistry(siblings) : _sets)
                    .Build(new List<object> { p.Id }, checkDataOnly: true, overrides: overrides);
                foreach (var prRaw in build.Problems)
                {
                    if (!(prRaw is Dictionary<string, object> pr)) continue;
                    string msg = Wire.Str(Get(pr, "message"));
                    list.Problem(Wire.Str(Get(pr, "code")), msg,
                        KitShared.M("where", Get(pr, "path"), "detail", msg));
                }
            }

            var patches = new List<Dictionary<string, object>>();
            if (p != null)
            {
                var parts = Obj(Get(p.Manifest, "parts"));
                foreach (var relRaw in Arr(Get(Obj(Get(parts, "data")), "files")) ?? new List<object>())
                {
                    string rel = Wire.Str(relRaw);
                    if (rel == null || p.Content == null || !p.Content.Documents.TryGetValue(rel, out var doc)) continue;
                    if (doc is Dictionary<string, object> d && Get(d, "patch") is double pv && pv == 1) patches.Add(d);
                }
            }
            if (list.problems.Count == 0 && patches.Count > 0 && p != null)
            {
                var official = StudioData.Read(Path.Combine(_root, "data"));
                object data = official;
                var settings = Patch.NormalizeSettings(Obj(Get(p.Manifest, "settings")));
                foreach (var doc in patches)
                {
                    foreach (var opRaw in Arr(Get(doc, "ops")) ?? new List<object>())
                    {
                        var applied = Patch.ApplyPatches(data, new List<object> { opRaw },
                            KitShared.M("pluginId", p.Id, "settings", settings));
                        if ((Arr(Get(applied, "problems")) ?? new List<object>()).Count == 0) data = Get(applied, "data");
                    }
                }
                OfficialBounds.AppendOfficialBounds(data as Dictionary<string, object>, official,
                    (path, message, code) => list.Problem(code, message, KitShared.M("where", path, "detail", message)));
            }

            return KitShared.M(
                "where", where,
                "plugin", list.problems.Count > 0 ? null : Get(r, "plugin"),
                "problems", list.problems, "warnings", list.warnings, "issues", list.issues);
        }

        /// <summary>`public/assets/local/fx/index.json`（可选；缺失 ⇒ null）。</summary>
        Dictionary<string, object> ReadLocalFxIndex()
        {
            try
            {
                string file = Path.Combine(_root, "public", "assets", "local", "fx", "index.json");
                if (!File.Exists(file)) return null;
                return Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            }
            catch (Exception) { return null; }
        }
    }
}
