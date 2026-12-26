// Stronghold.Sim / LoadoutModel.cs
//
// 逐行移植自 public/js/ui/loadoutModel.js（干员调配页的纯逻辑；含 shared/protocol.js 的 loadoutOptions /
// checkLoadout / checkLoadoutOps / resolveLoadout / LOADOUT_LIMITS，以及 shared/potential.js 的潜能/练度判定）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class LoadoutModel
    {
        public const string MODULE_NONE = "none";
        public const string LOADOUT_PREF = "loadout";
        public const double LOADOUT_VERSION = 2;
        public const string LOADOUT_EXPORT_KIND = "stronghold.loadout";
        public const double LOADOUT_IMPORT_MAX_BYTES = 256 * 1024;

        /// <summary>房间消息的结构上限。</summary>
        public static readonly Dictionary<string, object> LOADOUT_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["entries"] = 160.0, ["skillIndex"] = 9.0, ["ops"] = 256.0,
        };

        public static readonly List<object> PROF_ORDER = new List<object>
        {
            "PIONEER", "WARRIOR", "TANK", "SNIPER", "CASTER", "MEDIC", "SUPPORT", "SPECIAL",
        };

        public static readonly Dictionary<string, object> PROF_NAME = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PIONEER"] = "先锋", ["WARRIOR"] = "近卫", ["TANK"] = "重装", ["SNIPER"] = "狙击",
            ["CASTER"] = "术师", ["MEDIC"] = "医疗", ["SUPPORT"] = "辅助", ["SPECIAL"] = "特种",
        };

        public static readonly Dictionary<string, object> SP_TYPE = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["INCREASE_WITH_TIME"] = "自动回复", ["INCREASE_WHEN_ATTACK"] = "攻击回复",
            ["INCREASE_WHEN_TAKEN_DAMAGE"] = "受击回复", ["ON_DEPLOY"] = "被动", ["8"] = "被动",
        };

        static List<object> Pair(string label, string unit) => new List<object> { label, unit };

        /// <summary>模组属性键 → [标签, 单位]。</summary>
        public static readonly Dictionary<string, object> ATTR_LABEL = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["maxHp"] = Pair("生命上限", ""), ["max_hp"] = Pair("生命上限", ""),
            ["atk"] = Pair("攻击力", ""), ["def"] = Pair("防御力", ""), ["res"] = Pair("法术抗性", ""),
            ["magic_resistance"] = Pair("法术抗性", ""), ["aspd"] = Pair("攻击速度", ""),
            ["attack_speed"] = Pair("攻击速度", ""), ["cost"] = Pair("部署费用", ""),
            ["blockCnt"] = Pair("阻挡数", ""), ["block_cnt"] = Pair("阻挡数", ""),
            ["respawnTime"] = Pair("再部署时间", "秒"), ["respawn_time"] = Pair("再部署时间", "秒"),
            ["baseAttackTime"] = Pair("攻击间隔", "秒"), ["base_attack_time"] = Pair("攻击间隔", "秒"),
            ["moveSpeed"] = Pair("移动速度", ""), ["hpRecoveryPerSec"] = Pair("每秒回复", ""),
        };

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> UNSAFE_IDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "constructor", "prototype",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static Dictionary<string, object> D(object v) => v as Dictionary<string, object>;
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static bool Truthy(object v) => Json.Truthy(v);
        static bool Own(IDictionary<string, object> o, string k) => o != null && o.ContainsKey(k);

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool IsId(object v) => v is string s && ID_RE.IsMatch(s) && !UNSAFE_IDS.Contains(s);

        static bool IsPotentialObj(object v) => v is double d && Potential.IsPotential(d);
        static bool IsCultivateObj(object v) => v is double d && Potential.IsCultivate(d);

        const double POTENTIAL_DEFAULT = Potential.POTENTIAL_DEFAULT;
        const double CULTIVATE_DEFAULT = Potential.CULTIVATE_DEFAULT;

        /// <summary>JS 的 String(number)。</summary>
        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        static string KeyOf(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return null;
        }

        /// <summary>JS 模板串里 `${dict[key]}`：缺键 → "undefined"。</summary>
        static string JsVal(Dictionary<string, object> d, string k)
            => d != null && d.ContainsKey(k) ? JsStr(d[k]) : "undefined";

        /// <summary>shared/i18n.js 的 t(msgid)（缺省语言下 msgid 即文案）。</summary>
        public static string T(string msgid) => msgid ?? "";

        /// <summary>t(msgid, params)：`{key}` 用 params 的值替换。</summary>
        public static string T(string msgid, Dictionary<string, object> prms)
        {
            var s = msgid ?? "";
            if (prms == null || !s.Contains("{")) return s;
            foreach (var kv in prms)
                s = s.Replace("{" + kv.Key + "}", JsStr(kv.Value));
            return s;
        }

        // ---- 存储 ------------------------------------------------------------------------------------

        /// <summary>解析存档配置（垃圾 → {}）。</summary>
        public static Dictionary<string, object> ParseStored(object raw)
        {
            object src = IsObj(raw) && IsObj(Get(raw, "entries")) ? Get(raw, "entries")
                : IsObj(raw) && Get(raw, "v") == null ? raw : null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(src)) return outp;
            foreach (var kv in (Dictionary<string, object>)src)
            {
                if (outp.Count >= (double)LOADOUT_LIMITS["entries"]) break;
                if (UNSAFE_IDS.Contains(kv.Key) || !ID_RE.IsMatch(kv.Key) || !IsObj(kv.Value)) continue;
                var e = (Dictionary<string, object>)kv.Value;
                var x = new Dictionary<string, object>(StringComparer.Ordinal);
                if (IsInt(Get(e, "skill")) && (double)Get(e, "skill") >= 0 && (double)Get(e, "skill") <= (double)LOADOUT_LIMITS["skillIndex"])
                    x["skill"] = Get(e, "skill");
                if (Get(e, "module") is string ms && ID_RE.IsMatch(ms) && !UNSAFE_IDS.Contains(ms)) x["module"] = ms;
                if (x.Count > 0) outp[kv.Key] = x;
            }
            return outp;
        }

        /// <summary>解析存档的潜能 / 练度（垃圾 → {}；缺省值丢掉）。</summary>
        public static Dictionary<string, object> ParseStoredOps(object raw)
        {
            object src = IsObj(raw) && IsObj(Get(raw, "ops")) ? Get(raw, "ops") : null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(src)) return outp;
            foreach (var kv in (Dictionary<string, object>)src)
            {
                if (outp.Count >= (double)LOADOUT_LIMITS["ops"]) break;
                if (UNSAFE_IDS.Contains(kv.Key) || !ID_RE.IsMatch(kv.Key) || !IsObj(kv.Value)) continue;
                var e = (Dictionary<string, object>)kv.Value;
                var x = new Dictionary<string, object>(StringComparer.Ordinal);
                if (IsPotentialObj(Get(e, "potential")) && (double)Get(e, "potential") != POTENTIAL_DEFAULT) x["potential"] = Get(e, "potential");
                if (IsCultivateObj(Get(e, "cultivate")) && (double)Get(e, "cultivate") != CULTIVATE_DEFAULT) x["cultivate"] = Get(e, "cultivate");
                if (x.Count > 0) outp[kv.Key] = x;
            }
            return outp;
        }

        /// <summary>解析按干员的选择（v2：`{ v: 2, byChar, ops }`）。</summary>
        public static Dictionary<string, object> ParseStoredByChar(object raw)
            => IsObj(raw) && Get(raw, "v") is double v && v == 2 && IsObj(Get(raw, "byChar"))
                ? ParseStored(M("entries", Get(raw, "byChar"))) : new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>写进 localStorage 的形状（v2：byChar；给了 entries 时附一份旧版可读副本）。</summary>
        public static Dictionary<string, object> ToStored(object byChar, object ops = null, object entries = null)
        {
            var res = M("v", LOADOUT_VERSION, "byChar", byChar ?? new Dictionary<string, object>(StringComparer.Ordinal),
                "ops", ops ?? new Dictionary<string, object>(StringComparer.Ordinal));
            if (IsObj(entries)) res["entries"] = entries;
            return res;
        }

        /// <summary>v1 形状（chess id，只在 v1 存档等待迁移时写）。</summary>
        public static Dictionary<string, object> ToStoredV1(object entries, object ops = null)
            => M("v", 1.0, "entries", entries ?? new Dictionary<string, object>(StringComparer.Ordinal),
                "ops", ops ?? new Dictionary<string, object>(StringComparer.Ordinal));

        /// <summary>`charKeyMap`：chess id ↔ charId（每个干员的 loadout 槽优先）。</summary>
        public static (Dictionary<string, string> toChar, Dictionary<string, string> toChess) CharKeyMap(List<object> list)
        {
            var normal = (list ?? new List<object>()).OfType<Dictionary<string, object>>()
                .Where(c => !Truthy(Get(c, "isGolden")) && !Truthy(Get(c, "isDiy"))
                    && Get(c, "chessId") is string && Get(c, "charId") is string cs && cs.Length > 0
                    && (Get(c, "baseId") == null || Equals(Get(c, "baseId"), Get(c, "chessId"))))
                .ToList();
            var toChar = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var c in normal) toChar[(string)Get(c, "chessId")] = (string)Get(c, "charId");
            var toChess = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var c in normal.Where(IsLoadoutSlot).Concat(normal.Where(c => !IsLoadoutSlot(c))))
                if (!toChess.ContainsKey((string)Get(c, "charId"))) toChess[(string)Get(c, "charId")] = (string)Get(c, "chessId");
            return (toChar, toChess);
        }

        /// <summary>`entriesToChar`：chess id 选择 → charId（同一干员时 loadout 槽胜出）。</summary>
        public static Dictionary<string, object> EntriesToChar(object entries, Func<string, string> charOf, Func<string, bool> isSlot = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(entries)) return outp;
            var ids = ((Dictionary<string, object>)entries).Keys.ToList();
            ids.Sort((a, b) => (isSlot != null && isSlot(b) ? 1 : 0) - (isSlot != null && isSlot(a) ? 1 : 0));
            foreach (var id in ids)
            {
                string charId = charOf == null ? null : charOf(id);
                if (string.IsNullOrEmpty(charId) || UNSAFE_IDS.Contains(charId) || outp.ContainsKey(charId)) continue;
                if (IsObj(Get(entries, id))) outp[charId] = new Dictionary<string, object>((Dictionary<string, object>)Get(entries, id), StringComparer.Ordinal);
            }
            return outp;
        }

        /// <summary>`entriesView`：按 charId 的选择 → 当前数据的 chess id 视图。</summary>
        public static Dictionary<string, object> EntriesView(object byChar, Dictionary<string, string> toChess)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(byChar is Dictionary<string, object> d)) return outp;
            foreach (var kv in d)
            {
                if (toChess != null && toChess.TryGetValue(kv.Key, out var id) && IsObj(kv.Value))
                    outp[id] = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal);
            }
            return outp;
        }

        /// <summary>`rebaseByChar`：把一次视图编辑写回 charId 选择（只写改动）。</summary>
        public static Dictionary<string, object> RebaseByChar(object byChar, object prev, object next, Func<string, string> charOf)
        {
            var outp = new Dictionary<string, object>(byChar as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal);
            var before = prev as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var after = next as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in before.Keys)
                if (!after.ContainsKey(id))
                {
                    string c = charOf == null ? null : charOf(id);
                    if (!string.IsNullOrEmpty(c)) outp.Remove(c);
                }
            foreach (var kv in after)
            {
                if (before.ContainsKey(kv.Key) && RecordDiff.Stringify(before[kv.Key]) == RecordDiff.Stringify(kv.Value)) continue;
                string c = charOf == null ? null : charOf(kv.Key);
                if (!string.IsNullOrEmpty(c) && !UNSAFE_IDS.Contains(c) && IsObj(kv.Value))
                    outp[c] = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal);
            }
            return outp;
        }

        // ---- 潜能 / 练度 -----------------------------------------------------------------------------

        /// <summary>某干员生效的潜能 / 练度（缺省值补齐）。</summary>
        public static Dictionary<string, object> OpsOf(object ops, string charId)
        {
            var e = !string.IsNullOrEmpty(charId) && IsObj(ops) && ((Dictionary<string, object>)ops).ContainsKey(charId)
                && IsObj(Get(ops, charId)) ? Get(ops, charId) : null;
            object potential = e != null && IsPotentialObj(Get(e, "potential")) ? Get(e, "potential") : POTENTIAL_DEFAULT;
            object cultivate = e != null && IsCultivateObj(Get(e, "cultivate")) ? Get(e, "cultivate") : CULTIVATE_DEFAULT;
            return M("potential", potential, "cultivate", cultivate,
                "changed", (double)potential != POTENTIAL_DEFAULT || (double)cultivate != CULTIVATE_DEFAULT);
        }

        /// <summary>设置某干员的一部分潜能 / 练度；等于缺省值的条目被删掉。</summary>
        public static Dictionary<string, object> SetOps(object ops, string charId, object patch)
        {
            if (string.IsNullOrEmpty(charId)) return ops as Dictionary<string, object>;
            var cur = OpsOf(ops, charId);
            object potential = patch != null && IsPotentialObj(Get(patch, "potential")) ? Get(patch, "potential") : cur["potential"];
            object cultivate = patch != null && IsCultivateObj(Get(patch, "cultivate")) ? Get(patch, "cultivate") : cur["cultivate"];
            var outp = new Dictionary<string, object>(IsObj(ops) ? (Dictionary<string, object>)ops : new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal);
            outp.Remove(charId);
            var e = new Dictionary<string, object>(StringComparer.Ordinal);
            if ((double)potential != POTENTIAL_DEFAULT) e["potential"] = potential;
            if ((double)cultivate != CULTIVATE_DEFAULT) e["cultivate"] = cultivate;
            if (e.Count > 0) outp[charId] = e;
            return outp;
        }

        /// <summary>恢复某干员的潜能 / 练度。</summary>
        public static Dictionary<string, object> ResetOps(object ops, string charId)
        {
            if (!IsObj(ops) || !((Dictionary<string, object>)ops).ContainsKey(charId)) return ops as Dictionary<string, object>;
            var outp = new Dictionary<string, object>((Dictionary<string, object>)ops, StringComparer.Ordinal);
            outp.Remove(charId);
            return outp;
        }

        /// <summary>要发送的 ops：服务器会留的干员、缺省值丢掉、不改数值的潜能省略。</summary>
        public static Dictionary<string, object> SanitizeOps(object ops, Func<string, bool> isOperator,
            Func<string, bool> changesWithPotential = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(ops)) return outp;
            foreach (var kv in (Dictionary<string, object>)ops)
            {
                if (outp.Count >= (double)LOADOUT_LIMITS["ops"]) break;
                var e = kv.Value as Dictionary<string, object>;
                var one = new Dictionary<string, object>(StringComparer.Ordinal);
                if (IsPotentialObj(Get(e, "potential"))) one["potential"] = Get(e, "potential");
                if (IsCultivateObj(Get(e, "cultivate"))) one["cultivate"] = Get(e, "cultivate");
                if (one.TryGetValue("potential", out var po) && (double)po != POTENTIAL_DEFAULT
                    && changesWithPotential != null && changesWithPotential(kv.Key) == false)
                    one.Remove("potential");
                if (one.Count == 0) continue;
                var res = CheckLoadoutOps(new Dictionary<string, object>(StringComparer.Ordinal) { [kv.Key] = one },
                    isOperator, changesWithPotential);
                if (Truthy(Get(res, "ok")) && Get(Get(res, "ops"), kv.Key) is Dictionary<string, object> kept)
                {
                    var x = new Dictionary<string, object>(StringComparer.Ordinal);
                    if ((double)Get(kept, "potential") != POTENTIAL_DEFAULT) x["potential"] = Get(kept, "potential");
                    if ((double)Get(kept, "cultivate") != CULTIVATE_DEFAULT) x["cultivate"] = Get(kept, "cultivate");
                    outp[kv.Key] = x;
                }
            }
            return outp;
        }

        // ---- 导出 / 导入 -----------------------------------------------------------------------------

        /// <summary>可导出的负载（v2：byChar）。</summary>
        public static Dictionary<string, object> ExportPayload(object byChar, double? now = null, object ops = null)
        {
            var clean = new Dictionary<string, object>(StringComparer.Ordinal);
            if (IsObj(byChar))
                foreach (var kv in (Dictionary<string, object>)byChar)
                    if (IsObj(kv.Value)) clean[kv.Key] = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal);
            var cleanOps = new Dictionary<string, object>(StringComparer.Ordinal);
            if (IsObj(ops))
                foreach (var kv in (Dictionary<string, object>)ops)
                    if (IsObj(kv.Value)) cleanOps[kv.Key] = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal);
            double ms = now.HasValue && !double.IsNaN(now.Value) && !double.IsInfinity(now.Value)
                ? now.Value : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var iso = DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime
                .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            return M("kind", LOADOUT_EXPORT_KIND, "v", LOADOUT_VERSION, "exportedAt", iso,
                "count", (double)clean.Count, "byChar", clean, "ops", cleanOps);
        }

        /// <summary>exportPayload 的 2 空格美化 JSON。</summary>
        public static string SerializeExport(object byChar, double? now = null, object ops = null)
        {
            var sb = new StringBuilder();
            Pretty(sb, ExportPayload(byChar, now, ops), 0);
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

        /// <summary>解析导入内容（信封 / 存档 / 裸表 / 它们的文本）。</summary>
        public static Dictionary<string, object> ParseImport(object input)
        {
            object raw = input;
            if (raw is string str)
            {
                if (str.Length > LOADOUT_IMPORT_MAX_BYTES) return Err(T("内容过长，无法导入"));
                var text = str.Trim();
                if (text.Length == 0) return Err(T("没有可导入的内容"));
                try { raw = Json.Parse(text); }
                catch { return Err(T("无法识别的内容")); }
            }
            if (!IsObj(raw)) return Err(T("无法识别的格式"));
            var d = (Dictionary<string, object>)raw;
            var vRaw = Get(d, "v");
            double? v = IsInt(vRaw) ? vRaw as double? : null;
            if (v.HasValue && v.Value > LOADOUT_VERSION)
                return Err(T("这份调配来自更新的版本（v{v}），请先更新游戏",
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["v"] = v.Value }));
            var kind = Get(d, "kind") as string;
            if (Truthy(kind) && kind != LOADOUT_EXPORT_KIND) return Err(T("这不是干员调配的数据"));
            var ops = IsObj(Get(d, "ops")) ? ParseStoredOps(raw) : null;
            if (v.HasValue && v.Value == 2)
            {
                var byChar = ParseStoredByChar(raw);
                if (byChar.Count == 0 && !(ops != null && ops.Count > 0))
                    return Err(T("里面没有有效的调配条目"));
                return ops != null ? M("ok", true, "byChar", byChar, "ops", ops) : M("ok", true, "byChar", byChar);
            }
            var entries = ParseStored(raw);
            if (entries.Count == 0 && !(ops != null && ops.Count > 0))
                return Err(T("里面没有有效的调配条目"));
            return ops != null ? M("ok", true, "entries", entries, "ops", ops) : M("ok", true, "entries", entries);
        }

        static Dictionary<string, object> Err(string error) => M("ok", false, "error", error);

        // ---- 选项与选择 ------------------------------------------------------------------------------

        /// <summary>一个调配槽位的两条记录（普通 / 精锐）。</summary>
        public static Dictionary<string, object> RecordsOf(string baseId, Func<string, Dictionary<string, object>> getChess)
        {
            var baseRec = getChess != null && baseId != null ? getChess(baseId) : null;
            var golden = baseRec != null && Truthy(Get(baseRec, "goldenId")) ? getChess?.Invoke((string)Get(baseRec, "goldenId")) : null;
            return M("base", baseRec, "golden", golden);
        }

        /// <summary>按技能编号取记录（`skills[]`，退回默认 `skill`）。</summary>
        public static Dictionary<string, object> SkillRecord(Dictionary<string, object> chess, object index)
        {
            if (chess == null) return null;
            if (Get(chess, "skills") is List<object> skills)
                foreach (var x in skills)
                    if (x is Dictionary<string, object> sd && Equals(Get(sd, "index"), index)) return sd;
            var sk = Get(chess, "skill") as Dictionary<string, object>;
            return sk != null && Equals(Get(sk, "index"), index) ? sk : null;
        }

        /// <summary>按 uniEquipId 取精锐的模组记录。</summary>
        public static Dictionary<string, object> ModuleRecord(Dictionary<string, object> golden, string id)
        {
            if (golden == null || string.IsNullOrEmpty(id) || id == MODULE_NONE) return null;
            if (Get(golden, "modules") is List<object> mods)
                foreach (var x in mods)
                    if (x is Dictionary<string, object> md && (string)Get(md, "uniEquipId") == id) return md;
            var dm = Get(golden, "module") as Dictionary<string, object>;
            return dm != null && (string)Get(dm, "id") == id
                ? M("uniEquipId", Get(dm, "id"), "name", Get(dm, "name"), "typeName", Get(dm, "type"),
                    "isDefault", true, "attr", null, "traitOverride", null, "talentChanges", new List<object>())
                : null;
        }

        /// <summary>调配页为一件棋子列出的技能 / 模组选项。</summary>
        public static Dictionary<string, object> ChessOptions(Dictionary<string, object> baseRec, Dictionary<string, object> golden)
        {
            var opt = ProtocolLoadout.Options(baseRec, golden);
            var skills = new List<object>();
            foreach (var index in opt.skills)
                skills.Add(M("index", index, "normal", SkillRecord(baseRec, index), "elite", SkillRecord(golden, index),
                    "isDefault", index == opt.defaultSkill));
            var modules = new List<object>();
            foreach (var id in opt.modules)
                modules.Add(M("id", id, "rec", ModuleRecord(golden, id),
                    "isDefault", Equals(id, opt.defaultModule)));
            return M("skills", opt.skills.Cast<object>().ToList(), "defaultSkill", opt.defaultSkill,
                "modules", opt.modules.Cast<object>().ToList(), "defaultModule", opt.defaultModule,
                "skillOptions", skills, "moduleOptions", modules);
        }

        /// <summary>棋子在一份存档配置下实际生效的选择。</summary>
        public static Dictionary<string, object> EffectiveChoice(object entries, Dictionary<string, object> baseRec, Dictionary<string, object> golden)
        {
            var opt = ProtocolLoadout.Options(baseRec, golden);
            var e = baseRec != null && IsObj(entries) && ((Dictionary<string, object>)entries).ContainsKey((string)Get(baseRec, "chessId"))
                ? Get(entries, (string)Get(baseRec, "chessId")) : null;
            object skill = e != null && Get(e, "skill") is double es && opt.skills.Contains(es) ? Get(e, "skill") : opt.defaultSkill;
            object module = golden != null
                ? (e != null && Get(e, "module") is string ms && opt.modules.Contains(ms) ? Get(e, "module") : opt.defaultModule)
                : null;
            bool changed = !Equals(skill, opt.defaultSkill) || !Equals(module, opt.defaultModule);
            return M("skill", skill, "module", module, "changed", changed);
        }

        /// <summary>设置一件棋子的一部分选择；等于缺省值的条目被删掉。</summary>
        public static Dictionary<string, object> SetChoice(object entries, Dictionary<string, object> baseRec,
            Dictionary<string, object> golden, object patch)
        {
            if (baseRec == null) return entries as Dictionary<string, object>;
            var opt = ProtocolLoadout.Options(baseRec, golden);
            var cur = EffectiveChoice(entries, baseRec, golden);
            bool hasSkill = patch is Dictionary<string, object> pd && pd.ContainsKey("skill");
            bool hasModule = patch is Dictionary<string, object> pd2 && pd2.ContainsKey("module");
            object skill = hasSkill && Get(patch, "skill") is double ps && opt.skills.Contains(ps) ? Get(patch, "skill") : cur["skill"];
            object module = golden != null && hasModule && Get(patch, "module") is string pm && opt.modules.Contains(pm)
                ? Get(patch, "module") : cur["module"];
            var outp = new Dictionary<string, object>(entries is Dictionary<string, object> ed ? ed : new Dictionary<string, object>(),
                StringComparer.Ordinal);
            outp.Remove((string)Get(baseRec, "chessId"));
            var e = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!Equals(skill, opt.defaultSkill) && skill != null) e["skill"] = skill;
            if (golden != null && !Equals(module, opt.defaultModule) && module != null) e["module"] = module;
            if (e.Count > 0) outp[(string)Get(baseRec, "chessId")] = e;
            return outp;
        }

        /// <summary>删掉一件棋子的条目（恢复默认）。</summary>
        public static Dictionary<string, object> ResetChoice(object entries, string baseId)
        {
            if (!IsObj(entries) || !((Dictionary<string, object>)entries).ContainsKey(baseId)) return entries as Dictionary<string, object>;
            var outp = new Dictionary<string, object>((Dictionary<string, object>)entries, StringComparer.Ordinal);
            outp.Remove(baseId);
            return outp;
        }

        /// <summary>要发送的 entries：逐条丢掉对当前数据不再合法的项，缺省值丢掉。</summary>
        public static Dictionary<string, object> SanitizeEntries(object entries, Func<string, Dictionary<string, object>> getChess)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(entries)) return outp;
            foreach (var kv in (Dictionary<string, object>)entries)
            {
                if (outp.Count >= (double)LOADOUT_LIMITS["entries"]) break;
                var e = kv.Value as Dictionary<string, object>;
                var one = new Dictionary<string, object>(StringComparer.Ordinal);
                if (e != null && IsInt(Get(e, "skill"))) one["skill"] = Get(e, "skill");
                if (e != null && Get(e, "module") is string ms) one["module"] = ms;
                if (one.Count == 0) continue;
                var res = CheckLoadout(new Dictionary<string, object>(StringComparer.Ordinal) { [kv.Key] = one }, getChess);
                if (!Truthy(Get(res, "ok")))
                {
                    foreach (var k in new[] { "skill", "module" })
                    {
                        if (!one.ContainsKey(k)) continue;
                        var r = CheckLoadout(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            [kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal) { [k] = one[k] },
                        }, getChess);
                        if (Truthy(Get(r, "ok")) && Get(Get(r, "loadout"), kv.Key) != null)
                        {
                            var merged = new Dictionary<string, object>(
                                outp.TryGetValue(kv.Key, out var prev) && prev is Dictionary<string, object> pm ? pm : new Dictionary<string, object>(),
                                StringComparer.Ordinal);
                            merged[k] = one[k];
                            outp[kv.Key] = merged;
                        }
                    }
                    continue;
                }
                if (Get(Get(res, "loadout"), kv.Key) != null) outp[kv.Key] = one;
            }
            return outp;
        }

        /// <summary>棋盘 / 商店棋子在配置下选中的技能记录。</summary>
        public static Dictionary<string, object> SelectedSkill(object loadout, Dictionary<string, object> chess,
            Func<string, Dictionary<string, object>> getChess)
        {
            var r = ProtocolLoadout.Resolve(loadout as Dictionary<string, object>, chess, id => getChess?.Invoke(id as string));
            var sk = SkillRecord(chess, r.skillIndex.HasValue ? (object)r.skillIndex.Value : null);
            return sk ?? (Get(chess, "skill") as Dictionary<string, object>);
        }

        /// <summary>精锐在配置下选中的模组记录（普通 / 无 → null）。</summary>
        public static Dictionary<string, object> SelectedModule(object loadout, Dictionary<string, object> chess,
            Func<string, Dictionary<string, object>> getChess)
        {
            if (chess == null || !Truthy(Get(chess, "isGolden"))) return null;
            var r = ProtocolLoadout.Resolve(loadout as Dictionary<string, object>, chess, id => getChess?.Invoke(id as string));
            return ModuleRecord(chess, r.moduleId);
        }

        // ---- 名单与筛选 ------------------------------------------------------------------------------

        /// <summary>一条记录是不是调配槽位（可见的普通棋子）。</summary>
        public static bool IsLoadoutSlot(Dictionary<string, object> c)
            => c != null && !Truthy(Get(c, "isGolden")) && !Equals(Get(c, "visible"), false) && !Truthy(Get(c, "isHidden"))
               && !Truthy(Get(c, "isDiy")) && (!Truthy(Get(c, "baseId")) || Equals(Get(c, "baseId"), Get(c, "chessId")));

        public static List<object> RosterOf(List<object> list)
        {
            var rows = (list ?? new List<object>()).Where(x => x is Dictionary<string, object> c && IsLoadoutSlot(c))
                .Select(x => (Dictionary<string, object>)x).ToList();
            return rows
                .OrderBy(c => Get(c, "tier") is double t ? t : 0)
                .ThenBy(c => Get(c, "shopSortId") is double s ? s : 0)
                .ThenBy(c => JsStr(Get(c, "chessId")), StringComparer.Ordinal)
                .Cast<object>().ToList();
        }

        static bool OpsVisibleChange(object ops, string charId, Func<string, bool> potentialCounts)
        {
            var cur = OpsOf(ops, charId);
            if ((double)cur["cultivate"] != CULTIVATE_DEFAULT) return true;
            if (potentialCounts != null && potentialCounts(charId) == false) return false;
            return (double)cur["potential"] != POTENTIAL_DEFAULT;
        }

        /// <summary>按界面筛选条件过滤名单。</summary>
        public static List<object> FilterRoster(List<object> roster, Dictionary<string, object> f, object entries,
            Func<string, Dictionary<string, object>> getChess = null, Func<string, Dictionary<string, object>> getBond = null,
            object ops = null, Func<string, bool> potentialCounts = null)
        {
            f = f ?? new Dictionary<string, object>(StringComparer.Ordinal);
            entries = entries ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var q = JsStr(Get(f, "query") ?? "").Trim().ToLowerInvariant();
            var outp = new List<object>();
            foreach (var x in roster ?? new List<object>())
            {
                if (!(x is Dictionary<string, object> c)) continue;
                if (Truthy(Get(f, "tier")) && !Equals(Get(c, "tier"), Get(f, "tier"))) continue;
                if (Truthy(Get(f, "prof")) && !Equals(Get(c, "profession"), Get(f, "prof"))) continue;
                if (Truthy(Get(f, "bond")) && !(Get(c, "bonds") is List<object> bonds && bonds.Contains(Get(f, "bond")))) continue;
                if (Truthy(Get(f, "changedOnly")))
                {
                    var golden = Truthy(Get(c, "goldenId")) ? getChess?.Invoke((string)Get(c, "goldenId")) : null;
                    if (!Truthy(EffectiveChoice(entries, c, golden)["changed"])
                        && !OpsVisibleChange(ops, (string)Get(c, "charId"), potentialCounts)) continue;
                }
                if (q.Length > 0)
                {
                    var parts = new List<string>
                    {
                        Get(c, "name") as string, Get(c, "appellation") as string, Get(c, "subProfessionName") as string,
                        ProfText(c),
                    };
                    if (Get(c, "bonds") is List<object> cb)
                        foreach (var b in cb)
                            parts.Add(getBond?.Invoke(b as string) is Dictionary<string, object> bd ? Get(bd, "name") as string : null);
                    var hay = string.Join(" ", parts.Where(p => Truthy(p))).ToLowerInvariant();
                    if (!hay.Contains(q)) continue;
                }
                outp.Add(c);
            }
            return outp;
        }

        /// <summary>选择与缺省值不同的棋子数（含潜能 / 练度）。</summary>
        public static double ChangedCount(object entries, Func<string, Dictionary<string, object>> getChess,
            object ops = null, List<object> roster = null, Func<string, bool> potentialCounts = null)
        {
            var ids = new HashSet<string>(IsObj(entries) ? ((Dictionary<string, object>)entries).Keys : Enumerable.Empty<string>(),
                StringComparer.Ordinal);
            if (IsObj(ops) && ((Dictionary<string, object>)ops).Count > 0 && roster != null)
                foreach (var x in roster)
                    if (x is Dictionary<string, object> c && OpsVisibleChange(ops, (string)Get(c, "charId"), potentialCounts))
                        ids.Add((string)Get(c, "chessId"));
            double n = 0;
            foreach (var id in ids)
            {
                var recs = RecordsOf(id, getChess);
                var baseRec = (Dictionary<string, object>)recs["base"];
                var golden = (Dictionary<string, object>)recs["golden"];
                if (IsLoadoutSlot(baseRec) && Equals(Get(baseRec, "chessId"), id)
                    && (Truthy(EffectiveChoice(entries, baseRec, golden)["changed"])
                        || OpsVisibleChange(ops, (string)Get(baseRec, "charId"), potentialCounts))) n++;
            }
            return n;
        }

        // ---- 显示助手 --------------------------------------------------------------------------------

        /// <summary>"S2" 形式的技能标签。</summary>
        public static string SkillLabel(object index) => IsInt(index) ? "S" + JsStr((double)index + 1) : "—";

        /// <summary>模组的短类型徽标（"MAR-X" → "X"）。</summary>
        public static string ModuleBadge(Dictionary<string, object> rec, string id = null)
        {
            if (rec == null) return id == null || id == MODULE_NONE ? "—" : "?";
            var t = JsStr(Get(rec, "typeName") ?? Get(rec, "type") ?? "");
            var m = Regex.Match(t, "-([^-\\s]+)$");
            if (m.Success) return m.Groups[1].Value;
            return t.Length > 0 ? t.Substring(t.Length - 1) : "?";
        }

        /// <summary>特性记录的两行（本体 + 模组追加）。</summary>
        public static Dictionary<string, object> TraitLines(Dictionary<string, object> trait)
        {
            if (trait == null) return M("base", "", "added", null);
            var raw = Truthy(Get(trait, "descRaw")) ? Get(trait, "descRaw")
                : Truthy(Get(trait, "desc")) ? Get(trait, "desc") : "";
            var baseText = JsStr(raw);
            var added = Truthy(Get(trait, "moduleDescRaw")) ? Get(trait, "moduleDescRaw")
                : Truthy(Get(trait, "moduleDesc")) ? Get(trait, "moduleDesc") : null;
            return M("base", baseText, "added", added != null ? JsStr(added) : null);
        }

        /// <summary>完整特性文本（本体 + 换行 + 追加）。</summary>
        public static string FullTraitText(Dictionary<string, object> trait)
        {
            var l = TraitLines(trait);
            var b = (string)l["base"];
            var a = l["added"] as string;
            return b.Length > 0 && !string.IsNullOrEmpty(a) ? b + "\n" + a : (b.Length > 0 ? b : (a ?? ""));
        }

        /// <summary>模组数值加成 → 显示行（非零项）。</summary>
        public static List<object> AttrRows(object attr)
        {
            var outp = new List<object>();
            if (!IsObj(attr)) return outp;
            foreach (var kv in (Dictionary<string, object>)attr)
            {
                if (!(kv.Value is double v) || double.IsNaN(v) || double.IsInfinity(v) || v == 0) continue;
                var pair = Get(ATTR_LABEL, kv.Key) as List<object>;
                var label = pair != null ? (string)pair[0] : kv.Key;
                var unit = pair != null ? (string)pair[1] : "";
                double n;
                if (Math.Abs(v) < 10 && Math.Floor(v) != v)
                    n = double.Parse(v.ToString("F2", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                else n = Math.Floor(v + 0.5);
                var text = (v > 0 ? "+" : "") + GameLogicShared.JsNum(n) + T(unit);
                bool positive = kv.Key == "cost" || kv.Key == "respawnTime" || kv.Key == "respawn_time"
                    || kv.Key == "baseAttackTime" || kv.Key == "base_attack_time" ? v < 0 : v > 0;
                outp.Add(M("key", kv.Key, "label", T(label), "text", text, "positive", positive));
            }
            return outp;
        }

        static double NumOr(object v, double dflt)
        {
            if (v is double d) return d;
            if (v is bool) return double.NaN;
            return Json.Num(v, dflt);
        }

        /// <summary>技能记录的分条信息（SP / 类型 / 初动 / 消耗 / 持续时间 / 充能）。</summary>
        public static Dictionary<string, object> SkillTags(Dictionary<string, object> rec)
        {
            if (rec == null)
                return M("sp", "—", "spKind", "time", "init", null, "cost", null, "duration", null, "charges", null, "passive", false);
            var spType = Get(rec, "spType");
            bool passive = Equals(Get(rec, "skillType"), "PASSIVE") || Equals(spType, "ON_DEPLOY") || Equals(spType, 8.0);
            string spKind = passive ? "passive" : Equals(spType, "INCREASE_WHEN_ATTACK") ? "atk"
                : Equals(spType, "INCREASE_WHEN_TAKEN_DAMAGE") ? "def" : "time";
            object duration = null;
            if (Equals(Get(rec, "durationType"), "AMMO")) duration = T("弹药");
            else if (NumOr(Get(rec, "duration"), 0) > 0)
                duration = T("{n}秒", M("n", NumOr(Get(rec, "duration"), 0)));
            var spId = KeyOf(spType) is string spKey ? Get(SP_TYPE, spKey) : null;
            var sp = Truthy(spId) ? T((string)spId) : (passive ? T("被动") : T("技力"));
            var initSp = Get(rec, "initSp");
            var spCost = Get(rec, "spCost");
            var maxCharge = NumOr(Get(rec, "maxChargeTime"), 0);
            return M("sp", sp, "spKind", spKind,
                "init", passive ? null : (initSp is double id1 && !double.IsNaN(id1) && !double.IsInfinity(id1) ? initSp : 0.0),
                "cost", passive ? null : (spCost is double cd1 && !double.IsNaN(cd1) && !double.IsInfinity(cd1) ? spCost : 0.0),
                "duration", duration,
                "charges", maxCharge > 1 ? maxCharge : (object)null,
                "passive", passive);
        }

        /// <summary>紧凑技能预览（恢复 / 持续时间按形态展开）。</summary>
        public static Dictionary<string, object> QuickSkillTags(Dictionary<string, object> rec)
        {
            var tags = SkillTags(rec);
            if (rec == null)
            {
                tags["recovery"] = "—";
                tags["duration"] = "—";
                return tags;
            }
            double dur = NumOr(Get(rec, "duration"), 0);
            bool passive = (bool)tags["passive"];
            double seconds = dur > 0 ? dur : passive ? NumOr(Get(Get(rec, "bb") as Dictionary<string, object>, "duration"), 0) : 0;
            bool deployment = passive && seconds > 0;
            var recovery = deployment ? "—" : passive ? T("被动")
                : (string)tags["spKind"] == "atk" ? T("攻回") : (string)tags["spKind"] == "def" ? T("受回") : T("自回");
            var duration = Equals(Get(rec, "durationType"), "AMMO") ? T("弹药")
                : seconds > 0 ? GameLogicShared.JsNum(seconds) + "s"
                : passive ? T("常驻") : dur < 0 ? "∞" : T("瞬发");
            tags["sp"] = deployment ? T("部署触发") : tags["sp"];
            tags["recovery"] = recovery;
            tags["duration"] = duration;
            return tags;
        }

        // ---- shared/protocol.js ----------------------------------------------------------------------

        static bool IsLoadoutEntry(object e)
        {
            if (!IsObj(e)) return false;
            var d = (Dictionary<string, object>)e;
            if (d.Count == 0) return false;
            if (!d.Keys.All(k => k == "skill" || k == "module")) return false;
            if (d.ContainsKey("skill") && !(IsInt(d["skill"]) && (double)d["skill"] >= 0
                && (double)d["skill"] <= (double)LOADOUT_LIMITS["skillIndex"])) return false;
            if (d.ContainsKey("module") && !ProtocolLoadout.IsId(d["module"])) return false;
            return true;
        }

        static bool IsOpsEntry(object e)
        {
            if (!IsObj(e)) return false;
            var d = (Dictionary<string, object>)e;
            if (d.Count == 0) return false;
            if (!d.Keys.All(k => k == "potential" || k == "cultivate")) return false;
            if (d.ContainsKey("potential") && !IsPotentialObj(d["potential"])) return false;
            if (d.ContainsKey("cultivate") && !IsCultivateObj(d["cultivate"])) return false;
            return true;
        }

        static bool IsMap(object v, double max, Func<object, bool> key, Func<object, bool> val)
        {
            if (!IsObj(v)) return false;
            var d = (Dictionary<string, object>)v;
            if (d.Count > max) return false;
            foreach (var kv in d)
                if (!key(kv.Key) || !val(kv.Value)) return false;
            return true;
        }

        /// <summary>room.loadout.entries 的结构检查。</summary>
        public static bool IsLoadoutEntries(object v)
            => IsMap(v, (double)LOADOUT_LIMITS["entries"], ProtocolLoadout.IsId, IsLoadoutEntry);

        /// <summary>room.loadout.ops 的结构检查。</summary>
        public static bool IsLoadoutOps(object v)
            => IsMap(v, (double)LOADOUT_LIMITS["ops"], ProtocolLoadout.IsId, IsOpsEntry);

        /// <summary>干员调配可选技能 / 模组（shared/protocol.js loadoutOptions）。</summary>
        public static Dictionary<string, object> LoadoutOptions(Dictionary<string, object> baseRec, Dictionary<string, object> golden = null)
        {
            var opt = ProtocolLoadout.Options(baseRec, golden);
            return M("skills", opt.skills.Cast<object>().ToList(), "defaultSkill", opt.defaultSkill,
                "modules", opt.modules.Cast<object>().ToList(), "defaultModule", opt.defaultModule);
        }

        /// <summary>严格校验整份调配；未知 / 隐藏 / 精锐 id、非法技能或模组拒绝整份。</summary>
        public static Dictionary<string, object> CheckLoadout(object entries, Func<string, Dictionary<string, object>> getChess)
        {
            if (!IsLoadoutEntries(entries)) return M("error", "BAD_MSG", "detail", "bad loadout entries");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ((Dictionary<string, object>)entries).Keys)
            {
                var e = (Dictionary<string, object>)((Dictionary<string, object>)entries)[id];
                var baseRec = getChess != null ? getChess(id) : null;
                if (baseRec == null || Truthy(Get(baseRec, "isGolden")) || Equals(Get(baseRec, "visible"), false)
                    || Truthy(Get(baseRec, "isHidden")) || Truthy(Get(baseRec, "isDiy"))
                    || (Truthy(Get(baseRec, "baseId")) && !Equals(Get(baseRec, "baseId"), id)))
                    return M("error", "BAD_TARGET", "detail", "unknown chess " + id);
                var golden = Truthy(Get(baseRec, "goldenId")) ? getChess((string)Get(baseRec, "goldenId")) : null;
                var opt = ProtocolLoadout.Options(baseRec, golden);
                var skill = e.ContainsKey("skill") ? e["skill"] : (object)opt.defaultSkill;
                if (!(skill is double sd && opt.skills.Contains(sd)))
                    return M("error", "BAD_TARGET", "detail", "skill " + JsVal(e, "skill") + " not available for " + id);
                if (e.ContainsKey("module") && golden == null)
                    return M("error", "BAD_TARGET", "detail", id + " has no elite module");
                object module = golden != null
                    ? (e.ContainsKey("module") ? e["module"] : (object)opt.defaultModule) : null;
                if (golden != null && !(module is string mstr && opt.modules.Contains(mstr)))
                    return M("error", "BAD_TARGET", "detail", "module " + JsVal(e, "module") + " not available for " + id);
                if (Equals(skill, opt.defaultSkill.HasValue ? (object)opt.defaultSkill.Value : null)
                    && Equals(module, opt.defaultModule)) continue;
                outp[id] = M("skill", skill, "module", module);
            }
            return M("ok", true, "loadout", outp);
        }

        /// <summary>room.loadout.ops 的语义检查（未知干员 / 不改数值的潜能拒绝）。</summary>
        public static Dictionary<string, object> CheckLoadoutOps(object ops, Func<string, bool> isOperator,
            Func<string, bool> changesWithPotential = null)
        {
            if (ops == null) return M("ok", true, "ops", new Dictionary<string, object>(StringComparer.Ordinal));
            if (!IsLoadoutOps(ops)) return M("error", "BAD_MSG", "detail", "bad operator settings");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ((Dictionary<string, object>)ops).Keys)
            {
                if (isOperator == null || !isOperator(id))
                    return M("error", "BAD_TARGET", "detail", "unknown operator " + id);
                var e = (Dictionary<string, object>)((Dictionary<string, object>)ops)[id];
                var potential = e.ContainsKey("potential") ? e["potential"] : (object)POTENTIAL_DEFAULT;
                var cultivate = e.ContainsKey("cultivate") ? e["cultivate"] : (object)CULTIVATE_DEFAULT;
                if ((double)potential != POTENTIAL_DEFAULT && changesWithPotential != null && changesWithPotential(id) == false)
                    return M("error", "BAD_TARGET", "detail", "potential does not change " + id);
                if ((double)potential == POTENTIAL_DEFAULT && (double)cultivate == CULTIVATE_DEFAULT) continue;
                outp[id] = M("potential", potential, "cultivate", cultivate);
            }
            return M("ok", true, "ops", outp);
        }

        // ---- 职业名 ----------------------------------------------------------------------------------

        /// <summary>`t(PROF_NAME[profession])`：0.4 只认官方职业表（缺键给空串），不再回退记录自带职业名。</summary>
        public static string ProfText(Dictionary<string, object> rec)
        {
            var key = Get(rec, "profession") as string;
            return key != null && PROF_NAME.TryGetValue(key, out var v) && v is string s ? T(s) : "";
        }
    }
}
