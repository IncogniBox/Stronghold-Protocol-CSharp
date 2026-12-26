// Stronghold.Sim / UiDiyModel.cs
//
// 逐行移植自 public/js/ui/diyModel.js（自选编队页的纯逻辑；含 shared/protocol.js 的 DIY_LIMITS / checkDiyPicks）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiDiyModel
    {
        public const string DIY_PREF = "diy";
        public const double DIY_VERSION = 1;
        public const string DIY_EXPORT_KIND = "stronghold.diy";
        public const double DIY_IMPORT_MAX_BYTES = 64 * 1024;

        /// <summary>room.diy.picks 的结构上限。</summary>
        public static readonly Dictionary<string, object> DIY_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["slots"] = 12.0,
        };

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex WIRE_ID_RE = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> UNSAFE_IDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__", "constructor", "prototype",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static bool Truthy(object v) => Json.Truthy(v);

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        static bool IsId(object v) => v is string s && ID_RE.IsMatch(s) && !UNSAFE_IDS.Contains(s);
        static bool WireIsId(object v) => v is string s && s.Length > 0 && s.Length <= 64 && WIRE_ID_RE.IsMatch(s);

        static Dictionary<string, object> BackupsOf(Dictionary<string, object> data)
            => Get(data, "backups") is Dictionary<string, object> b ? b : null;

        static DiyData DataOf(Dictionary<string, object> data) => new DiyData
        {
            chess = Get(data, "chess") as Dictionary<string, object>,
            backups = Get(data, "backups") as Dictionary<string, object>,
        };

        /// <summary>结构上合法的选择表（垃圾项丢弃，最多 DIY_LIMITS.slots 条）。</summary>
        public static Dictionary<string, object> CleanPicks(object raw)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsObj(raw)) return outp;
            foreach (var kv in (Dictionary<string, object>)raw)
            {
                if (outp.Count >= (double)DIY_LIMITS["slots"]) break;
                var p = kv.Value;
                if (!IsId(kv.Key) || !IsObj(p) || !IsId(Get(p, "charId"))) continue;
                var pick = M("charId", Get(p, "charId"));
                var si = Get(p, "skillIndex");
                if (IsInt(si) && (double)si >= 0 && (double)si <= 9) pick["skillIndex"] = si;
                if (IsId(Get(p, "uniEquipId"))) pick["uniEquipId"] = Get(p, "uniEquipId");
                else if (Get(p, "uniEquipId") == null && ((Dictionary<string, object>)p).ContainsKey("uniEquipId"))
                    pick["uniEquipId"] = null;
                outp[kv.Key] = pick;
            }
            return outp;
        }

        /// <summary>解析存档（垃圾 → {}）：`{ v, picks }`。</summary>
        public static Dictionary<string, object> ParseStoredDiy(object raw)
            => IsObj(raw) ? CleanPicks(Get(raw, "picks")) : new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>写进 localStorage 的形状。</summary>
        public static Dictionary<string, object> ToStoredDiy(object picks) => M("v", DIY_VERSION, "picks", CleanPicks(picks));

        /// <summary>已填槽数。</summary>
        public static double DiyCount(object picks) => CleanPicks(picks).Count;

        /// <summary>按已加载数据与 kit 名单保留合法选择（checkDiyPicks）。</summary>
        public static Dictionary<string, object> SanitizeDiyPicks(object picks, Dictionary<string, object> data, IEnumerable<string> kitted = null)
        {
            var set = kitted != null ? new HashSet<string>(kitted, StringComparer.Ordinal) : null;
            var res = CheckDiyPicks(CleanPicks(picks), DataOf(data), set == null ? (Func<string, bool>)null : (id => set.Contains(id)));
            if (Truthy(Get(res, "ok")) && Get(res, "picks") is Dictionary<string, object> kept) return kept;
            return new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>四个槽（数据顺序）：[{ slotId, goldenId, tier, shopLevel }]。</summary>
        public static List<object> DiySlotList(Dictionary<string, object> data)
        {
            var idiy = DataOf(data);
            var outp = new List<object>();
            foreach (var id in Diy.DiySlotIds(idiy))
            {
                var s = Diy.DiySlot(id, idiy);
                if (s == null) continue;
                outp.Add(M("slotId", s.baseId, "goldenId", s.goldenId, "tier", s.tier, "shopLevel", s.shopLevel));
            }
            return outp;
        }

        /// <summary>某档对某干员提供的选择：两形态、技能表、可用模组、原型锁定选择。</summary>
        public static Dictionary<string, object> PickChoices(string charId, string slotId, Dictionary<string, object> data)
        {
            var idiy = DataOf(data);
            var slot = Diy.DiySlot(slotId, idiy);
            var backups = BackupsOf(data);
            if (slot == null || backups == null || slot.normal == null || slot.golden == null) return null;
            var normal = StandIn.UnitForm(backups, charId, Get(slot.normal, "status") as Dictionary<string, object>);
            var elite = StandIn.UnitForm(backups, charId, Get(slot.golden, "status") as Dictionary<string, object>);
            if (normal == null || elite == null) return null;
            bool proto = Diy.IsPrototypePick(idiy, slot.tier, charId);

            var skills = new List<object>();
            foreach (var sRaw in (Get(normal, "skills") as List<object>) ?? new List<object>())
            {
                var s = sRaw as Dictionary<string, object>;
                if (s == null) continue;
                object idx = Get(s, "index");
                object eliteSkill = s;
                foreach (var eRaw in (Get(elite, "skills") as List<object>) ?? new List<object>())
                {
                    var e = eRaw as Dictionary<string, object>;
                    if (e != null && Equals(Get(e, "index"), idx)) { eliteSkill = e; break; }
                }
                skills.Add(M("index", idx, "normal", s, "elite", eliteSkill));
            }

            var modules = new List<object>();
            foreach (var mRaw in (Get(elite, "modules") as List<object>) ?? new List<object>())
            {
                var m = mRaw as Dictionary<string, object>;
                if (!Diy.IsDiyModule(m)) continue;
                modules.Add(M("uniEquipId", Get(m, "uniEquipId"), "rec", m));
            }

            object stage = Get(Get(slot.golden, "status") as Dictionary<string, object>, "equipLevel");
            if (stage == null) stage = 0.0;
            object locked = null;
            if (proto)
            {
                var lk = Diy.LockedSelection(idiy, slot.tier, charId);
                locked = lk.HasValue ? M("skillIndex", lk.Value.skillIndex, "uniEquipId", lk.Value.uniEquipId) : null;
            }

            return M("tier", slot.tier, "stage", stage, "proto", proto, "locked", locked,
                "skills", skills, "modules", modules, "normal", normal, "elite", elite);
        }

        /// <summary>新选一名干员时的初始选择：原型取锁定选择；自持取最后一项技能与第一个模组。</summary>
        public static Dictionary<string, object> DefaultPick(string charId, string slotId, Dictionary<string, object> data)
        {
            var ch = PickChoices(charId, slotId, data);
            if (ch == null) return M("charId", charId);
            if (Truthy(Get(ch, "proto"))) return M("charId", charId);
            var skills = (Get(ch, "skills") as List<object>) ?? new List<object>();
            object last = skills.Count > 0 ? Get(skills[skills.Count - 1], "index") : 0.0;
            var modules = (Get(ch, "modules") as List<object>) ?? new List<object>();
            object modId = modules.Count > 0 ? Get(modules[0], "uniEquipId") : null;
            return M("charId", charId, "skillIndex", last, "uniEquipId", modId);
        }

        /// <summary>某槽列出的干员（原型在前，再自持 6★），带卡片字段与占用槽。</summary>
        public static List<object> PickOptions(string slotId, object picks, Dictionary<string, object> data, IEnumerable<string> kitted = null)
        {
            var idiy = DataOf(data);
            var slot = Diy.DiySlot(slotId, idiy);
            var backups = BackupsOf(data);
            var outp = new List<object>();
            if (slot == null || backups == null) return outp;
            var kit = kitted != null ? kitted.ToList() : new List<string>();
            var roster = CleanPicks(picks);
            var units = Get(backups, "units") as Dictionary<string, object>;
            var diy = Get(backups, "diy") as Dictionary<string, object>;
            var operators = Get(diy, "operators") as Dictionary<string, object>;

            Func<string, double?> tierOf = id =>
            {
                var s = Diy.DiySlot(id, idiy);
                return s != null ? s.tier : (double?)null;
            };

            foreach (var charId in Diy.DiyPool(slot.tier, idiy, id => kit.Contains(id)))
            {
                bool proto = Diy.IsPrototypePick(idiy, slot.tier, charId);
                string taken = null;
                foreach (var kv in roster)
                {
                    if (kv.Key == slot.baseId) continue;
                    var p = kv.Value as Dictionary<string, object>;
                    if (p == null || !Equals(Get(p, "charId"), charId)) continue;
                    var t = tierOf(kv.Key);
                    if ((t.HasValue && t.Value == slot.tier) || !Diy.IsPrototypePick(idiy, t ?? double.NaN, charId))
                    {
                        taken = kv.Key;
                        break;
                    }
                }
                var unit = units != null && units.TryGetValue(charId, out var u) ? u : null;
                var opRec = operators != null && operators.TryGetValue(charId, out var ov) ? ov as Dictionary<string, object> : null;
                var bonds = (Get(opRec, "bonds") as List<object>) ?? new List<object>();
                outp.Add(M("charId", charId, "unit", unit, "bonds", bonds, "proto", proto, "taken", taken));
            }
            return outp;
        }

        /// <summary>槽位对某选择的记录（shared/diy.js diyRecord）；不合法 → null。</summary>
        public static Dictionary<string, object> SlotRecord(string slotId, object pick, Dictionary<string, object> data,
            bool elite = false, double? potential = null)
        {
            if (!IsObj(pick)) return null;
            try { return Diy.DiyRecord(slotId, (Dictionary<string, object>)pick, DataOf(data), elite, potential); }
            catch { return null; }
        }

        /// <summary>设置（或清除）一个槽，返回新的选择表。</summary>
        public static Dictionary<string, object> SetPick(object picks, string slotId, object pick)
        {
            var next = CleanPicks(picks);
            if (IsObj(pick) && IsId(Get(pick, "charId")))
            {
                var single = CleanPicks(M(slotId, pick));
                next[slotId] = single.TryGetValue(slotId, out var v) ? v : null;
            }
            else next.Remove(slotId);
            return next;
        }

        // ---- 导出 / 导入 -----------------------------------------------------------------------------

        /// <summary>可导出的负载。</summary>
        public static Dictionary<string, object> ExportDiy(object picks, double? now = null)
        {
            var clean = CleanPicks(picks);
            double ms = now.HasValue && !double.IsNaN(now.Value) && !double.IsInfinity(now.Value)
                ? now.Value : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var iso = DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime
                .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            return M("kind", DIY_EXPORT_KIND, "v", DIY_VERSION, "exportedAt", iso, "count", (double)clean.Count, "picks", clean);
        }

        /// <summary>exportDiy 的 2 空格美化 JSON。</summary>
        public static string SerializeDiy(object picks, double? now = null)
        {
            var sb = new StringBuilder();
            Pretty(sb, ExportDiy(picks, now), 0);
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

        /// <summary>解析导入内容（信封 / 存档 / 它们的文本）；错误为 msgid。</summary>
        public static Dictionary<string, object> ParseDiyImport(object input)
        {
            object raw = input;
            if (raw is string str)
            {
                if (str.Length > DIY_IMPORT_MAX_BYTES) return Err("内容过长，无法导入");
                var text = str.Trim();
                if (text.Length == 0) return Err("没有可导入的内容");
                try { raw = Json.Parse(text); }
                catch { return Err("无法识别的内容"); }
            }
            if (!IsObj(raw)) return Err("无法识别的格式");
            var d = (Dictionary<string, object>)raw;
            var vRaw = Get(d, "v");
            double? v = IsInt(vRaw) ? vRaw as double? : null;
            if (v.HasValue && v.Value > DIY_VERSION)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = false,
                    ["error"] = "这份数据来自更新的版本（v{v}），请先更新游戏",
                    ["params"] = M("v", v.Value),
                };
            var kind = Get(d, "kind") as string;
            if (Truthy(kind) && kind != DIY_EXPORT_KIND) return Err("这不是自选编队的数据");
            if (!IsObj(Get(d, "picks"))) return Err("里面没有自选编队的数据");
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["picks"] = CleanPicks(Get(d, "picks")) };
        }

        static Dictionary<string, object> Err(string error) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ok"] = false, ["error"] = error,
        };

        // ---- shared/protocol.js ----------------------------------------------------------------------

        /// <summary>room.diy.picks 的结构检查：≤ 8 个槽 → 选择或 null。</summary>
        public static bool IsDiyPicks(object v)
        {
            if (!IsObj(v)) return false;
            var d = (Dictionary<string, object>)v;
            if (d.Count > (double)DIY_LIMITS["slots"]) return false;
            foreach (var kv in d)
                if (!WireIsId(kv.Key) || !IsDiyPickWire(kv.Value)) return false;
            return true;
        }

        static bool IsDiyPickWire(object p)
        {
            if (p == null) return true;
            if (!(p is Dictionary<string, object> d)) return false;
            if (!WireIsId(Get(d, "charId"))) return false;
            var si = Get(d, "skillIndex");
            if (!(si == null || (IsInt(si) && (double)si >= 0 && (double)si <= 9))) return false;
            var ue = Get(d, "uniEquipId");
            return ue == null || WireIsId(ue);
        }

        /// <summary>按数据做语义检查：逐项丢掉非法选择，绝不整条拒绝。</summary>
        public static Dictionary<string, object> CheckDiyPicks(object picks, IDiyData data,
            Func<string, bool> kitted = null)
        {
            if (!IsDiyPicks(picks))
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["error"] = "BAD_MSG", ["detail"] = "bad 自选 picks",
                };
            var slots = Diy.DiySlotIds(data);
            var kept = new Dictionary<string, object>(StringComparer.Ordinal);
            double dropped = 0;
            var src = (Dictionary<string, object>)picks;
            foreach (var kv in src)
                if (kv.Value != null && !slots.Contains(kv.Key)) dropped++;
            foreach (var slotId in slots)
            {
                object pick = src.TryGetValue(slotId, out var v) ? v : null;
                if (pick == null) continue;
                var trial = new Dictionary<string, object>(kept, StringComparer.Ordinal) { [slotId] = pick };
                var res = Diy.ValidateDiyPicks(trial, data, kitted);
                if (res.ok) kept[slotId] = PickDict(res.picks[slotId]);
                else dropped++;
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = true, ["picks"] = kept, ["dropped"] = dropped,
            };
        }

        static Dictionary<string, object> PickDict(DiyPick p) => M("charId", p.charId, "skillIndex", p.skillIndex, "uniEquipId", p.uniEquipId);
    }
}
