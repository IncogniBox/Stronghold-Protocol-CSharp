// Stronghold.Sim / MorphSlots.cs
//
// 逐行移植自 0.4 `shared/plugins/rules.js` 的装备位语义（morphSlotPolicy）：official / plus 两档，
// 以及 equipped 行计数（slotsUsed / isSlotless / occupies / accepts / canHold / replacedIndex）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class MorphSlotPolicy
    {
        public bool active;
        public Func<Dictionary<string, object>, bool> isSlotless;
        public Func<Dictionary<string, object>, Func<object, object>, bool> occupies;
        public Func<List<object>, Dictionary<string, object>, Func<object, object>, bool> accepts;
        public Func<List<object>, Func<object, object>, double> slotsUsed;
        public Func<double, double> slotCap;
        public Func<double, double> maxItems;
        public Func<List<object>, Dictionary<string, object>, double, Func<object, object>, bool> canHold;
        public Func<List<object>, object, Func<object, object>, int> replacedIndex;
    }

    public static class MorphSlots
    {
        /// <summary>装备行里的项 → 记录（字符串按 id 解析；给了 getItem 才查表）。</summary>
        public static object ResolveRec(object it, Func<object, object> getItem)
        {
            if (getItem == null)
            {
                if (it is string s) return new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = s };
                return it;
            }
            object id = it is string s2 ? (object)s2
                : it is Dictionary<string, object> d && d.TryGetValue("id", out var v) ? v
                : null;
            return id == null ? null : getItem(id);
        }

        /// <summary>这件装备是不是变形同构体本身（数据标记 `canGiveBond`）。</summary>
        public static bool IsMorphCarrier(Dictionary<string, object> rec)
            => rec != null && rec.TryGetValue("canGiveBond", out var v) && Json.Truthy(v);

        static bool Carrier(object it, Func<object, object> getItem)
            => IsMorphCarrier(ResolveRec(it, getItem) as Dictionary<string, object>);

        /// <summary>把声明 / 档位字符串归一化成 `official` / `plus`（0.4 只有房间规则会给出 plus）。</summary>
        static string PairingOf(object decl)
        {
            if (decl is string s) return s == "plus" ? "plus" : "official";
            if (decl is List<object> list)
                foreach (var e in list)
                    if (e is Dictionary<string, object> ed
                        && Equals(ed.TryGetValue("switch", out var sw) ? sw : null, "morphPairing"))
                        return Equals(ed.TryGetValue("option", out var op) ? op : null, "plus") ? "plus" : "official";
            return "official";
        }

        static List<object> Copy(List<object> items) => items != null ? new List<object>(items) : new List<object>();

        /// <summary>官方档：每件都占格，「满了顶掉最旧」。</summary>
        public static readonly MorphSlotPolicy OFFICIAL_SLOT_POLICY = new MorphSlotPolicy
        {
            active = false,
            isSlotless = _ => false,
            occupies = (_, __) => true,
            accepts = (_, __, ___) => true,
            slotsUsed = (items, _) => items != null ? items.Count : 0,
            slotCap = equipPerChess => equipPerChess,
            maxItems = equipPerChess => equipPerChess,
            canHold = (items, rec, equipPerChess, getItem) => (items != null ? items.Count : 0) < equipPerChess,
            replacedIndex = (items, replaceUid, _) =>
            {
                var list = Copy(items);
                int i = replaceUid != null ? list.FindIndex(x => Equals(IdOf(x), replaceUid)) : -1;
                return i >= 0 ? i : 0;
            },
        };

        /// <summary>plus 档：变形同构体不占位、每名干员最多一件、顶替只挑真正占格的那件。</summary>
        public static readonly MorphSlotPolicy PLUS_SLOT_POLICY = new MorphSlotPolicy
        {
            active = true,
            isSlotless = rec => IsMorphCarrier(rec),
            occupies = (rec, getItem) => !IsMorphCarrier(ResolveRec(rec, getItem) as Dictionary<string, object>),
            accepts = (items, rec, getItem) =>
            {
                var incoming = ResolveRec(rec, getItem) as Dictionary<string, object>;
                if (!IsMorphCarrier(incoming)) return true;
                foreach (var it in items ?? new List<object>())
                    if (Carrier(it, getItem)) return false;
                return true;
            },
            slotsUsed = (items, getItem) =>
            {
                double n = 0;
                foreach (var it in items ?? new List<object>()) if (!Carrier(it, getItem)) n += 1;
                return n;
            },
            slotCap = equipPerChess => equipPerChess,
            maxItems = equipPerChess => equipPerChess + 1,
            canHold = (items, rec, equipPerChess, getItem) =>
            {
                var incoming = ResolveRec(rec, getItem) as Dictionary<string, object>;
                if (!IsMorphCarrier(incoming))
                    return (PLUS_SLOT_POLICY.slotsUsed(items, getItem)) < equipPerChess;
                foreach (var it in items ?? new List<object>())
                    if (Carrier(it, getItem)) return false;
                return true;
            },
            replacedIndex = (items, replaceUid, getItem) =>
            {
                var list = Copy(items);
                int pick = -1, first = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    if (Carrier(list[i], getItem)) continue;   // 变形同构体不占格，也不会被顶掉
                    if (first < 0) first = i;
                    if (replaceUid != null && Equals(IdOf(list[i]), replaceUid)) { pick = i; break; }
                }
                return pick >= 0 ? pick : first >= 0 ? first : 0;
            },
        };

        static object IdOf(object it)
            => it is string s ? s : it is Dictionary<string, object> d && d.TryGetValue("uid", out var v) ? v : null;

        /// <summary>这一局用哪一套装备位语义（缺省 = 官方那份单例）。</summary>
        public static MorphSlotPolicy MorphSlotPolicyOf(object decl)
            => PairingOf(decl) == "plus" ? PLUS_SLOT_POLICY : OFFICIAL_SLOT_POLICY;

        /// <summary>装备行占几格（equipSlotsUsed）。</summary>
        public static double EquipSlotsUsed(List<object> items, Func<object, object> getItem = null, object morphed = null)
            => MorphSlotPolicyOf(morphed).slotsUsed(items, getItem);
    }
}
