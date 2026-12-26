using System.Text;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `index.js catalogList` + `server/plugins/install.js installedPluginVersion`：社区插件目录
    /// （`POST /studio/api/catalog`）—— 读 `{ text }` / `{ catalog }` / `{ url }`，`readCatalog` 校验，
    /// 再按本机 `plugins/&lt;id&gt;/plugin.json` 的版本注解每个条目。`{ url }` 由 `FetchHttps` 取（公共 https 判据）。
    /// </summary>
    internal static class StudioCatalog
    {
        static object Get(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static string Str(object v) => v as string;
        static bool Truthy(object v) => Json.Truthy(v);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static StudioError Err(string code, int status, string detail)
            => new StudioError(code, status,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = detail }, detail);

        /// <summary>`asStudio`：InstallError → 工坊错误（params 带上 detail）。</summary>
        public static StudioError AsStudio(InstallError e)
        {
            var parms = new Dictionary<string, object>(e.Params, StringComparer.Ordinal) { ["detail"] = e.Message };
            return new StudioError(e.Code, e.Status, parms, e.Message);
        }

        /// <summary>`install.js installedPluginVersion`：目录版本串 / null（在但读不出）/ Catalog.NotInstalled（不在）。</summary>
        public static object InstalledVersion(string pluginsDir, string id)
        {
            if (!Manifests.IsPluginId(id)) return Catalog.NotInstalled;
            string dir = Path.Combine(pluginsDir, id);
            FileAttributes attrs;
            try { attrs = File.GetAttributes(dir); }
            catch (Exception) { return Catalog.NotInstalled; }
            if ((attrs & FileAttributes.ReparsePoint) != 0) return null;
            if ((attrs & FileAttributes.Directory) == 0) return Catalog.NotInstalled;
            try
            {
                var raw = Json.Parse(File.ReadAllText(Path.Combine(dir, "plugin.json")));
                return raw is Dictionary<string, object> m && Get(m, "version") is string version ? version : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>`catalogList(body, pluginsDir)`：返回 `{ name, catalog, plugins }`（失败抛 StudioError）。</summary>
        public static async Task<Dictionary<string, object>> List(Dictionary<string, object> body, string pluginsDir)
        {
            string text;
            if (Get(body, "text") is string ts)
            {
                if (Encoding.UTF8.GetByteCount(ts) > (double)Catalog.CATALOG_FETCH_MAX_BYTES)
                    throw Err("PLUGIN_CATALOG_SIZE", 413, "the catalogue is over 1 MB");
                text = ts;
            }
            else if (Get(body, "catalog") is Dictionary<string, object> catalogBody)
            {
                text = RecordDiff.Stringify(catalogBody);
            }
            else if (Get(body, "url") is string url && url.Length > 0)
            {
                try
                {
                    var bytes = await FetchHttps.GetAsync(url, "catalog", (long)Catalog.CATALOG_FETCH_MAX_BYTES, pluginsDir);
                    text = Encoding.UTF8.GetString(bytes);
                }
                catch (InstallError e) { throw AsStudio(e); }
            }
            else throw Err("PLUGIN_CATALOG_SHAPE", 400, "send a catalogue url or the catalogue text");

            object parsed;
            try { parsed = Json.Parse(text); }
            catch (Exception) { throw Err("PLUGIN_CATALOG_SHAPE", 400, "the catalogue is not JSON"); }

            var read = Catalog.ReadCatalog(parsed);
            var catalog = Obj(Get(read, "catalog"));
            if (!Truthy(Get(read, "ok")) || catalog == null)
            {
                var first = (Arr(Get(read, "problems")) ?? new List<object>()).FirstOrDefault()
                    ?? (Arr(Get(read, "warnings")) ?? new List<object>()).FirstOrDefault();
                var fd = first as Dictionary<string, object>;
                throw Err(Str(Get(fd, "code")) ?? "PLUGIN_CATALOG_SHAPE",
                    400, Str(Get(fd, "detail")) ?? "the catalogue was refused");
            }
            var plugins = Catalog.AnnotateCatalog(catalog, id => InstalledVersion(pluginsDir, id));
            return M("name", Get(catalog, "name"), "catalog", Get(catalog, "catalog"), "plugins", plugins);
        }
    }
}
