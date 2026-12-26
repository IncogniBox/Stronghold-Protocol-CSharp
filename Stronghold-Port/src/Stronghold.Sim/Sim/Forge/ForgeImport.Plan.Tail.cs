// Stronghold.Sim / Forge/ForgeImport.Plan.Tail.cs
//
// `planForgeImport` 第三段（原工程 forgeImport.js 2376–2768 行）：
//   * kits/ → 脚本插件（本移植没有 acorn：按原版“parse 不可用”逐条拒绝，不产出脚本产品）；
//   * i18n（界面词条表 / 内容翻译）、client.panels（骨架/人工适配）、client.theme.vars；
//   * 包里没引用的文件、散落音轨、素材最终校验（readAssetOverlay）、fx.silentPhases；
//   * 素材键改名（记录 id → 新 id）、roles、以及 meta 全字段。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        sealed partial class Planner
        {
            ForgePlanResult PlanFinish()
            {
                ApplyBondEdits();
                RewriteIds();
                KitsSection();
                I18nSection();
                PanelsSection();
                Leftovers();
                FinalArtKeys();
                AssetOverlayCheck();
                FxPhases();
                return RolesAndMeta();
            }

            // ---- kits/（2376–2460）--------------------------------------------------------------------

            void KitsSection()
            {
                var safeKit = new System.Text.RegularExpressions.Regex("^[A-Za-z0-9_][A-Za-z0-9_./-]*\\.js$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                var named = files.Keys().Where(rel => System.Text.RegularExpressions.Regex.IsMatch(rel, "^kits/[^/]+\\.js$") && !rel.Substring(5).StartsWith("_", StringComparison.Ordinal)).ToList();
                Dictionary<string, object> OfficialTarget(string stem)
                {
                    string chessId = System.Text.RegularExpressions.Regex.Replace(stem, "_b$", "_a");
                    var chessTable = Table("chess");
                    if ((overrideKeys.Contains("chess:" + stem) || overrideKeys.Contains("chess:" + chessId))
                        && chessTable != null && chessTable.ContainsKey(chessId))
                        return KitShared.M("charId", chessId, "label", chessId, "kind", "official",
                            "override", Kits.Registry.ContainsKey(chessId) ? chessId : null);
                    if (overrideKeys.Contains("units:" + stem) && OfficialUnits().ContainsKey(stem))
                        return KitShared.M("charId", stem, "label", stem, "kind", "official",
                            "override", Kits.Registry.ContainsKey(stem) ? stem : null);
                    return null;
                }
                var jobs = new List<Dictionary<string, object>>();
                var taken = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var file in explicitKits.Keys.Concat(named).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                {
                    used.Add(file);
                    string stem = file.Split('/').Last().Replace(".js", "");
                    if (!safeKit.IsMatch(file))
                    {
                        Skip(file, "文件名里有字母、数字和 . _ - 以外的字符，转不成脚本插件；导入时不执行它。",
                            "The file name has characters other than letters, digits and . _ -, so it was not converted; the importer does not run it.", "PLUGIN_FORGE_SCRIPT", "kits");
                        continue;
                    }
                    Dictionary<string, object> owner = explicitKits.TryGetValue(file, out var o) ? (Dictionary<string, object>)o : null;
                    Dictionary<string, object> target = owner != null
                        ? KitShared.M("charId", owner["charId"], "label", owner["label"], "kind", "record", "override", null)
                        : recordTargets.TryGetValue(stem, out var rt)
                            ? KitShared.M("charId", Get(rt, "charId"), "label", Get(rt, "label"), "kind", "record", "override", null)
                            : OfficialTarget(stem);
                    if (target == null)
                    {
                        string[] why = packTokenIds.Contains(stem)
                            ? new[] { "这是召唤物（tokens）的 kit，当前脚本注册接口只支持干员；召唤物数据可导入，但这份 kit 没有转换，导入时不执行它。", "This is a summon (tokens) kit. Token data can import, but the script registration surface supports operators only, so this kit was not converted; the importer does not run it." }
                            : new[] { "文件名「" + stem + "」不是本包导入的棋子或干员，也不是 overrides 里声明的官方 id，转不成脚本插件；导入时不执行它。", "The file name \"" + stem + "\" is not an imported chess or operator record of this pack, nor an official id the pack declares in overrides, so it was not converted; the importer does not run it." };
                        Skip(file, why[0], why[1], "PLUGIN_FORGE_SCRIPT", "kits");
                        continue;
                    }
                    string targetChar = (string)target["charId"];
                    if (taken.ContainsKey(targetChar))
                    {
                        Skip(file, "「" + target["label"] + "」已经有 " + taken[targetChar] + " 这份 kit，这一份没有转换；导入时不执行它。",
                            "\"" + target["label"] + "\" already has the kit " + taken[targetChar] + ", so this one was not converted; the importer does not run it.", "PLUGIN_FORGE_SCRIPT", "kits");
                        continue;
                    }
                    if (!opts.Scripts)
                    {
                        Skip(file, "--no-scripts：没有生成脚本插件，「" + target["label"] + "」在数据插件里用它自己的 kit；导入时不执行这个文件。",
                            "--no-scripts: no script plugin was written, so \"" + target["label"] + "\" keeps its own kit in the content plugin; the importer does not run this file.", "PLUGIN_FORGE_SCRIPT");
                        continue;
                    }
                    taken[targetChar] = file;
                    jobs.Add(KitShared.M("file", file, "register", targetChar, "kind", target["kind"], "label", target["label"], "override", target["override"]));
                }
                if (jobs.Count > 0)
                {
                    // 原版 bundleForgeKits 用 acorn 解析；本移植没有 JS 解析器，等于「parse 不可用」：每份 kit 都被拒绝。
                    foreach (var job in jobs)
                    {
                        string file = (string)job["file"];
                        Skip(file,
                            file + "：解析不了（parse is not a function）。 没有写进脚本插件；导入时不执行它。",
                            file + ": it does not parse (parse is not a function). It was not written into the script plugin; the importer does not run it.",
                            "PLUGIN_FORGE_SCRIPT", "kits");
                    }
                }
                foreach (var kRaw in genericKits)
                {
                    var k = (Dictionary<string, object>)kRaw;
                    KitLine((string)k["label"], (string)k["name"], k["kitPath"] as string, k["reason"] as BindResult);
                }
            }

            // ---- i18n（2462–2501）---------------------------------------------------------------------

            void I18nSection()
            {
                if (!IsObj(Get(pack, "i18n"))) return;
                var seenLang = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)Get(pack, "i18n"))
                {
                    if (!(kv.Value is string rel))
                    {
                        Skip("i18n." + kv.Key, "翻译不是一个文件路径，没有导入。", "The translation is not a file path, so it was not imported.");
                        continue;
                    }
                    string code = I18nPacks.CanonicalLang(kv.Key);
                    if (string.IsNullOrEmpty(code))
                    {
                        Skip("i18n." + kv.Key, "不是语言代码，没有导入。", "Not a language code, so it was not imported.");
                        continue;
                    }
                    if (seenLang.TryGetValue(code, out var prev))
                        throw Fail("PLUGIN_FORGE_INPUT", "i18n \"" + prev + "\" and \"" + kv.Key + "\" are the same language");
                    seenLang[code] = kv.Key;
                    string found = Lookup(files, rel);
                    if (found == null)
                    {
                        Skip("i18n." + kv.Key, "翻译文件不在包里，没有导入。", "The translation file is not in the pack, so it was not imported.");
                        continue;
                    }
                    used.Add(found);
                    object doc;
                    try { doc = ReadJsonBuf(files.Get(found), found); }
                    catch (ForgeImportError) { throw; }
                    catch
                    {
                        Skip(found, "翻译文件读不了，没有导入。", "The translation file could not be read, so it was not imported.");
                        continue;
                    }
                    if (IsObj(doc) && Equals(Get(doc, "version"), 1.0) && I18nPacks.CanonicalLang(Get(doc, "lang")) == code && IsObj(Get(doc, "files")))
                    {
                        string badLeaf = ContentLeavesBad((Dictionary<string, object>)Get(doc, "files"), Table);
                        if (badLeaf != null)
                        {
                            Skip(found,
                                "翻译要改的词「" + badLeaf + "」在本安装里不是现成的字符串，整份没有导入（放进内容翻译会让整套数据被拒）。",
                                "The translation touches \"" + badLeaf + "\", which is not an existing string in this installation, so the file was not imported (a bad content translation refuses the whole set).");
                            continue;
                        }
                        translations.Add(KitShared.M("lang", code, "strings", new Dictionary<string, object>(StringComparer.Ordinal), "kind", "content", "doc", doc));
                        importedData.Add("i18n:" + code + " → content");
                        continue;
                    }
                    if (code == I18nPacks.SOURCE_LANG)
                    {
                        Skip(found, "中文是原文，不是语言包，没有导入。", "Chinese is the source language, not a language pack, so it was not imported.");
                        continue;
                    }
                    if (!IsObj(doc) || ((Dictionary<string, object>)doc).Count == 0
                        || ((Dictionary<string, object>)doc).Values.Any(v => !(v is string)))
                    {
                        Skip(found, "翻译既不是界面词条表，也不是内容翻译（version 1），没有导入。", "The translation is neither a UI string map nor a content translation (version 1), so it was not imported.");
                        continue;
                    }
                    var strings = new Dictionary<string, object>(StringComparer.Ordinal);
                    Assume("i18n-ui", "扁平界面词条写成 lang 插件；已有内置语言时覆盖同名词条，缺失词条回退。",
                        "A flat UI string map becomes a lang plugin; for a built-in language it overrides supplied keys and falls back for missing keys.");
                    foreach (var e in (Dictionary<string, object>)doc)
                        if (e.Value is string sv && e.Key.Length > 0 && !e.Key.StartsWith("_", StringComparison.Ordinal)) strings[e.Key] = sv;
                    translations.Add(KitShared.M("lang", code, "strings", strings, "kind", "ui"));
                    importedData.Add("i18n:" + code + " → lang");
                }
            }

            // ---- client / panels / theme（2503–2619）---------------------------------------------------

            void PanelsSection()
            {
                object clientRaw = Get(pack, "client");
                var panelList = clientRaw is Dictionary<string, object> clientObj && Get(clientObj, "panels") is List<object> pl
                    ? pl
                    : clientRaw is Dictionary<string, object> co && IsObj(Get(co, "panels"))
                        ? ((Dictionary<string, object>)Get(co, "panels")).Values.ToList()
                        : clientRaw is Dictionary<string, object> co2 && Get(co2, "panels") != null
                            ? new List<object> { Get(co2, "panels") } : new List<object>();
                var slotUses = new Dictionary<string, double>(StringComparer.Ordinal);
                if (clientRaw != null && !IsObj(clientRaw))
                    Skip("client", "client 不是对象，没有导入。", "client is not an object, so it was not imported.");
                else if (IsObj(clientRaw))
                {
                    var client = (Dictionary<string, object>)clientRaw;
                    foreach (var k in client.Keys.ToList())
                        if (k != "panels" && k != "theme")
                            Skip("client." + k, "除了只读面板和主题变量，client 里的其他声明不能导入。", "Apart from a read-only panel and theme variables, other client declarations cannot be imported.");
                    object theme = Get(client, "theme");
                    if (theme != null && !IsObj(theme)) Skip("client.theme", "主题不是对象，没有导入。", "The theme is not an object, so it was not imported.");
                    else if (IsObj(theme))
                    {
                        var themeObj = (Dictionary<string, object>)theme;
                        foreach (var k in themeObj.Keys.ToList())
                            if (k != "vars")
                                Skip("client.theme." + k, "主题里除了变量，其他声明不能导入。", "Apart from variables, other theme declarations cannot be imported.");
                        object rawVars = Get(themeObj, "vars");
                        if (rawVars != null && !IsObj(rawVars)) Skip("client.theme.vars", "主题变量不是对象，没有导入。", "Theme variables are not an object, so they were not imported.");
                        else if (IsObj(rawVars))
                        {
                            var vars = (Dictionary<string, object>)rawVars;
                            var read = Theme.ReadThemeDeclaration(KitShared.M("vars", vars), true);
                            var kept = Get(read, "vars") as Dictionary<string, object>;
                            themeVars = kept != null && kept.Count > 0 ? kept.ToDictionary(kv => kv.Key, kv => kv.Value as string, StringComparer.Ordinal) : null;
                            int i = 0;
                            foreach (var name in vars.Keys.ToList())
                            {
                                if (themeVars != null && themeVars.ContainsKey(name)) { i++; continue; }
                                var one = Theme.ReadThemeDeclaration(KitShared.M("vars", KitShared.M(name, vars[name])));
                                var problems = Get(one, "problems") as List<object>;
                                string code = i >= Theme.THEME_VAR_LIMIT ? "PLUGIN_THEME_LIMIT"
                                    : problems != null && problems.Count > 0 ? Get(problems[0], "code") as string ?? "PLUGIN_THEME_VALUE"
                                    : "PLUGIN_THEME_VALUE";
                                var texts = ThemeDrop(code, name);
                                Skip("client.theme.vars." + name, texts[0], texts[1], code);
                                i++;
                            }
                        }
                    }
                }
                Dictionary<string, object> UiStrings()
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var rowRaw in translations)
                    {
                        var row = (Dictionary<string, object>)rowRaw;
                        if (Get(row, "kind") as string == "ui" && Get(row, "strings") is Dictionary<string, object> strings) outp[(string)row["lang"]] = strings;
                    }
                    return outp;
                }
                foreach (var panelRaw in panelList)
                {
                    if (!IsObj(panelRaw))
                    {
                        Skip("client.panels", "面板不是对象，没有导入。", "A panel is not an object, so it was not imported.", null, "panels");
                        continue;
                    }
                    var panel = (Dictionary<string, object>)panelRaw;
                    string forgeSlot = Get(panel, "slot") as string ?? "";
                    string module = Get(panel, "module") as string ?? Get(panel, "entry") as string ?? "";
                    string title = SliceChars(JsStr(Truthy(Get(panel, "name")) ? Get(panel, "name") : Truthy(Get(panel, "id")) ? Get(panel, "id") : forgeSlot.Length > 0 ? forgeSlot : "?"), 80);
                    string shortTitle = Get(panel, "name") is string pn ? SliceChars(pn, 40)
                        : Get(panel, "id") is string pid ? SliceChars(pid, 40) : SliceChars(title, 40);
                    bool blocked = Get(panel, "wraps") != null || Equals(Get(panel, "readonly"), false) || Equals(Get(panel, "readOnly"), false);
                    string found = "";
                    List<string> surfaces = new List<string>();
                    bool listensRoom = false;
                    if (module.Length > 0)
                    {
                        string hit = Lookup(files, module);
                        if (hit != null) { found = hit; used.Add(hit); }
                    }
                    if (found.Length > 0 && !blocked)
                    {
                        // parse 不可用：原版这里返回 { ok: false, surfaces: ['parse'], listensRoom: false }。
                        surfaces = new List<string> { "parse" };
                    }
                    else if (blocked)
                    {
                        if (Get(panel, "wraps") != null) surfaces.Add("wraps");
                        if (Equals(Get(panel, "readonly"), false) || Equals(Get(panel, "readOnly"), false)) surfaces.Add("readonly");
                    }
                    bool compatible = false;
                    var display = ForgeDisplaySlot(forgeSlot, compatible, listensRoom);
                    if (!compatible)
                    {
                        string listed = surfaces.Count > 0 ? " 用到了这里没有的接口：" + string.Join("、", surfaces) + "。" : "";
                        string listedEn = surfaces.Count > 0 ? " Unsupported surfaces: " + string.Join(", ", surfaces) + "." : "";
                        bool capacity = surfaces.Contains("room.capacity");
                        var extra = surfaces.Count > 0 ? KitShared.M("surfaces", surfaces.Cast<object>().ToList()) : null;
                        Skip("client.panels:" + title + "#module",
                            "面板「" + title + "」的脚本 " + (module.Length > 0 ? module : "(none)") + " 没有复制；需要改写成 postMessage API v1。" + listed
                            + (capacity ? " 本服固定 4 个席位，没有扩容或房间容量设置。" : ""),
                            "Panel \"" + title + "\" script " + (module.Length > 0 ? module : "(none)") + " was not copied; rewrite it to postMessage API v1." + listedEn
                            + (capacity ? " This server has four fixed seats and no room-capacity setting." : ""),
                            "PLUGIN_FORGE_PANEL_SCRIPT", null, extra);
                    }
                    if (blocked)
                    {
                        string where = display["slot"] as string ?? display["suggested"] as string ?? "room.panel";
                        manualPanels.Add(KitShared.M("panel", title, "mount", forgeSlot, "suggestedSlot", where));
                        Skip("client.panels:" + title + "#mount",
                            "面板「" + title + "」在 " + forgeSlot + " 改写页面组件，需要人工适配为 " + where + " 的只读面板。",
                            "Panel \"" + title + "\" at " + forgeSlot + " rewrites a component; it needs manual adaptation as a read-only " + where + " panel.",
                            "PLUGIN_FORGE_MOUNT", "panels");
                        continue;
                    }
                    if (!compatible)
                    {
                        var styles = Get(panel, "styles") as List<object> ?? (Get(panel, "styles") is string st ? new List<object> { st } : new List<object>());
                        foreach (var rel in styles)
                        {
                            if (!(rel is string rels) || rels.Length == 0) continue;
                            string hit = Lookup(files, rels);
                            if (hit != null) used.Add(hit);
                            Skip("client.panels:" + title + "#styles",
                                "面板「" + title + "」的样式表 " + rels + " 没有复制；关掉动画之类的效果需要人工适配。",
                                "Panel \"" + title + "\" stylesheet " + rels + " was not copied; effects such as turning animations off need manual adaptation.",
                                "PLUGIN_FORGE_PANEL_SCRIPT");
                        }
                    }
                    if (display["slot"] == null)
                    {
                        string suggestedSlot = display["suggested"] as string
                            ?? (PANEL_REWRITE.TryGetValue(forgeSlot, out var rw) ? rw : "room.panel");
                        manualPanels.Add(KitShared.M("panel", title, "mount", forgeSlot, "suggestedSlot", suggestedSlot));
                        Skip("client.panels:" + title + "#mount",
                            "面板「" + title + "」挂载点 " + (forgeSlot.Length > 0 ? forgeSlot : "(none)") + " 需要人工适配，可改写到 " + suggestedSlot + "（位置与原版不同）。",
                            "Panel \"" + title + "\" at Forge mount " + (forgeSlot.Length > 0 ? forgeSlot : "(none)") + " needs manual adaptation; consider rewriting for " + suggestedSlot + " (a different location).",
                            "PLUGIN_FORGE_MOUNT", "panels");
                        continue;
                    }
                    string slot = (string)display["slot"];
                    if (!compatible)
                    {
                        if (slotUses.TryGetValue(slot, out var usedCount) && usedCount > 0)
                        {
                            manualPanels.Add(KitShared.M("panel", title, "mount", forgeSlot, "suggestedSlot", slot));
                            Skip("client.panels:" + title + "#mount",
                                "面板「" + title + "」在 " + forgeSlot + " 对应的 " + slot + " 插槽已有面板，需要人工合并。",
                                "Panel \"" + title + "\" at " + forgeSlot + " maps to occupied slot " + slot + "; it needs manual adaptation into the existing panel.",
                                "PLUGIN_FORGE_MOUNT", "panels");
                            continue;
                        }
                        slotUses[slot] = 1;
                        manualPanels.Add(KitShared.M("panel", title, "mount", forgeSlot, "suggestedSlot", slot));
                        NoteDrop("panels");
                        panels.Add(KitShared.M("slot", slot, "module", module, "title", shortTitle, "role", "ui:" + slot, "copied", false));
                        rewrittenAssets.Add(forgeSlot + " → " + slot);
                        continue;
                    }
                    // compatible 只在 parse 可用时成立；本移植不会走到这里。
                }
            }

            // ---- 包里没引用的文件（2621–2642）---------------------------------------------------------

            void Leftovers()
            {
                foreach (var rel in files.Keys().ToList())
                {
                    if (used.Contains(rel)) continue;
                    string ext = Manifests.ExtOf(rel);
                    if (SCRIPT_EXT.Contains(ext) || ext == ".spresources")
                    {
                        Skip(rel, "这是脚本或引擎资源，导入时不执行、也不复制。", "This is a script or an engine resource. The importer does not run it and does not copy it.", "PLUGIN_FORGE_SCRIPT");
                        continue;
                    }
                    string baseName = rel.Split('/').Last();
                    int dot = baseName.LastIndexOf('.');
                    if (dot >= 0) baseName = baseName.Substring(0, dot);
                    if (AUDIO_EXT.Contains(ext) && new[] { "lobby", "prep", "combat", "unite", "boss" }.Contains(baseName)
                        && Visual.GetPath(assets, new[] { "audio", "bgm", baseName }) == Visual.Undefined)
                    {
                        string dest = DestOf(rel);
                        if (dest != null)
                        {
                            Assume("loose-bgm", "没有被 pack.json 引用、但文件名是音轨的 " + rel + " 写入了 audio.bgm." + baseName + "。",
                                rel + " is not referenced by pack.json, but its name is a music track, so it was written to audio.bgm." + baseName + ".");
                            SetAt(assets, new List<object> { "audio", "bgm", baseName }, KitShared.M("loop", dest));
                            Remember(rel, dest);
                            used.Add(rel);
                            importedAssets.Add("audio.bgm." + baseName + " ← " + rel);
                            continue;
                        }
                    }
                    Skip(rel, "文件在包里，但 pack.json 没有引用它，没有导入。", "The file is in the pack, but pack.json does not reference it, so it was not imported.");
                }
            }

            // ---- 素材键改名（2644–2687）----------------------------------------------------------------

            void FinalArtKeys()
            {
                AssertNoPrefixClash(media.Keys);
                var destCase = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var dest in media.Keys.ToList()) NoteCase(destCase, dest);
                var artRenames = new Dictionary<string, string>(StringComparer.Ordinal);
                var voiceRenames = new Dictionary<string, string>(StringComparer.Ordinal);
                var iconRenames = new Dictionary<string, string>(StringComparer.Ordinal);
                void RewriteKey(Dictionary<string, object> table, Dictionary<string, string> map, string label, Dictionary<string, string> renamed = null)
                {
                    if (table == null) return;
                    foreach (var kv in map.ToList())
                    {
                        string from = kv.Key, to = kv.Value;
                        if (from.Length == 0 || from == to || DANGER_KEYS.Contains(from) || DANGER_KEYS.Contains(to)) continue;
                        if (!table.ContainsKey(from)) continue;
                        if (!Visual.IsAssetKey(to)) continue;
                        if (table.ContainsKey(to))
                        {
                            Skip(label + ":" + from, "改名后的键 " + to + " 已经有素材，" + from + " 没有并进去。",
                                "The renamed key " + to + " already has assets, so " + from + " was not merged into it.");
                            continue;
                        }
                        table[to] = table[from];
                        table.Remove(from);
                        if (renamed != null) renamed[from] = to;
                        rewrittenAssets.Add(label + "." + from + " → " + to);
                    }
                }
                RewriteKey(Get(assets, "chars") as Dictionary<string, object>, charIds, "art.chars", artRenames);
                RewriteKey(Get(assets, "enemies") as Dictionary<string, object>, enemyIds, "art.enemies");
                RewriteKey(Get(assets, "skills") as Dictionary<string, object>, skillIds, "art.skills", iconRenames);
                if (Get(assets, "bonds") is Dictionary<string, object> artBonds) RewriteKey(artBonds, recordIds, "art.bonds");
                if (Get(assets, "bands") is Dictionary<string, object> artBands) RewriteKey(artBands, recordIds, "art.bands");
                var audio = Get(assets, "audio") as Dictionary<string, object>;
                if (audio != null)
                {
                    foreach (var tree in new[] { "voiceJp", "voiceEn", "voiceKr" })
                        RewriteKey(Get(audio, tree) as Dictionary<string, object>, charIds, "audio." + tree, voiceRenames);
                    RewriteKey(Get(audio, "voice") as Dictionary<string, object>, charIds, "audio.voice", voiceRenames);
                    if (Get(audio, "sfx") is Dictionary<string, object> sfx)
                        RewriteKey(Get(sfx, "units") as Dictionary<string, object>, charIds, "audio.sfx.units");
                }
                string ArtKey(string id, Dictionary<string, string> ren)
                {
                    if (ren.TryGetValue(id, out var to)) return to;
                    var m = System.Text.RegularExpressions.Regex.Match(id ?? "", "_([12])$");
                    if (m.Success && ren.TryGetValue(id.Substring(0, id.Length - 2), out var stem)) return stem + id.Substring(id.Length - 2);
                    return id;
                }
                foreach (var opRaw in operators)
                {
                    var op = (Dictionary<string, object>)opRaw;
                    var art = Get(op, "art") as Dictionary<string, object>;
                    if (art != null && art.ContainsKey("ref") && art["ref"] is string before)
                    {
                        string after = ArtKey(before, artRenames);
                        art["ref"] = after;
                        if (after != before || voiceRenames.ContainsKey(before))
                        {
                            if (!(Get(art, "assets") is Dictionary<string, object> assetsMap))
                            {
                                assetsMap = new Dictionary<string, object>(StringComparer.Ordinal);
                                art["assets"] = assetsMap;
                            }
                            if (!assetsMap.ContainsKey("voice")) assetsMap["voice"] = before;
                        }
                    }
                    if (art != null && Get(art, "assets") is Dictionary<string, object> exact)
                    {
                        foreach (var key in exact.Keys.ToList())
                        {
                            if (!(exact[key] is string v)) continue;
                            exact[key] = ArtKey(v, key.StartsWith("skillIcon", StringComparison.Ordinal) ? iconRenames
                                : key.StartsWith("voice", StringComparison.Ordinal) ? voiceRenames : artRenames);
                        }
                    }
                }
            }

            // ---- 外观校验（2689–2709）------------------------------------------------------------------

            List<string> assetNeed = new List<string>();

            void AssetOverlayCheck()
            {
                if (assets.Count == 0) return;
                var ctx = KitShared.M(
                    "vanilla", manifestArt,
                    "permissions", new List<object> { "assets.override", "assets.add" },
                    "has", (Func<string, bool>)(_ => true));
                var trial = Visual.ReadAssetOverlay(assets, ctx);
                var problems = Get(trial, "problems") as List<object>;
                var warnings = Get(trial, "warnings") as List<object>;
                if (problems != null && problems.Count > 0)
                {
                    Skip("art", "外观叠加没有通过校验（" + JsStr(problems[0]) + "），整份外观没有导入。",
                        "The asset overlay did not pass (" + JsStr(problems[0]) + "), so none of the art was imported.");
                    assets.Clear();
                    media.Clear();
                }
                else if (warnings != null && warnings.Count > 0)
                {
                    Skip("art", "外观叠加有警告（" + JsStr(warnings[0]) + "），严格检查通不过，整份外观没有导入。",
                        "The asset overlay has a warning (" + JsStr(warnings[0]) + "). Strict check would fail, so none of the art was imported.");
                    assets.Clear();
                    media.Clear();
                }
                else if (manifestArt != null)
                {
                    var need = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var opRaw in Get(trial, "ops") as List<object> ?? new List<object>())
                    {
                        if (Truthy(Get(opRaw, "implied"))) continue;
                        var at = Get(opRaw, "at") as List<object> ?? new List<object>();
                        int depth = 1;
                        foreach (var container in Visual.ASSET_CONTAINERS)
                        {
                            if (container.path.Length <= at.Count
                                && container.path.Select((k, i) => Equals(at[i], k)).All(x => x))
                            {
                                depth = container.path.Length;
                                break;
                            }
                        }
                        var probe = at.Take(depth + 1).Select(k => (object)JsStr(k)).ToList();
                        need.Add(Visual.GetPath(manifestArt, probe) != Visual.Undefined ? "assets.override" : "assets.add");
                    }
                    assetNeed = need.ToList();
                }
                else assetNeed = new List<string> { "assets.add" };
            }

            // ---- fx.silentPhases（2711–2718）----------------------------------------------------------

            void FxPhases()
            {
                if (!IsObj(Get(pack, "fx")) || !(Get(Get(pack, "fx"), "silentPhases") is List<object> names)) return;
                bool ok = names.Count <= 128 && names.All(v => v is string s && System.Text.RegularExpressions.Regex.IsMatch(s, "^[A-Za-z][A-Za-z0-9_-]{0,63}$"));
                if (ok)
                {
                    if (names.Count > 0)
                    {
                        assets["fx"] = KitShared.M("silentPhases", names.Distinct().ToList());
                        importedAssets.Add("fx.silentPhases");
                    }
                }
                else Skip("fx.silentPhases", "静态相位名称无效或超过 128 项，没有导入。", "Invalid phase names or more than 128 entries; not imported.");
                foreach (var key in ((Dictionary<string, object>)Get(pack, "fx")).Keys.ToList())
                    if (key != "silentPhases")
                        Skip("fx." + key, "这个特效字段没有 Forge 对应项，没有导入。", "This effect field has no Forge equivalent; not imported.");
            }

            // ---- roles / 裸外观 / meta（2720–2768）-----------------------------------------------------

            ForgePlanResult RolesAndMeta()
            {
                var roles = new List<string>();
                var contentI18n = translations.Where(t => Get(t, "kind") as string == "content").ToList();
                bool hasContent = gameplayRecords.Count > 0 || patches.Count > 0 || operators.Count > 0
                    || enemyRecords.Count > 0 || contentI18n.Count > 0 || importedRules != null;
                if (hasContent) roles.Add("content");
                if (assets.Count > 0 && (media.Count > 0 || Truthy(Get(assets, "fx")))) roles.Add("cosmetic");
                if (!roles.Contains("cosmetic") && themeVars != null && themeVars.Count > 0) roles.Add("cosmetic");
                if (scriptPlan != null) roles.Add("script");
                foreach (var panelRaw in panels) roles.Add(Get(panelRaw, "role") as string ?? "ui:" + Get(panelRaw, "slot"));
                foreach (var t in translations.Where(t => Get(t, "kind") as string == "ui"))
                    roles.Add("lang:" + Get(t, "lang"));
                if (roles.Count == 0 && notices.Count > 0) roles.Add("cosmetic");

                var droppedArt = new HashSet<string>(StringComparer.Ordinal);
                var liveArt = new HashSet<string>(StringComparer.Ordinal);
                IEnumerable<string> VisualKeys(string name, string id, Dictionary<string, object> rec)
                {
                    string bucket = name == "chess" || name == "units" ? "chars" : name;
                    IEnumerable<string> keys = bucket == "chars"
                        ? new[] { (Get(rec, "charId") as string) ?? (name == "units" ? id : null) }
                        : name == "items"
                            ? new[] { id, Get(rec, "trapId") as string, Get(rec, "iconId") as string, Get(rec, "icon") as string }
                            : new[] { id };
                    return keys.Where(k => !string.IsNullOrEmpty(k)).Select(k => bucket + ":" + k);
                }
                foreach (var name in new[] { "chess", "units", "items", "bonds", "bands", "tokens" })
                {
                    if (Table(name) != null)
                        foreach (var kv in Table(name))
                            foreach (var key in VisualKeys(name, kv.Key, kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal)))
                                liveArt.Add(key);
                    Dictionary<string, object> records;
                    try { records = AsMap(LoadTableFile(files, used, name), name == "chess" ? "chessId" : name == "units" ? "charId" : "id"); }
                    catch { records = new Dictionary<string, object>(StringComparer.Ordinal); }
                    var parents = new Dictionary<string, string>(StringComparer.Ordinal);
                    if (name == "chess")
                        foreach (var kv in records)
                        {
                            var rec = kv.Value as Dictionary<string, object>;
                            foreach (var target in new[] { Get(rec, "upgradeChessId") as string, Get(rec, "goldenId") as string })
                                if (!string.IsNullOrEmpty(target) && target != kv.Key) parents[target] = kv.Key;
                        }
                    foreach (var kv in records)
                    {
                        var rec = kv.Value as Dictionary<string, object>;
                        string basePairId = Get(rec, "baseId") as string
                            ?? (parents.TryGetValue(kv.Key, out var parent) ? parent : System.Text.RegularExpressions.Regex.Replace(kv.Key, "_b$", "_a"));
                        var target = droppedIds.Contains(name + ":" + kv.Key) || droppedIds.Contains(name + ":" + basePairId) ? droppedArt : liveArt;
                        foreach (var key in VisualKeys(name, kv.Key, rec ?? new Dictionary<string, object>(StringComparer.Ordinal))) target.Add(key);
                    }
                }
                bool BareKey(string key) => droppedArt.Contains(key) && !liveArt.Contains(key);
                var asked = new List<string>();
                if (IsObj(Get(pack, "art")))
                {
                    var art = (Dictionary<string, object>)Get(pack, "art");
                    foreach (var t in new[] { "chars", "enemies", "tokens", "bonds", "bands", "items" })
                        if (IsObj(Get(art, t)))
                            asked.AddRange(((Dictionary<string, object>)Get(art, t)).Keys.Select(k => t + ":" + k));
                }
                if (IsObj(Get(pack, "bondIcons")))
                    asked.AddRange(((Dictionary<string, object>)Get(pack, "bondIcons")).Keys.Select(k => "bonds:" + k));
                if (IsObj(Get(pack, "itemIcons")))
                    asked.AddRange(((Dictionary<string, object>)Get(pack, "itemIcons")).Keys.Select(k => "items:" + k));
                var kept = new List<string>();
                foreach (var bucket in new[] { "chars", "enemies", "tokens", "bonds", "bands", "items", "skills", "modules" })
                    if (IsObj(Get(assets, bucket)))
                        kept.AddRange(((Dictionary<string, object>)Get(assets, bucket)).Keys.Select(k => bucket + ":" + k));
                bool cosmeticBare = asked.Count > 0 && asked.All(BareKey) && kept.All(BareKey);

                var meta = KitShared.M(
                    "base", baseId, "packName", packName, "version", version, "description", description, "credits", credits,
                    "authors", authors.Cast<object>().ToList(), "license", license,
                    "requires", requires.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                    "conflicts", conflicts.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                    "assets", assets, "media", media, "assetNeed", assetNeed.Cast<object>().ToList(),
                    "patches", patches, "operators", operators, "enemyRecords", enemyRecords,
                    "gameplayRecords", gameplayRecords, "contentI18n", contentI18n, "panels", panels,
                    "manualPanels", manualPanels, "manualReasons", manualReasons,
                    "translations", translations.Where(t => Get(t, "kind") as string == "ui").ToList(),
                    "importedAssets", importedAssets.Cast<object>().ToList(), "rewrittenAssets", rewrittenAssets.Cast<object>().ToList(),
                    "importedData", importedData.Cast<object>().ToList(), "rewrittenData", rewrittenData.Cast<object>().ToList(),
                    "skipped", skipped, "assumed", assumed, "script", scriptPlan, "packId", packId,
                    "dropped", dropped.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                    "cosmeticBare", cosmeticBare, "themeVars", themeVars != null ? (object)themeVars : null,
                    "notices", notices, "rules", importedRules,
                    "officialNeeded", officialNeeded.Cast<object>().ToList(), "officialTables", new List<object>());
                return new ForgePlanResult { meta = meta, roles = roles };
            }
        }
    }
}
