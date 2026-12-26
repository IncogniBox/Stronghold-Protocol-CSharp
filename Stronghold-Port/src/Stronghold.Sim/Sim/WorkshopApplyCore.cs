// Stronghold.Sim / WorkshopApplyCore.cs
//
// 逐行移植自原工程 shared/workshop.js 的叠加层前半段：阶段联动、重构盟约名册、只读点名通道
// （特质授予 / 干员与怪物模型）以及把包语音并进 assets.audio。0.4：口径数据补丁（files.variants）已随
// shared/variants.js 退场。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopApplyCore
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static string Tpl(object v) => v == null ? "null" : DataUtils.JsString(v);

        static List<object> Unique(IEnumerable<object> xs)
        {
            var seen = new HashSet<object>();
            var outp = new List<object>();
            foreach (var x in xs) if (seen.Add(x ?? NullKey.Instance)) outp.Add(x);
            return outp;
        }

        sealed class NullKey { public static readonly NullKey Instance = new NullKey(); }

        static Dictionary<string, object> Copy(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d != null) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>JS 的对象展开：`{ ...base, ...over }`。</summary>
        static Dictionary<string, object> Spread(Dictionary<string, object> baseD, Dictionary<string, object> over)
        {
            var outp = Copy(baseD);
            if (over != null) foreach (var kv in over) outp[kv.Key] = kv.Value;
            return outp;
        }

        // ---- 阶段联动 ----

        /// <summary>把新增地图挂到它自己声明的 mode 上（只追加 id）。</summary>
        public static void LinkWorkshopStages(Dictionary<string, object> data, Dictionary<string, object> report)
        {
            var added = Get(Get(report, "added"), "stages") as List<object> ?? new List<object>();
            if (added.Count == 0 || !IsPlainObj(Get(data, "stages")) || !IsPlainObj(Get(data, "config"))
                || !IsPlainObj(Get(Get(data, "config"), "modes"))) return;
            var modes = Copy((Dictionary<string, object>)Get(Get(data, "config"), "modes"));
            bool touched = false;
            foreach (var idObj in added)
            {
                var id = Tpl(idObj);
                var stage = Get(Get(data, "stages"), id);
                var declared = Get(stage, "modes") as List<object> ?? new List<object>();
                foreach (var modeIdObj in declared)
                {
                    var modeId = Tpl(modeIdObj);
                    if (!(Get(modes, modeId) is Dictionary<string, object> mode)) continue;
                    var list = Get(mode, "stages") is List<object> sl ? new List<object>(sl) : new List<object>();
                    if (list.Contains(idObj)) continue;
                    list.Add(idObj);
                    modes[modeId] = Spread(mode, KitShared.M("stages", list));
                    touched = true;
                    if (!report.TryGetValue("linkedStages", out var lsObj) || !(lsObj is List<object> ls))
                    {
                        ls = new List<object>();
                        report["linkedStages"] = ls;
                    }
                    ls.Add(id + " -> " + modeId);
                }
            }
            if (touched)
            {
                var cfg = Copy((Dictionary<string, object>)Get(data, "config"));
                cfg["modes"] = modes;
                data["config"] = cfg;
            }
        }

        // ---- 只读点名通道 ----

        public static List<object> ChessLookIssues(Dictionary<string, object> data, List<object> looked)
        {
            var chars = Get(Get(data, "assets"), "chars") as Dictionary<string, object>;
            if (chars == null || chars.Count == 0) return new List<object>();
            var outp = new List<object>();
            foreach (var item in looked)
            {
                var pack = Tpl(Get(item, "pack"));
                var id = Tpl(Get(item, "id"));
                var rec = Get(item, "rec");
                var spine = IsPlainObj(rec) && IsPlainObj(Get(rec, "assets")) && Get(Get(rec, "assets"), "spine") is string sp ? sp
                    : IsPlainObj(rec) && Get(rec, "charId") is string cid ? cid : null;
                if (!string.IsNullOrEmpty(spine) && chars.ContainsKey(spine)) continue;
                outp.Add(KitShared.M("pack", pack, "id", id, "spine", spine,
                    "code", !string.IsNullOrEmpty(spine) ? "MODEL_UNKNOWN" : "MODEL_MISSING",
                    "reason", !string.IsNullOrEmpty(spine)
                        ? id + ": assets.spine \"" + spine + "\" is not in this install's model list (data/assets.json chars) — it renders as a flat portrait, not a model"
                        : id + ": no assets.spine — it renders as a flat portrait, not a model. Reuse an installed spine id (an existing operator's) instead"));
            }
            return outp;
        }

        public static List<object> EnemyLookIssues(Dictionary<string, object> data, List<object> looked)
        {
            if (looked.Count == 0) return new List<object>();
            var enemies = Get(Get(data, "assets"), "enemies") as Dictionary<string, object>;
            if (enemies == null || enemies.Count == 0) return new List<object>();
            var outp = new List<object>();
            foreach (var item in looked)
            {
                var pack = Tpl(Get(item, "pack"));
                var id = Tpl(Get(item, "id"));
                var rec = Get(item, "rec");
                var want = IsPlainObj(rec) && Get(rec, "spine") is string rs && rs.Length > 0 ? rs : id;
                var cur = want;
                bool ok = false;
                for (int hop = 0; hop < 8 && cur.Length > 0; hop++)
                {
                    var entry = Get(enemies, cur);
                    if (!IsPlainObj(entry)) break;
                    if (IsPlainObj(Get(entry, "spine"))) { ok = true; break; }
                    cur = Get(entry, "spineAliasOf") is string alias && alias.Length > 0 ? alias : "";
                }
                if (ok) continue;
                bool known = enemies.ContainsKey(want);
                outp.Add(KitShared.M("pack", pack, "id", id, "spine", want, "kind", "enemy",
                    "code", known ? "MODEL_MISSING" : "MODEL_UNKNOWN",
                    "reason", known
                        ? id + ": assets.enemies \"" + want + "\" carries no model of its own (no spine, and no spineAliasOf to borrow one) — it renders as a flat icon, not a model"
                        : id + ": assets.spine \"" + want + "\" is not in this install's model list (data/assets.json enemies) — it renders as a flat icon, not a model"));
            }
            return outp;
        }

        // ---- 语音并表 ----

        static Dictionary<string, object> AppendVoiceLines(object table, Dictionary<string, object> index)
        {
            var outp = table is Dictionary<string, object> td ? Copy(td) : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var charKv in index)
            {
                var lines = Get(outp, charKv.Key) is Dictionary<string, object> ld ? Copy(ld) : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var slotKv in (Dictionary<string, object>)charKv.Value)
                {
                    var cur = Get(lines, slotKv.Key);
                    var official = cur is List<object> cl ? cl
                        : cur is string cs && cs.Length > 0 ? new List<object> { cs }
                        : new List<object>();
                    lines[slotKv.Key] = Unique(official.Concat((List<object>)slotKv.Value));
                }
                outp[charKv.Key] = lines;
            }
            return outp;
        }

        static int CountVoiceLines(object table)
        {
            if (!(table is Dictionary<string, object> d)) return 0;
            int n = 0;
            foreach (var slots in d.Values)
                if (slots is Dictionary<string, object> sd)
                    foreach (var files in sd.Values)
                        if (files is List<object> l) n += l.Count;
            return n;
        }

        static bool PackDeclaresVoices(object pack)
            => (IsPlainObj(Get(pack, "voices")) && ((Dictionary<string, object>)Get(pack, "voices")).Count > 0)
               || (IsPlainObj(Get(pack, "voiceLangs")) && ((Dictionary<string, object>)Get(pack, "voiceLangs")).Count > 0);

        public static void MergeWorkshopVoices(Dictionary<string, object> data, object packs, Dictionary<string, object> report)
        {
            var index = WorkshopI18nVoice.WorkshopVoiceIndex(packs);
            var langIndex = WorkshopI18nVoice.WorkshopVoiceLangIndex(packs);
            var langs = langIndex.Keys.ToList();
            if (index.Count == 0 && langs.Count == 0) return;
            var assets = Get(data, "assets") as Dictionary<string, object>;
            if (assets == null)
            {
                foreach (var pack in packs as List<object> ?? new List<object>())
                {
                    if (!PackDeclaresVoices(pack)) continue;
                    ((List<object>)report["errors"]).Add(KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "audio.voice",
                        "code", "MANIFEST_MISSING",
                        "reason", "this pack declares voice lines, but data/assets.json is missing — run `npm run assets` so the client has an audio manifest to extend"));
                }
                return;
            }
            var audio = Get(assets, "audio") is Dictionary<string, object> ad ? Copy(ad) : new Dictionary<string, object>(StringComparer.Ordinal);
            var voice = AppendVoiceLines(IsPlainObj(Get(audio, "voice")) ? Get(audio, "voice") : new Dictionary<string, object>(), index);
            var counts = new Dictionary<string, object>(StringComparer.Ordinal);
            var sortedPacks = (packs as List<object> ?? new List<object>())
                .OrderBy(p => Tpl(Get(p, "id")), StringComparer.Ordinal).ToList();
            foreach (var pack in sortedPacks)
            {
                var n = CountVoiceLines(Get(pack, "voices"));
                if (n > 0) counts[Tpl(Get(pack, "id"))] = (double)n;
            }
            Dictionary<string, object> voiceLangs = null;
            Dictionary<string, object> langCounts = null;
            if (langs.Count > 0)
            {
                var baseTable = Get(audio, "voiceLangs") is Dictionary<string, object> bv ? bv : new Dictionary<string, object>(StringComparer.Ordinal);
                voiceLangs = Copy(baseTable);
                foreach (var langKv in langIndex)
                {
                    var lang = langKv.Key;
                    voiceLangs[lang] = AppendVoiceLines(IsPlainObj(Get(baseTable, lang)) ? Get(baseTable, lang) : new Dictionary<string, object>(),
                        (Dictionary<string, object>)langKv.Value);
                    foreach (var pack in sortedPacks)
                    {
                        var n = CountVoiceLines(Get(Get(pack, "voiceLangs"), lang));
                        if (n > 0)
                        {
                            if (langCounts == null) langCounts = new Dictionary<string, object>(StringComparer.Ordinal);
                            var pid = Tpl(Get(pack, "id"));
                            if (!langCounts.TryGetValue(pid, out var lmObj) || !(lmObj is Dictionary<string, object>))
                            {
                                lmObj = new Dictionary<string, object>(StringComparer.Ordinal);
                                langCounts[pid] = lmObj;
                            }
                            ((Dictionary<string, object>)lmObj)[lang] = (double)n;
                        }
                    }
                }
            }
            var newAudio = Copy(audio);
            newAudio["voice"] = voice;
            if (voiceLangs != null) newAudio["voiceLangs"] = voiceLangs;
            var newAssets = Copy(assets);
            newAssets["audio"] = newAudio;
            data["assets"] = newAssets;
            report["voices"] = counts;
            if (langCounts != null) report["voiceLangs"] = langCounts;
        }
    }
}
