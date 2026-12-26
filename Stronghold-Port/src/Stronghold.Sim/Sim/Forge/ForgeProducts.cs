// Stronghold.Sim / Forge/ForgeProducts.cs
//
// 逐行移植自原工程 server/plugins/forgeImport.js 的输出层（第 669 批，forge 第二批之二）：
//   * `manifestCommon` / `uiHtml` / `readme` —— 每个产品的 plugin.json、面板骨架页与 README；
//   * `buildProducts(meta, ids, primaryRole)` —— content / cosmetic / script / ui / lang 五个产品的文件与清单；
//   * `scriptNote` / `droppedBlock` / `reportMarkdown` / `publicReport` —— IMPORT-REPORT.md 与给页面的报告；
//   * `contentLeavesBad`（内容翻译只能改已有字符串）与 Spine 清理的纯函数 `removeSpineValue` / `pruneEmptyObjects`。
// 复制面板（`panel.copied`）要跑 acorn 静态扫描；本移植没有 JS 解析器，计划层永远不会产出这种面板，这里按不可达报错。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        const string APP_RANGE = ">=0.3.0 <0.4.0";

        /// <summary>`manifestCommon(id, meta, extra)`。</summary>
        public static Dictionary<string, object> ManifestCommon(string id, Dictionary<string, object> meta,
            Dictionary<string, object> extra)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["$schema"] = "../../schemas/plugin.schema.json",
                ["manifest"] = 2.0,
                ["id"] = id,
                ["name"] = KitShared.M("zh", Get(meta, "packName"), "en", Get(meta, "packName")),
                ["version"] = Get(meta, "version"),
                ["app"] = APP_RANGE,
                ["api"] = 1.0,
                ["sourceLang"] = "zh",
            };
            if (extra != null) foreach (var kv in extra) outp[kv.Key] = kv.Value;
            string description = Get(meta, "description") as string;
            if (!string.IsNullOrEmpty(description)) outp["description"] = KitShared.M("zh", description, "en", description);
            if (Truthy(Get(meta, "credits"))) outp["credits"] = Get(meta, "credits");
            var authors = Get(meta, "authors") as List<object>;
            if (authors != null && authors.Count > 0) outp["authors"] = authors;
            if (Truthy(Get(meta, "license"))) outp["license"] = Get(meta, "license");
            var requires = Get(meta, "requires") as Dictionary<string, object>;
            if (requires != null && requires.Count > 0 && !requires.ContainsKey(id))
                outp["requires"] = requires.Where(kv => kv.Key != id)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            var conflicts = Get(meta, "conflicts") as Dictionary<string, object>;
            if (conflicts != null && conflicts.Count > 0)
                outp["conflicts"] = conflicts.Where(kv => kv.Key != id)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            return outp;
        }

        /// <summary>`uiHtml(slot, title, modulePath)`：手工改写面板的骨架页。</summary>
        public static string UiHtml(string slot, string title, string modulePath)
        {
            string safeTitle = (title ?? "").Replace("<", "").Replace(">", "").Replace("&", "");
            string note = string.IsNullOrEmpty(modulePath) ? ""
                : "Forge module was not copied: " + modulePath.Replace("<", "").Replace(">", "").Replace("&", "") + ". ";
            return "<!DOCTYPE html>\n"
                + "<html lang=\"zh\">\n"
                + "<head>\n"
                + "<meta charset=\"utf-8\">\n"
                + "<title>" + safeTitle + "</title>\n"
                + "<style>html{color-scheme:dark}html,body{margin:0;background:transparent;color:#e8e0d0;font:12px/1.4 sans-serif}body{padding:6px}</style>\n"
                + "</head>\n"
                + "<body>\n"
                + "<p>" + safeTitle + "</p>\n"
                + "<p>这是从 Forge 面板生成的骨架。" + note + "请手改成 postMessage API v1（welcome → ready，再发 slot / resize）。不要把原来的脚本贴回来。</p>\n"
                + "<script>\n"
                + "window.addEventListener('message', function (ev) {\n"
                + "  var m = ev.data;\n"
                + "  if (!m || m.v !== 1 || m.t !== 'welcome') return;\n"
                + "  parent.postMessage({ v: 1, t: 'ready' }, '*');\n"
                + "});\n"
                + "parent.postMessage({ v: 1, t: 'ready' }, '*');\n"
                + "parent.postMessage({ v: 1, t: 'slot', slot: '" + slot + "' }, '*');\n"
                + "parent.postMessage({ v: 1, t: 'resize', height: 72 }, '*');\n"
                + "</script>\n"
                + "</body>\n"
                + "</html>\n";
        }

        /// <summary>`readme(id, cls, lines, tail)`。</summary>
        public static string Readme(string id, string cls, IEnumerable<string> lines, string tail = null)
        {
            string foot = tail == "sandbox"
                ? "详细对照见同一次导入的 IMPORT-REPORT.md。这份界面在玩家浏览器的沙箱 iframe 里运行，导入时没有执行包里的脚本。"
                : "详细对照见同一次导入的 IMPORT-REPORT.md。界面骨架要手改成 postMessage API v1。";
            return "# " + id + "\n\n从 Forge 工坊包导入的 " + cls + " 插件。导入器不执行包里的脚本，也不检查官方素材。\n\n"
                + string.Join("\n", lines) + "\n\n" + foot + "\n";
        }

        /// <summary>`buildProducts(meta, ids, primaryRole)`：产品按 content → cosmetic → script → ui → lang 排列。</summary>
        public static List<Dictionary<string, object>> BuildProducts(Dictionary<string, object> meta,
            Dictionary<string, string> ids, string primaryRole)
        {
            var products = new List<Dictionary<string, object>>();
            string version = Get(meta, "version") as string;
            var patches = Get(meta, "patches") as List<object> ?? new List<object>();
            var gameplayRecords = Get(meta, "gameplayRecords") as List<object> ?? new List<object>();
            var operators = Get(meta, "operators") as List<object> ?? new List<object>();
            var enemyRecords = Get(meta, "enemyRecords") as List<object> ?? new List<object>();
            var contentI18n = Get(meta, "contentI18n") as List<object> ?? new List<object>();
            var rules = Get(meta, "rules") as Dictionary<string, object>;
            var assets = Get(meta, "assets") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var media = Get(meta, "media") as Dictionary<string, byte[]>;
            var themeVars = Get(meta, "themeVars") as Dictionary<string, object>;
            var notices = Get(meta, "notices") as List<object> ?? new List<object>();

            if (ids.TryGetValue("content", out var contentId) && contentId != null)
            {
                var perms = new List<string>();
                var man = ManifestCommon(contentId, meta, KitShared.M("class", "content", "scope", new List<object> { "room" }));
                if (ids.TryGetValue("cosmetic", out var cosmeticId) && cosmeticId != null)
                    man["optional"] = KitShared.M(cosmeticId, version);
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                if (patches.Count > 0)
                {
                    perms.Add("data.patch");
                    man["data"] = new List<object> { "data/patch.json" };
                    files["data/patch.json"] = JsJson.StringifyIndent(KitShared.M("patch", 1.0, "ops", patches)) + "\n";
                }
                if (gameplayRecords.Count > 0)
                {
                    perms.Add("data.add");
                    man["data"] = new List<object> { "data/records.json" }.Concat(
                        Get(man, "data") as List<object> ?? new List<object>()).ToList();
                    files["data/records.json"] = JsJson.StringifyIndent(KitShared.M("records", 1.0, "entries", gameplayRecords)) + "\n";
                }
                if (operators.Count > 0)
                {
                    perms.Add("data.add");
                    man["operators"] = new List<object> { "operators/imported.json" };
                    files["operators/imported.json"] = JsJson.StringifyIndent(operators.Count == 1 ? operators[0] : operators) + "\n";
                }
                if (enemyRecords.Count > 0)
                {
                    if (!perms.Contains("data.add")) perms.Add("data.add");
                    man["enemies"] = new List<object> { "enemies/imported.json" };
                    files["enemies/imported.json"] = JsJson.StringifyIndent(enemyRecords.Count == 1 ? enemyRecords[0] : enemyRecords) + "\n";
                }
                if (contentI18n.Count > 0)
                {
                    var i18n = new Dictionary<string, object>(StringComparer.Ordinal);
                    man["i18n"] = i18n;
                    foreach (var rowRaw in contentI18n)
                    {
                        var row = (Dictionary<string, object>)rowRaw;
                        string rel = "i18n/" + (string)row["lang"] + ".json";
                        i18n[(string)row["lang"]] = rel;
                        files[rel] = JsJson.StringifyIndent(row["doc"]) + "\n";
                    }
                }
                if (rules != null) man["rules"] = rules;
                if (perms.Count == 0 && contentI18n.Count == 0 && rules == null) perms.Add("data.patch");
                if (perms.Count > 0) man["permissions"] = perms.Distinct().Cast<object>().ToList();
                files["README.md"] = Readme(contentId, "content", new[]
                {
                    "- 数值补丁、干员和敌人见 data/、operators/、enemies/。",
                    "- 技能脚本没有执行，映射不上的用通用 kit。",
                }.Concat(rules != null ? new[] { "- 规则开关写在 plugin.json 的 rules 里。公告没有导入。" } : new string[0]));
                products.Add(KitShared.M(
                    "id", contentId, "class", "content", "role", "content", "files", files,
                    "imported", Get(meta, "importedData") ?? new List<object>(),
                    "rewritten", Get(meta, "rewrittenData") ?? new List<object>(),
                    "manifest", man));
            }

            if (ids.TryGetValue("cosmetic", out var cosId) && cosId != null)
            {
                bool art = (media != null && media.Count > 0 || Truthy(Get(assets, "fx"))) && assets.Count > 0;
                bool theme = themeVars != null && themeVars.Count > 0;
                var manExtra = KitShared.M("class", "cosmetic",
                    "scope", art ? new List<object> { "room", "personal" } : new List<object> { "personal" });
                if (art)
                {
                    var need = Get(meta, "assetNeed") as List<object>;
                    manExtra["permissions"] = need != null && need.Count > 0 ? need : new List<object> { "assets.add" };
                    manExtra["assets"] = "assets.json";
                }
                if (theme)
                {
                    manExtra["theme"] = KitShared.M("vars", themeVars);
                    manExtra["permissions"] = (Get(manExtra, "permissions") as List<object> ?? new List<object>())
                        .Concat(new object[] { "theme" }).ToList();
                }
                var man = ManifestCommon(cosId, meta, manExtra);
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                if (art)
                {
                    files["assets.json"] = JsJson.StringifyIndent(assets) + "\n";
                    if (media != null) foreach (var kv in media) files[kv.Key] = kv.Value;
                }
                var lines = new List<string>();
                if (art)
                {
                    lines.Add("- 素材在 assets.json 指向的文件里。");
                    lines.Add("- Spine 的剪辑由 pack 写入 plugin.lock.json，不要手写 anims。");
                }
                if (theme) lines.Add("- 主题变量在 plugin.json 的 theme.vars。只改这名玩家自己的界面，不注入样式表。");
                if (!art && !theme) lines.Add("- 这份外观只有公告，不改画面。");
                files["README.md"] = Readme(cosId, "cosmetic", lines);
                List<object> imported;
                if (!art) imported = new List<object>();
                else if (Truthy(Get(meta, "cosmeticBare")))
                    imported = new List<object> { "没有可应用的目标：要套的干员、棋子或道具都没有导入。 (This cosmetic has nothing to apply to.)" };
                else imported = new List<object>(Get(meta, "importedAssets") as List<object> ?? new List<object>());
                if (theme) imported.Add("client.theme.vars → theme.vars（" + string.Join(", ", themeVars.Keys) + "）");
                products.Add(KitShared.M(
                    "id", cosId, "class", "cosmetic", "role", "cosmetic", "files", files,
                    "imported", imported,
                    "rewritten", art ? Get(meta, "rewrittenAssets") ?? new List<object>() : new List<object>(),
                    "manifest", man));
            }

            var script = Get(meta, "script") as Dictionary<string, object>;
            if (ids.TryGetValue("script", out var scriptId) && scriptId != null && script != null)
            {
                var man = ManifestCommon(scriptId, meta, KitShared.M(
                    "class", "script", "scope", new List<object> { "room" },
                    "permissions", new List<object> { "sim.code" }, "entry", KitShared.M("sim", "sim/index.js")));
                var registered = Get(script, "registered") as List<object> ?? new List<object>();
                if (ids.TryGetValue("content", out var contentForScript) && contentForScript != null
                    && registered.Any(r => Get(r, "kind") as string == "record"))
                {
                    var req = Get(man, "requires") as Dictionary<string, object>;
                    var next = req != null
                        ? new Dictionary<string, object>(req, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    next[contentForScript] = version;
                    man["requires"] = next;
                }
                var overrides = Get(script, "overrides") as List<object>;
                if (overrides != null && overrides.Count > 0) man["overrides"] = new List<object>(overrides);
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                files["sim/index.js"] = Get(script, "source");
                files["README.md"] = Readme(scriptId, "script", new[]
                {
                    "- sim/index.js 是包里 kits/ 的行为脚本合成的一个入口：每个 Forge 文件一个作用域，import 改成 sp:sdk@1。导入时没有执行它。",
                    "- 它只在服主设置 SP_PLUGIN_SCRIPTS=sandbox（或 trusted / trusted-force，并在 plugins/config.json 写锁文件哈希、每位玩家同意）并且房间选中它时运行。",
                    "- 改了任何文件都要重新 pack：沙箱只运行锁文件和文件一致的脚本插件。",
                });
                var imported = registered.Select(r =>
                {
                    var carried = Get(r, "carried") as List<object> ?? new List<object>();
                    return (object)("" + Get(r, "file") + " → sim/index.js · sp.kits.register(\"" + Get(r, "register") + "\")（"
                        + Get(r, "label") + "）" + (carried.Count > 0 ? " + " + string.Join(", ", carried) : ""));
                }).ToList();
                products.Add(KitShared.M(
                    "id", scriptId, "class", "script", "role", "script", "files", files,
                    "imported", imported,
                    "rewritten", new List<object>(Get(script, "mapped") as List<object> ?? new List<object>()),
                    "manifest", man));
            }

            foreach (var panelRaw in Get(meta, "panels") as List<object> ?? new List<object>())
            {
                var panel = (Dictionary<string, object>)panelRaw;
                string slot = Get(panel, "slot") as string;
                string role = Get(panel, "role") as string ?? "ui:" + slot;
                if (!ids.TryGetValue(role, out var id) || id == null) continue;
                var man = ManifestCommon(id, meta, KitShared.M(
                    "class", "ui", "scope", new List<object> { "personal" },
                    "permissions", new List<object> { "ui.frame" },
                    "entry", KitShared.M("client", "ui/index.html"),
                    "slots", new List<object> { slot }));
                if (Truthy(Get(panel, "title"))) man["name"] = KitShared.M("zh", Get(panel, "title"), "en", Get(panel, "title"));
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Truthy(Get(panel, "copied")))
                    throw Fail("PLUGIN_FORGE_PANEL_SCRIPT",
                        "a copied panel page needs the JS scanner, which this build does not have");
                files["ui/index.html"] = UiHtml(slot, Get(panel, "title") as string, Get(panel, "module") as string);
                string module = Get(panel, "module") as string;
                files["README.md"] = Readme(id, "ui", new[]
                {
                    "- 插槽 " + slot + "。",
                    "- 原面板脚本没有复制" + (string.IsNullOrEmpty(module) ? "" : "（" + module + "）") + "。",
                    "- 请把页面改成 postMessage API v1，不要贴回 Forge 的模块。",
                });
                products.Add(KitShared.M(
                    "id", id, "class", "ui", "role", role, "files", files,
                    "imported", new List<object> { "client.panels → " + slot },
                    "rewritten", string.IsNullOrEmpty(module)
                        ? new List<object>()
                        : new List<object> { module + " → ui/index.html（骨架，未复制脚本）" },
                    "manifest", man));
            }

            foreach (var transRaw in Get(meta, "translations") as List<object> ?? new List<object>())
            {
                var t = (Dictionary<string, object>)transRaw;
                string lang = (string)t["lang"];
                string role = "lang:" + lang;
                if (!ids.TryGetValue(role, out var id) || id == null) continue;
                var man = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["manifest"] = 2.0, ["id"] = id, ["class"] = "lang", ["lang"] = lang,
                    ["name"] = I18nPacks.LanguageName(lang), ["version"] = version,
                    ["files"] = KitShared.M("ui", "ui.json"),
                };
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                files["ui.json"] = JsJson.StringifyIndent(t["strings"]) + "\n";
                files["README.md"] = Readme(id, "lang", new[] { "- 语言 " + lang + "。", "- 这是界面词条，不是内容翻译。" });
                products.Add(KitShared.M(
                    "id", id, "class", "lang", "role", role, "files", files,
                    "imported", new List<object> { "i18n/" + lang + " → files.ui" },
                    "rewritten", new List<object>(), "manifest", man));
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in products)
            {
                string id = (string)p["id"];
                if (!seen.Add(id)) throw Fail("PLUGIN_FORGE_ID", "two products share the id " + id);
            }
            if (notices.Count > 0 && products.Count > 0)
            {
                var host = products.FirstOrDefault(p => Get(p, "role") as string == primaryRole) ?? products[0];
                var hostMan = (Dictionary<string, object>)host["manifest"];
                hostMan["notices"] = notices;
                var hostImported = (List<object>)host["imported"];
                foreach (var n in notices) hostImported.Add("notices → " + Get(n, "id"));
            }
            return products;
        }

        /// <summary>`scriptNote(products)`：报告抬头里脚本插件的运行条件。</summary>
        public static string ScriptNote(List<Dictionary<string, object>> products)
        {
            var ids = products.Where(p => Get(p, "class") as string == "script")
                .Select(p => "`" + p["id"] + "`").ToList();
            if (ids.Count == 0) return "";
            string zh = string.Join("、", ids);
            string en = string.Join(", ", ids);
            return "\n脚本插件 " + zh + " 只在服主设置 SP_PLUGIN_SCRIPTS=sandbox（或 trusted / trusted-force，见 PLUGINS.md §13）并且房间选中它时运行；导入时没有执行它。沙箱模式下它的锁文件有效，写入后房间就能选它。 (The script plugin "
                + en + " runs only where the server owner set SP_PLUGIN_SCRIPTS=sandbox (or trusted / trusted-force, PLUGINS.md §13) and a room selects it; it was not run during the import. In sandbox mode its lock is valid, so rooms can select it once it is written.)\n";
        }

        /// <summary>`droppedBlock(report)`：整条没写的玩法记录数。</summary>
        public static string DroppedBlock(Dictionary<string, object> report)
        {
            var d = Get(report, "dropped") as Dictionary<string, object>;
            if (!Truthy(Get(report, "partial")) || d == null) return "";
            var rows = new[]
            {
                ("operators", "干员 / 棋子", "operators / chess"), ("bonds", "盟约", "bonds"),
                ("bands", "乐队", "bands"), ("items", "道具", "items"), ("tokens", "召唤物", "tokens"),
                ("traits", "特性", "traits"), ("kits", "技能脚本", "kits"), ("panels", "面板", "panels"),
            }.Where(row => Get(d, row.Item1) is double n && n > 0)
             .Select(row => "- " + JsStr(Get(d, row.Item1)) + " " + row.Item2 + " (" + row.Item3 + ")");
            string bare = Truthy(Get(report, "cosmeticBare"))
                ? "\n外观要套的目标都没有导入，这份外观没有可应用的对象。 (This cosmetic has nothing to apply to.)\n" : "";
            return "\n## 没有导入的玩法\n\n这些玩法记录整条没有写进插件。检查通过只说明没有硬错误，不说明玩法都在。 (These gameplay records were not written into a plugin. A passing check means there is no hard error; it does not mean the gameplay is all here.)\n\n"
                + string.Join("\n", rows) + "\n" + bare;
        }

        static string Bullets(IEnumerable<object> rows, Func<object, string> fmt)
        {
            var list = rows.ToList();
            return list.Count > 0 ? string.Join("\n", list.Select(fmt)) : "- （无）";
        }

        /// <summary>`reportMarkdown(report)`。</summary>
        public static string ReportMarkdown(Dictionary<string, object> report)
        {
            string Line(string s) => string.IsNullOrEmpty(s) ? "（无）" : s;
            var pack = (Dictionary<string, object>)report["pack"];
            var skipped = Get(report, "skipped") as List<object> ?? new List<object>();
            var assumed = Get(report, "assumed") as List<object> ?? new List<object>();
            var products = Get(report, "products") as List<object> ?? new List<object>();
            var manualReasons = Get(report, "manualReasons") as List<object> ?? new List<object>();
            bool partial = Truthy(Get(report, "partial"));
            bool needsManual = Truthy(Get(report, "needsManualAdaptation"));
            var officialTables = Get(report, "officialTables") as List<object>;
            var productList = products.Cast<Dictionary<string, object>>().ToList();

            var sb = new StringBuilder();
            sb.Append("# 导入报告 IMPORT-REPORT\n\n");
            sb.Append("来源：").Append(JsStr(Get(pack, "id"))).Append(' ').Append(JsStr(Get(pack, "name"))).Append(' ').Append(JsStr(Get(pack, "version"))).Append('\n');
            sb.Append("写入：").Append(Truthy(Get(report, "wrote")) ? "是" : "否")
              .Append(Truthy(Get(report, "dryRun")) ? "（dry-run，没有写文件）" : "").Append('\n');
            sb.Append(partial ? "\n状态：部分导入 / Partial import\n" : "");
            if (needsManual)
                sb.Append("\n需要人工适配 / Needs manual adaptation\n\n")
                  .Append(Bullets(manualReasons, s => "- `" + Get(s, "path") + "`：" + Get(s, "zh") + " (" + Get(s, "en") + ")")).Append('\n');
            sb.Append("\n\n导入器只读文件，不执行包里的任何脚本，也不拦截官方素材（和打包工具一样，作者自己对素材负责）。\n");
            sb.Append(ScriptNote(productList)).Append('\n');
            if (officialTables != null && officialTables.Count > 0) sb.Append(string.Join("\n\n", officialTables)).Append('\n');
            sb.Append('\n');
            sb.Append(DroppedBlock(report));
            sb.Append('\n');
            sb.Append("## 导入了什么\n\n");
            sb.Append(Bullets(products, p =>
            {
                var imported = Get(p, "imported") as List<object> ?? new List<object>();
                return "### " + Get(p, "class") + " `" + Get(p, "id") + "`\n\n"
                    + (imported.Count > 0 ? string.Join("\n", imported.Select(x => "- " + x)) : "- （这一类没有条目）");
            })).Append("\n\n");
            sb.Append("## 改成了什么\n\n");
            var rewritten = productList.SelectMany(p =>
                (Get(p, "rewritten") as List<object> ?? new List<object>()).Select(x => (object)("- `" + p["id"] + "` " + x))).ToList();
            sb.Append(Bullets(rewritten, x => (string)x)).Append("\n\n");
            sb.Append("## 没有导入\n\n");
            sb.Append(Bullets(skipped, s => "- `" + Get(s, "path") + "`：" + Get(s, "zh") + " (" + Get(s, "en") + ")")).Append("\n\n");
            sb.Append("## 需要作者确认的 [ASSUMED]\n\n");
            sb.Append(Bullets(assumed, a => "- " + Get(a, "zh") + " (" + Get(a, "en") + ")")).Append("\n\n");
            sb.Append("## 检查\n\n");
            sb.Append(Line(Get(report, "check") as string)).Append('\n');
            return sb.ToString();
        }

        /// <summary>`publicReport({ meta, products, primaryId, wrote, dryRun, check, issues })`。</summary>
        public static Dictionary<string, object> PublicReport(Dictionary<string, object> meta,
            List<Dictionary<string, object>> products, string primaryId, bool wrote, bool dryRun,
            string check, List<object> issues)
        {
            var assumed = (Get(meta, "assumed") as List<object> ?? new List<object>())
                .OrderBy(a => (string)Get(a, "what"), StringComparer.Ordinal).ToList();
            var report = KitShared.M(
                "assumed", assumed,
                "check", check ?? "",
                "dryRun", dryRun,
                "issues", issues ?? new List<object>(),
                "ok", (issues == null || issues.Count == 0),
                "pack", KitShared.M("id", Get(meta, "packId"), "name", Get(meta, "packName"), "version", Get(meta, "version")),
                "primary", primaryId,
                "needsManualAdaptation", (Get(meta, "manualPanels") is List<object> mp && mp.Count > 0)
                    || (Get(meta, "manualReasons") is List<object> mr && mr.Count > 0),
                "manualPanels", Get(meta, "manualPanels") ?? new List<object>(),
                "products", products.Select(p =>
                {
                    var man = (Dictionary<string, object>)p["manifest"];
                    var row = KitShared.M(
                        "class", p["class"], "dir", "plugins/" + p["id"], "id", p["id"],
                        "imported", new List<object>(Get(p, "imported") as List<object> ?? new List<object>()),
                        "permissions", Get(man, "permissions") ?? new List<object>(),
                        "rewritten", new List<object>(Get(p, "rewritten") as List<object> ?? new List<object>()));
                    if (Truthy(Get(man, "rules"))) row["rules"] = Get(man, "rules");
                    return row;
                }).OrderBy(r => (string)Get(r, "id"), StringComparer.Ordinal).Cast<object>().ToList(),
                "skipped", (Get(meta, "skipped") as List<object> ?? new List<object>())
                    .OrderBy(s => (string)Get(s, "path"), StringComparer.Ordinal).ToList(),
                "wrote", wrote);
            if (Get(meta, "manualReasons") is List<object> manualReasonRows && manualReasonRows.Count > 0)
            {
                report["partial"] = true;
                report["manualReasons"] = manualReasonRows
                    .OrderBy(r => (string)Get(r, "path"), StringComparer.Ordinal).ToList();
            }
            var dropped = Get(meta, "dropped") as Dictionary<string, object>;
            if (dropped != null && dropped.Values.Any(v => v is double n && n > 0))
            {
                report["partial"] = true;
                report["dropped"] = new Dictionary<string, object>(dropped, StringComparer.Ordinal);
            }
            if (Truthy(Get(meta, "cosmeticBare"))) report["cosmeticBare"] = true;
            var officialTables = Get(meta, "officialTables") as List<object>;
            if (officialTables != null && officialTables.Count > 0) report["officialTables"] = officialTables;
            report["markdown"] = ReportMarkdown(report);
            return report;
        }

        /// <summary>`contentLeavesBad(files, table)`：内容翻译只能改本安装里已有的字符串；返回第一个坏叶子。</summary>
        public static string ContentLeavesBad(Dictionary<string, object> fileTables,
            Func<string, Dictionary<string, object>> table)
        {
            string Walk(object baseNode, object overlay, List<string> path)
            {
                if (overlay is string) return GetBy(baseNode, path) is string ? null : (path.Count > 0 ? string.Join(".", path) : "(root)");
                if (!IsObj(overlay)) return path.Count > 0 ? string.Join(".", path) : "(root)";
                foreach (var kv in (Dictionary<string, object>)overlay)
                {
                    var next = new List<string>(path) { kv.Key };
                    string bad = Walk(baseNode, kv.Value, next);
                    if (bad != null) return bad;
                }
                return null;
            }
            object GetBy(object node, List<string> p)
            {
                object n = node;
                foreach (var k in p)
                {
                    if (!IsObj(n) || !((Dictionary<string, object>)n).ContainsKey(k)) return null;
                    n = ((Dictionary<string, object>)n)[k];
                }
                return n;
            }
            foreach (var kv in fileTables)
            {
                if (!IsObj(kv.Value)) return kv.Key;
                var data = table(kv.Key);
                foreach (var rec in (Dictionary<string, object>)kv.Value)
                {
                    if (data == null || !data.ContainsKey(rec.Key)) return kv.Key + "." + rec.Key;
                    object baseRec = data[rec.Key];
                    string bad = Walk(baseRec, rec.Value, new List<string>());
                    if (bad != null) return kv.Key + "." + rec.Key + "." + bad;
                }
            }
            return null;
        }

        /// <summary>`removeSpineValue(node, skel)`：删掉指向这个骨架的每一处模型声明。</summary>
        public static void RemoveSpineValue(object node, string skel)
        {
            if (node is List<object> list)
            {
                foreach (var item in list) RemoveSpineValue(item, skel);
                return;
            }
            if (!IsObj(node)) return;
            var o = (Dictionary<string, object>)node;
            foreach (var k in o.Keys.ToList())
            {
                object v = o[k];
                if (IsObj(v) && Equals(Get(v, "skel"), skel)) o.Remove(k);
                else RemoveSpineValue(v, skel);
            }
        }

        /// <summary>`pruneEmptyObjects(node)`。</summary>
        public static void PruneEmptyObjects(object node)
        {
            if (!IsObj(node)) return;
            var o = (Dictionary<string, object>)node;
            foreach (var k in o.Keys.ToList())
            {
                PruneEmptyObjects(o[k]);
                if (IsObj(o[k]) && ((Dictionary<string, object>)o[k]).Count == 0) o.Remove(k);
            }
        }
    }
}
