// Stronghold.Sim / OwnershipModel.cs
//
// 逐行移植自 public/js/ui/ownershipModel.js（含 shared/protocol.js 的 OWNERSHIP_LIMITS / checkNotOwned）：
// 干员持有（下掉 / 恢复）的纯逻辑。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class OwnershipModel
    {
        public const string OWNERSHIP_PREF = "ownership";
        public const double OWNERSHIP_VERSION = 2;
        public const string OWNERSHIP_EXPORT_KIND = "stronghold.ownership";
        public const double OWNERSHIP_IMPORT_MAX_BYTES = 64 * 1024;

        /// <summary>room.ownership.notOwned 的上限。</summary>
        public static readonly Dictionary<string, object> OWNERSHIP_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["notOwned"] = 160.0,
        };

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> UNSAFE_IDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "constructor", "prototype",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>`shared/protocol.js isId`：结构上合法的 id。</summary>
        static bool IsId(object v) => v is string s && ID_RE.IsMatch(s) && !UNSAFE_IDS.Contains(s);

        /// <summary>结构上合法、去重、排序的 id 列表（垃圾丢弃，最多 160）。</summary>
        public static List<object> CleanIds(object list)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in list as List<object> ?? new List<object>())
            {
                if (set.Count >= (double)OWNERSHIP_LIMITS["notOwned"]) break;
                if (id is string s && ID_RE.IsMatch(s) && !UNSAFE_IDS.Contains(s)) set.Add(s);
            }
            var outp = set.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
            return outp;
        }

        /// <summary>解析 v1 存档（`{v:1,notOwned}` 或旧裸数组；v2 不算 v1）。</summary>
        public static List<object> ParseStoredOwnership(object raw)
        {
            if (raw is List<object> list) return CleanIds(list);
            if (IsObj(raw) && !(Get(raw, "v") is double v && v == 2)) return CleanIds(Get(raw, "notOwned"));
            return new List<object>();
        }

        /// <summary>解析 v2 存档（`{v:2,notOwnedChars}`，按干员 charId）。</summary>
        public static List<object> ParseStoredOwnershipChars(object raw)
            => IsObj(raw) && Get(raw, "v") is double v && v == 2 ? CleanIds(Get(raw, "notOwnedChars")) : new List<object>();

        /// <summary>写进 localStorage 的形状（v2 charId；给了 notOwned 时附一份旧版可读的 chess id 副本）。</summary>
        public static Dictionary<string, object> ToStoredOwnership(object notOwnedChars, object notOwned = null)
        {
            var res = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = OWNERSHIP_VERSION, ["notOwnedChars"] = CleanIds(notOwnedChars),
            };
            if (notOwned is List<object>) res["notOwned"] = CleanIds(notOwned);
            return res;
        }

        /// <summary>v1 形状（chess id，只在 v1 存档等待迁移时写）。</summary>
        public static Dictionary<string, object> ToStoredOwnershipV1(object notOwned) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["v"] = 1.0, ["notOwned"] = CleanIds(notOwned),
        };


        /// <summary>把 charId 列表映射成当前数据的 chess id 视图（`map` 提供 toChess）。</summary>
        public static List<object> NotOwnedView(object chars, Func<string, string> toChess)
        {
            var outp = new List<object>();
            foreach (var c in chars as List<object> ?? new List<object>())
            {
                if (!(c is string cs)) continue;
                string chess = toChess == null ? null : toChess(cs);
                if (!string.IsNullOrEmpty(chess)) outp.Add(chess);
            }
            return CleanIds(outp);
        }

        /// <summary>按干员把一次视图编辑写回 charId 列表（只写改动：删掉的清干员，新增的加干员）。</summary>
        public static List<object> RebaseChars(object chars, object prev, object next, Func<string, string> charOf)
        {
            var outp = new HashSet<string>((chars as List<object> ?? new List<object>()).OfType<string>(), StringComparer.Ordinal);
            var keep = new HashSet<string>((next as List<object> ?? new List<object>()).OfType<string>(), StringComparer.Ordinal);
            var had = new HashSet<string>((prev as List<object> ?? new List<object>()).OfType<string>(), StringComparer.Ordinal);
            foreach (var id in had)
                if (!keep.Contains(id))
                {
                    string c = charOf == null ? null : charOf(id);
                    if (!string.IsNullOrEmpty(c)) outp.Remove(c);
                }
            foreach (var id in keep)
                if (!had.Contains(id))
                {
                    string c = charOf == null ? null : charOf(id);
                    if (!string.IsNullOrEmpty(c)) outp.Add(c);
                }
            return CleanIds(outp.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
        }

        /// <summary>按已加载数据保留可下掉的棋子（排序）。</summary>
        public static List<object> SanitizeNotOwned(object notOwned, Func<string, Dictionary<string, object>> getChess)
        {
            var res = CheckNotOwned(CleanIds(notOwned), getChess);
            return res.TryGetValue("notOwned", out var v) ? v as List<object> : new List<object>();
        }

        /// <summary>这个棋子是否被持有（base id 不在列表里）。</summary>
        public static bool IsOwned(List<object> notOwned, object chessId)
            => !(notOwned != null && notOwned.Any(x => Equals(x, chessId)));

        /// <summary>切换一个棋子（返回新的排序列表）。</summary>
        public static List<object> SetOwned(List<object> notOwned, object chessId, bool? owned = null)
        {
            bool want = owned ?? !IsOwned(notOwned, chessId);
            var set = new HashSet<string>(CleanIds(notOwned).Cast<string>(), StringComparer.Ordinal);
            if (want) set.Remove(chessId as string);
            else if (chessId is string s) set.Add(s);
            return set.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
        }

        // ---- roster -----------------------------------------------------------------------------------

        /// <summary>界面列出的棋子：本赛季商店里可下掉的普通棋子（按商店顺序）。</summary>
        public static List<object> OwnershipRoster(List<object> list)
        {
            var rows = (list ?? new List<object>())
                .Where(x => x is Dictionary<string, object> c
                    && StandIn.IsDroppableChess(c) && !Equals(Get(c, "visible"), false) && !Truthy(Get(c, "isHidden")))
                .Select(x => (Dictionary<string, object>)x).ToList();
            rows.Sort((a, b) =>
            {
                double ta = Get(a, "tier") is double d1 ? d1 : 0, tb = Get(b, "tier") is double d2 ? d2 : 0;
                int d = ta.CompareTo(tb);
                if (d != 0) return d;
                double sa = Get(a, "shopSortId") is double s1 ? s1 : 0, sb = Get(b, "shopSortId") is double s2 ? s2 : 0;
                d = sa.CompareTo(sb);
                if (d != 0) return d;
                return string.Compare(Str(Get(a, "chessId")), Str(Get(b, "chessId")), StringComparison.Ordinal);
            });
            return rows.Cast<object>().ToList();
        }

        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return v == null ? "null" : v.ToString();
        }

        /// <summary>按阶级分组的名单 [{ tier, list }]（阶级升序）。</summary>
        public static List<object> RosterByTier(List<object> roster)
        {
            var by = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var cRaw in roster ?? new List<object>())
            {
                var c = cRaw as Dictionary<string, object>;
                if (c == null) continue;
                var tier = Get(c, "tier");
                var key = Str(tier);
                if (!by.TryGetValue(key, out var l))
                {
                    l = new List<object>();
                    by[key] = l;
                    order.Add(key);
                }
                l.Add(c);
            }
            return order.Select(k => new { k, tier = by[k].Count > 0 ? Get((Dictionary<string, object>)by[k][0], "tier") : null })
                .OrderBy(x => x.tier is double d ? d : 0)
                .Select(x => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tier"] = x.tier, ["list"] = by[x.k],
                }).ToList();
        }

        /// <summary>补位记录的摘要（standInRecord 组合后取卡片字段）。</summary>
        public static Dictionary<string, object> StandInSummary(Dictionary<string, object> chess, Dictionary<string, object> backups)
        {
            Dictionary<string, object> rec;
            try { rec = StandIn.StandInRecord(chess, backups); } catch { rec = null; }
            if (rec == null) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["charId"] = Get(rec, "charId"),
                ["name"] = Get(rec, "name"),
                ["appellation"] = Truthy(Get(rec, "appellation")) ? Get(rec, "appellation") : "",
                ["profession"] = Get(rec, "profession"),
                ["subProfessionName"] = Truthy(Get(rec, "subProfessionName")) ? Get(rec, "subProfessionName") : "",
                ["rarity"] = Get(rec, "rarity"),
                ["skill"] = Get(rec, "skill"),
                ["record"] = rec,
            };
        }

        /// <summary>名单里被标为未持有的数量（退役 / 未知 id 不算）。</summary>
        public static double NotOwnedCount(List<object> notOwned, List<object> roster)
        {
            var ids = new HashSet<object>(notOwned ?? new List<object>());
            double n = 0;
            foreach (var cRaw in roster ?? new List<object>())
            {
                var c = cRaw as Dictionary<string, object>;
                if (c != null && ids.Contains(Get(c, "chessId"))) n++;
            }
            return n;
        }

        // ---- 导出 / 导入 ---------------------------------------------------------------------------------

        /// <summary>可导出的负载（v2：按干员 charId）。</summary>
        public static Dictionary<string, object> ExportOwnership(object notOwnedChars, double? now = null)
        {
            var list = CleanIds(notOwnedChars);
            double ms = now.HasValue && !double.IsNaN(now.Value) && !double.IsInfinity(now.Value)
                ? now.Value : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var iso = DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime
                .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = OWNERSHIP_EXPORT_KIND,
                ["v"] = OWNERSHIP_VERSION,
                ["exportedAt"] = iso,
                ["count"] = (double)list.Count,
                ["notOwnedChars"] = list,
            };
        }

        /// <summary>exportOwnership 的 2 空格美化 JSON。</summary>
        public static string SerializeOwnership(object notOwnedChars, double? now = null)
        {
            var sb = new StringBuilder();
            Pretty(sb, ExportOwnership(notOwnedChars, now), 0);
            return sb.ToString();
        }

        static void Pretty(StringBuilder sb, object v, int indent)
        {
            if (v is Dictionary<string, object> d)
            {
                if (d.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                int i = 0;
                foreach (var kv in d)
                {
                    sb.Append(' ', (indent + 1) * 2).Append(Quote(kv.Key)).Append(": ");
                    Pretty(sb, kv.Value, indent + 1);
                    if (++i < d.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(' ', indent * 2).Append('}');
                return;
            }
            if (v is List<object> l)
            {
                if (l.Count == 0) { sb.Append("[]"); return; }
                sb.Append("[\n");
                for (int i = 0; i < l.Count; i++)
                {
                    sb.Append(' ', (indent + 1) * 2);
                    Pretty(sb, l[i], indent + 1);
                    if (i + 1 < l.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(' ', indent * 2).Append(']');
                return;
            }
            if (v is string s) { sb.Append(Quote(s)); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is double dd) { sb.Append(GameLogicShared.JsNum(dd)); return; }
            sb.Append("null");
        }

        static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        /// <summary>解析导入内容（信封 / 存档 / 裸数组 / 它们的文本）。</summary>
        public static Dictionary<string, object> ParseOwnershipImport(object input)
        {
            object raw = input;
            if (raw is string str)
            {
                if (str.Length > OWNERSHIP_IMPORT_MAX_BYTES) return Err("内容过长，无法导入");
                var text = str.Trim();
                if (text.Length == 0) return Err("没有可导入的内容");
                try { raw = Json.Parse(text); }
                catch { return Err("无法识别的内容"); }
            }
            if (raw is List<object> l) return Ok(l);
            if (!IsObj(raw)) return Err("无法识别的格式");
            var d = (Dictionary<string, object>)raw;
            double? ver = Get(d, "v") is double vd && !double.IsNaN(vd) && !double.IsInfinity(vd) && Math.Floor(vd) == vd
                ? vd : (double?)null;
            if (ver.HasValue && ver.Value > OWNERSHIP_VERSION)
                return Err("这份数据来自更新的版本（v" + GameLogicShared.JsNum(ver.Value) + "），请先更新游戏");
            var kind = Get(d, "kind") as string;
            if (kind != null && kind != OWNERSHIP_EXPORT_KIND) return Err("这不是干员持有的数据");
            if (ver.HasValue && ver.Value == 2)
            {
                if (!(Get(d, "notOwnedChars") is List<object> nc)) return Err("里面没有干员持有的数据");
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = true, ["notOwnedChars"] = CleanIds(nc),
                };
            }
            if (!(Get(d, "notOwned") is List<object> no)) return Err("里面没有干员持有的数据");
            return Ok(no);
        }

        static Dictionary<string, object> Ok(List<object> list) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ok"] = true, ["notOwned"] = CleanIds(list),
        };

        static Dictionary<string, object> Err(string error) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ok"] = false, ["error"] = error,
        };

        // ---- shared/protocol.js ----------------------------------------------------------------------

        /// <summary>room.ownership.notOwned 的结构检查。</summary>
        public static bool IsNotOwnedList(object v)
            => v is List<object> l && l.Count <= (double)OWNERSHIP_LIMITS["notOwned"]
               && l.All(id => IsId(id));

        /// <summary>按数据做语义检查：只留可下掉的棋子，去重排序。</summary>
        public static Dictionary<string, object> CheckNotOwned(object list, Func<string, Dictionary<string, object>> getChess)
        {
            if (!IsNotOwnedList(list))
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["error"] = "BAD_MSG", ["detail"] = "bad notOwned list",
                };
            var keep = new HashSet<string>(StringComparer.Ordinal);
            foreach (var idRaw in (List<object>)list)
            {
                var id = idRaw as string;
                var c = getChess != null && id != null ? getChess(id) : null;
                if (c != null && Equals(Get(c, "chessId"), id) && StandIn.IsDroppableChess(c)) keep.Add(id);
            }
            var outp = keep.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true, ["notOwned"] = outp, ["dropped"] = (double)(((List<object>)list).Count - outp.Count),
            };
        }
    }
}
