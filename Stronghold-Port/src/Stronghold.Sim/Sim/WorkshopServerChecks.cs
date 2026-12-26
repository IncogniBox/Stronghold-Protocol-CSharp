// Stronghold.Sim / WorkshopServerChecks.cs
//
// 逐行移植自原工程 server/workshop.js 的其余**装载期**判据（§28.13.3「一条用不了的声明拒绝整个包」）：
//   * `metaIssues` / `battleIssues` / `roomIssues` —— `server.{meta,battle,room}.module` 必须在包内且可读；
//   * `serverModuleIssues` —— `server.modules[*].entry` 逐个判断（第一个坏的即返回）；
//   * `i18nIssues` —— 每份译文文件在包内、能解析成 JSON，且合并校验通过（复用 `ParsePackI18n` / `MergeWorkshopI18n`）；
//   * `fxManifestIssues` —— `fx.manifest` 在包的 `assets/` 之下、可解析成带 `groups` 表的 JSON 对象。
// 文件系统与 JSON 解析都以委托注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class WorkshopServerChecks
    {
        /// <summary>`server.meta.module`。</summary>
        public static List<object> MetaIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
            => ModuleIssues(ServerDecl(pack, "meta"), packDir, fs, "server.meta.module", "META_BAD_PATH", "META_BAD_MODULE");

        /// <summary>`server.battle.module`。</summary>
        public static List<object> BattleIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
            => ModuleIssues(ServerDecl(pack, "battle"), packDir, fs, "server.battle.module", "BATTLE_BAD_PATH", "BATTLE_BAD_MODULE");

        /// <summary>`server.room.module`。</summary>
        public static List<object> RoomIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
            => ModuleIssues(ServerDecl(pack, "room"), packDir, fs, "server.room.module", "ROOM_BAD_PATH", "ROOM_BAD_MODULE");

        /// <summary>`server.modules[*].entry`（第一个坏条目即返回）。</summary>
        public static List<object> ServerModuleIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs)
        {
            var outp = new List<object>();
            var server = pack != null && pack.TryGetValue("server", out var sv) ? sv as Dictionary<string, object> : null;
            var list = server != null && server.TryGetValue("modules", out var lv) ? lv as List<object> : null;
            if (list == null || list.Count == 0 || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);
            foreach (var raw in list)
            {
                var mod = raw as Dictionary<string, object>;
                string rel = JsString(mod != null && mod.TryGetValue("entry", out var ev) ? ev : JsJson.Undefined);
                string abs = Join(dir, rel.Split('/'));
                if (abs != dir && !abs.StartsWith(dir + "/", StringComparison.Ordinal))
                {
                    outp.Add(Issue("MODULES_BAD_ENTRY",
                        "server.modules[\"" + IdOf(mod) + "\"].entry \"" + rel + "\" must resolve inside the pack"));
                    return outp;
                }
                if (fs == null || !fs.IsFile(abs))
                {
                    outp.Add(Issue("MODULES_BAD_ENTRY",
                        "server.modules[\"" + IdOf(mod) + "\"].entry \"" + rel + "\" is not a readable file inside the pack"));
                    return outp;
                }
            }
            return outp;
        }

        /// <summary>`i18n` 声明的每份译文文件。</summary>
        public static List<object> I18nIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs,
            Func<string, object> parseJson, Func<string, object> readBase)
        {
            var outp = new List<object>();
            object decl = pack != null && pack.TryGetValue("i18n", out var dv) ? dv : null;
            if (decl == null || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);
            var parsed = WorkshopI18nVoice.ParsePackI18n(new List<object>
            {
                KitShared.M("id", pack.TryGetValue("id", out var idv) ? idv : JsJson.Undefined, "i18n", decl),
            });
            var langs = parsed["langs"] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var keys = new List<string>(langs.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (var lang in keys)
            {
                var holder = langs[lang] as Dictionary<string, object>;
                string rel = holder != null && holder.TryGetValue("file", out var fv) ? JsString(fv) : "undefined";
                string abs = Join(dir, rel.Split('/'));
                if (abs != dir && !abs.StartsWith(dir + "/", StringComparison.Ordinal))
                {
                    outp.Add(Issue("I18N_BAD_FILE",
                        "i18n[\"" + lang + "\"] must resolve inside the pack (got \"" + rel + "\")"));
                    return outp;
                }
                string text = fs != null ? fs.ReadText(abs) : null;
                if (text == null)
                {
                    outp.Add(Issue("I18N_BAD_FILE",
                        "i18n[\"" + lang + "\"] is declared in pack.json but \"" + rel + "\" is missing from the pack"));
                    return outp;
                }
                object json;
                try
                {
                    if (parseJson == null) throw new Exception("no JSON parser injected");
                    json = parseJson(text);
                }
                catch (Exception err)
                {
                    outp.Add(Issue("I18N_BAD_FILE",
                        "i18n[\"" + lang + "\"] (\"" + rel + "\") is not readable JSON: " + err.Message));
                    return outp;
                }
                string packId = pack.TryGetValue("id", out var pid) ? JsString(pid) : "undefined";
                var merged = WorkshopI18nVoice.MergeWorkshopI18n(
                    readBase != null ? readBase(lang) : null, json, packId, lang);
                bool ok = merged.TryGetValue("ok", out var okv) && okv is bool okb && okb;
                if (!ok)
                {
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = merged.TryGetValue("error", out var ec) ? ec : null,
                        ["reason"] = merged.TryGetValue("detail", out var dt) ? dt : null,
                    });
                    return outp;
                }
            }
            return outp;
        }

        /// <summary>`fx.manifest`（路径相对包的 `assets/`）。</summary>
        public static List<object> FxManifestIssues(Dictionary<string, object> pack, string packDir, IWorkshopAssetsFs fs,
            Func<string, object> parseJson)
        {
            var outp = new List<object>();
            var fx = pack != null && pack.TryGetValue("fx", out var fv) ? fv as Dictionary<string, object> : null;
            string rel = fx != null && fx.TryGetValue("manifest", out var mv) && mv is string ms ? ms : "";
            if (string.IsNullOrEmpty(rel) || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir + "/assets");
            string abs = Join(dir, rel.Split('/'));
            if (abs == dir || !abs.StartsWith(dir + "/", StringComparison.Ordinal))
            {
                outp.Add(Issue("FX_BAD_MANIFEST",
                    "fx.manifest \"" + rel + "\" must resolve inside the pack's own assets/ folder"));
                return outp;
            }
            string text = fs != null ? fs.ReadText(abs) : null;
            if (text == null)
            {
                outp.Add(Issue("FX_MANIFEST_BAD",
                    "fx.manifest is declared in pack.json but \"assets/" + rel + "\" is missing from the pack"));
                return outp;
            }
            object json;
            try
            {
                if (parseJson == null) throw new Exception("no JSON parser injected");
                json = parseJson(text);
            }
            catch (Exception err)
            {
                outp.Add(Issue("FX_MANIFEST_BAD",
                    "fx.manifest (\"assets/" + rel + "\") is not readable JSON: " + err.Message));
                return outp;
            }
            var obj = json as Dictionary<string, object>;
            var groups = obj != null && obj.TryGetValue("groups", out var gv) ? gv : null;
            if (obj == null || !(groups is Dictionary<string, object>))
            {
                outp.Add(Issue("FX_MANIFEST_BAD",
                    "fx.manifest (\"assets/" + rel + "\") must be a JSON object with a \"groups\" table — it is the fx file list the client reads"));
            }
            return outp;
        }

        // ---- 共用 ------------------------------------------------------------------------------------------------

        static List<object> ModuleIssues(object declRaw, string packDir, IWorkshopAssetsFs fs,
            string declPath, string badPathCode, string badModuleCode)
        {
            var outp = new List<object>();
            var decl = declRaw as Dictionary<string, object>;
            if (decl == null || string.IsNullOrEmpty(packDir)) return outp;
            string dir = Normalize(packDir);
            string rel = JsString(decl.TryGetValue("module", out var mv) ? mv : JsJson.Undefined);
            string abs = Join(dir, rel.Split('/'));
            if (!(abs == dir || abs.StartsWith(dir + "/", StringComparison.Ordinal)))
            {
                outp.Add(Issue(badPathCode, declPath + " \"" + rel + "\" must resolve inside the pack"));
                return outp;
            }
            if (fs == null || !fs.IsFile(abs))
            {
                outp.Add(Issue(badModuleCode, declPath + " \"" + rel + "\" is not a readable file inside the pack"));
            }
            return outp;
        }

        static object ServerDecl(Dictionary<string, object> pack, string name)
        {
            var server = pack != null && pack.TryGetValue("server", out var sv) ? sv as Dictionary<string, object> : null;
            return server != null && server.TryGetValue(name, out var d) ? d : null;
        }

        static string IdOf(Dictionary<string, object> d)
            => d != null && d.TryGetValue("id", out var v) ? JsString(v) : "undefined";

        static Dictionary<string, object> Issue(string code, string reason)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["reason"] = reason };

        static string Join(string dir, string[] segments) => Normalize(dir + "/" + string.Join("/", segments));

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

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
