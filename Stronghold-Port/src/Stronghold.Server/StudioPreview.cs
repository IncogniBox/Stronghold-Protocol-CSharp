using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/preview.js`：把插件此刻的素材覆盖合成为页面可直接铺在自己素材表上的 ops
    /// （`GET /studio/api/plugins/&lt;id&gt;/preview`）。插件还有问题时也给（注册表不收它，工坊仍然展示能展示的）；
    /// 锁里的片段数据与现在的骨架对不上时，现读骨架（`StudioPack.ClipData`）。
    /// </summary>
    internal sealed class StudioPreview
    {
        readonly StudioFiles _files;
        readonly PackIndex _registry;
        readonly StudioPack _pack;

        public StudioPreview(StudioFiles files, PackIndex registry, StudioPack pack)
        {
            _files = files;
            _registry = registry;
            _pack = pack;
        }

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static string Str(object v) => Wire.Str(v);

        /// <summary>`preview(id, dir)`：`{ ops, issues }`。`dir` 缺省 = 线上文件夹（草稿试玩会换成临时目录）。</summary>
        public Dictionary<string, object> Preview(string id, string dir = null)
        {
            dir = dir ?? _files.Root(id);
            var issues = new List<object>();
            Dictionary<string, object> raw;
            try
            {
                string manifestAbs = Abs(dir, "plugin.json");
                if (new FileInfo(manifestAbs).LinkTarget != null)
                    throw new StudioError("PLUGIN_STUDIO_PATH", 403,
                        M("detail", "plugin.json is a symbolic link"), "plugin.json is a symbolic link");
                string text = File.ReadAllText(manifestAbs);
                raw = Json.Parse(text) as Dictionary<string, object>;
                if (raw == null) throw new FormatException("not an object");
            }
            catch (StudioError e) when (e.Code == "PLUGIN_STUDIO_PATH")
            {
                issues.Add(PluginErrors.MakeIssue("problem", "PLUGIN_FILE_LINK",
                    "plugin.json is a symbolic link", M("file", "plugin.json")));
                return M("ops", new List<object>(), "issues", issues);
            }
            catch (Exception e)
            {
                issues.Add(PluginErrors.MakeIssue("problem", "PLUGIN_JSON",
                    "plugin.json: " + e.Message, M("file", "plugin.json", "detail", e.Message)));
                return M("ops", new List<object>(), "issues", issues);
            }
            // `preview.js` 用的是 fxAssets.js 的 `readFxManifest`（assets.fx 先摘掉再读清单，读完放回 inline）。
            var read = FxManifests.Read(raw, id, Manifests.PLUGIN_APP_VERSION);
            var manifest = Obj(Get(read, "manifest")) ?? Obj(Get(read, "draft"));
            var assetsPart = Obj(Get(Obj(Get(manifest, "parts")), "assets"));
            if (manifest == null || assetsPart == null)
                return M("ops", new List<object>(), "issues", new List<object>());

            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fRaw in PluginFileWalk.List(dir, out _))
            {
                var f = Obj(fRaw);
                if (!Equals(Get(f, "link"), true)) present.Add(Str(Get(f, "rel")));
            }
            object assets = Get(assetsPart, "inline") is Dictionary<string, object> inline ? inline : null;
            if (assets == null && Get(assetsPart, "files") is List<object> partFiles && partFiles.Count > 0
                && partFiles[0] is string rel)
            {
                try { assets = Json.Parse(File.ReadAllText(Abs(dir, rel))); }
                catch (Exception) { assets = null; }
            }
            object fxConfig = assets is Dictionary<string, object> withFx && withFx.ContainsKey("fx") ? withFx["fx"] : null;
            if (assets is Dictionary<string, object> assetObj && assetObj.ContainsKey("fx"))
            {
                var stripped = new Dictionary<string, object>(assetObj, StringComparer.Ordinal);
                stripped.Remove("fx");
                assets = stripped;
            }
            if (assets == null && fxConfig == null) return M("ops", new List<object>(), "issues", new List<object>());

            var vanilla = Obj(_registry?.VanillaAssets());
            var ov = PackIndex.ReadInstalledAssetOverlay(assets ?? new Dictionary<string, object>(StringComparer.Ordinal),
                null, Get(vanilla, "manifest"), Get(manifest, "permissions") as List<object>, rel => present.Contains(rel));
            var opsIn = Arr(Get(ov, "ops")) ?? new List<object>();

            // `assets.fx` 的编译效果：读完追加一条 `{ at:['fx', id], value }`（预览只换 images 的 URL）。
            StudioFxAssets.ReadResult effects = null;
            if (fxConfig is Dictionary<string, object> fxObj)
            {
                var owners = new List<string> { id };
                if (Get(manifest, "requires") is Dictionary<string, object> requires) owners.AddRange(requires.Keys);
                // 原版 `readOverlayOf` 有一份自己的 issues，但 `preview.js` 只取它的 ops —— fx 的问题在这里被忽略。
                try { effects = StudioFxAssets.Read(dir, fxObj, owners, _files.List(id)); }
                catch (Exception) { effects = null; }
            }

            Dictionary<string, object> lockSpine = null;
            if (present.Contains(Visual.LOCK_FILE))
            {
                try
                {
                    var lockRead = Visual.ReadPluginLock(Json.Parse(File.ReadAllText(Abs(dir, Visual.LOCK_FILE))));
                    lockSpine = Get(Obj(lockRead["lock"]) ?? new Dictionary<string, object>(StringComparer.Ordinal),
                        "spine") as Dictionary<string, object>;
                }
                catch (Exception) { lockSpine = null; }
            }

            var users = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var opRaw in opsIn)
            {
                var op = Obj(opRaw);
                if (!(Get(op, "spine") is Dictionary<string, object> sp)) continue;
                string skel = Str(Get(sp, "skel"));
                if (!users.TryGetValue(skel, out var set))
                    users[skel] = set = new HashSet<string>(StringComparer.Ordinal);
                var at = Arr(Get(op, "at"));
                if (at != null && at.Count > 0) set.Add(Str(at[0]));
            }

            var shaCache = new Dictionary<string, string>(StringComparer.Ordinal);
            string Sha(string rel)
            {
                if (rel == null) return null;
                if (shaCache.TryGetValue(rel, out var hit)) return hit;
                try { hit = Sha256.Sha256Hex(File.ReadAllBytes(Abs(dir, rel))); }
                catch (Exception) { hit = null; }
                if (hit != null) shaCache[rel] = hit;
                return hit;
            }
            string Url(string rel, string hash = null)
            {
                string h = hash ?? Sha(rel);
                if (h == null) return null;
                string tail = string.Join("/", rel.Split('/').Select(Visual.EncodeUriComponent));
                return "/studio/api/plugins/" + id + "/f/" + h.Substring(0, (int)Visual.FILE_URL_DIGITS) + "/" + tail;
            }

            var ops = new List<object>();
            foreach (var opRaw in opsIn)
            {
                var op = Obj(opRaw);
                var at = Get(op, "at");
                if (Get(op, "effects") != null) continue;   // fx 效果那条写：预览面还没移植（见 HANDOFF）
                if (op.ContainsKey("ref"))
                {
                    ops.Add(M("at", at, "from", Get(op, "from")));
                    continue;
                }
                if (Truthy(Get(op, "clear")))
                {
                    ops.Add(M("at", at, "clear", true));
                    continue;
                }
                if (op.ContainsKey("file"))
                {
                    string u = Url(Str(Get(op, "file")));
                    if (u != null) ops.Add(M("at", at, "value", u));
                    continue;
                }
                if (op.ContainsKey("files"))
                {
                    var list = (Arr(Get(op, "files")) ?? new List<object>()).Select(x => Url(Str(x))).ToList();
                    if (list.All(u => u != null)) ops.Add(M("at", at, "value", list.Cast<object>().ToList()));
                    continue;
                }
                if (op.ContainsKey("text"))
                {
                    ops.Add(M("at", at, "value", Get(op, "text")));
                    continue;
                }
                if (Get(op, "track") is Dictionary<string, object> track)
                {
                    bool hasIntro = track.ContainsKey("intro");
                    string loop = Url(Str(Get(track, "loop")));
                    string intro = hasIntro ? Url(Str(Get(track, "intro"))) : null;
                    if (loop != null && (!hasIntro || intro != null))
                        ops.Add(M("at", at, "value", intro != null ? M("intro", intro, "loop", loop) : M("loop", loop)));
                    continue;
                }
                if (Get(op, "spine") is Dictionary<string, object> sp)
                {
                    var model = new List<string> { Str(Get(sp, "skel")), Str(Get(sp, "atlas")) };
                    model.AddRange((Arr(Get(sp, "textures")) ?? new List<object>()).Select(Str));
                    var shas = model.Select(Sha).ToList();
                    if (shas.Any(s => s == null)) continue;
                    string m = Visual.ModelHashOf(shas);
                    string skel = model[0];
                    Dictionary<string, object> meta = null;
                    if (lockSpine != null && lockSpine.TryGetValue(skel, out var metaRaw)
                        && Obj(metaRaw) is Dictionary<string, object> locked && Equals(Get(locked, "sha256"), shas[0]))
                        meta = locked;
                    if (meta == null)
                    {
                        var c = _pack.ClipData(dir, sp, users.TryGetValue(skel, out var u) ? u
                            : new HashSet<string>(StringComparer.Ordinal));
                        issues.AddRange(Arr(Get(c, "issues")) ?? new List<object>());
                        meta = Obj(Get(c, "entry"));
                    }
                    if (meta == null) continue;
                    ops.Add(M("at", at, "value", M(
                        "skel", Url(skel, m), "atlas", Url(model[1], m),
                        "textures", model.Skip(2).Select(t => Url(t, m)).Cast<object>().ToList(),
                        "pma", Get(sp, "pma"),
                        "anims", Get(meta, "anims"), "animations", Get(meta, "animations"),
                        "events", Get(meta, "events"), "hits", Get(meta, "hits"), "bounds", Get(meta, "bounds"))));
                }
            }
            if (effects != null)
            {
                var value = new Dictionary<string, object>(effects.Value, StringComparer.Ordinal);
                var images = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in Obj(Get(effects.Value, "images")) ?? new Dictionary<string, object>(StringComparer.Ordinal))
                {
                    var size = new Dictionary<string, object>(
                        Obj(kv.Value) ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal)
                    { ["url"] = Url(kv.Key) };
                    images[kv.Key] = size;
                }
                value["id"] = id;
                value["images"] = images;
                ops.Add(M("at", new List<object> { "fx", id }, "value", value));
            }
            return M("ops", ops, "issues", issues);
        }

        static bool Truthy(object v) => Json.Truthy(v);
        static string Abs(string dir, string rel)
            => Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
    }
}
