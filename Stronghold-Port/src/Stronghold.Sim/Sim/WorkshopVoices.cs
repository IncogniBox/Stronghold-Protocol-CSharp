// Stronghold.Sim / WorkshopVoices.cs
//
// 逐行移植自原工程 shared/workshop.js 的语音表解析（`parseVoiceTable`）：`voices`（默认配音）与每个
// `voiceLangs[<lang>]` 共用同一套槽位词表、路径判据与 CDN 条目登记。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopVoices
    {
        public static readonly List<string> VOICE_SLOTS = new List<string>
        {
            "start", "faceEnemy", "select", "place",
            "skill1", "skill2", "skill3", "skill4", "resultFour", "resultThree", "resultTwo", "resultLose",
        };

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static readonly System.Text.RegularExpressions.Regex VOICE_CHAR_ID_RE =
            new System.Text.RegularExpressions.Regex("^[A-Za-z0-9_\\-]{1,64}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string Str(object v) => v == null ? "undefined" : DataUtils.JsString(v);

        public static bool AnyLocalVoicePath(object tbl)
        {
            if (!(tbl is Dictionary<string, object> d)) return false;
            foreach (var slotsObj in d.Values)
            {
                if (!(slotsObj is Dictionary<string, object> slots)) continue;
                foreach (var v in slots.Values)
                {
                    var entries = v as List<object> ?? new List<object> { v };
                    if (entries.Any(e => e is string s && s.Length > 0)) return true;
                }
            }
            return false;
        }

        /// <summary>解析一张 `<charId> → <slot> → [path]>` 表；CDN 条目同时登记到 `voiceCdn`。</summary>
        public static Dictionary<string, object> ParseVoiceTable(object table, string where, string lang, List<object> voiceCdn)
        {
            if (!IsPlainObj(table)) return Fail("VOICE_BAD_SHAPE", where + " must map slots to file lists");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var charKv in (Dictionary<string, object>)table)
            {
                var charId = charKv.Key;
                if (!VOICE_CHAR_ID_RE.IsMatch(charId))
                    return Fail("VOICE_BAD_CHAR_ID", where + ": \"" + charId + "\" is not a valid operator id");
                if (!(charKv.Value is Dictionary<string, object> slots))
                    return Fail("VOICE_BAD_SHAPE", where + "[\"" + charId + "\"] must map slots to file lists");
                var clean = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var slotKv in slots)
                {
                    var slot = slotKv.Key;
                    if (!VOICE_SLOTS.Contains(slot))
                        return Fail("VOICE_SLOT_UNKNOWN", where + "[\"" + charId + "\"][\"" + slot + "\"] is not a voice slot (one of: "
                            + string.Join(", ", VOICE_SLOTS) + ")");
                    var list = new List<object>();
                    var files = slotKv.Value as List<object> ?? new List<object> { slotKv.Value };
                    var isArray = slotKv.Value is List<object>;
                    for (int i = 0; i < files.Count; i++)
                    {
                        var entry = files[i];
                        var at = where + "[\"" + charId + "\"][\"" + slot + "\"]" + (isArray ? "[" + i + "]" : "");
                        if (IsPlainObj(entry))
                        {
                            var e = (Dictionary<string, object>)entry;
                            foreach (var key in e.Keys)
                            {
                                if (!WorkshopDecls.VOICE_CDN_FIELDS.Contains(key))
                                    return Fail("VOICE_CDN_UNKNOWN_FIELD", at + ": \"" + key + "\" is not a field of a CDN voice entry (url, sha256, file)");
                            }
                            var url = Get(e, "url");
                            if (!(url is string us) || !us.StartsWith("https://", StringComparison.Ordinal))
                                return Fail("VOICE_CDN_BAD_URL", at + ".url must be an absolute \"https://\" URL — this channel fetches from the AUTHOR's own CDN, and https is the only protocol it will speak (http: / data: / file: / protocol-relative all refuse)");
                            if (!WorkshopPaths.IsAbsoluteHttps(us))
                                return Fail("VOICE_CDN_BAD_URL", at + ".url must be an absolute \"https://\" URL with a host and no credentials in it");
                            var sha = Get(e, "sha256");
                            if (!(sha is string ss) || !WorkshopExtras.VOICE_CDN_SHA256_RE.IsMatch(ss))
                                return Fail("VOICE_CDN_BAD_DIGEST", at + ".sha256 must be a 64-character lowercase hex sha256 of the bytes that URL serves — the engine checks it against what it downloads and refuses anything else");
                            var fileObj = Get(e, "file");
                            var lowerFile = Str(fileObj).ToLowerInvariant();
                            if (!WorkshopPaths.IsSafeRelativePath(fileObj)
                                || !WorkshopDecls.VOICE_CDN_AUDIO_EXTS.Any(ext => lowerFile.EndsWith((string)ext, StringComparison.Ordinal)))
                            {
                                return Fail("VOICE_CDN_BAD_FILE", at + ".file must be a relative path inside assets/ ending in "
                                    + string.Join(" / ", WorkshopDecls.VOICE_CDN_AUDIO_EXTS) + " (e.g. \"voice/char_1/place_1.mp3\") — that is the URL the client will ask for");
                            }
                            voiceCdn.Add(KitShared.M("lang", lang ?? null, "charId", charId, "slot", slot,
                                "file", fileObj, "url", us, "sha256", ss));
                            list.Add(fileObj);
                            continue;
                        }
                        if (entry is string es && es.Length > 0) list.Add(es);
                    }
                    if (list.Count == 0)
                        return Fail("VOICE_EMPTY", where + "[\"" + charId + "\"][\"" + slot + "\"] names no file");
                    foreach (var fObj in list)
                    {
                        var f = (string)fObj;
                        if (f.StartsWith("/", StringComparison.Ordinal) || f.Contains("\\")
                            || f.Split('/').Any(seg => seg == ".." || seg == ".")
                            || System.Text.RegularExpressions.Regex.IsMatch(f, "^[A-Za-z]:"))
                        {
                            return Fail("VOICE_PATH_UNSAFE", where + "[\"" + charId + "\"][\"" + slot + "\"]: \"" + f
                                + "\" must be a relative path inside assets/ (no absolute paths, no \"..\")");
                        }
                    }
                    clean[slot] = list.Distinct().OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
                }
                if (clean.Count > 0) outp[charId] = clean;
            }
            return KitShared.M("ok", true, "table", outp);
        }
    }
}
