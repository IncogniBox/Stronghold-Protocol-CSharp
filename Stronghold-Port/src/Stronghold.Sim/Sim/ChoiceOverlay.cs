// Stronghold.Sim / ChoiceOverlay.cs
//
// 逐行移植自 public/js/ui/choiceOverlay.js 的纯逻辑：卡面文本（cardText）、卡显示字段（resolveSpCard）、
// 进行中的选择（pickBusy）、能不能选（cardPickable）、两次点击（spTap）、仍有效的选择（armedCard）、
// 队伍面板上的取牌顺序（spMarks）。对话框本体留在宿主；data 查表由宿主注入。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ChoiceOverlay
    {
        /// <summary>resolveSpCard 需要的 data 面（choices / assets / lookup / lookupRaw）。</summary>
        public sealed class SpData
        {
            public Dictionary<string, object> choices;
            public object assets;
            public Func<string, object, object> lookup;
            public Func<string, object, object> lookupRaw;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 `String(v)`（null 是 "null"）。</summary>
        static string JsText(object v) => v == null ? "null" : v is string s ? s : DataUtils.JsString(v);

        static string Bare(object t) => Regex.Replace(Truthy(t) ? JsText(t) : "", @"\s+", "");

        static object Nullish(params object[] vals)
        {
            foreach (var v in vals) if (v != null) return v;
            return null;
        }

        static object FirstTruthy(params object[] vals)
        {
            foreach (var v in vals) if (Truthy(v)) return v;
            return null;
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        /// <summary>
        /// 卡面效果文本：卡自己的富文本 → 数据里与服务器明文一致的富文本 → 服务器明文。
        /// </summary>
        public static object CardText(Dictionary<string, object> card, string rich, string rawRich = null)
        {
            string rawString = rawRich ?? rich;
            object descRaw = Get(card, "descRaw");
            if (Truthy(descRaw))
                return Truthy(rich) && Equals(descRaw, rawString) ? (object)rich : descRaw;
            object desc = Get(card, "desc");
            if (Truthy(rich) && (!Truthy(desc) || Bare(RichText.RichTextPlain(rawString)) == Bare(desc)))
                return rich;
            return Truthy(desc) ? desc : (Truthy(rich) ? (object)rich : "");
        }

        /// <summary>把一张机变卡解析成显示字段（kind / name / desc / tier / icon / team / coin）。</summary>
        public static Dictionary<string, object> ResolveSpCard(Dictionary<string, object> card, string family, SpData data)
        {
            card = card ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object lookup(string table, object id) => data?.lookup == null ? null : data.lookup(table, id);
            object lookupRaw(string table, object id) => data?.lookupRaw == null ? null : data.lookupRaw(table, id);
            var choices = data?.choices;
            var choiceCards = Obj(Get(choices, "cards"));

            Dictionary<string, object> ByEffect(object list, object id)
            {
                if (!(list is List<object> arr) || !Truthy(id)) return null;
                foreach (var x in arr)
                    if (x is Dictionary<string, object> xd && Equals(Get(xd, "effectId"), id)) return xd;
                return null;
            }

            object cardId = Get(card, "id");
            object effectId = FirstTruthy(Get(card, "effectId"),
                !Truthy(Get(card, "itemId")) && cardId is string cid && Truthy(lookup("effects", cid)) ? cardId : null);
            var eff = effectId != null ? Obj(lookup("effects", effectId)) : null;
            object itemId = FirstTruthy(Get(card, "itemId"),
                effectId == null && cardId is string cid2 && Truthy(lookup("items", cid2)) ? cardId : null);
            var item = itemId != null ? Obj(lookup("items", itemId)) : null;

            object rawRich = FirstTruthy(
                itemId != null ? Get(Obj(lookupRaw("items", itemId)), "descRaw") : null,
                effectId != null ? Get(Obj(lookupRaw("effects", effectId)), "descRaw") : null) ?? "";

            var bounty = ByEffect(Get(choiceCards, "bounty"), effectId);
            var tactic = ByEffect(Get(choiceCards, "tactic"), effectId);
            object m = data?.assets;

            string kind = Get(card, "kind") as string == "item" || item != null ? "item"
                : Get(card, "kind") as string == "bounty" || bounty != null || family == "bounty" ? "bounty"
                : "tactic";
            object enemyKey = FirstTruthy(Get(card, "enemyKey"), Get(bounty, "enemyKey"),
                Get(Obj(Get(eff, "params")), "enemy_id"));
            object team = Nullish(Get(card, "team"), Get(tactic, "team"),
                (Get(eff, "decoIconId") as string) == "icon_team_buff");

            string icon;
            string tacticKind = FirstTruthy(Get(card, "tacticKind"), Get(tactic, "kind")) as string;
            if (item != null) icon = AssetUrls.ItemIconUrl(m, item);
            else if (kind == "bounty" && Truthy(enemyKey)) icon = AssetUrls.EnemyIconUrl(m, JsText(enemyKey));
            else if (tacticKind == "terrain") icon = AssetUrls.UiUrl(m, "buffIcon/icon_stage_buff");
            else if (tacticKind == "enemyDebuff") icon = AssetUrls.UiUrl(m, "buffIcon/icon_enemy_debuff");
            else icon = AssetUrls.UiUrl(m, "buffIcon/" + (Truthy(team) ? "icon_team_buff" : "icon_player_buff"));

            object tier = Get(card, "tier") is double td && !double.IsNaN(td) && !double.IsInfinity(td)
                ? (object)td : Nullish(Get(item, "tier"), Get(bounty, "tier"));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = kind,
                ["name"] = FirstTruthy(I18n.TName(Get(card, "name")), Get(item, "name"), Get(eff, "name"),
                    Get(bounty, "name"), Get(tactic, "name"), I18n.T("机变")),
                ["desc"] = FirstTruthy(
                    CardText(card, (Get(item, "descRaw") ?? Get(eff, "descRaw") ?? "") as string, rawRich as string),
                    Get(item, "desc"), Get(eff, "desc"), Get(bounty, "desc"), Get(tactic, "desc")) ?? "",
                ["tier"] = tier,
                ["icon"] = icon,
                ["team"] = Truthy(team),
                ["coin"] = Nullish(Get(card, "coin"), Get(bounty, "coin"), Get(eff, "enemyPrice")),
            };
        }

        /// <summary>这张卡是否显示「选择中」：请求还没落到公共态、卡还空着。</summary>
        public static bool PickBusy(object busyIdx, Dictionary<string, object> card, object mine)
        {
            return busyIdx != null && card != null && Equals(busyIdx, Get(card, "idx"))
                && mine == null && !Truthy(Get(card, "takenBy"));
        }

        static bool HasPick(SpState sp, string myId)
        {
            if (sp?.pickOf == null) return false;
            foreach (var kv in sp.pickOf) if (kv.Key == myId) return true;
            return false;
        }

        /// <summary>我现在能不能选这张卡（我的回合、我还没选、卡没被拿走 / 没售罄、没有在途请求）。</summary>
        public static bool CardPickable(SpState sp, SpCard card, string myId, bool solo, object busyIdx = null)
        {
            if (sp == null || card == null) return false;
            bool myTurn = solo || sp.turnPid == myId;
            return myTurn && !HasPick(sp, myId) && !Truthy(card.takenBy)
                && !Truthy(Get(card.rec, "soldOut")) && busyIdx == null;
        }

        static SpCard FindCard(SpState sp, object idx)
        {
            if (sp?.cards == null) return null;
            foreach (var c in sp.cards) if (c != null && Equals(c.idx, idx)) return c;
            return null;
        }

        /// <summary>两次点击：可选的卡第一下选中、再点同一张确认；别的卡不改变状态。</summary>
        public static Dictionary<string, object> SpTap(object armed, object idx, bool pickable)
        {
            if (!pickable || !(idx is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d))
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["armed"] = armed, ["pick"] = null };
            if (Equals(armed, idx))
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["armed"] = null, ["pick"] = idx };
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["armed"] = idx, ["pick"] = null };
        }

        /// <summary>仍然有效的选择（我的回合、卡还在、没有在途请求），否则 null。</summary>
        public static object ArmedCard(object armed, SpState sp, string myId, bool solo, object busyIdx = null)
        {
            if (armed == null || sp == null) return null;
            var card = FindCard(sp, armed);
            return CardPickable(sp, card, myId, solo, busyIdx) ? armed : null;
        }

        /// <summary>队伍面板上的取牌顺序：playerId → 'done' | 'turn'（单人 / 个人选择为空）。</summary>
        public static List<KeyValuePair<string, string>> SpMarks(SpState sp, bool solo)
        {
            var outp = new List<KeyValuePair<string, string>>();
            if (sp == null || solo || sp.order == null) return outp;
            foreach (var pid in sp.order)
            {
                if (HasPick(sp, pid)) outp.Add(new KeyValuePair<string, string>(pid, "done"));
                else if (sp.turnPid == pid) outp.Add(new KeyValuePair<string, string>(pid, "turn"));
            }
            return outp;
        }
    }
}
