// Stronghold.Sim / Manifests.Index.cs
//
// shared/plugins/manifest.js 的目录面：pluginIndexEntry（GET /plugins/index.json 的一条）与 buildPluginIndex。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Manifests
    {
        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static Dictionary<string, object> ShallowCopy(Dictionary<string, object> d)
            => d == null ? null : new Dictionary<string, object>(d, StringComparer.Ordinal);

        /// <summary>一个插件 / 包的目录条目：客户端能知道的东西，绝不含服务器路径。</summary>
        public static Dictionary<string, object> PluginIndexEntry(Dictionary<string, object> p)
        {
            var m = (Dictionary<string, object>)Get(p, "manifest");
            var cls = Get(p, "class") as string;
            var e = KitShared.M(
                "id", Get(p, "id"), "class", Get(p, "class"), "status", Get(p, "status"), "source", Get(p, "source"),
                "manifest", Get(m, "manifest"), "name", Get(m, "name"), "englishName", Get(m, "englishName"));
            if (cls != null && PLUGIN_CLASSES.TryGetValue(cls, out var kind) && Equals(Get(kind, "unofficial"), true))
                e["unofficial"] = true;
            if (Get(m, "names") is Dictionary<string, object> names && names.Count > 0) e["names"] = ShallowCopy(names);
            if (Get(m, "description") is Dictionary<string, object> desc && desc.Count > 0) e["description"] = ShallowCopy(desc);
            if (Truthy(Get(m, "version"))) e["version"] = Get(m, "version");
            if (Get(m, "versions") is List<object> versions && versions.Count > 0) e["versions"] = versions.ToList();
            if (Truthy(Get(m, "app"))) e["app"] = Get(m, "app");
            e["compatible"] = Get(m, "compatible");
            if (Get(m, "api") != null) e["api"] = Get(m, "api");
            e["scope"] = (Get(m, "scope") as List<object> ?? new List<object>()).ToList();
            if (Get(m, "authors") is List<object> authors && authors.Count > 0) e["authors"] = authors.ToList();
            if (Truthy(Get(m, "credits"))) e["credits"] = Get(m, "credits");
            if (Truthy(Get(m, "license"))) e["license"] = Get(m, "license");
            if (Truthy(Get(m, "homepage"))) e["homepage"] = Get(m, "homepage");
            if (cls == "lang" && Truthy(Get(m, "lang"))) e["lang"] = Get(m, "lang");
            foreach (var k in new[] { "requires", "optional", "conflicts" })
                if (Get(m, k) is Dictionary<string, object> deps && deps.Count > 0) e[k] = ShallowCopy(deps);
            foreach (var k in new[] { "loadAfter", "loadBefore" })
                if (Get(m, k) is List<object> order && order.Count > 0) e[k] = order.ToList();
            if (Truthy(Get(m, "priority"))) e["priority"] = Get(m, "priority");
            if (Get(m, "settings") is Dictionary<string, object> settings && settings.Count > 0)
                e["settings"] = Spec.JsonClone(settings);
            if (Get(m, "permissions") is List<object> perms && perms.Count > 0) e["permissions"] = perms.ToList();
            if (Finite(Get(p, "bytes"))) e["bytes"] = Get(p, "bytes");
            if (Finite(Get(p, "count"))) e["files"] = Get(p, "count");
            // 只有表现内容（主题 / 公告）、没有覆盖任何素材的 cosmetic 不发布 vs / artBytes。
            var visual = Get(p, "visual") as Dictionary<string, object>;
            bool presentationOnly = (Truthy(Get(m, "themeVars")) || Truthy(Get(m, "notices")))
                && visual != null && Equals(Get(visual, "bytes"), 0.0)
                && Get(visual, "ops") is List<object> ops && ops.Count == 0;
            if (visual != null && !presentationOnly && Get(visual, "vs") is string vs) e["vs"] = vs;
            if (visual != null && !presentationOnly && Finite(Get(visual, "bytes"))) e["artBytes"] = Get(visual, "bytes");
            if (Get(p, "script") is Dictionary<string, object> script)
            {
                e["sandboxable"] = Get(script, "sandboxable");
                e["execution"] = Get(script, "execution");
                e["hash"] = Get(script, "lockHash");
            }
            if (Truthy(Get(p, "disabled"))) e["disabled"] = Get(p, "disabled");
            if (Get(p, "ui") is Dictionary<string, object> ui)
            {
                e["slots"] = (Get(ui, "slots") as List<object> ?? new List<object>()).ToList();
                if (Get(ui, "entry") is string entry) e["entry"] = entry;
                if (Get(ui, "vs") is string uvs) e["vs"] = uvs;
                if (Finite(Get(ui, "bytes"))) e["frameBytes"] = Get(ui, "bytes");
                if (Get(ui, "frameFiles") is Dictionary<string, object> frameFiles) e["frameFiles"] = ShallowCopy(frameFiles);
            }
            if (Get(m, "themeVars") is Dictionary<string, object> themeVars && themeVars.Count > 0)
                e["theme"] = KitShared.M("vars", ShallowCopy(themeVars));
            if (Equals(Get(p, "status"), "loaded") && Get(m, "notices") is List<object> notices && notices.Count > 0)
                e["notices"] = Spec.JsonClone(notices);
            return e;
        }

        /// <summary>目录正文：{ version, app, api, content?, plugins } —— 按类（PLUGIN_CLASSES 顺序），再按 id。</summary>
        public static Dictionary<string, object> BuildPluginIndex(List<object> plugins, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var app = opts.ContainsKey("app") ? Get(opts, "app") : PLUGIN_APP_VERSION;
            var api = Get(opts, "api") as Dictionary<string, object> ?? PLUGIN_API;
            var vanilla = Get(opts, "vanilla");
            var order = PLUGIN_CLASSES.Keys.ToList();
            int Rank(object p)
            {
                var cls = Get(p, "class") as string;
                return cls == null ? -1 : order.IndexOf(cls);
            }
            int IdCmp(object a, object b)
            {
                var sa = Get(a, "id");
                var sb = Get(b, "id");
                if (sa is string x && sb is string y) return string.CompareOrdinal(x, y);
                return string.CompareOrdinal(JsStr(sa), JsStr(sb));
            }
            var indexed = (plugins ?? new List<object>()).Select((p, i) => (p, i)).ToList();
            indexed.Sort((x, y) =>
            {
                int r = Rank(x.p) - Rank(y.p);
                if (r != 0) return r;
                int c = IdCmp(x.p, y.p);
                return c != 0 ? c : x.i - y.i;
            });
            var body = KitShared.M(
                "version", PLUGIN_INDEX_VERSION, "app", app,
                "api", KitShared.M("current", Get(api, "current"), "min", Get(api, "min")));
            if (Truthy(vanilla)) body["content"] = KitShared.M("vanilla", vanilla);
            body["plugins"] = Notices.CapCatalogueNotices(
                indexed.Select(x => (object)PluginIndexEntry((Dictionary<string, object>)x.p)).ToList());
            return body;
        }
    }
}
