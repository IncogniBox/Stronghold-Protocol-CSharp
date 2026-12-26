using Stronghold.Sim;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>`server/plugins/pack.js buildPluginLock / packPlugin` 的当前面：文件夹里每个文件的 SHA-256 与大小进
    /// `plugin.lock.json`（`{lock, id, version, generator, files, spine}`），再校验一次文件夹。**Spine 模型的片段数据
    /// （skeleton 解析）还没移植**：有 Spine 模型的文件夹会明确报错，不会写出一份缺 spine 的锁。</summary>
    internal sealed class StudioPack
    {
        readonly StudioFiles _files;
        readonly string _appVersion;

        public StudioPack(StudioFiles files, string appVersion)
        {
            _files = files;
            _appVersion = appVersion;
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>`packPlugin(dir, { vanilla, dataDir })`：`{ wrote, lock, build: { problems, warnings, issues } }`。</summary>
        public Dictionary<string, object> Pack(string realDir)
        {
            var built = Build(realDir);
            var problems = (List<object>)built["problems"];
            var build = M("problems", built["problems"], "warnings", built["warnings"], "issues", built["issues"]);
            if (built["lock"] == null || problems.Count > 0)
                return M("wrote", false, "lock", built["lock"], "build", build);
            string id = Path.GetFileName(realDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            _files.Write(id, StudioFiles.LockFile,
                System.Text.Encoding.UTF8.GetBytes(ManifestText(built["lock"])), generated: true, aggregate: false);
            return M("wrote", true, "lock", built["lock"], "build", build);
        }

        /// <summary>`packPlugin(dir)` 的写盘位置：把 `plugin.lock.json` 写进这个目录本身（importForge 的暂存目录用）。</summary>
        public Dictionary<string, object> PackDir(string realDir)
        {
            var built = Build(realDir);
            var problems = (List<object>)built["problems"];
            var build = M("problems", built["problems"], "warnings", built["warnings"], "issues", built["issues"]);
            if (built["lock"] == null || problems.Count > 0)
                return M("wrote", false, "lock", built["lock"], "build", build);
            File.WriteAllText(Path.Combine(realDir, "plugin.lock.json"), ManifestText(built["lock"]),
                new System.Text.UTF8Encoding(false));
            return M("wrote", true, "lock", built["lock"], "build", build);
        }

        /// <summary>`buildPluginLock(dir)`（不写文件）：`{ lock, problems, warnings, issues }`。</summary>
        public Dictionary<string, object> Build(string realDir)
        {
            string id = Path.GetFileName(realDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var problems = new List<object>();
            var warnings = new List<object>();
            var issues = new List<object>();
            void Problem(string code, string text, Dictionary<string, object> extra = null)
            {
                problems.Add(text);
                issues.Add(PluginErrors.MakeIssue("problem", code, text, extra));
            }

            Dictionary<string, object> manifest = null;
            try { manifest = Json.Parse(File.ReadAllText(Path.Combine(realDir, "plugin.json"))) as Dictionary<string, object>; }
            catch (Exception e) { Problem("PLUGIN_JSON", "plugin.json: not valid JSON (" + e.Message + ")", M("file", "plugin.json", "detail", e.Message)); }

            if (manifest != null)
            {
                var read = FxManifests.Read(manifest, id, _appVersion);
                foreach (var pRaw in (List<object>)read["problems"]) problems.Add(pRaw);
                if (read["issues"] is List<object> readIssues)
                    foreach (var iRaw in readIssues)
                        if (iRaw is Dictionary<string, object> issue && Equals(Wire.Get(issue, "level"), "problem"))
                            issues.Add(issue);
                if (read["warnings"] is List<object> readWarnings) warnings.AddRange(readWarnings);
                if (read["manifest"] == null)
                    return M("lock", null, "problems", problems, "warnings", warnings, "issues", issues);
                manifest = Obj(read["manifest"]);
            }
            if (manifest == null)
                return M("lock", null, "problems", problems, "warnings", warnings, "issues", issues);

            var all = PluginFileWalk.List(realDir, out string truncated);
            if (truncated != null)
            {
                string walkWhere = truncated == "dirs" ? "more than " + PluginFileWalk.WalkDirs + " folders"
                    : truncated == "depth" ? "folders deeper than " + PluginFileWalk.WalkDepth + " levels"
                    : "more than " + PluginFileWalk.WalkEntries + " entries in its folders";
                Problem("PLUGIN_FILE_SIZE", PluginFileWalk.ProblemText(truncated), M("where", walkWhere));
                return M("lock", null, "problems", problems, "warnings", warnings, "issues", issues);
            }
            var files = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var fRaw in all)
            {
                var f = Obj(fRaw);
                if (Equals(Get(f, "link"), true)) continue;
                string rel = Wire.Str(Get(f, "rel"));
                if (rel == StudioFiles.LockFile) continue;
                byte[] data = File.ReadAllBytes(Path.Combine(new[] { realDir }.Concat(rel.Split('/')).ToArray()));
                files[rel] = M("sha256", Sha256.Sha256Hex(data), "bytes", (double)data.LongLength);
            }

            // 装饰插件的素材覆盖（readOverlayOf）+ 每个 Spine 模型的片段数据（skeletonClipData）。
            void Warning(string code, string text, Dictionary<string, object> extra = null)
            {
                warnings.Add(text);
                issues.Add(PluginErrors.MakeIssue("warning", code, text, extra));
            }
            void Take(Dictionary<string, object> r)
            {
                foreach (var iRaw in PluginErrors.IssuesOf(r))
                {
                    if (!(iRaw is Dictionary<string, object> issue)) continue;
                    bool warning = Equals(Wire.Get(issue, "level"), "warning");
                    (warning ? warnings : problems).Add(Wire.Str(Wire.Get(issue, "text")));
                    issues.Add(issue);
                }
            }

            var spine = new Dictionary<string, object>(StringComparer.Ordinal);
            var parts = Obj(Get(manifest, "parts"));
            var assetsPart = Obj(Get(parts, "assets"));
            if (Equals(Str(Get(manifest, "class")), "cosmetic") && assetsPart != null)
            {
                object assets = Get(assetsPart, "inline") is Dictionary<string, object> inline ? inline : null;
                if (assets == null)
                {
                    var partFiles = Get(assetsPart, "files") as List<object>;
                    string assetsFile = partFiles != null && partFiles.Count > 0 ? partFiles[0] as string : null;
                    if (assetsFile == null) Problem("PLUGIN_PART_SHAPE", "\"assets\" names no file",
                        M("at", KitShared.L("assets")));
                    else
                    {
                        try { assets = Json.Parse(File.ReadAllText(Abs(realDir, assetsFile))); }
                        catch (Exception e)
                        {
                            Problem("PLUGIN_JSON", assetsFile + ": " + e.Message,
                                M("file", assetsFile, "detail", e.Message));
                        }
                    }
                }
                // `assets.fx` 由 registry 的效果层读；锁这一段像 JS 的 readOverlayOf 一样把它摘掉再读覆盖。
                if (assets is Dictionary<string, object> assetObj && assetObj.ContainsKey("fx"))
                {
                    var stripped = new Dictionary<string, object>(assetObj, StringComparer.Ordinal);
                    stripped.Remove("fx");
                    assets = stripped;
                }
                if (assets != null)
                {
                    var ov = Visual.ReadAssetOverlay(assets, M(
                        "permissions", Get(manifest, "permissions"),
                        "has", (Func<string, bool>)(rel => files.ContainsKey(rel))));
                    foreach (var iRaw in PluginErrors.IssuesOf(ov))
                    {
                        if (!(iRaw is Dictionary<string, object> issue)) continue;
                        if (Equals(Wire.Get(issue, "level"), "warning")) continue;   // warningsToo: false
                        problems.Add(Wire.Str(Wire.Get(issue, "text")));
                        issues.Add(issue);
                    }
                    var ops = Arr(Get(ov, "ops")) ?? new List<object>();
                    var users = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                    foreach (var opRaw in ops)
                    {
                        var op = Obj(opRaw);
                        if (Get(op, "spine") is Dictionary<string, object> sp && Str(Get(sp, "skel")) is string skel)
                        {
                            if (!users.TryGetValue(skel, out var set))
                                users[skel] = set = new HashSet<string>(StringComparer.Ordinal);
                            var at = Arr(Get(op, "at"));
                            if (at != null && at.Count > 0) set.Add(Str(at[0]));
                        }
                    }
                    foreach (var opRaw in ops)
                    {
                        var op = Obj(opRaw);
                        if (!(Get(op, "spine") is Dictionary<string, object> sp)) continue;
                        string skel = Str(Get(sp, "skel"));
                        if (spine.ContainsKey(skel)) continue;
                        var entry = ClipData(realDir, sp, users.TryGetValue(skel, out var u) ? u : new HashSet<string>());
                        Take(entry);
                        if (Get(entry, "entry") is Dictionary<string, object> built) spine[skel] = built;
                    }
                }
            }

            var lockObj = M(
                "lock", 1.0,
                "id", Wire.Get(manifest, "id") ?? id,
                "version", Wire.Get(manifest, "version") ?? "",
                "generator", "tools/plugin.mjs pack",
                "files", files,
                "spine", spine);
            return M("lock", lockObj, "problems", problems, "warnings", warnings, "issues", issues);
        }

        static List<object> Arr(object v) => v as List<object>;
        static string Str(object v) => Wire.Str(v);

        static string Abs(string dir, string rel)
            => Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());

        /// <summary>`skeletonClipData(dir, spine, containers)`：一个模型的角色 / 时长 / 事件 / 命中 / 包围盒。</summary>
        public Dictionary<string, object> ClipData(string dir, Dictionary<string, object> spine, HashSet<string> containers)
        {
            var list = PluginErrors.NewIssueList();
            string skel = Str(Get(spine, "skel")), atlas = Str(Get(spine, "atlas"));
            var textures = (Arr(Get(spine, "textures")) ?? new List<object>()).Select(Str).ToList();
            void Problem(string code, string text, Dictionary<string, object> extra = null)
            {
                list.problems.Add(text);
                list.issues.Add(PluginErrors.MakeIssue("problem", code, text, extra));
            }
            void Warning(string code, string text, Dictionary<string, object> extra = null)
            {
                list.warnings.Add(text);
                list.issues.Add(PluginErrors.MakeIssue("warning", code, text, extra));
            }
            Dictionary<string, object> entry = null;
            try
            {
                var info = SpineAtlas.Info(File.ReadAllText(Abs(dir, atlas)));
                string folder = Regex.Replace(atlas, "[^/]*$", "");
                var pages = (Arr(Get(info, "pages")) ?? new List<object>()).Select(p => folder + Str(p)).ToList();
                foreach (var p in pages)
                    if (!textures.Contains(p))
                        Problem("PLUGIN_SPINE_PAGES",
                            atlas + ": its page " + p + " is not in \"textures\" (a page the server is not told about is never served)",
                            M("file", atlas, "page", p, "pages", pages.Cast<object>().ToList()));
                foreach (var t in textures)
                    if (!pages.Contains(t))
                        Warning("PLUGIN_SPINE_NOTE",
                            skel + ": \"textures\" names " + t + ", which its atlas does not use",
                            M("file", skel, "detail", "\"textures\" names " + t + ", which its atlas does not use"));
                byte[] bytes = File.ReadAllBytes(Abs(dir, skel));
                var regions = new HashSet<string>((Arr(Get(info, "regions")) ?? new List<object>()).Select(Str),
                    StringComparer.Ordinal);
                var parsed = SpineSkel.Parse(bytes, regions);
                if (parsed.Animations.Count == 0)
                {
                    Problem("PLUGIN_SPINE_PARSE", skel + ": the skeleton has no animations", M("file", skel));
                }
                else
                {
                    if (parsed.MissingRegions.Count > 0)
                        Warning("PLUGIN_SPINE_NOTE",
                            skel + ": " + parsed.MissingRegions.Count + " attachment(s) not in its atlas (e.g. "
                                + parsed.MissingRegions[0] + ")",
                            M("file", skel,
                                "detail", parsed.MissingRegions.Count + " attachment(s) not in its atlas (e.g. "
                                    + parsed.MissingRegions[0] + ")"));
                    var roleOptions = containers.Contains("chars") ? new[] { 0, 1, 2 } : new[] { 0 };
                    entry = M(
                        "sha256", Sha256.Sha256Hex(bytes),
                        "anims", AnimRoles.Resolve(parsed.Animations, roleOptions, containers.Contains("enemies"), parsed.Durations),
                        "animations", parsed.Durations,
                        "events", parsed.Events,
                        "hits", parsed.Hits,
                        "bounds", parsed.Bounds);
                }
            }
            catch (Exception e)
            {
                string why = e.Message;
                if (why.Length > 120) why = why.Substring(0, 120);
                Problem("PLUGIN_SPINE_PARSE",
                    skel + ": not a Spine 3.8 skeleton the client can read (" + why + ")",
                    M("file", skel, "detail", why));
            }
            var outp = M("problems", list.problems, "warnings", list.warnings, "issues", list.issues, "entry", entry);
            return outp;
        }

        /// <summary>`manifestText`：两空格 + 末尾换行（LF）。</summary>
        static string ManifestText(object v)
            => System.Text.Json.JsonSerializer.Serialize(v, PrettyJson).Replace("\r\n", "\n") + "\n";

        static readonly System.Text.Json.JsonSerializerOptions PrettyJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
    }
}

