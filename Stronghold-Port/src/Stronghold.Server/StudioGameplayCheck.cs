using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/gameplayCheck.js`：候选目录的严格检查（`checkGameplayFolder`）——打包器的锁、文件夹自己的校验、
    /// 内容插件的 JSON 与组合（`buildContentSet({checkDataOnly})`），以及上传的 png / atlas / skel。
    /// 原版在一次性子进程里跑；这里在同一进程里跑（结果相同）。
    /// </summary>
    internal sealed class StudioGameplayCheck
    {
        internal sealed class Checked
        {
            public bool Ok;
            public readonly List<object> Problems = new();
            public readonly List<object> Warnings = new();
        }

        readonly StudioFiles _files;
        readonly StudioCheck _check;
        readonly PackIndex _registry;
        readonly StudioPack _pack;
        readonly string _dataDir;
        ContentSetBuilder _sets;

        public StudioGameplayCheck(StudioFiles files, StudioCheck check, PackIndex registry, StudioPack pack, string root)
        {
            _files = files;
            _check = check;
            _registry = registry;
            _pack = pack;
            _dataDir = Path.Combine(root, "data");
        }

        public void AttachContentSets(ContentSetBuilder sets) { _sets = sets; }

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => Wire.Str(v);
        static List<object> Arr(object v) => v as List<object>;

        /// <summary>`checkCandidate({dir, live, uploads, strict})`：上传文件先验形状，再查整个候选目录，最后跟线上目录的
        /// 老问题逐条抵消（严格模式下上传带来新问题才算失败）。</summary>
        public Checked CheckFull(string dir, string liveDir, List<string> uploads,
            bool strict = true, bool enforceLimits = true)
        {
            try
            {
                if (uploads != null && uploads.Count > 0)
                {
                    string id = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    var staged = new StudioFiles(Path.GetDirectoryName(dir));
                    var images = StudioMedia.EffectImages(staged, id);
                    foreach (var rel in uploads)
                    {
                        string ext = Manifests.ExtOf(rel);
                        if (ext != ".png" && ext != ".skel" && ext != ".atlas") continue;
                        byte[] bytes = File.ReadAllBytes(staged.Stat(id, rel));
                        if (ext == ".png") StudioMedia.ValidatePng(bytes, rel, images.Contains(rel));
                        else if (ext == ".atlas")
                        {
                            var info = SpineAtlas.Info(System.Text.Encoding.UTF8.GetString(bytes));
                            if ((Arr(Get(info, "pages")) ?? new List<object>()).Count == 0 || !Truthy(Get(info, "hasSize")))
                                throw new Exception("invalid Spine atlas");
                        }
                        else
                        {
                            var parsed = SpineSkel.Parse(bytes, new HashSet<string>(StringComparer.Ordinal));
                            if (parsed.Animations.Count == 0) throw new Exception("skeleton has no animations");
                        }
                    }
                }
                var checkedResult = CheckFolder(dir, strict, true, enforceLimits);
                if (liveDir != null && !checkedResult.Ok)
                {
                    var before = CheckFolder(liveDir, strict, false, false);
                    var existing = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var p in before.Problems)
                    {
                        string k = Key(p as Dictionary<string, object>);
                        existing[k] = (existing.TryGetValue(k, out var n) ? n : 0) + 1;
                    }
                    var kept = new List<object>();
                    foreach (var pRaw in checkedResult.Problems)
                    {
                        var p = pRaw as Dictionary<string, object>;
                        string k = Key(p);
                        if (existing.TryGetValue(k, out var count) && count > 0)
                        {
                            existing[k] = count - 1;
                            continue;
                        }
                        kept.Add(pRaw);
                    }
                    checkedResult.Problems.Clear();
                    checkedResult.Problems.AddRange(kept);
                    checkedResult.Ok = kept.Count == 0;
                }
                return checkedResult;
            }
            catch (StudioError) { throw; }
            catch (Exception e)
            {
                throw new StudioError("PLUGIN_PART_SHAPE", 400, M("detail", e.Message));
            }
        }

        /// <summary>`checkGameplayFolder(dir, {strict, updateLock, enforceLimits})`。</summary>
        public Checked CheckFolder(string dir, bool strict, bool updateLock, bool enforceLimits)
        {
            string id = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            Dictionary<string, object> manifest = null;
            try { manifest = Json.Parse(File.ReadAllText(Path.Combine(dir, "plugin.json"))) as Dictionary<string, object>; }
            catch (Exception) { manifest = new Dictionary<string, object>(StringComparer.Ordinal); }
            var modelIssues = new List<object>();
            if (strict)
            {
                var model = _pack.Build(dir);
                modelIssues = Arr(Get(model, "issues")) ?? new List<object>();
                var spine = model["lock"] is Dictionary<string, object> lockObj
                    ? Get(lockObj, "spine") as Dictionary<string, object> : null;
                if (updateLock && spine != null && spine.Count > 0)
                {
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(ManifestText(model["lock"]));
                    string old = Path.Combine(dir, "plugin.lock.json");
                    if (!File.Exists(old) || !bytes.AsSpan().SequenceEqual(File.ReadAllBytes(old)))
                        new StudioFiles(Path.GetDirectoryName(dir)).Write(id, "plugin.lock.json", bytes,
                            generated: true, aggregate: false);
                }
            }
            if (enforceLimits) StudioCandidates.Limits(CurrentCandidate(dir));

            var check = _check.Check(dir, "plugins/" + id + "/");
            var problems = new List<object>();
            void TakeIssue(object issueRaw)
            {
                if (!(issueRaw is Dictionary<string, object> issue)) return;
                if (!strict && !Equals(Get(issue, "level"), "problem")) return;
                problems.Add(Finding(issue));
            }
            foreach (var iRaw in modelIssues) TakeIssue(iRaw);
            foreach (var iRaw in Arr(Get(check, "issues")) ?? new List<object>()) TakeIssue(iRaw);

            var content = ContentForCheck(dir, manifest, Get(check, "plugin"), problems, strict);
            if (content != null)
            {
                var keyCount = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var pRaw in problems)
                {
                    string k = Key(pRaw as Dictionary<string, object>);
                    keyCount[k] = (keyCount.TryGetValue(k, out var n) ? n : 0) + 1;
                }
                var overrides = new Dictionary<string, PackIndex.PluginInfo>(StringComparer.Ordinal) { [id] = content };
                var set = _sets?.Build(new List<object> { id }, checkDataOnly: true, overrides: overrides);
                if (set != null)
                    foreach (var pRaw in set.Problems)
                    {
                        string k = Key(pRaw as Dictionary<string, object>);
                        if (keyCount.TryGetValue(k, out var n) && n > 0)
                        {
                            keyCount[k] = n - 1;
                            continue;
                        }
                        problems.Add(pRaw);
                    }
            }
            var checkedResult = new Checked { Ok = problems.Count == 0 };
            checkedResult.Problems.AddRange(problems);
            checkedResult.Warnings.AddRange(Arr(Get(check, "warnings")) ?? new List<object>());
            return checkedResult;
        }

        /// <summary>`contentForCheck`：注册表已经读出内容快照就用它；否则在内存里摘掉 assets 再读一次内容 JSON。</summary>
        PackIndex.PluginInfo ContentForCheck(string dir, Dictionary<string, object> raw, object checkedPlugin,
            List<object> problems, bool strict)
        {
            if (checkedPlugin is PackIndex.Loaded loaded && loaded.Class == "content")
                return new PackIndex.PluginInfo
                {
                    Id = loaded.Id, Class = loaded.Class, Status = loaded.Status, Source = loaded.Source,
                    Manifest = loaded.Manifest, Content = loaded.Content, Visual = loaded.Visual,
                    Offers = loaded.Offers, Ui = loaded.Ui,
                };
            if (!Equals(Str(Get(raw, "class")), "content")) return null;
            var stripped = new Dictionary<string, object>(raw, StringComparer.Ordinal);
            stripped.Remove("assets");
            var read = Manifests.ReadPluginManifest(stripped, M("id", Path.GetFileName(dir.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))));
            var manifest = Obj(Get(read, "manifest"));
            if (manifest == null) return null;
            var data = ContentData.Read(dir, manifest);
            foreach (var p in data.Problems)
            {
                var copy = new Dictionary<string, object>(p, StringComparer.Ordinal);
                if (Equals(Str(Get(p, "path")), dir)) copy["path"] = "content";
                problems.Add(copy);
            }
            if (data.Content == null) return null;
            var offers = _registry.ReadOffersForCheck(Str(Get(manifest, "id")) ?? Path.GetFileName(dir), manifest, data.Content);
            foreach (var iRaw in Arr(Get(offers, "issues")) ?? new List<object>())
            {
                if (!(iRaw is Dictionary<string, object> issue)) continue;
                if (!strict && !Equals(Get(issue, "level"), "problem")) continue;
                problems.Add(Finding(issue));
            }
            return new PackIndex.PluginInfo
            {
                Id = Str(Get(manifest, "id")), Class = "content", Status = "loaded", Manifest = manifest,
                Content = data.Content, Offers = Get(offers, "offers") as List<object>,
            };
        }

        /// <summary>
        /// `importForge` 的内容集复核：在验证视图里整份构建（原版 `buildContentSet({ registry, ids: [id] })`），
        /// 问题和 warning 的条数都回到调用方（forge 按原版文案判失败）。
        /// </summary>
        public ContentBuild BuildContentSetFor(PackIndex registry, string id)
            => _sets?.WithRegistry(registry).Build(new List<object> { id });

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static StudioCandidates.Candidate CurrentCandidate(string dir)
        {
            // candidateLimits 只需要目录本身；用一个只带 Dir 的壳。
            return new StudioCandidates.Candidate
            {
                Dir = dir,
                Id = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            };
        }

        /// <summary>`finding(p)`：`{ code, path, message, params }`（path 取 params.where / file / at 的拼接）。</summary>
        static Dictionary<string, object> Finding(Dictionary<string, object> p)
        {
            var parms = Get(p, "params") as Dictionary<string, object>;
            string path = "";
            if (parms != null && Truthy(Get(parms, "where"))) path = Str(Get(parms, "where"));
            else if (Truthy(Get(p, "file"))) path = Str(Get(p, "file"));
            else if (Get(p, "at") is List<object> at && at.Count > 0)
                path = string.Join(".", at.Select(x => x as string ?? (x == null ? "null" : x.ToString())));
            return M("code", Get(p, "code"), "path", path, "message", Get(p, "text"), "params", parms);
        }

        /// <summary>JS 比较「同一条发现」的键：code + path + message（文本 / detail 依次退）。</summary>
        static string Key(Dictionary<string, object> p)
        {
            if (p == null) return "";
            var parms = Get(p, "params") as Dictionary<string, object>;
            string path = Str(Get(p, "path"));
            if (path.Length == 0 && parms != null && Truthy(Get(parms, "where"))) path = Str(Get(parms, "where"));
            if (path.Length == 0 && Truthy(Get(p, "file"))) path = Str(Get(p, "file"));
            if (path.Length == 0 && Get(p, "at") is List<object> at)
                path = string.Join(".", at.Select(x => x as string ?? (x == null ? "null" : x.ToString())));
            object message = Get(p, "message");
            if (!Truthy(message)) message = Get(p, "text");
            if (!Truthy(message) && parms != null) message = Get(parms, "detail");
            return Str(Get(p, "code")) + "\u0000" + path + "\u0000" + Str(message);
        }

        static readonly System.Text.Json.JsonSerializerOptions PrettyJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        static string ManifestText(object v)
            => System.Text.Json.JsonSerializer.Serialize(v, PrettyJson).Replace("\r\n", "\n") + "\n";
    }
}
