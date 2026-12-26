using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/fxAssets.js readFxManifest`：`assets.fx` 不是素材文件表里的一项 —— 先把 fx 摘掉再读清单，
    /// 效果自己的形状问题记成 `PLUGIN_PART_SHAPE`（`fx: …`），读完把 fx 放回 `parts.assets.inline`，并把 `fx.index` /
    /// 翻页图加进 `parts.assets.files`（清单点名的文件因此仍然要求存在）。
    /// </summary>
    internal static class FxManifests
    {
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        public static Dictionary<string, object> Read(object raw, string id, string appVersion)
        {
            var rawObj = Obj(raw);
            var assets = Obj(Get(rawObj, "assets"));
            if (rawObj == null || assets == null || !assets.ContainsKey("fx"))
                return Manifests.ReadPluginManifest(raw, KitShared.M("id", id, "app", appVersion));

            object fx = assets["fx"];
            var stripped = new Dictionary<string, object>(assets, StringComparer.Ordinal);
            stripped.Remove("fx");
            var clone = new Dictionary<string, object>(rawObj, StringComparer.Ordinal) { ["assets"] = stripped };
            var read = Manifests.ReadPluginManifest(clone, KitShared.M("id", id, "app", appVersion));

            var list = PluginErrors.NewIssueList();
            list.Take(read);
            var owners = new List<string> { id };
            if (Obj(Get(rawObj, "requires")) is Dictionary<string, object> requires)
                owners.AddRange(requires.Keys);
            foreach (var message in VfxPluginFormat.PluginFxProblems(Obj(fx), owners))
                list.Problem("PLUGIN_PART_SHAPE", "fx: " + message,
                    KitShared.M("at", KitShared.L("assets", "fx"), "detail", message));

            var draft = Obj(Get(read, "manifest")) ?? Obj(Get(read, "draft"));
            var parts = Obj(Get(draft, "parts"));
            var assetsPart = Obj(Get(parts, "assets"));
            if (assetsPart != null)
            {
                var inline = Obj(Get(assetsPart, "inline")) is Dictionary<string, object> inl
                    ? new Dictionary<string, object>(inl, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                inline["fx"] = fx;
                assetsPart["inline"] = inline;
                if (list.problems.Count == 0)
                {
                    var files = Get(assetsPart, "files") as List<object> ?? new List<object>();
                    assetsPart["files"] = files;
                    void AddPart(object rel)
                    {
                        if (rel is string s && s.Length > 0 && !files.Contains(rel)) files.Add(rel);
                    }
                    var fxObj = Obj(fx);
                    if (fxObj != null && fxObj.ContainsKey("index")) AddPart(fxObj["index"]);
                    if (Obj(Get(fxObj, "flipbooks")) is Dictionary<string, object> flipbooks)
                        foreach (var b in flipbooks.Values)
                            if (Obj(b) is Dictionary<string, object> bd && bd.ContainsKey("image")) AddPart(bd["image"]);
                }
            }
            return KitShared.M(
                "manifest", list.problems.Count > 0 ? null : Get(read, "manifest"),
                "draft", draft,
                "problems", list.problems, "warnings", list.warnings, "issues", list.issues);
        }
    }
}
