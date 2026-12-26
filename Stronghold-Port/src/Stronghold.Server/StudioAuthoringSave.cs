using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/authoring.js` 的保存面（`saveAsync` / `prepare` / `generate`）、`authorMerge.js`、
    /// `mediaDraft.js` 与 `authorOptions.js`：向导保存时按字段合并现有文档，候选目录严格检查通过后才提交。
    /// </summary>
    internal static class StudioAuthoringSave
    {
        static readonly object Und = new object();

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> L(params object[] xs) => new List<object>(xs);
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static object At(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : Und;
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => Wire.Str(v);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static string Compact(object v) => Wire.Stringify(v);
        static bool Equal(object a, object b) => ReferenceEquals(a, Und) || ReferenceEquals(b, Und)
            ? ReferenceEquals(a, b) : Compact(a) == Compact(b);
        static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);
        static string Text(byte[] b) => Encoding.UTF8.GetString(b);
        static bool IsTextRel(string rel)
            => rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
               || rel.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
        static byte[] BytesOf(object value) => value is byte[] b ? b : Utf8((string)value);
        static string ManifestText(object v)
            => System.Text.Json.JsonSerializer.Serialize(v, PrettyJson).Replace("\r\n", "\n") + "\n";
        static readonly System.Text.Json.JsonSerializerOptions PrettyJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        static readonly string[] CheckedTemplates =
            { "bond", "item", "trait", "offers", "rules", "theme", "notices", "fx", "skins" };
        static readonly string[] StrictTemplates = { "theme", "notices", "fx", "skins" };
        static bool IsStrict(string template) => Array.IndexOf(StrictTemplates, template) >= 0;
        static bool IsChecked(string template) => Array.IndexOf(CheckedTemplates, template) >= 0;

        // ---- 文档快照 / 写入 -------------------------------------------------------------------

        /// <summary>`snapshotDocuments`：目录里每个 `.json` / `.html` 的原始字节（点文件跳过）。</summary>
        public static Dictionary<string, byte[]> Snapshot(StudioFiles files, string id)
        {
            var outp = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var f in StudioCandidates.Inventory(files.Root(id)))
            {
                if (f.Rel.Split('/').Any(p => p.StartsWith(".", StringComparison.Ordinal))) continue;
                if (!IsTextRel(f.Rel)) continue;
                outp[f.Rel] = File.ReadAllBytes(f.Abs);
            }
            return outp;
        }

        /// <summary>`writeDocuments`：只有表单文本与旧文件不同才写；上传 / 生成的媒体总是写。</summary>
        static void WriteDocuments(StudioCandidates.Candidate candidate, string id, Dictionary<string, byte[]> documents)
        {
            foreach (var kv in documents)
            {
                var old = candidate.Entries.FirstOrDefault(e => e.Rel == kv.Key);
                if (old != null && IsTextRel(kv.Key) && File.ReadAllBytes(old.Abs).AsSpan().SequenceEqual(kv.Value)) continue;
                CandidateFilesWrite(candidate, id, kv.Key, kv.Value);
            }
        }

        /// <summary>写进候选副本并记进 `changes`（JS 的 `candidate.files.write` 被包过一层）。</summary>
        static void CandidateFilesWrite(StudioCandidates.Candidate candidate, string id, string rel, byte[] bytes)
            => candidate.Write(id, rel, bytes, generated: true);

        /// <summary>`stageUploads`：fx 的翻页书 png（最多 128 个、必须与清单里声明的 image 一一对应）。</summary>
        static void StageUploads(Dictionary<string, object> input, Dictionary<string, byte[]> documents,
            Dictionary<string, object> manifest, bool validate)
        {
            if (!input.ContainsKey("uploads")) return;
            var uploads = Arr(Get(input, "uploads"));
            if (Get(input, "template") as string != "fx" || uploads == null || uploads.Count > 128)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["detail"] = "uploads: at most 128 flipbook PNG files" });
            object overlayRaw = Get(manifest, "assets");
            if (overlayRaw is string overlayRel)
                overlayRaw = documents.TryGetValue(overlayRel, out var docBytes) ? Json.Parse(Text(docBytes)) : null;
            var images = new HashSet<string>(StringComparer.Ordinal);
            var flipbooks = Obj(Get(Obj(Get(Obj(overlayRaw), "fx")), "flipbooks"));
            if (flipbooks != null)
                foreach (var b in flipbooks.Values)
                    if (Get(Obj(b), "image") is string image) images.Add(image);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var uploadRaw in uploads)
            {
                var upload = Obj(uploadRaw);
                string rel = Get(upload, "path") as string;
                if (rel == null || !Manifests.IsPackPath(rel) || !rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    || !images.Contains(rel) || !seen.Add(rel))
                    throw new StudioError("PLUGIN_STUDIO_PATH", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = "upload must name a distinct declared flipbook PNG" });
                string data = Get(upload, "data") as string;
                if (data == null || data.Length > (long)Math.Ceiling(64.0 * 1024 * 1024 / 3) * 4)
                    throw new StudioError("PLUGIN_STUDIO_SIZE", 413, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["file"] = rel });
                byte[] bytes;
                try { bytes = Convert.FromBase64String(data); }
                catch (FormatException)
                {
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 400, new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = "uploads: invalid base64" });
                }
                if (validate) StudioMedia.ValidatePng(bytes, rel, true);
                documents[rel] = bytes;
            }
        }

        // ---- authoring.read --------------------------------------------------------------------

        /// <summary>`authoring.read(id)`：侧记的 authoring + 从现有文档重算的 options + revision。</summary>
        public static Dictionary<string, object> Read(StudioFiles files, string id, StudioAuthoring official)
        {
            try
            {
                string text = files.ReadSidecar(id, ".studio.json");
                if (text == null) return null;
                var side = Json.Parse(text) as Dictionary<string, object>;
                var authoring = Obj(Get(side, "authoring"));
                if (authoring == null) return null;
                var documents = Snapshot(files, id);
                var manifest = documents.TryGetValue("plugin.json", out var manBytes)
                    ? Json.Parse(Text(manBytes)) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                string template = Get(authoring, "template") as string;
                var o = new Dictionary<string, object>(authoring, StringComparer.Ordinal);
                o["options"] = StudioGameplayModel.IsGameplay(template)
                    ? ReadAuthorOptions(id, authoring, documents, manifest, official.OfficialData())
                    : ReadPresentationOptions(id, authoring, documents, manifest,
                        template == "fx" ? official.OfficialData() : null);
                o["revision"] = StudioCandidates.FolderRevision(StudioCandidates.Inventory(files.Root(id)));
                return o;
            }
            catch (Exception) { return null; }
        }

        static Dictionary<string, object> Doc(Dictionary<string, byte[]> documents, string rel)
        {
            if (!documents.TryGetValue(rel, out var bytes)) return null;
            try { return Json.Parse(Text(bytes)) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        /// <summary>`authorOptions.js readAuthorOptions`：玩法模板的表单值来自现有文档。</summary>
        static Dictionary<string, object> ReadAuthorOptions(string id, Dictionary<string, object> author,
            Dictionary<string, byte[]> documents, Dictionary<string, object> manifest, Dictionary<string, object> data)
        {
            string template = Get(author, "template") as string;
            string local = StudioWizard.LocalId(id);
            var o = new Dictionary<string, object>(StudioGameplayModel.Defaults(template, id), StringComparer.Ordinal);
            Spread(o, Get(author, "options"));
            Dictionary<string, object> Pick(object value, params string[] keys)
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                var v = Obj(value);
                foreach (var k in keys)
                    if (v != null && v.TryGetValue(k, out var val)) outp[k] = val;
                return outp;
            }
            if (template == "rules") o["rules"] = Get(manifest, "rules") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (template == "bond")
            {
                string bid = StudioGameplayModel.BondId(id);
                var bondDoc = Doc(documents, "data/bond.json");
                Dictionary<string, object> entry = null;
                foreach (var rRaw in Arr(Get(bondDoc, "entries")) ?? new List<object>())
                    if (Equals(Get(Obj(rRaw), "id"), bid)) { entry = Obj(rRaw); break; }
                var picked = Pick(Get(entry, "value"), "name", "desc", "thresholds", "countMode", "isCore");
                foreach (var kv in picked) o[kv.Key] = kv.Value;
                var membersDoc = Doc(documents, "data/members.json");
                var members = new List<object>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var rRaw in Arr(Get(membersDoc, "ops")) ?? new List<object>())
                {
                    var r = Obj(rRaw);
                    if (EqStr(Get(r, "file"), "chess")
                        && Arr(Get(r, "path")) is List<object> path && path.Count > 0 && EqStr(path[0], "bonds")
                        && (Arr(Get(r, "value")) ?? new List<object>()).Contains(bid))
                    {
                        var chess = Obj(Get(Obj(Get(data, "chess")), Str(Get(r, "id"))));
                        string charId = Get(chess, "charId") as string;
                        if (charId != null && seen.Add(charId)) members.Add(charId);
                    }
                }
                if (Get(membersDoc, "ops") is List<object>) o["members"] = members;
                List<object> Unguard(object rules)
                {
                    var outp = new List<object>();
                    foreach (var rRaw in Arr(rules) ?? new List<object>())
                    {
                        var copy = Obj(StudioWizard.Clone(rRaw)) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                        var cond = Obj(Get(copy, "if"));
                        if (cond != null && EqStr(Get(Obj(Get(cond, "bondActive")), "id"), bid))
                        {
                            o["effectTier"] = Get(Obj(Get(cond, "bondActive")), "tier");
                            cond.Remove("bondActive");
                        }
                        if (cond != null && cond.Count == 0) copy.Remove("if");
                        outp.Add(copy);
                    }
                    return outp;
                }
                var dslList = Arr(Get(manifest, "dsl")) ?? new List<object>();
                o["prep"] = dslList.Contains("dsl/bond.json")
                    ? Unguard(Get(Obj(Get(Doc(documents, "dsl/bond.json"), "meta")), "on")) : new List<object>();
                var opList = Arr(Get(manifest, "operators")) ?? new List<object>();
                object firstChar = members.Count > 0 ? members[0] : null;
                List<object> guardTalents = null;
                if (opList.Contains("data/talents.json"))
                {
                    var talentDoc = Arr(Json.Parse(Text(documents.TryGetValue("data/talents.json", out var tb) ? tb : Utf8("[]"))));
                    foreach (var rRaw in talentDoc ?? new List<object>())
                        if (Equals(Get(Obj(rRaw), "charId"), firstChar))
                        {
                            guardTalents = Unguard(Get(Obj(Get(Obj(Get(Obj(rRaw), "trait")), "dsl")), "talents"));
                            break;
                        }
                }
                o["talents"] = guardTalents ?? new List<object>();
            }
            if (template == "item")
            {
                var itemDoc = Doc(documents, "data/item.json");
                var entries = Arr(Get(itemDoc, "entries"));
                if (entries == null)
                {
                    entries = new List<object>();
                    foreach (var rRaw in Arr(Get(itemDoc, "ops")) ?? new List<object>())
                        if (EqStr(Get(Obj(rRaw), "op"), "add")) entries.Add(rRaw);
                }
                string normalId = "item_x_" + local + "_a", eliteId = "item_x_" + local + "_b";
                Dictionary<string, object> normal = null;
                foreach (var rRaw in entries) if (EqStr(Get(Obj(rRaw), "id"), normalId)) { normal = Obj(rRaw); break; }
                if (normal != null)
                {
                    var value = Obj(Get(normal, "value")) ?? Obj(Get(normal, "set")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var identityDoc = Doc(documents, "data/identity.json");
                    object identityRef = null;
                    foreach (var rRaw in Arr(Get(identityDoc, "ops")) ?? new List<object>())
                        if (Equals(Get(Obj(rRaw), "id"), Get(normal, "id")))
                            identityRef = Get(Obj(Get(Obj(rRaw), "value")), "effectRef");
                    o["base"] = Get(normal, "base") ?? Get(value, "effectRef") ?? identityRef ?? Get(o, "base");
                    foreach (var kv in Pick(value, "name", "hideInShop", "shopExcluded", "shopSortId")) o[kv.Key] = kv.Value;
                    bool paired = entries.Any(r => EqStr(Get(Obj(r), "id"), eliteId));
                    o["paired"] = paired;
                    int idx = 0;
                    foreach (var which in new[] { "normal", "elite" })
                    {
                        string wanted = idx == 0 ? normalId : eliteId;
                        foreach (var rRaw in entries)
                            if (EqStr(Get(Obj(rRaw), "id"), wanted))
                            {
                                var r = Obj(rRaw);
                                o[which] = Pick(Get(r, "value") ?? Get(r, "set"), "price", "tier", "desc", "buffs");
                                break;
                            }
                        idx++;
                    }
                }
            }
            if (template == "trait")
            {
                var r = Doc(documents, "data/trait.json");
                if (r != null)
                {
                    var trait = Obj(Get(r, "trait"));
                    var text = Obj(Get(trait, "text"));
                    o["charId"] = Get(r, "charId");
                    o["desc"] = Get(text, "zh") as string ?? "";
                    o["translations"] = Get(trait, "translations") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    o["spec"] = Get(trait, "dsl");
                    var overrides = Arr(Get(r, "overrides")) ?? new List<object>();
                    o["override"] = overrides.Contains("trait:" + (Get(r, "charId") as string ?? ""));
                }
            }
            if (template == "offers")
            {
                o["window"] = Doc(documents, "offers/window.json") ?? Get(o, "window");
                var cards = documents.TryGetValue("offers/cards.json", out var cb) ? Json.Parse(Text(cb)) : null;
                o["cards"] = cards ?? Get(o, "cards");
            }
            return o;
        }

        static bool EqStr(object a, object b) => Equals(Str(a), Str(b));

        /// <summary>`authorOptions.js readPresentationOptions`：展示模板的当前声明（含手工改过的值）。</summary>
        static Dictionary<string, object> ReadPresentationOptions(string id, Dictionary<string, object> author,
            Dictionary<string, byte[]> documents, Dictionary<string, object> manifest, Dictionary<string, object> data)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            Spread(o, Get(author, "options"));
            string template = Get(author, "template") as string;
            if (template == "theme") o["vars"] = Get(Obj(Get(manifest, "theme")), "vars") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (template == "notices") o["notices"] = Get(manifest, "notices") ?? new List<object>();
            if (template == "skins")
            {
                string target = (Get(author, "target") as string ?? "operator:char_102_texas");
                string charId = target.StartsWith("operator:", StringComparison.Ordinal) ? target.Substring(9) : target;
                var outfits = new List<object>();
                var skins = Obj(Get(Obj(Get(Obj(Get(Obj(Get(manifest, "assets")), "chars")), charId)), "skins"));
                if (skins != null)
                    foreach (var kv in skins)
                    {
                        var row = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = kv.Key };
                        if (Obj(kv.Value) is Dictionary<string, object> rec)
                            foreach (var r in rec) row[r.Key] = r.Value;
                        outfits.Add(row);
                    }
                o["outfits"] = outfits;
            }
            if (template == "fx")
            {
                Dictionary<string, object> record = null;
                if (documents.TryGetValue("data/operator.json", out var ob))
                {
                    object doc = null;
                    try { doc = Json.Parse(Text(ob)); } catch (Exception) { doc = null; }
                    string wanted = "char_x_" + StudioWizard.LocalId(id) + "_one";
                    if (doc is List<object> list)
                    {
                        foreach (var r in list) if (EqStr(Get(Obj(r), "charId"), wanted)) { record = Obj(r); break; }
                    }
                    else record = Obj(doc);
                }
                string kitRef = Get(Obj(Get(record, "kit")), "ref") as string;
                o["kitRef"] = (Get(Obj(Get(Obj(Get(data, "chess")), kitRef)), "charId") as string) ?? kitRef ?? Get(o, "kitRef");
                o["source"] = Get(record, "fx") != null ? "official" : "flipbook";
                o["unit"] = Get(Obj(Get(record, "fx")), "unit") as string ?? "";
                o["skills"] = Get(Obj(Get(record, "fx")), "skills") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var books = new List<object>();
                var flipbooks = Obj(Get(Obj(Get(Obj(Get(manifest, "assets")), "fx")), "flipbooks"));
                if (flipbooks != null)
                    foreach (var kv in flipbooks)
                    {
                        var row = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = kv.Key };
                        if (Obj(kv.Value) is Dictionary<string, object> book)
                            foreach (var b in book) row[b.Key] = b.Value;
                        books.Add(row);
                    }
                o["flipbooks"] = books;
                var bindings = new List<object>();
                var bind = Obj(Get(Obj(Get(Obj(Get(manifest, "assets")), "fx")), "bind"));
                var perChar = Obj(Get(bind, Get(record, "charId") as string));
                if (perChar != null)
                    foreach (var slot in perChar)
                    {
                        var phases = Obj(slot.Value);
                        if (phases == null) continue;
                        foreach (var ph in phases)
                            bindings.Add(D("slot", slot.Key, "phase", ph.Key, "effect", ph.Value));
                    }
                o["bindings"] = bindings;
            }
            return o;
        }

        static void Spread(Dictionary<string, object> into, object src)
        {
            if (src is Dictionary<string, object> d)
                foreach (var kv in d) into[kv.Key] = kv.Value;
        }

        // ---- authorMerge.js --------------------------------------------------------------------

        static string Identity(object x, int index)
        {
            if (x is Dictionary<string, object> d && (Truthy(Get(d, "id")) || Truthy(Get(d, "charId"))))
                return Compact(L(Get(d, "file"), Get(d, "id"), Get(d, "charId"), Get(d, "op"), Get(d, "path")));
            if (x == null || !(x is Dictionary<string, object>) && !(x is List<object>)) return Compact(x);
            return index.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>`removeAuthorOwned`：移除向导拥有的那一份；整份文档手工加的东西留着。</summary>
        public static object RemoveAuthorOwned(object current, object before)
        {
            if (Equal(current, before)) return Und;
            if (current is List<object> curList && before is List<object> beforeList)
            {
                var old = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i < beforeList.Count; i++) old[Identity(beforeList[i], i)] = beforeList[i];
                var outp = new List<object>();
                for (int i = 0; i < curList.Count; i++)
                {
                    string key = Identity(curList[i], i);
                    if (old.TryGetValue(key, out var oldValue))
                    {
                        var remaining = RemoveAuthorOwned(curList[i], oldValue);
                        if (!ReferenceEquals(remaining, Und)) outp.Add(remaining);
                    }
                    else outp.Add(curList[i]);
                }
                return outp.Count > 0 ? outp : Und;
            }
            if (current is Dictionary<string, object> curObj && before is Dictionary<string, object> beforeObj)
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in curObj)
                {
                    var remaining = beforeObj.TryGetValue(kv.Key, out var bv) ? RemoveAuthorOwned(kv.Value, bv) : kv.Value;
                    if (!ReferenceEquals(remaining, Und)) outp[kv.Key] = remaining;
                }
                if (outp.Count == 0) return Und;
                foreach (var key in new[] { "op", "file", "id", "charId", "path", "records", "patch", "dsl", "pluginId" })
                    if (curObj.TryGetValue(key, out var v)) outp[key] = v;
                return outp;
            }
            return current;
        }

        public static object MergeAuthorValue(object current, object before, object after)
        {
            if (Equal(before, after)) return current;
            if (Equal(current, before)) return after;
            if (current is Dictionary<string, object> curObj && before is Dictionary<string, object> beforeObj
                && after is Dictionary<string, object> afterObj)
            {
                var outp = new Dictionary<string, object>(curObj, StringComparer.Ordinal);
                var keys = new List<string>(beforeObj.Keys);
                foreach (var k in afterObj.Keys) if (!keys.Contains(k)) keys.Add(k);
                foreach (var key in keys)
                {
                    object bv = beforeObj.TryGetValue(key, out var b0) ? b0 : Und;
                    object av = afterObj.TryGetValue(key, out var a0) ? a0 : Und;
                    if (Equal(bv, av)) continue;
                    if (ReferenceEquals(av, Und))
                    {
                        var remaining = RemoveAuthorOwned(curObj.TryGetValue(key, out var cv) ? cv : Und, bv);
                        if (ReferenceEquals(remaining, Und)) outp.Remove(key);
                        else outp[key] = remaining;
                    }
                    else outp[key] = MergeAuthorValue(curObj.TryGetValue(key, out var c2) ? c2 : Und, bv, av);
                }
                return outp;
            }
            if (current is List<object> curList && before is List<object> beforeList && after is List<object> afterList)
            {
                var old = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i < beforeList.Count; i++) old[Identity(beforeList[i], i)] = beforeList[i];
                var next = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i < afterList.Count; i++) next[Identity(afterList[i], i)] = afterList[i];
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var outp = new List<object>();
                for (int i = 0; i < curList.Count; i++)
                {
                    string key = Identity(curList[i], i);
                    seen.Add(key);
                    if (!old.TryGetValue(key, out var oldValue)) outp.Add(curList[i]);
                    else if (next.TryGetValue(key, out var nextValue)) outp.Add(MergeAuthorValue(curList[i], oldValue, nextValue));
                    else
                    {
                        var remaining = RemoveAuthorOwned(curList[i], oldValue);
                        if (!ReferenceEquals(remaining, Und)) outp.Add(remaining);
                    }
                }
                for (int i = 0; i < afterList.Count; i++)
                    if (!seen.Contains(Identity(afterList[i], i))) outp.Add(afterList[i]);
                return outp;
            }
            return after;
        }

        public static string MergeAuthorText(string text, object before, object after)
            => ReviseJson(text, MergeAuthorValue(Json.Parse(text), before, after));

        /// <summary>`mergeWidgetText`：只换三处（标题 / 标签 / slot），周围的自定义标记留着。</summary>
        public static string MergeWidgetText(string text, string before, string after)
        {
            foreach (var (pattern, options) in new[]
            {
                (new Regex("<title>[\\s\\S]*?</title>"), RegexOptions.None),
                (new Regex("<div id=\"label\">[\\s\\S]*?</div>"), RegexOptions.None),
                (new Regex("slot: '[^']*'"), RegexOptions.None),
            })
            {
                var oldMatch = pattern.Match(before);
                var nextMatch = pattern.Match(after);
                string oldText = oldMatch.Success ? oldMatch.Value : null;
                string nextText = nextMatch.Success ? nextMatch.Value : null;
                if (!Equals(oldText, nextText) && nextText != null)
                    text = pattern.Replace(text, _ => nextText, 1);
            }
            return text;
        }

        // ---- reviseJson：按 JSON 源文本的节点范围只替换变了的部分 --------------------------------

        sealed class JNode
        {
            public int Start, End;
            public bool IsObject, IsArray;
            public List<JProp> Props;
            public List<JNode> Elem;
        }

        sealed class JProp
        {
            public string Key;
            public int Start, ValueStart, End;
            public JNode Value;
        }

        static JNode ParseSource(string text)
        {
            int i = 0;
            void Ws() { while (i < text.Length && char.IsWhiteSpace(text[i])) i++; }
            JNode Value()
            {
                Ws();
                int start = i;
                var node = new JNode { Start = start };
                if (i >= text.Length) { node.End = i; return node; }
                char c = text[i];
                if (c == '{')
                {
                    node.IsObject = true;
                    node.Props = new List<JProp>();
                    i++;
                    Ws();
                    if (i < text.Length && text[i] == '}') { i++; node.End = i; return node; }
                    while (i < text.Length)
                    {
                        Ws();
                        int propStart = i;
                        string key = String();
                        Ws();
                        if (i < text.Length && text[i] == ':') i++;
                        Ws();
                        int valueStart = i;
                        var child = Value();
                        node.Props.Add(new JProp { Key = key, Start = propStart, ValueStart = valueStart, End = child.End, Value = child });
                        Ws();
                        if (i < text.Length && text[i] == ',') { i++; continue; }
                        if (i < text.Length && text[i] == '}') { i++; break; }
                        break;
                    }
                    node.End = i;
                    return node;
                }
                if (c == '[')
                {
                    node.IsArray = true;
                    node.Elem = new List<JNode>();
                    i++;
                    Ws();
                    if (i < text.Length && text[i] == ']') { i++; node.End = i; return node; }
                    while (i < text.Length)
                    {
                        node.Elem.Add(Value());
                        Ws();
                        if (i < text.Length && text[i] == ',') { i++; continue; }
                        if (i < text.Length && text[i] == ']') { i++; break; }
                        break;
                    }
                    node.End = i;
                    return node;
                }
                if (c == '"') { String(); node.End = i; return node; }
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != ',' && text[i] != '}' && text[i] != ']') i++;
                node.End = i;
                return node;
            }
            string String()
            {
                if (i >= text.Length || text[i] != '"') return null;
                int start = i++;
                var sb = new StringBuilder();
                while (i < text.Length)
                {
                    char ch = text[i++];
                    if (ch == '\\') { if (i < text.Length) sb.Append(text[i++]); continue; }
                    if (ch == '"') break;
                    sb.Append(ch);
                }
                return sb.ToString();
            }
            return Value();
        }

        static string StripFirstComma(string s)
        {
            int at = s.IndexOf(',');
            return at < 0 ? s : s.Substring(0, at) + s.Substring(at + 1);
        }

        /// <summary>`authorMerge.js reviseJson`：没变的值、键、转义、数字拼写与空白保留原字节。</summary>
        public static string ReviseJson(string text, object value)
        {
            var tree = ParseSource(text);
            object current = Json.Parse(text);

            string Render(JNode node, object oldValue, object newValue)
            {
                if (Equal(oldValue, newValue)) return text.Substring(node.Start, node.End - node.Start);
                bool array = oldValue is List<object> && newValue is List<object>;
                if (!(oldValue is Dictionary<string, object>) && !(newValue is Dictionary<string, object>) && !array)
                    return Compact(newValue);
                var childrenProps = node.Props ?? new List<JProp>();
                var childrenElems = node.Elem ?? new List<JNode>();
                var keys = new List<string>();
                if (array)
                {
                    var oldList = (List<object>)oldValue;
                    for (int k = 0; k < oldList.Count; k++) keys.Add(Identity(oldList[k], k));
                }
                else if (node.Props != null)
                {
                    foreach (var p in node.Props) keys.Add(p.Key);
                }
                var entries = new List<KeyValuePair<string, object>>();
                if (array)
                    for (int k = 0; k < ((List<object>)newValue).Count; k++)
                        entries.Add(new KeyValuePair<string, object>(Identity(((List<object>)newValue)[k], k), ((List<object>)newValue)[k]));
                else if (newValue is Dictionary<string, object> nextObj)
                    foreach (var kv in nextObj) entries.Add(new KeyValuePair<string, object>(kv.Key, kv.Value));
                var fragments = new List<string>();
                foreach (var entry in entries)
                {
                    int idx = keys.IndexOf(entry.Key);
                    int childCount = array ? childrenElems.Count : childrenProps.Count;
                    JNode child = idx >= 0 && idx < childCount ? (array ? childrenElems[idx] : childrenProps[idx].Value) : null;
                    string lead = "";
                    if (idx >= 0 && idx < childCount)
                    {
                        int from = idx > 0
                            ? (array ? childrenElems[idx - 1].End : childrenProps[idx - 1].End)
                            : node.Start + 1;
                        int to = array ? childrenElems[idx].Start : childrenProps[idx].Start;
                        lead = StripFirstComma(text.Substring(from, to - from));
                    }
                    if (child == null)
                        fragments.Add(lead + (array ? "" : Compact(entry.Key) + ":") + Compact(entry.Value));
                    else if (array)
                        fragments.Add(lead + Render(child, ((List<object>)oldValue)[idx], entry.Value));
                    else
                    {
                        var prop = childrenProps[idx];
                        fragments.Add(lead + text.Substring(prop.Start, prop.ValueStart - prop.Start)
                            + Render(child, Get((Dictionary<string, object>)oldValue, prop.Key), entry.Value));
                    }
                }
                int lastEnd = array
                    ? (childrenElems.Count > 0 ? childrenElems[childrenElems.Count - 1].End : node.Start + 1)
                    : (childrenProps.Count > 0 ? childrenProps[childrenProps.Count - 1].End : node.Start + 1);
                string tail = text.Substring(lastEnd, (node.End - 1) - lastEnd);
                return (array ? "[" : "{") + string.Join(",", fragments) + tail + (array ? "]" : "}");
            }

            return text.Substring(0, tree.Start) + Render(tree, current, value) + text.Substring(tree.End);
        }

        // ---- mergeAuthorManifest ---------------------------------------------------------------

        static List<object> Paths(object v) => v is string s ? L(s) : Arr(v) ?? new List<object>();

        public static Dictionary<string, object> MergeManifest(Dictionary<string, object> manifest,
            Dictionary<string, object> generated, Dictionary<string, object> before, Dictionary<string, byte[]> documents)
        {
            foreach (var key in new[] { "operators", "data", "dsl", "modes", "slots", "entry", "offers", "rules" })
            {
                object bv = At(before, key), gv = At(generated, key);
                if (bv is List<object> || gv is List<object>)
                {
                    var retained = new List<object>();
                    foreach (var x in Paths(Get(manifest, key)))
                        if (!(bv is List<object> bl && bl.Contains(x)) || (gv is List<object> gl && gl.Contains(x)))
                            retained.Add(x);
                    var next = new List<object>(retained);
                    foreach (var rel in Paths(gv)) if (!next.Contains(rel)) next.Add(rel);
                    if (next.Count > 0)
                    {
                        object mv = Get(manifest, key);
                        if (!(mv is string ms && next.Count == 1 && Equals(next[0], ms))) manifest[key] = next;
                    }
                    else manifest.Remove(key);
                }
                else if (!ReferenceEquals(bv, Und) || !ReferenceEquals(gv, Und))
                {
                    var merged = MergeAuthorValue(At(manifest, key), bv, gv);
                    if (ReferenceEquals(merged, Und)) manifest.Remove(key); else manifest[key] = merged;
                }
            }
            foreach (var key in new[] { "theme", "notices" })
            {
                object bv = At(before, key), gv = At(generated, key);
                if (ReferenceEquals(bv, Und) && ReferenceEquals(gv, Und)) continue;
                var merged = MergeAuthorValue(At(manifest, key), bv, gv);
                if (ReferenceEquals(merged, Und)) manifest.Remove(key); else manifest[key] = merged;
            }
            object ba = At(before, "assets"), ga = At(generated, "assets");
            if (!ReferenceEquals(ba, Und) || !ReferenceEquals(ga, Und))
            {
                if (Get(manifest, "assets") is string)
                    throw new StudioError("PLUGIN_STUDIO_REQUEST", 409,
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "wizard assets must be inline" });
                var currentAssets = Obj(Get(manifest, "assets")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var beforeAssets = Obj(ba) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var genAssets = Obj(ga) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var merged = Obj(MergeAuthorValue(currentAssets, beforeAssets, genAssets));
                if (merged == null || merged.Count == 0) manifest.Remove("assets");
                else manifest["assets"] = merged;
            }
            bool Needed(string permission)
            {
                if (permission == "dsl")
                {
                    if ((Arr(Get(manifest, "dsl"))?.Count ?? 0) > 0) return true;
                    foreach (var rel in Paths(Get(manifest, "operators")).Concat(Paths(Get(manifest, "data"))))
                    {
                        if (!(rel is string r) || !documents.TryGetValue(r, out var bytes)) continue;
                        object doc;
                        try { doc = Json.Parse(Text(bytes)); } catch (Exception) { continue; }
                        var rows = doc is List<object> list ? list : (Arr(Get(Obj(doc), "entries")) ?? L(doc));
                        foreach (var row in rows)
                        {
                            var record = Obj(row);
                            if (record == null) continue;
                            if (Get(Obj(Get(record, "kit")), "dsl") != null) return true;
                            if (Get(Obj(Get(record, "trait")), "dsl") != null) return true;
                        }
                    }
                    return false;
                }
                if (permission == "data.patch" || permission == "data.add")
                    return (Arr(Get(manifest, "data"))?.Count ?? 0) > 0
                        || (Arr(Get(manifest, "operators"))?.Count ?? 0) > 0
                        || (Arr(Get(manifest, "modes"))?.Count ?? 0) > 0;
                if (permission == "offers") return (Arr(Get(manifest, "offers"))?.Count ?? 0) > 0;
                if (permission == "assets.add") return Obj(Get(manifest, "assets"))?.Count > 0;
                return true;
            }
            var beforePerms = Arr(Get(before, "permissions")) ?? new List<object>();
            var genPerms = Arr(Get(generated, "permissions")) ?? new List<object>();
            var permissions = new List<object>();
            foreach (var p in Arr(Get(manifest, "permissions")) ?? new List<object>())
            {
                string ps = p as string;
                if (ps == null) continue;
                if (!beforePerms.Contains(p) || genPerms.Contains(p) || Needed(ps)) permissions.Add(p);
            }
            foreach (var p in genPerms) if (!permissions.Contains(p)) permissions.Add(p);
            if (manifest.ContainsKey("permissions") || permissions.Count > 0) manifest["permissions"] = permissions;
            return manifest;
        }

        // ---- generate / prepare ----------------------------------------------------------------

        sealed class Prepared
        {
            public Dictionary<string, object> Manifest;
            public Dictionary<string, byte[]> Files;
            public Dictionary<string, object> Authoring;
        }

        static Prepared Generate(string id, Dictionary<string, object> input,
            Dictionary<string, object> manifest, StudioTargets.Index index, StudioAuthoring official, string root,
            bool validate, bool previous, StudioGameplayCheck gameplay = null)
        {
            string templateId = Get(input, "template") as string;
            var tpl = StudioTemplates.ById(templateId);
            var options = Obj(Get(input, "options"));
            if (tpl == null || !tpl.Built || options == null || Get(input, "options") is List<object>)
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = "wizard template and options required" });
            var jsonProblems = DataUtils.JsonProblems(options, "options");
            if (jsonProblems.Count > 0)
            {
                var p = Obj(jsonProblems[0]);
                throw new StudioError(Str(Get(p, "code")), 400, new Dictionary<string, object>(StringComparer.Ordinal)
                { ["where"] = Get(p, "path"), ["detail"] = Get(p, "message") });
            }
            var (targets, _) = index.Get();
            string targetSpecText = Get(input, "target") as string;
            Dictionary<string, object> target = null;
            if (tpl.Id == "skins" && targetSpecText != null && targetSpecText.StartsWith("operator:", StringComparison.Ordinal))
                target = D("kind", "operator", "key", targetSpecText.Substring(9));
            else if (!string.IsNullOrEmpty(targetSpecText))
                target = StudioTargets.TargetOf(targets, targetSpecText);
            if (!string.IsNullOrEmpty(targetSpecText)
                && (target == null || Array.IndexOf(tpl.Kinds, (string)target["kind"]) < 0))
                throw new StudioError("PLUGIN_STUDIO_TARGET", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["target"] = targetSpecText });
            string name = Get(manifest, "name") is string ns ? ns
                : Get(Obj(Get(manifest, "name")), "zh") as string
                  ?? Get(Obj(Get(manifest, "name")), "en") as string ?? id;
            var made = StudioWizard.Build(tpl.Id, id, name, target, options, official.OfficialData(), root, previous, official);
            StudioWizard.ValidateFiles(made, id);
            // `generate(id, input)` 没有现有清单：`createPlugin` 先放基底清单，再 Object.assign 生成物。
            if (manifest == null || manifest.Count == 0)
            {
                var full = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["$schema"] = "../../schemas/plugin.schema.json",
                    ["manifest"] = 2.0,
                    ["name"] = D("zh", id),
                    ["version"] = "1.0.0",
                    ["app"] = Studio.AppRangeNow(),
                    ["api"] = Get(Stronghold.Sim.Manifests.PLUGIN_API, "current"),
                    ["class"] = tpl.Class,
                    ["scope"] = new List<object> { "room", "personal" },
                };
                foreach (var kv in made.Manifest) full[kv.Key] = kv.Value;
                made.Manifest = full;
            }
            if (validate && IsChecked(tpl.Id))
            {
                var uploadDocuments = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                foreach (var kv in made.Files) uploadDocuments[kv.Key] = BytesOf(kv.Value);
                StageUploads(input, uploadDocuments, made.Manifest, true);
                // `authoring.generate` 的 validate 分支：上传写回生成物，再把整份草稿放进临时目录跑
                // `checkGameplayFolder`（严格度按 PRESENTATION_TEMPLATES）。
                made.Files = uploadDocuments.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal);
                if (gameplay != null)
                    CheckDraftFolder(gameplay, id, made.Manifest,
                        made.Files.ToDictionary(kv => kv.Key, kv => BytesOf(kv.Value), StringComparer.Ordinal),
                        IsStrict(tpl.Id));
            }
            return new Prepared
            {
                Manifest = made.Manifest,
                Files = made.Files.ToDictionary(kv => kv.Key, kv => BytesOf(kv.Value), StringComparer.Ordinal),
                Authoring = D("template", tpl.Id,
                    "target", target != null ? StudioTargets.TargetSpec(target) : "",
                    "options", made.Options ?? options),
            };
        }

        static Prepared Prepare(StudioFiles files, string id, Dictionary<string, object> input,
            StudioTargets.Index index, StudioAuthoring official, string root, bool validate, bool validateMedia,
            bool allowUntracked = false)
        {
            var old = Read(files, id, official);
            // 试玩 API 也预演「没有工坊侧记的文件夹」：只有它允许（`authoring.js prepare` 的 allowUntracked）。
            if (old == null && allowUntracked)
                old = D("template", Get(input, "template"), "target", Get(input, "target"),
                    "options", new Dictionary<string, object>(StringComparer.Ordinal), "revision", null);
            if (old == null || Get(old, "template") as string == "script"
                || !Equals(Get(input, "template"), Get(old, "template")))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 409,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["detail"] = "this plugin is not editable with this wizard" });
            if (input.TryGetValue("revision", out var revision)
                && !Equals(Str(revision), Str(Get(old, "revision"))))
                throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
            var documents = Snapshot(files, id);
            string source = documents.TryGetValue("plugin.json", out var manBytes) ? Text(manBytes) : "{}";
            var manifest = Json.Parse(source) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var present = new HashSet<string>(files.List(id)
                .Select(x => Str(Get(Obj(x), "rel"))).Where(x => x != null), StringComparer.Ordinal);
            var before = Generate(id, old, manifest, index, official, root, false, true);
            var made = Generate(id, input, manifest, index, official, root, false, false);

            foreach (var kv in made.Files)
            {
                string rel = kv.Key;
                if (rel == "README.md") continue;
                string text = Text(kv.Value);
                if (rel == "assets/studio-bond.png" && !BondSampleNamed(manifest, id, rel)) continue;
                if (documents.TryGetValue(rel, out var existing) && rel.EndsWith(".json", StringComparison.Ordinal)
                    && before.Files.TryGetValue(rel, out var beforeBytes))
                {
                    object previous = Json.Parse(Text(beforeBytes)), next = Json.Parse(text);
                    if (Get(input, "template") as string == "fx" && rel == "data/operator.json"
                        && Json.Parse(Text(existing)) is List<object>)
                    {
                        previous = L(previous);
                        next = L(next);
                    }
                    string mergedText = MergeAuthorText(Text(existing), previous, next);
                    documents[rel] = Utf8(mergedText);
                }
                else if (documents.TryGetValue(rel, out var existingHtml)
                    && Get(input, "template") as string == "ui" && rel == "ui/index.html")
                {
                    string beforeText = before.Files.TryGetValue(rel, out var beforeUi) ? Text(beforeUi) : "undefined";
                    documents[rel] = Utf8(MergeWidgetText(Text(existingHtml), beforeText, text));
                }
                else if (!present.Contains(rel)) documents[rel] = kv.Value;
            }
            foreach (var kv in before.Files)
            {
                string rel = kv.Key;
                if (!rel.EndsWith(".json", StringComparison.Ordinal) || made.Files.ContainsKey(rel)
                    || !documents.TryGetValue(rel, out var existing)) continue;
                var remaining = RemoveAuthorOwned(Json.Parse(Text(existing)), Json.Parse(Text(kv.Value)));
                if (ReferenceEquals(remaining, Und)) continue;
                documents[rel] = Utf8(ReviseJson(Text(existing), remaining));
                foreach (var key in new[] { "operators", "data", "dsl", "modes", "offers" })
                    if ((Arr(Get(before.Manifest, key)) ?? new List<object>()).Contains(rel))
                    {
                        var list = Arr(Get(made.Manifest, key));
                        if (list == null) { list = new List<object>(); made.Manifest[key] = list; }
                        if (!list.Contains(rel)) list.Add(rel);
                    }
            }
            if (Get(input, "template") as string == "item" && documents.TryGetValue("data/item.json", out var itemBytes))
            {
                string itemText = Text(itemBytes);
                var doc = Json.Parse(itemText) as Dictionary<string, object>;
                string local = StudioWizard.LocalId(id);
                foreach (var part in new[] { "entries", "ops" })
                {
                    foreach (var rRaw in Arr(Get(doc, part)) ?? new List<object>())
                    {
                        var r = Obj(rRaw);
                        if (r == null || !EqStr(Get(r, "file"), "items")) continue;
                        string rid = Get(r, "id") as string;
                        if (rid != $"item_x_{local}_a" && rid != $"item_x_{local}_b") continue;
                        var value = Obj(Get(r, "value")) ?? Obj(Get(r, "set"));
                        if (value == null) continue;
                        value["params"] = StudioWizard.ItemParams(Get(value, "buffs"));
                    }
                }
                documents["data/item.json"] = Utf8(ReviseJson(itemText, doc));
            }
            MergeManifest(manifest, made.Manifest, before.Manifest, documents);
            documents["plugin.json"] = Utf8(ReviseJson(source, manifest));
            StageUploads(input, documents, manifest, validateMedia);
            return new Prepared { Manifest = manifest, Files = documents, Authoring = made.Authoring };
        }

        /// <summary>`authoring.js prepare(id, input, { validate:false, allowUntracked:true })` —— 试玩的草稿路径用。</summary>
        public static (Dictionary<string, object> Manifest, Dictionary<string, byte[]> Files) TrialPrepare(
            StudioFiles files, string id, Dictionary<string, object> input, StudioTargets.Index index,
            StudioAuthoring official, string root)
        {
            var made = Prepare(files, id, input, index, official, root, false, false, allowUntracked: true);
            return (made.Manifest, made.Files);
        }

        /// <summary>`authoring.generate(id, input)`（validate 默认为真）：生成物先做内容检查再返回。</summary>
        public static (Dictionary<string, object> Manifest, Dictionary<string, byte[]> Files) GenerateForDraft(
            string id, Dictionary<string, object> input, StudioTargets.Index index, StudioAuthoring official,
            string root, StudioGameplayCheck gameplay)
        {
            var made = Generate(id, input, new Dictionary<string, object>(StringComparer.Ordinal),
                index, official, root, true, false, gameplay);
            return (made.Manifest, made.Files);
        }

        /// <summary>`checkGameplayDraft`：生成物写进临时文件夹，再跑 `checkGameplayFolder`。</summary>
        static void CheckDraftFolder(StudioGameplayCheck gameplay, string id, Dictionary<string, object> manifest,
            Dictionary<string, byte[]> files, bool strict)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sp-studio-check-" + Guid.NewGuid().ToString("N"));
            string dir = Path.Combine(tmp, id);
            try
            {
                Directory.CreateDirectory(dir);
                var utf8 = new UTF8Encoding(false);
                File.WriteAllText(Path.Combine(dir, "plugin.json"), ManifestText(manifest), utf8);
                foreach (var kv in files)
                {
                    string abs = Path.Combine(new[] { dir }.Concat(kv.Key.Split('/')).ToArray());
                    Directory.CreateDirectory(Path.GetDirectoryName(abs) ?? dir);
                    File.WriteAllBytes(abs, kv.Value);
                }
                var checkedResult = gameplay.CheckFolder(dir, strict, updateLock: true, enforceLimits: false);
                if (checkedResult.Ok) return;
                var p = checkedResult.Problems.Count > 0 ? Obj(checkedResult.Problems[0]) : null;
                throw new StudioError(Str(Get(p, "code")) ?? "PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["where"] = Str(Get(p, "path")) ?? "",
                        ["detail"] = Str(Get(p, "message")) ?? "",
                    });
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch (Exception) { /* 已经没了 */ }
            }
        }

        /// <summary>`authoring.checkedCandidate(id, input, save:false)`：暂存副本上的检查（不提交）。</summary>
        public static Dictionary<string, object> CheckDraft(StudioFiles files, StudioCandidates candidates,
            StudioGameplayCheck gameplay, StudioTargets.Index index, StudioAuthoring official, string root,
            string id, Dictionary<string, object> input)
        {
            var made = Prepare(files, id, input, index, official, root, false, false);
            var candidate = candidates.CreateAsync(files, id);
            try
            {
                if (input.TryGetValue("revision", out var revision) && !Equals(Str(revision), candidate.Revision))
                    throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
                WriteDocuments(candidate, id, made.Files);
                var uploads = new List<string>();
                foreach (var uploadRaw in Arr(Get(input, "uploads")) ?? new List<object>())
                    if (Get(Obj(uploadRaw), "path") is string up) uploads.Add(up);
                var checkedResult = gameplay.CheckFull(candidate.Dir, null, uploads,
                    IsStrict(Get(input, "template") as string), true);
                if (!checkedResult.Ok)
                {
                    var p = checkedResult.Problems.Count > 0 ? Obj(checkedResult.Problems[0]) : null;
                    throw new StudioError(Str(Get(p, "code")) ?? "PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["where"] = Str(Get(p, "path")) ?? "",
                            ["detail"] = Str(Get(p, "message")) ?? "",
                        });
                }
                StudioCandidates.CaptureLockChange(candidate);
                return D("ok", true, "problems", new List<object>());
            }
            finally { candidate.Cleanup(); }
        }

        static bool BondSampleNamed(Dictionary<string, object> manifest, string id, string rel)
            => Get(Obj(Get(Obj(Get(manifest, "assets")), "bonds")), StudioGameplayModel.BondId(id)) is string named
               && named == rel;

        // ---- saveAsync -------------------------------------------------------------------------

        public static Dictionary<string, object> Save(StudioFiles files, StudioCandidates candidates,
            StudioGameplayCheck gameplay, StudioTargets.Index index, StudioAuthoring official, string root,
            string id, Dictionary<string, object> input)
        {
            string live = files.Root(id);
            if (input.TryGetValue("revision", out var revision)
                && !Equals(Str(revision), StudioCandidates.FolderRevision(StudioCandidates.Inventory(live))))
                throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
            var made = Prepare(files, id, input, index, official, root, false, false);
            var candidate = candidates.CreateAsync(files, id);
            try
            {
                if (input.TryGetValue("revision", out var rev2) && !Equals(Str(rev2), candidate.Revision))
                    throw new StudioError("PLUGIN_STUDIO_CHANGED", 409);
                WriteDocuments(candidate, id, made.Files);
                var uploads = new List<string>();
                foreach (var uploadRaw in Arr(Get(input, "uploads")) ?? new List<object>())
                    if (Get(Obj(uploadRaw), "path") is string up) uploads.Add(up);
                var checkedResult = gameplay.CheckFull(candidate.Dir, null, uploads, IsStrict(Get(input, "template") as string), true);
                if (!checkedResult.Ok)
                {
                    var p = checkedResult.Problems.Count > 0 ? Obj(checkedResult.Problems[0]) : null;
                    throw new StudioError(Str(Get(p, "code")) ?? "PLUGIN_STUDIO_REQUEST", 400,
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["where"] = Str(Get(p, "path")) ?? "",
                            ["detail"] = Str(Get(p, "message")) ?? "",
                        });
                }
                StudioCandidates.CaptureLockChange(candidate);
                var side = new Dictionary<string, object>(StringComparer.Ordinal);
                try
                {
                    string sideText = files.ReadSidecar(id, ".studio.json");
                    if (sideText != null && Json.Parse(sideText) is Dictionary<string, object> parsed)
                        side = new Dictionary<string, object>(parsed, StringComparer.Ordinal);
                }
                catch (Exception) { /* 侧记坏了按空的重写 */ }
                side["authoring"] = made.Authoring;
                candidates.Commit(files, id, candidate, Utf8(ManifestText(side)));
                return D("ok", true, "problems", new List<object>());
            }
            finally { candidate.Cleanup(); }
        }
    }
}
