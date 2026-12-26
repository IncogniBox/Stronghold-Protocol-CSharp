// Stronghold.Sim / Diy.cs
//
// 逐行移植自原工程 shared/diy.js（自选编队：槽位、候选池、选人校验、组成记录、整册校验）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>数据入口：原实现接受 {chess, backups} 或 DataSource（rawChess / rawBackups）。</summary>
    public interface IDiyData
    {
        Dictionary<string, object> RawChess(string id);
        Dictionary<string, object> RawBackups();
    }

    public sealed class DiyData : IDiyData
    {
        public Dictionary<string, object> chess;
        public Dictionary<string, object> backups;
        public Dictionary<string, object> RawChess(string id)
            => id != null && chess != null && chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> RawBackups() => backups;
    }

    /// <summary>diySlot 的结果。</summary>
    public sealed class DiySlotInfo
    {
        public string baseId, goldenId;
        public double tier, shopLevel;
        public bool elite;
        public Dictionary<string, object> normal, golden;
    }

    /// <summary>一个完整的自选选择。</summary>
    public sealed class DiyPick
    {
        public string charId;
        public double skillIndex;
        public string uniEquipId;   // null = 不带模组
    }

    /// <summary>checkDiyPick 的结果（二选一）。</summary>
    public sealed class DiyCheck
    {
        public bool ok;
        public string error;
        public DiyPick pick;
    }

    /// <summary>validateDiyPicks 的结果。</summary>
    public sealed class DiyRoster
    {
        public bool ok;
        public string error;         // BAD_MSG / BAD_TARGET
        public string detail;
        public Dictionary<string, DiyPick> picks = new Dictionary<string, DiyPick>(StringComparer.Ordinal);
    }

    public static class Diy
    {
        public static readonly double[] DIY_TIERS = { 5, 6 };
        public static readonly Regex DIY_EXCLUDED_MODULE_TYPE = new Regex("^(?:ISW|SO|RA)-", RegexOptions.CultureInvariant);
        static readonly Regex ID = new Regex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

        static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        static Dictionary<string, object> BackupsOf(IDiyData data)
        {
            if (data == null) return null;
            var b = data.RawBackups();
            return IsObj(b) ? b : null;
        }

        static Dictionary<string, object> ChessOf(IDiyData data, string id)
        {
            if (data == null) return null;
            var r = data.RawChess(id);
            return IsObj(r) ? r : null;
        }

        static Dictionary<string, object> DiyOf(IDiyData data)
        {
            var d = Get(BackupsOf(data), "diy") as Dictionary<string, object>;
            return d != null && IsObj(Get(d, "slots")) ? d : null;
        }

        public static bool IsDiyModule(Dictionary<string, object> mod)
            => mod != null && Get(mod, "uniEquipId") is string && !DIY_EXCLUDED_MODULE_TYPE.IsMatch(Convert.ToString(Get(mod, "typeName") ?? ""));

        /// <summary>棋子 id 指向的自选槽（普通 / 精锐）；其它 id 返回 null。</summary>
        public static DiySlotInfo DiySlot(string slotId, IDiyData data)
        {
            var diy = DiyOf(data);
            if (diy == null || slotId == null) return null;
            var slots = Get(diy, "slots") as Dictionary<string, object>;
            string baseId = null;
            if (slots != null && slots.ContainsKey(slotId)) baseId = slotId;
            else if (slots != null)
                foreach (var kv in slots)
                    if (kv.Value is Dictionary<string, object> sd && (Get(sd, "goldenId") as string) == slotId) { baseId = kv.Key; break; }
            if (baseId == null) return null;
            var s = Get(slots, baseId) as Dictionary<string, object>;
            if (s == null) return null;
            double tier = Json.Num(Get(s, "tier"), 0);
            double shopLevel = IsInt(Get(s, "shopLevel")) && Json.Num(Get(s, "shopLevel"), 0) > 0 ? Json.Num(Get(s, "shopLevel"), 0) : tier;
            return new DiySlotInfo
            {
                baseId = baseId,
                goldenId = Get(s, "goldenId") as string,
                tier = tier,
                shopLevel = shopLevel,
                elite = slotId != baseId,
                normal = ChessOf(data, baseId),
                golden = ChessOf(data, Get(s, "goldenId") as string),
            };
        }

        public static List<string> DiySlotIds(IDiyData data)
        {
            var outp = new List<string>();
            var slots = Get(DiyOf(data), "slots") as Dictionary<string, object>;
            if (slots != null) foreach (var kv in slots) outp.Add(kv.Key);
            return outp;
        }

        /// <summary>一个合法自选选择必须拥有的角色形态键（从槽位记录本身推导）。</summary>
        public static List<string> RequiredUnitForms(IDiyData data, double? tier = null)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slotId in DiySlotIds(data))
            {
                var slot = DiySlot(slotId, data);
                if (slot == null || (tier.HasValue && slot.tier != tier.Value)) continue;
                foreach (var rec in new[] { slot.normal, slot.golden })
                    if (rec != null && Get(rec, "status") is Dictionary<string, object> st) set.Add(StandIn.StatusKey(st));
            }
            var outp = new List<string>(set);
            outp.Sort(StringComparer.Ordinal);
            return outp;
        }

        /// <summary>召唤物变体键：`${charId}@${statusKey(status)}`。</summary>
        public static string DiyTokenOwner(string charId, Dictionary<string, object> status)
            => charId + "@" + StandIn.StatusKey(status);

        public static bool IsPrototypePick(IDiyData data, double tier, string charId)
        {
            var protos = Get(Get(DiyOf(data), "prototypes") as Dictionary<string, object>, JsKey(tier)) as List<object>;
            if (protos == null) return false;
            foreach (var x in protos) if (x is string s && s == charId) return true;
            return false;
        }

        static string JsKey(double d) => d == Math.Floor(d) ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>原型干员在某档的锁定选择（技能 + 模组）；其他人返回 null。</summary>
        public static (double skillIndex, string uniEquipId)? LockedSelection(IDiyData data, double tier, string charId)
        {
            var locked = Get(DiyOf(data), "locked") as Dictionary<string, object>;
            var byTier = Get(locked, JsKey(tier)) as Dictionary<string, object>;
            var l = Get(byTier, charId) as Dictionary<string, object>;
            if (l == null || !IsInt(Get(l, "skillIndex"))) return null;
            return (Json.Num(Get(l, "skillIndex"), 0), Get(l, "uniEquipId") as string);
        }

        static Func<string, bool> KittedTest(Func<string, bool> kitted) => kitted ?? (_ => true);

        /// <summary>某档的合法候选：先原型，再自持 6★（数据顺序），去重。</summary>
        public static List<string> DiyPool(double tier, IDiyData data, Func<string, bool> kitted = null)
        {
            var diy = DiyOf(data);
            var outp = new List<string>();
            if (diy == null || Array.IndexOf(DIY_TIERS, tier) < 0) return outp;
            var ok = KittedTest(kitted);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Add(object v)
            {
                if (v is List<object> arr) foreach (var x in arr) if (x is string s && seen.Add(s)) { if (ok(s)) outp.Add(s); }
            }
            Add(Get(Get(diy, "prototypes") as Dictionary<string, object>, JsKey(tier)));
            Add(Get(diy, "ownedPool"));
            return outp;
        }

        /// <summary>校验一个选择并补全（原型取锁定选择；自持需要技能索引与可选模组）。</summary>
        public static DiyCheck CheckDiyPick(string slotId, Dictionary<string, object> pick, IDiyData data)
        {
            var slot = DiySlot(slotId, data);
            if (slot == null) return new DiyCheck { error = "not a 自选 slot: " + slotId };
            bool pickOk = pick != null && Get(pick, "charId") is string c0 && ID.IsMatch(c0);
            if (!pickOk) return new DiyCheck { error = slot.baseId + ": bad pick" };
            string charId = (string)Get(pick, "charId");

            var diy = DiyOf(data);
            bool proto = IsPrototypePick(data, slot.tier, charId);
            bool ownedHit = false;
            if (Get(diy, "ownedPool") is List<object> owned)
                foreach (var x in owned) if (x is string s && s == charId) { ownedHit = true; break; }
            if (!proto && !ownedHit) return new DiyCheck { error = charId + " is not a tier-" + JsKey(slot.tier) + " 自选 pick" };

            object wantObj = Get(pick, "skillIndex");
            double? want = null;
            if (wantObj != null)
            {
                if (!IsInt(wantObj) || Json.Num(wantObj, 0) < 0 || Json.Num(wantObj, 0) > 9)
                    return new DiyCheck { error = charId + ": bad skill index " + Convert.ToString(wantObj, System.Globalization.CultureInfo.InvariantCulture) };
                want = Json.Num(wantObj, 0);
            }

            object wantModObj = Get(pick, "uniEquipId");
            string wantMod = null;
            if (wantModObj != null && !(wantModObj is string ws0 && ws0 == "none"))
            {
                if (!(wantModObj is string ws1) || !ID.IsMatch(ws1))
                    return new DiyCheck { error = charId + ": bad module " + Convert.ToString(wantModObj, System.Globalization.CultureInfo.InvariantCulture) };
                wantMod = (string)wantModObj;
            }

            var forms = new List<Dictionary<string, object>>();
            foreach (var rec in new[] { slot.normal, slot.golden })
                forms.Add(rec != null ? StandIn.UnitForm(BackupsOf(data), charId, Get(rec, "status") as Dictionary<string, object>) : null);
            foreach (var f in forms) if (f == null) return new DiyCheck { error = charId + ": no form for " + slot.baseId };

            double skillIndex;
            string uniEquipId;
            if (proto)
            {
                var lk = LockedSelection(data, slot.tier, charId);
                if (!lk.HasValue) return new DiyCheck { error = charId + ": no locked selection at tier " + JsKey(slot.tier) };
                if (want.HasValue && want.Value != lk.Value.skillIndex)
                    return new DiyCheck { error = charId + ": a prototype carries skill " + JsKey(lk.Value.skillIndex) + " (与系统补位时一致)" };
                if (wantModObj != null && wantMod != lk.Value.uniEquipId)
                    return new DiyCheck { error = charId + ": a prototype carries module " + (lk.Value.uniEquipId ?? "none") };
                skillIndex = lk.Value.skillIndex;
                uniEquipId = lk.Value.uniEquipId;
            }
            else
            {
                if (!want.HasValue) return new DiyCheck { error = charId + ": an owned pick needs a skill index" };
                skillIndex = want.Value;
                uniEquipId = wantMod;
            }

            foreach (var f in forms)
            {
                bool has = false;
                if (Get(f, "skills") is List<object> sk)
                    foreach (var s in sk)
                        if (s is Dictionary<string, object> sd && Json.Num(Get(sd, "index"), double.NaN) == skillIndex) { has = true; break; }
                if (!has) return new DiyCheck { error = charId + ": no skill " + JsKey(skillIndex) };
            }

            var elite = forms[1];
            Dictionary<string, object> mod = null;
            if (uniEquipId != null && Get(elite, "modules") is List<object> mods)
                foreach (var m in mods)
                    if (m is Dictionary<string, object> md && (Get(md, "uniEquipId") as string) == uniEquipId) { mod = md; break; }
            if (uniEquipId != null && mod == null)
            {
                var gstat = Get(slot.golden, "status") as Dictionary<string, object>;
                string eq = IsInt(Get(gstat, "equipLevel")) ? JsKey(Json.Num(Get(gstat, "equipLevel"), 0)) : "?";
                return new DiyCheck { error = charId + ": no module " + uniEquipId + " at stage " + eq };
            }

            return new DiyCheck { ok = true, pick = new DiyPick { charId = charId, skillIndex = skillIndex, uniEquipId = uniEquipId } };
        }

        /// <summary>把一个已校验的选择填进自选槽记录；不合法或数据缺失返回 null。</summary>
        public static Dictionary<string, object> DiyRecordOf(Dictionary<string, object> slot, Dictionary<string, object> pick,
            IDiyData data, double? potential = null)
        {
            if (slot == null || !Json.Truthy(Get(slot, "isDiy")) || !(Get(slot, "chessId") is string)) return null;
            var c = CheckDiyPick((string)Get(slot, "chessId"), pick, data);
            if (!c.ok) return null;
            string charId = c.pick.charId;
            var backups = BackupsOf(data);
            var units = Get(backups, "units") as Dictionary<string, object>;
            var unit = units != null && units.TryGetValue(charId, out var u) ? u as Dictionary<string, object> : null;
            bool proto = IsPrototypePick(data, Json.Num(Get(slot, "tier"), 0), charId);
            var form = StandIn.UnitForm(backups, charId, Get(slot, "status") as Dictionary<string, object>);

            Dictionary<string, object> formAtPot = proto ? form : Potential.AtPotential(form, potential);
            var operators = Get(DiyOf(data), "operators") as Dictionary<string, object>;
            var opRec = operators != null && operators.TryGetValue(charId, out var ov) ? ov as Dictionary<string, object> : null;
            var bonds = Get(opRec, "bonds") as List<object>;

            var rec = StandIn.ComposeUnitRecord(slot, unit, formAtPot, c.pick.skillIndex, c.pick.uniEquipId, null, bonds);
            if (rec == null || Get(rec, "skill") == null) return null;
            rec["diyFor"] = Get(slot, "baseId") as string ?? Get(slot, "chessId") as string;
            if (proto) rec["diyProto"] = true;
            return rec;
        }

        /// <summary>槽位填充记录（elite = 槽位精锐形态）。</summary>
        public static Dictionary<string, object> DiyRecord(string slotId, Dictionary<string, object> pick, IDiyData data,
            bool elite = false, double? potential = null)
        {
            var slot = DiySlot(slotId, data);
            if (slot == null) return null;
            return DiyRecordOf(elite || slot.elite ? slot.golden : slot.normal, pick, data, potential);
        }

        /// <summary>某角色在槽位阶段（精锐形态）的模组记录。</summary>
        public static Dictionary<string, object> DiyModuleOf(string slotId, string charId, string uniEquipId, IDiyData data)
        {
            var slot = DiySlot(slotId, data);
            var form = slot != null && slot.golden != null
                ? StandIn.UnitForm(BackupsOf(data), charId, Get(slot.golden, "status") as Dictionary<string, object>) : null;
            if (Get(form, "modules") is List<object> mods)
                foreach (var m in mods)
                    if (m is Dictionary<string, object> md && (Get(md, "uniEquipId") as string) == uniEquipId) return md;
            return null;
        }

        /// <summary>整册校验：未知槽 / 非法选择 / 其它模式模组 / 同档重复 / 自持跨槽。</summary>
        public static DiyRoster ValidateDiyPicks(Dictionary<string, object> picks, IDiyData data, Func<string, bool> kitted = null)
        {
            if (picks == null) return new DiyRoster { error = "BAD_MSG", detail = "bad 自选 picks" };
            var diy = DiyOf(data);
            if (diy == null) return new DiyRoster { error = "BAD_TARGET", detail = "no 自选 data" };
            var ok = KittedTest(kitted);
            var outp = new DiyRoster { ok = true };
            var byTier = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var ownedSeen = new Dictionary<string, string>(StringComparer.Ordinal);
            var slots = Get(diy, "slots") as Dictionary<string, object>;

            foreach (var kv in picks)
            {
                string slotId = kv.Key;
                if (slots == null || !slots.ContainsKey(slotId))
                    return new DiyRoster { error = "BAD_TARGET", detail = "not a 自选 slot: " + slotId };
                if (kv.Value == null) continue;
                var c = CheckDiyPick(slotId, kv.Value as Dictionary<string, object>, data);
                if (!c.ok) return new DiyRoster { error = "BAD_TARGET", detail = c.error };
                string charId = c.pick.charId;
                if (!ok(charId)) return new DiyRoster { error = "BAD_TARGET", detail = charId + " has no kit yet" };

                Dictionary<string, object> mod = null;
                if (!string.IsNullOrEmpty(c.pick.uniEquipId)) mod = DiyModuleOf(slotId, charId, c.pick.uniEquipId, data);
                if (mod != null && !IsDiyModule(mod))
                {
                    string tn = Convert.ToString(Get(mod, "typeName") ?? "");
                    string mode = new Regex("^RA-").IsMatch(tn) ? "生息演算" : "集成战略";
                    return new DiyRoster { error = "BAD_TARGET", detail = charId + ": " + c.pick.uniEquipId + " is a module of another game mode (" + tn + ", " + mode + ")" };
                }

                double tier = Json.Num(Get(slots[slotId] as Dictionary<string, object>, "tier"), 0);
                string tierKey = JsKey(tier);
                if (!byTier.TryGetValue(tierKey, out var inTier)) { inTier = new HashSet<string>(StringComparer.Ordinal); byTier[tierKey] = inTier; }
                if (inTier.Contains(charId)) return new DiyRoster { error = "BAD_TARGET", detail = charId + " fills two tier-" + tierKey + " slots" };
                inTier.Add(charId);
                if (!IsPrototypePick(data, tier, charId))
                {
                    if (ownedSeen.ContainsKey(charId))
                        return new DiyRoster { error = "BAD_TARGET", detail = charId + " fills " + ownedSeen[charId] + " and " + slotId + " (an owned operator fills one slot)" };
                    ownedSeen[charId] = slotId;
                }
                outp.picks[slotId] = c.pick;
            }
            return outp;
        }
    }
}
