// Stronghold.Sim / EquipReplace.cs
//
// 逐行移植自 public/js/ui/equipReplace.js 的两个**纯**函数：`replaceRequest`（装备栏已满时替换对话框要显示的数据，
// 不满足条件则 null）与 `replaceIntent`（确认替换后发出的 g.equip）。对话框的 html / 图标 / 焦点不在移植范围内；
// `getChess` / `getItem` 由宿主注入，plus 模式走 Rules.MorphSlotPolicy。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EquipReplace
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 Number.isInteger。</summary>
        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static string KindOf(object piece) => Get(piece as Dictionary<string, object>, "kind") as string;

        static Dictionary<string, object> PieceOf(PlacementCtx ctx, object uid)
        {
            if (ctx?.pieces == null || uid == null) return null;
            return ctx.pieces.TryGetValue(uid, out var e) ? e?.piece : null;
        }

        /// <summary>
        /// 丢到装备栏已满的干员身上时，替换对话框要显示的内容（目标 / 新装备 / 可替换的两件）。
        /// 没有可替换的（或 plus 模式下不成立）给 null。
        /// </summary>
        public static Dictionary<string, object> ReplaceRequest(PlacementCtx ctx, Dictionary<string, object> intent,
            Func<object, object> getChess = null, Func<object, object> getItem = null)
        {
            if (intent == null || Get(intent, "t") as string != "g.equip" || !Truthy(Get(intent, "confirmReplace")))
                return null;
            if (!(Get(intent, "fields") is Dictionary<string, object> fields)) return null;
            object target = PieceOf(ctx, Get(fields, "targetUid"));
            object item = PieceOf(ctx, Get(fields, "itemUid"));
            if (!IsObj(target) || KindOf(target) != "chess") return null;
            if (!IsObj(item) || KindOf(item) != "item") return null;

            var targetD = (Dictionary<string, object>)target;
            var itemD = (Dictionary<string, object>)item;
            object rawItems = Get(targetD, "items");
            var equipped = (rawItems is List<object> list ? list : new List<object>())
                .Where(it => IsObj(it) && IsInteger(Get((Dictionary<string, object>)it, "uid"))).ToList();

            object Rec(object id)
            {
                object r = getItem == null ? null : getItem(id);
                return r ?? null;
            }

            // 0.4：容量按目标干员的记录（equipSlotNum）与经济的 equipPerChess 算，不再固定 2。
            var shownForCap = getChess == null ? null : getChess(Get(targetD, "id"));
            double capacity = ItemRules.EquipmentCapacity(shownForCap, ctx?.equipPerChess);

            var options = equipped;
            string morphMode = ctx?.morphMode;
            if (morphMode == "plus")
            {
                var policy = Rules.MorphSlotPolicy("plus", it =>
                {
                    object id = it is string s ? s : Get(it as Dictionary<string, object>, "id");
                    return Truthy(Get(Rec(id) as Dictionary<string, object>, "canGiveBond"));
                });
                if (!Truthy(policy.occupies(Rec(Get(itemD, "id"))))) return null;
                if (policy.slotsUsed(equipped) < TestDock.JsNumber(policy.slotCap(capacity))) return null;
                options = equipped
                    .Where(it => Truthy(policy.occupies(Rec(Get((Dictionary<string, object>)it, "id"))))).ToList();
                if (options.Count == 0) return null;
            }
            else if (equipped.Count < capacity) return null;

            object shown = (getChess == null ? null : getChess(Get(targetD, "id"))) ?? null;
            var shownD = shown as Dictionary<string, object>;
            object itemName = Get(Rec(Get(itemD, "id")) as Dictionary<string, object>, "name");
            var itemOut = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["uid"] = Get(itemD, "uid"),
                ["id"] = Get(itemD, "id"),
                ["name"] = Truthy(itemName) ? itemName : I18n.T("装备"),
            };
            var optOut = options.Select(it =>
            {
                var d = (Dictionary<string, object>)it;
                object nm = Get(Rec(Get(d, "id")) as Dictionary<string, object>, "name");
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["uid"] = Get(d, "uid"), ["id"] = Get(d, "id"),
                    ["name"] = Truthy(nm) ? nm : Get(d, "id"),
                };
            }).ToList();

            object shownName = Get(shownD, "name");
            var res = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["targetUid"] = Get(targetD, "uid"),
                ["targetId"] = Get(targetD, "id"),
                ["targetName"] = Truthy(shownName) ? shownName : I18n.T("该干员"),
                ["targetRec"] = shown != null && (Truthy(Get(shownD, "standInFor")) || Truthy(Get(shownD, "diyFor")))
                    ? shown : null,
                ["golden"] = Truthy(Get(targetD, "golden")),
                ["capacity"] = capacity,
                ["item"] = itemOut,
                ["options"] = optOut,
            };
            return res;
        }

        /// <summary>替换 `replaceUid` 后的 g.equip（不是整数就原样不带 replaceUid）。</summary>
        public static Dictionary<string, object> ReplaceIntent(Dictionary<string, object> intent, object replaceUid)
        {
            var f = Get(intent, "fields") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var fields = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["itemUid"] = Get(f, "itemUid"),
                ["targetUid"] = Get(f, "targetUid"),
            };
            if (IsInteger(replaceUid)) fields["replaceUid"] = replaceUid;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "g.equip",
                ["fields"] = fields,
            };
        }
    }
}
