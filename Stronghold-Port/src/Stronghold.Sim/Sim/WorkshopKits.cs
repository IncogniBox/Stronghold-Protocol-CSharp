// Stronghold.Sim / WorkshopKits.cs
//
// 逐行移植自原工程 server/workshop.js `loadWorkshopKits(...)`（1309–1469）里**动态 import 之前**的全部判据：
//   * 哪些文件是 kit（顶层 `<id>.js`、不以 `_` 开头、是普通文件）；子目录与 `_` 前缀是辅助文件；
//   * 两个键空间（干员 / 召唤物）分开裁决：目标由「本包自己的记录 / 交进来的表 / 声明的 tokens: 覆盖」判出来，
//     同时落在两个空间里 ⇒ `KIT_TARGET_AMBIGUOUS`；
//   * 同空间撞车 ⇒ `KIT_ID_COLLISION`（小包 id 持有，报出持有者）；
//   * 没有目标 ⇒ `KIT_NO_TARGET`；覆盖别人的 / 官方的而没声明 ⇒ `KIT_OFFICIAL_OVERRIDE_UNDECLARED`；
//   * 源文件的 import 白名单复判（`KitImports`，与编辑器同一份裁决）⇒ `KIT_IMPORT`；
//   * `callBudget.max`（整数才算）随包记进 `Budgets`（只带 `kits/` 的包也要开账）。
// import 本身与 `modules` 的 URL 拼装由宿主完成（本层只给「接受哪些 kit、属于哪个空间、预算多少」）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class WorkshopKits
    {
        public sealed class KitPlan
        {
            public string Id;
            public string Pack;
            public string Name;
            public string Space;
            public object Budget;
        }

        public sealed class KitsResult
        {
            public List<KitPlan> Accepted = new List<KitPlan>();
            public List<object> Errors = new List<object>();
            public Dictionary<string, string> Owners = new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, string> TokenOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, object> Budgets = new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>`effectivePackCallBudget(pack)`：`callBudget.max` 是整数才是预算，否则 null。</summary>
        public static object EffectivePackCallBudget(Dictionary<string, object> pack)
        {
            var decl = Get(pack, "callBudget") as Dictionary<string, object>;
            object max = Get(decl, "max");
            return IsInteger(max) ? max : null;
        }

        public static KitsResult PlanKits(Dictionary<string, object> loaded, string defaultWorkshopDir,
            IWorkshopAssetsFs fs, HashSet<string> knownIds = null, HashSet<string> knownTokenIds = null)
        {
            var res = new KitsResult();
            var chessIds = knownIds;
            var tokenIds = knownTokenIds;
            bool IsChess(string id) => chessIds != null && chessIds.Contains(id);
            bool IsToken(string id) => tokenIds != null && tokenIds.Contains(id);
            bool IsAmbiguous(string id) => IsChess(id) && IsToken(id);

            var packs = loaded != null && loaded.TryGetValue("packs", out var pv) ? pv as List<object> : null;
            var ordered = new List<Dictionary<string, object>>();
            if (packs != null)
                foreach (var raw in packs)
                    if (raw is Dictionary<string, object> d) ordered.Add(d);
            ordered.Sort((a, b) => string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id"))));

            var chessKits = new HashSet<string>(StringComparer.Ordinal);
            var tokenKits = new HashSet<string>(StringComparer.Ordinal);

            foreach (var pack in ordered)
            {
                string packId = JsString(Get(pack, "id"));
                string dir = ResolveDir(pack, defaultWorkshopDir);
                string kitDir = dir + "/kits";
                if (fs == null || !fs.IsDirectory(kitDir)) continue;

                object budget = EffectivePackCallBudget(pack);
                if (budget != null && !res.Budgets.ContainsKey(packId)) res.Budgets[packId] = budget;

                var files = Get(pack, "files") as Dictionary<string, object>;
                var ownChess = KeysOf(Get(files, "chess"));
                var ownCharIds = KeysOf(Get(pack, "operators"));
                var ownTokens = KeysOf(Get(files, "tokens"));
                var declared = new HashSet<string>(StringComparer.Ordinal);
                if (Get(pack, "overrides") is List<object> ov)
                    foreach (var o in ov) if (o is string s) declared.Add(s);

                var names = fs.ListDirectory(kitDir) ?? new List<string>();
                names.Sort(StringComparer.Ordinal);
                foreach (var name in names)
                {
                    if (!name.EndsWith(".js", StringComparison.Ordinal) || name.StartsWith("_", StringComparison.Ordinal)) continue;
                    string file = kitDir + "/" + name;
                    if (!fs.IsFile(file)) continue;
                    string id = name.Substring(0, name.Length - 3);

                    string space = ownTokens.Contains(id) || (tokenIds != null && IsToken(id))
                        ? "token"
                        : (ownChess.Contains(id) || ownCharIds.Contains(id) || (chessIds != null && IsChess(id))
                            ? "chess"
                            : (declared.Contains("tokens:" + id) ? "token" : "chess"));
                    var ownerMap = space == "token" ? res.TokenOwners : res.Owners;
                    var spaceKits = space == "token" ? tokenKits : chessKits;

                    if (spaceKits.Contains(id))
                    {
                        ownerMap.TryGetValue(id, out var holder);
                        res.Errors.Add(Error(packId, id, "KIT_ID_COLLISION", holder,
                            "kit \"" + id + "\" is already defined by pack \"" + (holder ?? "undefined") +
                            "\" — two packs must not ship the same kit id; rename this file, or drop one of the two packs"));
                        continue;
                    }
                    if (IsAmbiguous(id))
                    {
                        res.Errors.Add(Error(packId, id, "KIT_TARGET_AMBIGUOUS", null,
                            "\"" + id + "\" is both a chess id and a summon's token id, so the loader cannot tell which one " +
                            "this kit is for — it would be installed as the operator kit and the token would silently keep " +
                            "its own behaviour; rename the record, or let the two spaces keep different ids"));
                        continue;
                    }
                    if ((chessIds != null || tokenIds != null)
                        && !IsChess(id) && !IsToken(id) && !ownChess.Contains(id) && !ownCharIds.Contains(id) && !ownTokens.Contains(id))
                    {
                        res.Errors.Add(Error(packId, id, "KIT_NO_TARGET", null,
                            "no chess record and no summon carries this id, so the kit would never be used"));
                        continue;
                    }
                    if (!ownChess.Contains(id) && !ownCharIds.Contains(id) && !ownTokens.Contains(id)
                        && !declared.Contains("chess:" + id) && !declared.Contains("tokens:" + id))
                    {
                        res.Errors.Add(Error(packId, id, "KIT_OFFICIAL_OVERRIDE_UNDECLARED", null,
                            (IsToken(id) ? "a summon" : "a chess record") + " carries this id but this pack does not own it — " +
                            "replacing another pack's or an official kit requires \"" +
                            (IsToken(id) ? "tokens" : "chess") + ":" + id + "\" in pack.json overrides"));
                        continue;
                    }

                    string source = fs.ReadText(file);
                    if (source == null)
                    {
                        res.Errors.Add(Error(packId, id, "KIT_IMPORT_FAILED", null, "import failed: ENOENT"));
                        continue;
                    }
                    var decls = KitImports.KitImportDeclarations(source);
                    var imports = KitImports.KitImportIssues(source, decls);
                    if (imports.Count > 0)
                    {
                        res.Errors.Add(Error(packId, id, imports[0].code, null, imports[0].reason));
                        continue;
                    }

                    spaceKits.Add(id);
                    ownerMap[id] = packId;
                    res.Accepted.Add(new KitPlan
                    {
                        Id = id, Pack = packId, Name = name, Space = space, Budget = budget,
                    });
                }
            }
            return res;
        }

        static Dictionary<string, object> Error(string pack, string id, string code, string definedBy, string reason)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack, ["id"] = id, ["code"] = code, ["reason"] = reason,
            };
            if (definedBy != null) d["definedBy"] = definedBy;
            return d;
        }

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static HashSet<string> KeysOf(object table)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (table is Dictionary<string, object> d)
                foreach (var k in d.Keys) set.Add(k);
            return set;
        }

        static string JsString(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Truncate(d) == d;

        static string ResolveDir(Dictionary<string, object> pack, string defaultWorkshopDir)
        {
            object dir = Get(pack, "dir");
            if (dir is string ds && ds.Length > 0) return Normalize(ds);
            return Normalize(Normalize(defaultWorkshopDir) + "/" + JsString(Get(pack, "id")));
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
