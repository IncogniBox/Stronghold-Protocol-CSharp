// Stronghold.Server / OfferData.cs
//
// 逐行移植自原工程 server/plugins/offerData.js：交互窗口（PLUGIN API v2）的**引用检查**。发现时对着
// `getData()`（官方 + 工坊合并的数据）查一次，内容集构建时再对着**合成后**的房间快照查一次 —— 两处用同一个函数，
// 区别只在调用方传进来的 `official` / `composed`。
//
// 窗口只能引用三类记录：`item`（items、item_x）、`chess`（chess、chess_x）、`layers`（bonds、bond_x）。
// 允许的来源只有两种：官方数据里本来就有，或者这个插件自己在房间内容集里声明（`data.add` 权限 + 命名空间）。
// 静态授予不能把官方的 DIY 占位符绑到某位玩家的编队上，所以 `isDiy` 且没有 `diyFor` 的棋子一律报问题。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    internal static class OfferData
    {
        sealed class Ref
        {
            public string Table;
            public string Prefix;
        }

        static readonly Dictionary<string, Ref> Refs = new Dictionary<string, Ref>(StringComparer.Ordinal)
        {
            ["item"] = new Ref { Table = "items", Prefix = "item_x" },
            ["chess"] = new Ref { Table = "chess", Prefix = "chess_x" },
            ["layers"] = new Ref { Table = "bonds", Prefix = "bond_x" },
        };

        static readonly Regex CharPrefix = new Regex("^char_x_", RegexOptions.CultureInvariant);
        static readonly Regex ABEnd = new Regex("_[ab]$", RegexOptions.CultureInvariant);
        static readonly Regex AEnd = new Regex("_a$", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);

        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;

        /// <summary>`data[table]`（记录表），不是对象时按不存在处理（JS 的 `official[table] || {}`）。</summary>
        static Dictionary<string, object> Table(Dictionary<string, object> data, string table)
            => data != null && data.TryGetValue(table, out var v) ? v as Dictionary<string, object> : null;

        static bool HasOwn(Dictionary<string, object> map, object id)
        {
            if (map == null) return false;
            if (id is string s) return map.ContainsKey(s);
            return map.ContainsKey(DataUtils.JsString(id));
        }

        static Dictionary<string, object> RecordOf(Dictionary<string, object> data, string table, object id)
        {
            var map = Table(data, table);
            if (map == null) return null;
            string key = id is string s ? s : DataUtils.JsString(id);
            return map.TryGetValue(key, out var rec) ? rec as Dictionary<string, object> : null;
        }

        /// <summary>一个效果对象唯一的键（JS 的 `Object.keys(effect)[0]`）。</summary>
        static string FirstKey(Dictionary<string, object> effect)
            => effect == null || effect.Count == 0 ? null : effect.Keys.First();

        static IEnumerable<object> EffectsOf(Dictionary<string, object> offer)
        {
            if (offer.TryGetValue("apply", out var apply) && Json.Truthy(apply)) yield return apply;
            if (Get(offer, "cards") is List<object> cards)
                foreach (var cardRaw in cards)
                {
                    if (!(cardRaw is Dictionary<string, object> card)) continue;
                    if (card.TryGetValue("effect", out var effect) && Json.Truthy(effect)) yield return effect;
                }
        }

        /// <summary>
        /// `offerReferenceProblems(offers, manifest, documents, official = getData(), composed = null)`：
        /// 每个窗口的 `apply` 与每张牌的 `effect` 引用的记录必须可用。返回 `{ code, path, message }` 列表。
        /// </summary>
        public static List<object> OfferReferenceProblems(List<object> offers, Dictionary<string, object> manifest,
            Dictionary<string, object> documents, Dictionary<string, object> official,
            Dictionary<string, object> composed = null)
        {
            official ??= new Dictionary<string, object>(StringComparer.Ordinal);
            documents ??= new Dictionary<string, object>(StringComparer.Ordinal);
            var declared = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var r in Refs.Values) declared[r.Table] = new HashSet<string>(StringComparer.Ordinal);

            void Add(object tableObj, object idObj)
            {
                if (!(tableObj is string table) || !declared.TryGetValue(table, out var set)) return;
                if (idObj is string id) set.Add(id);
            }

            foreach (var part in new[] { "data", "operators" })
            {
                var partFiles = Get(Get(Get(manifest, "parts"), part), "files") as List<object> ?? new List<object>();
                foreach (var relRaw in partFiles)
                {
                    if (!(relRaw is string rel) || !documents.TryGetValue(rel, out var docRaw)) continue;
                    var doc = Obj(docRaw);
                    if (part == "data" && doc != null && Equals(Get(doc, "patch"), 1.0))
                    {
                        foreach (var opRaw in Get(doc, "ops") as List<object> ?? new List<object>())
                            if (opRaw is Dictionary<string, object> op && Equals(Get(op, "op"), "add"))
                                Add(Get(op, "file"), Get(op, "id"));
                        continue;
                    }
                    IEnumerable<object> records;
                    if (part == "data")
                        records = Get(doc, "entries") as List<object> ?? new List<object>();
                    else if (docRaw is List<object> list) records = list;
                    else records = new List<object> { docRaw };
                    foreach (var rRaw in records)
                    {
                        if (rRaw == null) continue;
                        var r = Obj(rRaw);
                        if (r != null && Equals(Get(r, "op"), 1.0))
                        {
                            // 紧凑干员记录：它声明的是这一对棋子（普通 / 精英），除非 `as: 'diy'`。
                            var chess = Obj(Get(r, "chess"));
                            string stem = Get(chess, "id") as string;
                            if (stem == null && Get(r, "charId") is string charId)
                                stem = CharPrefix.Replace(charId, "chess_x_");
                            var ids = Obj(Get(chess, "ids"));
                            string normal = Get(ids, "normal") as string
                                ?? (stem == null ? "undefined" : ABEnd.Replace(stem, "")) + "_a";
                            if (!Equals(Get(r, "as"), "diy"))
                            {
                                Add("chess", normal);
                                Add("chess", Get(ids, "elite") as string ?? AEnd.Replace(normal, "_b"));
                            }
                        }
                        else if (r != null) Add(Get(r, "file"), Get(r, "id"));
                    }
                }
            }

            var problems = new List<object>();
            var permissions = Get(manifest, "permissions") as List<object> ?? new List<object>();
            foreach (var offerRaw in offers ?? new List<object>())
            {
                var offer = Obj(offerRaw);
                if (offer == null) continue;
                foreach (var effectRaw in EffectsOf(offer))
                {
                    var effect = Obj(effectRaw);
                    if (effect == null) continue;
                    string kind = FirstKey(effect);
                    if (kind == null || !Refs.TryGetValue(kind, out var refs)) continue;
                    object id = kind == "layers"
                        ? Get(Obj(Get(effect, "layers")), "bond")
                        : effect[kind];
                    bool allowed = HasOwn(Table(official, refs.Table), id)
                        || (DataUtils.RecordId(id, Get(manifest, "id"), refs.Prefix)
                            && declared[refs.Table].Contains(id as string)
                            && permissions.Contains("data.add"));
                    var record = RecordOf(composed ?? official, refs.Table, id);
                    bool unresolved = kind == "chess" && record != null
                        && Json.Truthy(Get(record, "isDiy")) && !Json.Truthy(Get(record, "diyFor"));
                    if (!allowed || unresolved || (composed != null && !HasOwn(Table(composed, refs.Table), id)))
                        problems.Add(DataUtils.Problem("PLUGIN_OFFER_REFERENCE",
                            DataUtils.JsString(Get(offer, "rel")) + ".apply",
                            refs.Table + "." + DataUtils.JsString(id)
                            + " must exist in official data or this plugin's own room records and cannot be an unresolved DIY slot"));
                }
            }
            return problems;
        }
    }
}
