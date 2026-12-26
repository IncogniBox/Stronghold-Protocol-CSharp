// Stronghold.Sim / GameActions.cs
//
// 逐行移植自 ui/gameActions.js 的纯逻辑：对局意图（g.*）的 payload 造型、成功音效表、
// 落点被拒时的「要一帧完整 m.public」自愈判定（2 秒节流）、商店刷新的单飞门、
// 以及「卸下装备」的房间档 / 玩家档开关。网络、音效、提示由宿主注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class GameActions
    {
        /// <summary>两次「要一帧完整 m.public」之间的最短间隔（JS 的 PUBLIC_FULL_ASK_MS）。</summary>
        public const double PUBLIC_FULL_ASK_MS = 2000;

        /// <summary>意图成功后播的音效（JS 的 SUCCESS_SFX）。</summary>
        public static readonly Dictionary<string, string> SUCCESS_SFX =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["g.buy"] = "buy", ["g.sell"] = "sell", ["g.refresh"] = "refresh", ["g.freeze"] = "freeze",
                ["g.levelUp"] = "levelup", ["g.move"] = "drop", ["g.equip"] = "equip", ["g.art"] = "artPlace",
                ["g.reward"] = "pick", ["g.choice"] = "pick", ["g.band"] = "confirm", ["g.bandSkip"] = "back",
                ["g.infoReady"] = "ready", ["g.emote"] = "emote", ["g.destroy"] = "back", ["g.unequip"] = "back",
            };

        /// <summary>落点类意图（拖拽落子 / 配装 / 战术道具）：被服务器判非法时部署场可能已经漂了。</summary>
        static readonly HashSet<string> PLACEMENT_INTENTS =
            new HashSet<string>(StringComparer.Ordinal) { "g.move", "g.equip", "g.art" };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 Number.isInteger（NaN / Infinity / 非数 / 小数都不算）。</summary>
        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>
        /// 成功时要播的音效：`opts.sfx === undefined ? SUCCESS_SFX[t] : opts.sfx`，再按真值取（空串 / false / 0
        /// 都当没有）。返回 null 表示不播。
        /// </summary>
        public static string SuccessSfx(string t, object optsSfx)
        {
            object s = ReferenceEquals(optsSfx, JsJson.Undefined)
                ? (SUCCESS_SFX.TryGetValue(t, out var v) ? (object)v : null)
                : optsSfx;
            if (!Truthy(s)) return null;
            return s as string ?? DataUtils.JsString(s);
        }

        /// <summary>没有给 `opts.sfx`（JS 的 undefined）时的音效。</summary>
        public static string SuccessSfx(string t) => SuccessSfx(t, JsJson.Undefined);

        /// <summary>这个意图是不是落点类（`g.move` / `g.equip` / `g.art`）。</summary>
        public static bool IsPlacementIntent(string t) => PLACEMENT_INTENTS.Contains(t);

        /// <summary>失败时要不要向服务器要一帧完整 m.public：落点类且错误码是 BAD_TILE / BAD_TARGET。</summary>
        public static bool ErrorAsksPublicFull(string t, object code)
            => IsPlacementIntent(t) && (Equals(code, "BAD_TILE") || Equals(code, "BAD_TARGET"));

        /// <summary>失败时要不要弹错误提示（`unless quiet`）。</summary>
        public static bool ErrorToasts(object quiet) => !Truthy(quiet);

        /// <summary>现在能不能发出自愈请求（JS：`now - last < 2000` 就返回；时钟倒退也算可以）。</summary>
        public static bool CanAskPublicFull(double now, double lastAskedAt)
            => !(now - lastAskedAt < PUBLIC_FULL_ASK_MS);

        /// <summary>
        /// 商店刷新的单飞门：上一次 `g.refresh` 还在路上时再点直接丢掉（返回 false），否则占位（返回 true）。
        /// </summary>
        public static bool TryBeginRefresh(ref bool pending)
        {
            if (pending) return false;
            pending = true;
            return true;
        }

        /// <summary>刷新请求结束（成功或失败）后放行。</summary>
        public static void EndRefresh(ref bool pending) => pending = false;

        /// <summary>
        /// 「卸下装备」的当前档位：房间声明（`unequip: "allow"`）或玩家自己的选择，任一为真即允许；
        /// 缺省档下界面不画那个按钮。
        /// </summary>
        public static bool UnequipAllowed(bool roomOn, bool selfOn) => roomOn || selfOn;

        // ---- 意图 payload 造型（actions.* 的字段构造） ----

        /// <summary>`g.move`：有朝向才带 `dir`（服务器缺省 RIGHT）。</summary>
        public static Dictionary<string, object> MoveFields(object uid, object to, object dir)
            => Truthy(dir)
                ? KitShared.M("uid", uid, "to", to, "dir", dir)
                : KitShared.M("uid", uid, "to", to);

        /// <summary>`g.equip`：替换对话框选了装备（整数）才带 `replaceUid`。</summary>
        public static Dictionary<string, object> EquipFields(object itemUid, object targetUid, object replaceUid)
            => IsInteger(replaceUid)
                ? KitShared.M("itemUid", itemUid, "targetUid", targetUid, "replaceUid", replaceUid)
                : KitShared.M("itemUid", itemUid, "targetUid", targetUid);

        /// <summary>`g.art`：有朝向才带 `dir`。</summary>
        public static Dictionary<string, object> ArtFields(object itemUid, object row, object col, object dir)
            => Truthy(dir)
                ? KitShared.M("itemUid", itemUid, "row", row, "col", col, "dir", dir)
                : KitShared.M("itemUid", itemUid, "row", row, "col", col);

        /// <summary>`g.choice`：没点具体选项（undefined）时只发下标。</summary>
        public static Dictionary<string, object> ChoiceFields(object idx) => KitShared.M("idx", idx);

        /// <summary>`g.choice` 带选项 id（null 也算「带了」）。</summary>
        public static Dictionary<string, object> ChoiceFields(object idx, object choiceId)
            => KitShared.M("idx", idx, "choiceId", choiceId);

        /// <summary>`g.watch`：只带队伍面板里点到的真人（非空字符串）才带 `playerId`。</summary>
        public static Dictionary<string, object> WatchFields(object fieldId)
            => KitShared.M("fieldId", fieldId);

        /// <summary>`g.watch` 带被观察的玩家。</summary>
        public static Dictionary<string, object> WatchFields(object fieldId, object playerId)
            => playerId is string s && s.Length > 0
                ? KitShared.M("fieldId", fieldId, "playerId", s)
                : KitShared.M("fieldId", fieldId);

        /// <summary>`g.offer` / `g.offerRefresh` 的意图名。</summary>
        public static string OfferType(bool refresh) => refresh ? "g.offerRefresh" : "g.offer";

        static object MemberOrUndefined(Dictionary<string, object> d, string k)
            => d != null && d.ContainsKey(k) ? d[k] : JsJson.Undefined;

        /// <summary>`g.offer` 的字段：`{ offerId, pluginId, seq, idx, cardId }`（缺的键是 undefined，序列化时丢掉）。</summary>
        public static Dictionary<string, object> OfferFields(Dictionary<string, object> offer, object idx)
            => OfferFields(offer, idx, JsJson.Undefined);

        /// <summary>`g.offer` 的字段（带 cardId）。</summary>
        public static Dictionary<string, object> OfferFields(Dictionary<string, object> offer, object idx, object cardId)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["offerId"] = MemberOrUndefined(offer, "id"),
                ["pluginId"] = MemberOrUndefined(offer, "pluginId"),
                ["seq"] = MemberOrUndefined(offer, "seq"),
                ["idx"] = idx,
                ["cardId"] = cardId,
            };

        /// <summary>`g.pause`：`{ on: !!on }`。</summary>
        public static Dictionary<string, object> PauseFields(object on) => KitShared.M("on", Truthy(on));
    }
}
