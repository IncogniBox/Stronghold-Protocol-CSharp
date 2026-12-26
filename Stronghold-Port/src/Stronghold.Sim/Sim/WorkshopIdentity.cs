// Stronghold.Sim / WorkshopIdentity.cs
//
// 逐行移植自原工程 server/workshop.js `identifyPack(packDir, pack, files, { assetsDigest })`（1020–1187）
// 与 server/packFiles.js `listPackFiles(packDir)`：
//   * 身份清单的七段贡献：归一的 `pack.json`、归一的内容记录、**包目录下的每一个普通文件**、面板 / 整屏模块、
//     面板样式表、`server.{meta,battle,module,room}` 模块、`assets.container.sha256` 合成行、i18n / notices 译文；
//   * `kits` 只数顶层、非 `_` 前缀、`isFile()` 的 `.js`（决定 layer B 与 `combat`）；
//   * layer / combat 的推导：声明的 layer 优先，其次按 kits / 服务端逻辑 / 媒体 / 面板 / 主题推 B / C / A。
// 文件系统以 IWorkshopAssetsFs 注入（枚举 / 存在 / 哈希）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class WorkshopIdentity
    {
        /// <summary>身份清单里那条**合成**路径：声明的资源容器摘要。</summary>
        public const string ASSETS_DIGEST_PATH = "assets.container.sha256";

        public sealed class Identity
        {
            public string Hash;
            public List<object> Manifest;
            public object Layer;
            public object Combat;
            public object Api;
            public object Game;
        }

        /// <summary>`listPackFiles(packDir)`：递归枚举普通文件，返回按路径排序的相对路径。</summary>
        public static List<string> ListPackFiles(string packDir, IWorkshopAssetsFs fs)
        {
            var outp = new List<string>();
            if (fs == null || string.IsNullOrEmpty(packDir)) return outp;
            Walk(packDir, "", fs, outp);
            outp.Sort(StringComparer.Ordinal);
            return outp;
        }

        static void Walk(string dir, string prefix, IWorkshopAssetsFs fs, List<string> outp)
        {
            var names = fs.ListDirectory(dir);
            if (names == null) return;
            foreach (var name in names)
            {
                string rel = prefix.Length > 0 ? prefix + "/" + name : name;
                string abs = dir + "/" + name;
                if (fs.IsDirectory(abs)) Walk(abs, rel, fs, outp);
                else if (fs.IsFile(abs)) outp.Add(rel);
            }
        }

        /// <summary>`identifyPack(...)`。</summary>
        public static Identity IdentifyPack(string packDir, Dictionary<string, object> pack,
            Dictionary<string, object> files, IWorkshopAssetsFs fs, string assetsDigest = null)
        {
            var manifest = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(string rel, string hash)
            {
                if (seen.Contains(rel)) return;
                seen.Add(rel);
                manifest.Add(new KeyValuePair<string, string>(rel, hash));
            }
            void AddText(string rel, string text) => Add(rel, Sha(text));
            void AddBytes(string rel)
            {
                try { Add(rel, fs.HashFile(Join(packDir, rel))); }
                catch { /* 读不到就当它不在 */ }
            }
            bool InManifest(string rel)
            {
                foreach (var kv in manifest) if (kv.Key == rel) return true;
                return false;
            }
            bool InsidePack(string rel)
            {
                string dir = Normalize(packDir);
                string abs = Normalize(dir + "/" + rel);
                return abs != dir && abs.StartsWith(dir + "/", StringComparison.Ordinal);
            }

            // 1. 归一化清单
            AddText("pack.json", ModIdentity.CanonicalJson(pack));
            // 2. 归一化内容记录
            if (files != null)
                foreach (var kv in files) AddText(kv.Key + ".json", ModIdentity.CanonicalJson(kv.Value));
            // 3 + 4. 包目录下的每一个普通文件
            foreach (var rel in ListPackFiles(packDir, fs))
            {
                if (seen.Contains(rel)) continue;
                AddBytes(rel);
            }
            // kits 计数
            double kits = 0;
            string kitDir = Normalize(packDir) + "/kits";
            var kitNames = fs.ListDirectory(kitDir) ?? new List<string>();
            kitNames.Sort(StringComparer.Ordinal);
            foreach (var name in kitNames)
            {
                if (!name.EndsWith(".js", StringComparison.Ordinal)) continue;
                if (!fs.IsFile(kitDir + "/" + name)) continue;
                if (!name.StartsWith("_", StringComparison.Ordinal)) kits++;
            }
            // 5. 面板 / 整屏模块
            var client = Get(pack, "client") as Dictionary<string, object>;
            var declarationList = new List<Dictionary<string, object>>();
            AppendDicts(declarationList, Get(client, "panels") as List<object>);
            AppendDicts(declarationList, Get(client, "screens") as List<object>);
            var panelFiles = UniqueSorted(declarationList, "module");
            foreach (var rel in panelFiles)
            {
                if (InManifest(rel) || !InsidePack(rel)) continue;
                AddBytes(rel);
            }
            // 5b. 面板样式表
            var styleFiles = new List<string>();
            var styleSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in declarationList)
            {
                if (!(Get(d, "styles") is List<object> styles)) continue;
                foreach (var s in styles)
                    if (s is string ss && ss.Length > 0 && styleSeen.Add(ss)) styleFiles.Add(ss);
            }
            styleFiles.Sort(StringComparer.Ordinal);
            foreach (var rel in styleFiles)
            {
                if (InManifest(rel) || !InsidePack(rel)) continue;
                AddBytes(rel);
            }
            // server.meta / battle / modules / room
            var server = Get(pack, "server") as Dictionary<string, object>;
            var metaFiles = UniqueFromSingle(Get(Get(server, "meta"), "module"));
            var battleFiles = UniqueFromSingle(Get(Get(server, "battle"), "module"));
            var moduleFiles = UniqueSorted(AppendDictsOf(Get(server, "modules") as List<object>), "entry");
            var roomFiles = UniqueFromSingle(Get(Get(server, "room"), "module"));
            foreach (var rel in moduleFiles)
            {
                if (InManifest(rel) || !InsidePack(rel)) continue;
                AddBytes(rel);
            }
            foreach (var rel in roomFiles)
            {
                if (InManifest(rel) || !InsidePack(rel)) continue;
                AddBytes(rel);
            }
            // layer / combat 推导
            bool hasMedia = HasKeys(pack, "voices") || HasKeys(pack, "voiceLangs") || HasKeys(pack, "bondIcons")
                            || HasKeys(pack, "itemIcons") || HasKeys(pack, "art");
            var theme = Get(client, "theme") as Dictionary<string, object>;
            bool hasTheme = theme != null && HasKeys(theme, "vars");
            bool hasServerModules = moduleFiles.Count > 0;
            bool hasServerLogic = metaFiles.Count > 0 || battleFiles.Count > 0 || roomFiles.Count > 0;
            object layerDecl = Get(pack, "layer");
            object layer = Json.Truthy(layerDecl)
                ? layerDecl
                : (kits > 0 || hasServerModules || hasServerLogic ? (object)"B"
                    : (hasMedia || panelFiles.Count > 0 || styleFiles.Count > 0 || hasTheme ? (object)"C" : (object)"A"));
            object combatDecl = Get(pack, "combat");
            object combat = combatDecl == null || ReferenceEquals(combatDecl, JsJson.Undefined)
                ? (object)(kits > 0)
                : combatDecl;
            // 6. 资源容器摘要（合成行）
            if (!string.IsNullOrEmpty(assetsDigest)) Add(ASSETS_DIGEST_PATH, assetsDigest);
            // 7 + 8. i18n 译文与 notices
            var declaredText = new List<string>();
            var textSeen = new HashSet<string>(StringComparer.Ordinal);
            CollectValues(Get(pack, "i18n"), declaredText, textSeen);
            CollectValues(Get(pack, "notices"), declaredText, textSeen);
            declaredText.Sort(StringComparer.Ordinal);
            foreach (var rel in declaredText)
            {
                if (InManifest(rel) || !InsidePack(rel)) continue;
                AddBytes(rel);
            }

            manifest.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var shaped = new List<object>();
            foreach (var kv in manifest)
                shaped.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["path"] = kv.Key, ["hash"] = kv.Value,
                });

            return new Identity
            {
                Hash = ModIdentity.ModManifestDigest(shaped),
                Manifest = shaped,
                Layer = layer,
                Combat = combat,
                Api = Json.Truthy(Get(pack, "api")) ? Get(pack, "api") : null,
                Game = Json.Truthy(Get(pack, "game")) ? Get(pack, "game")
                    : (Json.Truthy(Get(pack, "gameVersion")) ? Get(pack, "gameVersion") : null),
            };
        }

        // ---- 小工具 ----------------------------------------------------------------------------------------------

        static string Sha(string text) => ModIdentity.Sha256Hex(text);

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static bool HasKeys(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) && v is Dictionary<string, object> m && m.Count > 0;

        static void AppendDicts(List<Dictionary<string, object>> into, List<object> list)
        {
            if (list == null) return;
            foreach (var raw in list)
                if (raw is Dictionary<string, object> d) into.Add(d);
        }

        static List<Dictionary<string, object>> AppendDictsOf(List<object> list)
        {
            var outp = new List<Dictionary<string, object>>();
            AppendDicts(outp, list);
            return outp;
        }

        /// <summary>`[ ...new Set([str].filter(Boolean)) ]`（单值版）。</summary>
        static List<string> UniqueFromSingle(object value)
        {
            var outp = new List<string>();
            if (value is string s && s.Length > 0) outp.Add(s);
            return outp;
        }

        /// <summary>`[...new Set(items.map(...).filter(Boolean))].sort()`。</summary>
        static List<string> UniqueSorted(List<Dictionary<string, object>> items, string key)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<string>();
            foreach (var d in items)
            {
                object v = Get(d, key);
                if (!(v is string s) || s.Length == 0) continue;
                if (seen.Add(s)) outp.Add(s);
            }
            outp.Sort(StringComparer.Ordinal);
            return outp;
        }

        static void CollectValues(object table, List<string> into, HashSet<string> seen)
        {
            if (!(table is Dictionary<string, object> d)) return;
            foreach (var kv in d)
            {
                if (!(kv.Value is string rel) || rel.Length == 0) continue;
                if (seen.Add(rel)) into.Add(rel);
            }
        }

        static string Join(string packDir, string rel) => Normalize(packDir) + "/" + rel;

        static string Normalize(string p)
        {
            bool abs = p.StartsWith("/", StringComparison.Ordinal);
            var parts = new List<string>();
            foreach (var seg in p.Split('/'))
            {
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..")
                {
                    if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                parts.Add(seg);
            }
            return (abs ? "/" : "") + string.Join("/", parts);
        }
    }
}
