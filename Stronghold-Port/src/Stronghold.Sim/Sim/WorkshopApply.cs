// Stronghold.Sim / WorkshopApply.cs
//
// 逐行移植自原工程 shared/workshop.js 的叠加层后半段（`applyWorkshop` 及其内容文件落盘与各条素材 / 声明通道）：
// overlayContentFile / baseContainerFor、盟约与装备图标、三张外观表与两张扁平表、时装、形态、静态相位、助战池、
// 自选池，以及整趟合并的报告（含 lostRecords 冲突索引）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopApply
    {
        static readonly Dictionary<string, List<object>> OVERLAY_TARGET_BY_FILE = new Dictionary<string, List<object>>(StringComparer.Ordinal)
        {
            ["units"] = new List<object> { "backups", "units" },
        };

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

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

        static List<object> SortedPacks(object packs)
            => (packs as List<object> ?? new List<object>())
                .OrderBy(p => JsStr(Get(p, "id")), StringComparer.Ordinal)
                .ToList();

        static Dictionary<string, object> Shape(string table)
            => WorkshopDecls.ART_TABLES.TryGetValue(table, out var s) ? s as Dictionary<string, object> : null;

        static bool IsFlat(string table)
        {
            var shape = Shape(table);
            return shape != null && Json.Truthy(Get(shape, "flat"));
        }

        static void Err(Dictionary<string, object> report, Dictionary<string, object> err)
        {
            if (!(report.TryGetValue("errors", out var listObj)) || !(listObj is List<object> list))
            {
                list = new List<object>();
                report["errors"] = list;
            }
            list.Add(err);
        }

        static void Push(Dictionary<string, object> bag, string file, object id)
        {
            if (!(bag.TryGetValue(file, out var listObj)) || !(listObj is List<object> list))
            {
                list = new List<object>();
                bag[file] = list;
            }
            list.Add(id);
        }

        static Dictionary<string, object> BaseContainerFor(Dictionary<string, object> baseData, string file)
        {
            var path = OVERLAY_TARGET_BY_FILE.TryGetValue(file, out var p) ? p : new List<object> { file };
            Dictionary<string, object> cur = baseData;
            if (cur == null) return null;
            foreach (var segObj in path)
            {
                var seg = (string)segObj;
                if (!IsPlainObj(Get(cur, seg))) return null;
                cur = (Dictionary<string, object>)Get(cur, seg);
            }
            return cur;
        }

        /// <summary>把一组记录并进 `out` 上由落点表指定的那一层（逐层浅复制，只复制这条路径）。</summary>
        static Dictionary<string, object> OverlayContentFile(
            Dictionary<string, object> outData, string file, object recordsObj,
            Func<string, object, Dictionary<string, object>, Dictionary<string, object>> mergeOne)
        {
            var path = OVERLAY_TARGET_BY_FILE.TryGetValue(file, out var p) ? p : new List<object> { file };
            var chain = new List<(Dictionary<string, object> owner, string key, Dictionary<string, object> value)>();
            var cur = outData;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var seg = (string)path[i];
                var inner = Get(cur, seg) is Dictionary<string, object> id ? Copy(id) : new Dictionary<string, object>(StringComparer.Ordinal);
                chain.Add((cur, seg, inner));
                cur = inner;
            }
            var leaf = (string)path[path.Count - 1];
            var prior = Get(cur, leaf) is Dictionary<string, object> pd ? pd : new Dictionary<string, object>(StringComparer.Ordinal);
            var merged = Copy(prior);
            int added = 0, overridden = 0;
            if (recordsObj is Dictionary<string, object> records)
            {
                foreach (var kv in records)
                {
                    var outcome = mergeOne(kv.Key, kv.Value, prior);
                    if (outcome == null) continue;
                    merged[kv.Key] = outcome["record"];
                    if (Json.Truthy(outcome["existed"])) overridden++; else added++;
                }
            }
            cur[leaf] = merged;
            for (int i = chain.Count - 1; i >= 0; i--) chain[i].owner[chain[i].key] = chain[i].value;
            return KitShared.M("added", (double)added, "overridden", (double)overridden);
        }

        // ---- applyWorkshop ----

        public static Dictionary<string, object> ApplyWorkshop(object baseObj, object packsObj)
        {
            var baseData = baseObj as Dictionary<string, object>;
            var outData = Copy(baseData);
            var report = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["packs"] = new List<object>(),
                ["added"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["overridden"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["errors"] = new List<object>(),
            };
            var lostRecords = new Dictionary<string, object>(StringComparer.Ordinal);
            var looked = new List<object>();
            var lookedEnemies = new List<object>();
            var contributors = new Dictionary<string, string>(StringComparer.Ordinal);

            Dictionary<string, object> MergeOne(Dictionary<string, object> pack, string file, string id,
                object rec, Dictionary<string, object> priorMap, HashSet<string> declared)
            {
                var key = file + ":" + id;
                var exists = priorMap.ContainsKey(id);
                contributors.TryGetValue(key, out var holder);
                var packRef = Get(pack, "id");
                if (!string.IsNullOrEmpty(holder))
                {
                    Err(report, KitShared.M("pack", packRef, "file", file, "id", id, "code", "PACK_ID_COLLISION", "definedBy", holder,
                        "reason", "\"" + id + "\" is already contributed by pack \"" + holder + "\" — the pack with the smaller id keeps it (DESIGN §28.3). Rename this record, or let \"" + holder + "\" drop it; an \"overrides\" entry does not win against another pack"));
                    var container = BaseContainerFor(baseData, file);
                    var official = container != null && container.ContainsKey(id) ? container[id] : null;
                    var candidate = IsPlainObj(official) ? WorkshopDecls.MergeRecord(official, rec) : rec;
                    if (!(lostRecords.TryGetValue(file, out var byIdObj)) || !(byIdObj is Dictionary<string, object>))
                    {
                        byIdObj = new Dictionary<string, object>(StringComparer.Ordinal);
                        lostRecords[file] = byIdObj;
                    }
                    var byId = (Dictionary<string, object>)byIdObj;
                    if (!(byId.TryGetValue(id, out var slotObj)) || !(slotObj is Dictionary<string, object>))
                    {
                        slotObj = KitShared.M("winner", holder, "alts", new List<object>());
                        byId[id] = slotObj;
                    }
                    ((List<object>)((Dictionary<string, object>)slotObj)["alts"]).Add(KitShared.M("pack", packRef, "record", candidate));
                    return null;
                }
                if (exists && !declared.Contains(key))
                {
                    Err(report, KitShared.M("pack", packRef, "file", file, "id", id, "code", "OFFICIAL_ID_COLLISION", "definedBy", "official",
                        "reason", "\"" + id + "\" already exists in the official data — add \"" + file + ":" + id + "\" to pack.json overrides to replace it"));
                    return null;
                }
                if (exists)
                {
                    var container = BaseContainerFor(baseData, file);
                    var official = container != null && container.TryGetValue(id, out var ov) ? ov : priorMap[id];
                    var unknown = WorkshopDecls.UnknownOverrideKeys(official, rec);
                    if (unknown != null && unknown.Count > 0)
                    {
                        Err(report, KitShared.M("pack", packRef, "file", file, "id", id, "code", "UNKNOWN_OVERRIDE_FIELD", "definedBy", "official",
                            "reason", "the override of \"" + id + "\" names " + string.Join(", ", unknown.Select(k => "\"" + k + "\""))
                                + ", which the record does not have — an override may only change fields that exist (add the record under a new id to invent one)"));
                        return null;
                    }
                }
                contributors[key] = JsStr(packRef);
                if (file == "chess") looked.Add(KitShared.M("pack", packRef, "id", id, "rec", rec));
                if (file == "enemies") lookedEnemies.Add(KitShared.M("pack", packRef, "id", id, "rec", rec));
                if (exists) Push((Dictionary<string, object>)report["overridden"], file, id);
                else Push((Dictionary<string, object>)report["added"], file, id);
                return KitShared.M("record", exists ? WorkshopDecls.MergeRecord(priorMap[id], rec) : rec, "existed", exists);
            }

            var sortedPacks = (packsObj as List<object> ?? new List<object>())
                .Where(p => IsPlainObj(p) && Json.Truthy(Get(p, "id")))
                .OrderBy(p => JsStr(Get(p, "id")), StringComparer.Ordinal)
                .ToList();
            foreach (var packObj in sortedPacks)
            {
                var pack = (Dictionary<string, object>)packObj;
                var declared = new HashSet<string>(
                    (Get(pack, "overrides") as List<object> ?? new List<object>()).Select(JsStr), StringComparer.Ordinal);
                var entry = KitShared.M("id", Get(pack, "id"),
                    "name", Json.Truthy(Get(pack, "name")) ? Get(pack, "name") : Get(pack, "id"),
                    "files", new Dictionary<string, object>(StringComparer.Ordinal));
                var entryFiles = (Dictionary<string, object>)entry["files"];
                if (Get(pack, "files") is Dictionary<string, object> files)
                {
                    foreach (var fileKv in files)
                    {
                        if (fileKv.Key == "variants") continue;
                        var res = OverlayContentFile(outData, fileKv.Key, fileKv.Value,
                            (id, rec, prior) => MergeOne(pack, fileKv.Key, id, rec, prior, declared));
                        entryFiles[fileKv.Key] = KitShared.M("added", res["added"], "overridden", res["overridden"]);
                    }
                }
                ((List<object>)report["packs"]).Add(entry);
            }

            WorkshopApplyCore.LinkWorkshopStages(outData, report);
            WorkshopApplyCore.MergeWorkshopVoices(outData, packsObj, report);
            MergeWorkshopBondIcons(outData, packsObj, report);
            MergeWorkshopItemIcons(outData, packsObj, report);
            MergeWorkshopArt(outData, packsObj, report);
            MergeWorkshopFlatArt(outData, packsObj, report);
            MergeWorkshopSkins(outData, packsObj, report);
            MergeWorkshopForms(outData, packsObj, report);
            MergeWorkshopFx(outData, packsObj, report);
            MergeWorkshopSupport(outData, packsObj, report);
            MergeWorkshopOperators(outData, packsObj, report);

            var playtest = WorkshopI18nVoice.WorkshopPlaytestIndex(packsObj);
            foreach (var e in playtest["errors"] as List<object> ?? new List<object>())
                Err(report, KitShared.M("pack", Get(e, "pack"), "file", "playtest", "id", Get(e, "id"),
                    "code", Get(e, "code"), "definedBy", Get(e, "definedBy"), "reason", Get(e, "reason")));

            var looks = new List<object>();
            looks.AddRange(WorkshopApplyCore.ChessLookIssues(outData, looked));
            looks.AddRange(WorkshopApplyCore.EnemyLookIssues(outData, lookedEnemies));
            report["looks"] = looks;

            var pool = WorkshopDecls.StripPackOperators(packsObj, outData);
            report["overlaps"] = pool["overlaps"];
            report["strippedPool"] = pool["stripped"];
            report["strippedByPack"] = pool["declaredStripped"];
            report["poolStripped"] = pool["applied"];
            var declaredStripped = pool["declaredStripped"] as List<object> ?? new List<object>();
            if (declaredStripped.Count > 0 && report.TryGetValue("operators", out var opsObj)
                && opsObj is Dictionary<string, object> operatorsReport)
            {
                var drop = new HashSet<string>(declaredStripped.Select(JsStr), StringComparer.Ordinal);
                foreach (var packKey in operatorsReport.Keys.ToList())
                {
                    var kept = (operatorsReport[packKey] as List<object> ?? new List<object>())
                        .Where(x => !drop.Contains(JsStr(x))).ToList();
                    if (kept.Count > 0) operatorsReport[packKey] = kept; else operatorsReport.Remove(packKey);
                }
            }

            foreach (var bag in new[] { (Dictionary<string, object>)report["added"], (Dictionary<string, object>)report["overridden"] })
                foreach (var list in bag.Values.OfType<List<object>>())
                    list.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));

            if (lostRecords.Count > 0)
            {
                var index = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var fileKv in lostRecords)
                {
                    foreach (var idKv in (Dictionary<string, object>)fileKv.Value)
                    {
                        var winner = Get(idKv.Value, "winner");
                        var alts = Get(idKv.Value, "alts") as List<object> ?? new List<object>();
                        var winnerRec = Get(outData, fileKv.Key) is Dictionary<string, object> table && table.TryGetValue(idKv.Key, out var wr)
                            ? wr : null;
                        if (!IsPlainObj(winnerRec)) continue;
                        if (!(index.TryGetValue(fileKv.Key, out var byIdObj)) || !(byIdObj is Dictionary<string, object>))
                        {
                            byIdObj = new Dictionary<string, object>(StringComparer.Ordinal);
                            index[fileKv.Key] = byIdObj;
                        }
                        var packsArr = new List<object> { KitShared.M("pack", winner, "record", winnerRec) };
                        packsArr.AddRange(alts);
                        ((Dictionary<string, object>)byIdObj)[idKv.Key] = KitShared.M("winner", winner, "packs", packsArr);
                    }
                }
                if (index.Count > 0) outData["workshopConflicts"] = index;
            }

            return KitShared.M("data", outData, "report", report);
        }

        // ---- 盟约 / 装备图标 ----

        static void MergeWorkshopBondIcons(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var index = WorkshopIndexes.WorkshopBondIconIndex(packsObj);
            var ids = index.Keys.ToList();
            if (ids.Count == 0) return;
            var list = SortedPacks(packsObj);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in list)
            {
                if (!(Get(pack, "bondIcons") is Dictionary<string, object> icons)) continue;
                var packId = JsStr(Get(pack, "id"));
                foreach (var bondId in icons.Keys)
                {
                    if (claimed.TryGetValue(bondId, out var holder))
                    {
                        Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "bonds." + bondId,
                            "code", "ASSET_COLLISION", "definedBy", holder,
                            "reason", "another pack (" + holder + ") already ships an icon for this bond; keep only one"));
                    }
                    else claimed[bondId] = packId;
                }
            }
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in list)
                {
                    if (!(Get(pack, "bondIcons") is Dictionary<string, object> icons) || icons.Count == 0) continue;
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "bonds", "code", "MANIFEST_MISSING",
                        "reason", "this pack ships a bond icon, but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend"));
                }
                return;
            }
            var bonds = Get(assets, "bonds") is Dictionary<string, object> ab ? Copy(ab) : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ids) bonds[id] = index[id];
            data["assets"] = Spread(assets, KitShared.M("bonds", bonds));
            var counts = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in claimed)
            {
                if (!(counts.TryGetValue(kv.Value, out var listObj)) || !(listObj is List<object>))
                {
                    listObj = new List<object>();
                    counts[kv.Value] = listObj;
                }
                ((List<object>)listObj).Add(kv.Key);
            }
            foreach (var l in counts.Values.OfType<List<object>>()) l.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            report["bondIcons"] = counts;
        }

        static void MergeWorkshopItemIcons(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var index = WorkshopIndexes.WorkshopItemIconIndex(packsObj);
            var ids = index.Keys.ToList();
            if (ids.Count == 0) return;
            var list = SortedPacks(packsObj);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in list)
            {
                if (!(Get(pack, "itemIcons") is Dictionary<string, object> icons)) continue;
                var packId = JsStr(Get(pack, "id"));
                foreach (var itemId in icons.Keys)
                {
                    if (claimed.TryGetValue(itemId, out var holder))
                    {
                        Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "items." + itemId,
                            "code", "ASSET_COLLISION", "definedBy", holder,
                            "reason", "another pack (" + holder + ") already ships an icon for this item; keep only one"));
                    }
                    else claimed[itemId] = packId;
                }
            }
            var assets = Get(data, "assets") as Dictionary<string, object>;
            if (assets == null || !IsPlainObj(Get(assets, "items")))
            {
                foreach (var pack in list)
                {
                    if (!(Get(pack, "itemIcons") is Dictionary<string, object> icons) || icons.Count == 0) continue;
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "items", "code", "MANIFEST_MISSING",
                        "reason", "this pack ships an item icon, but data/assets.json has no \"items\" map — run `npm run assets` so the client has an icon table to extend"));
                }
                return;
            }
            var items = Copy((Dictionary<string, object>)Get(assets, "items"));
            foreach (var id in ids) items[id] = index[id];
            data["assets"] = Spread(assets, KitShared.M("items", items));
            var counts = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in claimed)
            {
                if (!(counts.TryGetValue(kv.Value, out var listObj)) || !(listObj is List<object>))
                {
                    listObj = new List<object>();
                    counts[kv.Value] = listObj;
                }
                ((List<object>)listObj).Add(kv.Key);
            }
            foreach (var l in counts.Values.OfType<List<object>>()) l.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            report["itemIcons"] = counts;
        }

        // ---- 外观三张表 ----

        static Dictionary<string, string> ArtClaims(List<object> list, Func<string, bool> include, Dictionary<string, object> report)
        {
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in list)
            {
                if (!(Get(pack, "art") is Dictionary<string, object> art)) continue;
                foreach (var tableKv in art)
                {
                    var table = tableKv.Key;
                    if (!WorkshopDecls.ART_TABLES.ContainsKey(table) || !include(table)) continue;
                    if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                    foreach (var id in entries.Keys)
                    {
                        var key = table + "." + id;
                        if (claimed.TryGetValue(key, out var holder))
                        {
                            Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", key,
                                "code", "ASSET_COLLISION", "definedBy", holder,
                                "reason", "another pack (" + holder + ") already ships art for this entry; keep only one"));
                        }
                        else claimed[key] = JsStr(Get(pack, "id"));
                    }
                }
            }
            return claimed;
        }

        static Dictionary<string, object> ArtClaimCounts(Dictionary<string, string> claimed, Func<string, bool> include)
        {
            var counts = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in claimed)
            {
                var dot = kv.Key.IndexOf('.');
                var table = dot >= 0 ? kv.Key.Substring(0, dot) : kv.Key;
                if (!include(table)) continue;
                if (!(counts.TryGetValue(kv.Value, out var listObj)) || !(listObj is List<object>))
                {
                    listObj = new List<object>();
                    counts[kv.Value] = listObj;
                }
                ((List<object>)listObj).Add(kv.Key);
            }
            foreach (var l in counts.Values.OfType<List<object>>()) l.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            return counts;
        }

        static Dictionary<string, object> MergeArtEntry(Dictionary<string, object> cur, object patchObj, Dictionary<string, object> shape)
        {
            var outp = Copy(cur);
            if (!(patchObj is Dictionary<string, object> patch)) return outp;
            var maps = Get(shape, "maps");
            foreach (var kv in patch)
            {
                if (kv.Key != "spine" || !IsPlainObj(kv.Value))
                {
                    var byIndex = maps is List<object> ml && ml.Any(x => Equals(x, kv.Key));
                    outp[kv.Key] = byIndex && IsPlainObj(kv.Value) && IsPlainObj(Get(cur, kv.Key))
                        ? Spread((Dictionary<string, object>)Get(cur, kv.Key), (Dictionary<string, object>)kv.Value)
                        : kv.Value;
                    continue;
                }
                var spine = IsPlainObj(Get(cur, "spine")) ? Copy((Dictionary<string, object>)Get(cur, "spine"))
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var inner in (Dictionary<string, object>)kv.Value)
                {
                    spine[inner.Key] = IsPlainObj(inner.Value) && IsPlainObj(Get(spine, inner.Key))
                        ? Spread((Dictionary<string, object>)Get(spine, inner.Key), (Dictionary<string, object>)inner.Value)
                        : inner.Value;
                }
                outp["spine"] = spine;
            }
            return outp;
        }

        static void MergeWorkshopArt(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var index = WorkshopArt.WorkshopArtIndex(packsObj);
            var tables = index.Keys.Where(t => !IsFlat(t)).ToList();
            if (tables.Count == 0) return;
            var list = SortedPacks(packsObj);
            var claimed = ArtClaims(list, t => !IsFlat(t), report);
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in list)
                {
                    if (!(Get(pack, "art") is Dictionary<string, object> art)) continue;
                    if (!art.Keys.Any(t => WorkshopDecls.ART_TABLES.ContainsKey(t) && !IsFlat(t))) continue;
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "art", "code", "MANIFEST_MISSING",
                        "reason", "this pack ships art (avatars / portraits / spine models), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend"));
                }
                return;
            }
            var next = Copy(assets);
            foreach (var table in tables)
            {
                var shape = Shape(table);
                var target = Get(shape, "target") is List<object> tl && tl.Count > 0 ? tl : new List<object> { table };
                var chain = new List<(Dictionary<string, object> owner, string key, Dictionary<string, object> value)>();
                Dictionary<string, object> cur = next;
                foreach (var segObj in target)
                {
                    var seg = (string)segObj;
                    var inner = IsPlainObj(Get(cur, seg)) ? Copy((Dictionary<string, object>)Get(cur, seg))
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    chain.Add((cur, seg, inner));
                    cur = inner;
                }
                foreach (var kv in (Dictionary<string, object>)index[table])
                {
                    cur[kv.Key] = MergeArtEntry(IsPlainObj(Get(cur, kv.Key))
                        ? (Dictionary<string, object>)Get(cur, kv.Key)
                        : new Dictionary<string, object>(StringComparer.Ordinal), kv.Value, shape);
                }
                for (int i = chain.Count - 1; i >= 0; i--) chain[i].owner[chain[i].key] = chain[i].value;
            }
            data["assets"] = next;
            report["art"] = ArtClaimCounts(claimed, t => !IsFlat(t));
        }

        static void MergeWorkshopFlatArt(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var index = WorkshopArt.WorkshopArtIndex(packsObj);
            var tables = index.Keys.Where(IsFlat).ToList();
            if (tables.Count == 0) return;
            var list = SortedPacks(packsObj);
            var claimed = ArtClaims(list, IsFlat, report);
            if (!IsPlainObj(Get(data, "assets")))
            {
                foreach (var pack in list)
                {
                    var art = Get(pack, "art") as Dictionary<string, object>;
                    if (art == null || !art.Keys.Any(t => IsFlat(t))) continue;
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "art", "code", "MANIFEST_MISSING",
                        "reason", "this pack ships skill / sub-profession icons, but data/assets.json is missing — run `npm run assets` so the client has an icon table to extend"));
                }
                return;
            }
            var next = Copy((Dictionary<string, object>)Get(data, "assets"));
            var merged = new HashSet<string>(StringComparer.Ordinal);
            foreach (var table in tables)
            {
                var target = Get(Shape(table), "target") as List<object> ?? new List<object> { table };
                var ownMap = target.Count == 1 && Equals(target[0], table);
                if (ownMap && !IsPlainObj(Get(next, (string)target[0])))
                {
                    foreach (var pack in list)
                    {
                        if (!(Get(pack, "art") is Dictionary<string, object> art) || !art.ContainsKey(table)) continue;
                        Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "art." + table, "code", "MANIFEST_MISSING",
                            "reason", "this pack ships art." + table + " icons, but data/assets.json has no \"" + target[0] + "\" map — run `npm run assets` so the client has a table to extend"));
                    }
                    continue;
                }
                var chain = new List<(Dictionary<string, object> owner, string key, Dictionary<string, object> value)>();
                Dictionary<string, object> cur = next;
                foreach (var segObj in target)
                {
                    var seg = (string)segObj;
                    var inner = IsPlainObj(Get(cur, seg)) ? Copy((Dictionary<string, object>)Get(cur, seg))
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    chain.Add((cur, seg, inner));
                    cur = inner;
                }
                foreach (var kv in (Dictionary<string, object>)index[table]) cur[kv.Key] = kv.Value;
                for (int i = chain.Count - 1; i >= 0; i--) chain[i].owner[chain[i].key] = chain[i].value;
                merged.Add(table);
            }
            data["assets"] = next;
            report["flatArt"] = ArtClaimCounts(claimed, t => merged.Contains(t));
        }

        // ---- 时装 / 形态 / 静态相位 ----

        static void MergeWorkshopSkins(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var list = SortedPacks(packsObj);
            var withSkins = list.Where(p => Get(p, "skins") is List<object> sl && sl.Count > 0).ToList();
            if (withSkins.Count == 0) return;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withSkins)
                {
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "skins", "code", "MANIFEST_MISSING",
                        "reason", "this pack declares 时装 (skins), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend"));
                }
                return;
            }
            var charsShape = Shape("chars");
            var sfxShape = Shape("sfxUnits");
            var byChar = new Dictionary<string, object>(StringComparer.Ordinal);
            var entriesByPack = new Dictionary<string, object>(StringComparer.Ordinal);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in withSkins)
            {
                var packId = JsStr(Get(pack, "id"));
                Func<object, object> toUrl = rel => WorkshopExtras.WorkshopAssetUrl(packId, rel);
                foreach (var skinObj in (List<object>)Get(pack, "skins"))
                {
                    if (!(skinObj is Dictionary<string, object> skin)) continue;
                    var charId = JsStr(Get(skin, "charId"));
                    var skinId = JsStr(Get(skin, "id"));
                    var key = charId + "|" + skinId;
                    if (claimed.TryGetValue(key, out var holder))
                    {
                        Err(report, KitShared.M("pack", Get(pack, "id"), "file", "skins", "id", key,
                            "code", "SKIN_COLLISION", "definedBy", holder,
                            "reason", "another pack (" + holder + ") already ships the outfit \"" + skinId + "\" for \"" + charId + "\"; keep only one"));
                        continue;
                    }
                    claimed[key] = packId;
                    entriesByPack[packId] = (entriesByPack.TryGetValue(packId, out var nObj) ? (double)nObj : 0) + 1;
                    var art = IsPlainObj(Get(skin, "art")) ? WorkshopArt.ArtEntryUrls(Get(skin, "art"), charsShape, toUrl) : null;
                    Dictionary<string, object> voices = null;
                    if (IsPlainObj(Get(skin, "voices")))
                    {
                        voices = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var v in (Dictionary<string, object>)Get(skin, "voices"))
                            voices[v.Key] = (v.Value as List<object> ?? new List<object>()).Select(toUrl).ToList();
                    }
                    var sfx = IsPlainObj(Get(skin, "sfx")) ? WorkshopArt.ArtEntryUrls(Get(skin, "sfx"), sfxShape, toUrl) : null;
                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pack"] = Get(pack, "id"), ["id"] = Get(skin, "id"), ["name"] = Get(skin, "name"),
                    };
                    if (skin.ContainsKey("series")) entry["series"] = skin["series"];
                    if (skin.ContainsKey("desc")) entry["desc"] = skin["desc"];
                    if (art != null && art.Count > 0) entry["art"] = art;
                    if (voices != null) entry["voices"] = voices;
                    if (sfx != null && sfx.Count > 0) entry["sfx"] = sfx;
                    if (!(byChar.TryGetValue(charId, out var arrObj)) || !(arrObj is List<object>))
                    {
                        arrObj = new List<object>();
                        byChar[charId] = arrObj;
                    }
                    ((List<object>)arrObj).Add(entry);
                }
            }
            if (byChar.Count == 0) return;
            foreach (var arr in byChar.Values.OfType<List<object>>())
            {
                arr.Sort((a, b) =>
                {
                    var pa = JsStr(Get(a, "pack")); var pb = JsStr(Get(b, "pack"));
                    if (string.CompareOrdinal(pa, pb) != 0) return string.CompareOrdinal(pa, pb);
                    return string.CompareOrdinal(JsStr(Get(a, "id")), JsStr(Get(b, "id")));
                });
            }
            var prevSkins = Get(assets, "skins") is Dictionary<string, object> ps ? ps : new Dictionary<string, object>(StringComparer.Ordinal);
            var next = Copy(prevSkins);
            foreach (var kv in byChar)
            {
                var arr = new List<object>();
                if (prevSkins.TryGetValue(kv.Key, out var prevArr) && prevArr is List<object> pl) arr.AddRange(pl);
                arr.AddRange((List<object>)kv.Value);
                next[kv.Key] = arr;
            }
            data["assets"] = Spread(assets, KitShared.M("skins", next));
            var skins = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in byChar) skins[kv.Key] = (double)((List<object>)kv.Value).Count;
            report["skins"] = skins;
            var skinsByPack = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in entriesByPack) if (Json.Truthy(kv.Value)) skinsByPack[kv.Key] = kv.Value;
            report["skinsByPack"] = skinsByPack;
        }

        static void MergeWorkshopForms(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var list = SortedPacks(packsObj);
            var withForms = list.Where(p => IsPlainObj(Get(p, "forms")) && ((Dictionary<string, object>)Get(p, "forms")).Count > 0).ToList();
            if (withForms.Count == 0) return;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withForms)
                {
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "forms", "code", "MANIFEST_MISSING",
                        "reason", "this pack declares forms (clip sets), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend"));
                }
                return;
            }
            var bySpine = new Dictionary<string, object>(StringComparer.Ordinal);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            var byPack = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pack in withForms)
            {
                var packId = JsStr(Get(pack, "id"));
                foreach (var tableKv in (Dictionary<string, object>)Get(pack, "forms"))
                {
                    if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                    foreach (var idKv in entries)
                    {
                        if (!(idKv.Value is Dictionary<string, object> forms)) continue;
                        foreach (var kindKv in forms)
                        {
                            var key = idKv.Key + "|" + kindKv.Key;
                            if (claimed.TryGetValue(key, out var holder))
                            {
                                Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets",
                                    "id", "forms." + tableKv.Key + "." + idKv.Key + "." + kindKv.Key,
                                    "code", "FORM_COLLISION", "definedBy", holder,
                                    "reason", "another pack (" + holder + ") already adds the form \"" + kindKv.Key + "\" on spine \"" + idKv.Key
                                        + "\"; the pack with the smaller id keeps it — rename the form, or let \"" + holder + "\" drop it"));
                                continue;
                            }
                            claimed[key] = packId;
                            if (!(bySpine.TryGetValue(idKv.Key, out var bucketObj)) || !(bucketObj is Dictionary<string, object>))
                            {
                                bucketObj = new Dictionary<string, object>(StringComparer.Ordinal);
                                bySpine[idKv.Key] = bucketObj;
                            }
                            ((Dictionary<string, object>)bucketObj)[kindKv.Key] = KitShared.M("pack", Get(pack, "id"), "form", kindKv.Value);
                            if (!(byPack.TryGetValue(packId, out var arrObj)) || !(arrObj is List<object>))
                            {
                                arrObj = new List<object>();
                                byPack[packId] = arrObj;
                            }
                            ((List<object>)arrObj).Add("forms." + tableKv.Key + "." + idKv.Key + "." + kindKv.Key);
                        }
                    }
                }
            }
            if (bySpine.Count == 0) return;
            var prev = Get(assets, "modForms") is Dictionary<string, object> pm ? pm : new Dictionary<string, object>(StringComparer.Ordinal);
            var next = Copy(prev);
            foreach (var kv in bySpine)
                next[kv.Key] = Spread(IsPlainObj(Get(prev, kv.Key)) ? (Dictionary<string, object>)Get(prev, kv.Key) : new Dictionary<string, object>(StringComparer.Ordinal),
                    (Dictionary<string, object>)kv.Value);
            data["assets"] = Spread(assets, KitShared.M("modForms", next));
            foreach (var arr in byPack.Values.OfType<List<object>>()) arr.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            report["forms"] = byPack;
        }

        static void MergeWorkshopFx(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var list = SortedPacks(packsObj);
            var withPhases = list.Where(p => IsPlainObj(Get(p, "fx"))
                && Get(Get(p, "fx"), "silentPhases") is List<object> sp && sp.Count > 0).ToList();
            if (withPhases.Count == 0) return;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withPhases)
                {
                    Err(report, KitShared.M("pack", Get(pack, "id"), "file", "assets", "id", "fx", "code", "MANIFEST_MISSING",
                        "reason", "this pack declares fx.silentPhases, but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend"));
                }
                return;
            }
            var prev = Get(assets, "silentPhases") as List<object> ?? new List<object>();
            var merged = new List<object>(prev);
            var byPack = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pack in withPhases)
            {
                var packId = JsStr(Get(pack, "id"));
                foreach (var kind in (List<object>)Get(Get(pack, "fx"), "silentPhases"))
                {
                    if (!merged.Contains(kind)) merged.Add(kind);
                    if (!(byPack.TryGetValue(packId, out var arrObj)) || !(arrObj is List<object>))
                    {
                        arrObj = new List<object>();
                        byPack[packId] = arrObj;
                    }
                    ((List<object>)arrObj).Add(kind);
                }
            }
            merged.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            foreach (var arr in byPack.Values.OfType<List<object>>()) arr.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            data["assets"] = Spread(assets, KitShared.M("silentPhases", merged));
            report["silentPhases"] = byPack;
        }

        // ---- 助战池 / 自选池 ----

        static void MergeWorkshopSupport(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var parsed = WorkshopSupport.WorkshopSupportEntries(data, packsObj);
            var errors = parsed["errors"] as List<object> ?? new List<object>();
            foreach (var e in errors)
            {
                Err(report, KitShared.M("pack", Get(e, "pack"), "file", "support", "id", Get(e, "id"),
                    "code", Get(e, "code"), "reason", Get(e, "reason")));
            }
            var entries = parsed["entries"] as List<object> ?? new List<object>();
            if (entries.Count == 0) return;
            var support = IsPlainObj(Get(data, "support")) ? (Dictionary<string, object>)Get(data, "support") : null;
            if (support == null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var e in entries)
                {
                    var pid = JsStr(Get(e, "pack"));
                    if (!seen.Add(pid)) continue;
                    Err(report, KitShared.M("pack", Get(e, "pack"), "file", "support", "id", Get(e, "id"), "code", "MANIFEST_MISSING",
                        "reason", "this pack declares 助战 operators, but data/support.json is missing — 助战 is off for this install"));
                }
                return;
            }
            if (Get(support, "workshop") is bool off && !off)
            {
                report["supportOff"] = true;
                return;
            }
            var pool = Get(support, "pool") is Dictionary<string, object> sp ? Copy(sp) : new Dictionary<string, object>(StringComparer.Ordinal);
            var added = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var e in entries)
            {
                var key = DataUtils.JsString(Get(e, "tier"));
                var list = Get(pool, key) is List<object> l ? new List<object>(l) : new List<object>();
                var id = Get(e, "id");
                if (!list.Contains(id)) list.Add(id);
                list.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
                pool[key] = list;
                var packId = JsStr(Get(e, "pack"));
                if (!(added.TryGetValue(packId, out var arrObj)) || !(arrObj is List<object>))
                {
                    arrObj = new List<object>();
                    added[packId] = arrObj;
                }
                ((List<object>)arrObj).Add(id);
            }
            data["support"] = Spread(support, KitShared.M("pool", pool));
            report["support"] = added;
        }

        static void MergeWorkshopOperators(Dictionary<string, object> data, object packsObj, Dictionary<string, object> report)
        {
            var parsed = WorkshopOperators.WorkshopOperatorEntries(data, packsObj);
            foreach (var e in parsed["errors"] as List<object> ?? new List<object>()) Err(report, (Dictionary<string, object>)e);
            var entries = parsed["entries"] as List<object> ?? new List<object>();
            if (entries.Count == 0) return;
            var backups = IsPlainObj(Get(data, "backups")) ? (Dictionary<string, object>)Get(data, "backups") : null;
            var diy = backups != null && IsPlainObj(Get(backups, "diy")) ? (Dictionary<string, object>)Get(backups, "diy") : null;
            if (diy == null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var e in entries)
                {
                    var pid = JsStr(Get(e, "pack"));
                    if (!seen.Add(pid)) continue;
                    Err(report, KitShared.M("pack", Get(e, "pack"), "file", "backups", "id", "diy", "code", "MANIFEST_MISSING",
                        "reason", "this pack declares 自选池 operators, but data/backups.json has no \"diy\" map — run `npm run build-data` so the 自选 pool has somewhere to publish to"));
                }
                return;
            }
            var pool = Get(diy, "ownedPool") is List<object> op ? new List<object>(op) : new List<object>();
            var operators = Get(diy, "operators") is Dictionary<string, object> od ? Copy(od) : new Dictionary<string, object>(StringComparer.Ordinal);
            var added = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var e in entries)
            {
                var id = Get(e, "id");
                if (!pool.Contains(id)) pool.Add(id);
                operators[JsStr(id)] = Get(e, "rec");
                var packId = JsStr(Get(e, "pack"));
                if (!(added.TryGetValue(packId, out var arrObj)) || !(arrObj is List<object>))
                {
                    arrObj = new List<object>();
                    added[packId] = arrObj;
                }
                ((List<object>)arrObj).Add(id);
            }
            foreach (var arr in added.Values.OfType<List<object>>()) arr.Sort((a, b) => string.CompareOrdinal(JsStr(a), JsStr(b)));
            data["backups"] = Spread(backups, KitShared.M("diy", Spread(diy, KitShared.M("ownedPool", pool, "operators", operators))));
            report["operators"] = added;
        }
    }
}
