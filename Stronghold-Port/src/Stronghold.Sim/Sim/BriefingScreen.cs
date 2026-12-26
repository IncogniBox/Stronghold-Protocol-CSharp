// Stronghold.Sim / BriefingScreen.cs
//
// 逐行移植自 screens/briefing.js 的纯判定：单人 / 就绪人数 / 首领卡 / 首领能力条目 /
// 战场池文案 / 准备按钮的三态与禁用门。数据表与引擎查询由宿主注入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BriefingScreen
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        static string StrOr(object v, string fallback)
            => Truthy(v) ? DataUtils.JsString(v) : fallback;

        /// <summary>
        /// 简报屏的派生事实。`enemyOf` / `bossOf` / `stageOf` 对应 gd.enemy / gd.boss / gd.stage。
        /// </summary>
        public static Dictionary<string, object> Facts(
            Dictionary<string, object> pub,
            Dictionary<string, object> room,
            object myId,
            Dictionary<string, object> config,
            Func<string, object> enemyOf,
            Func<string, object> bossOf,
            Func<string, object> stageOf)
        {
            if (pub == null) return null;

            object modeId = Get(pub, "modeId");
            string modeText = Truthy(modeId) ? DataUtils.JsString(modeId) : "";
            bool solo = Equals(Get(room, "mode"), "solo")
                || modeText.IndexOf("single", StringComparison.Ordinal) >= 0;

            var players = GameLogicShared.SortedPlayers(pub);
            Dictionary<string, object> me = null;
            var rows = new List<object>();
            int readyN = 0;
            foreach (var p in players)
            {
                bool ready = Truthy(Get(p, "ready"));
                if (ready) readyN++;
                bool isMe = Equals(Get(p, "playerId"), myId);
                if (isMe) me = p;
                rows.Add(KitShared.M(
                    "playerId", Get(p, "playerId"),
                    "name", Get(p, "name"),
                    "ready", ready,
                    "me", isMe));
            }
            bool meReady = me != null && Truthy(Get(me, "ready"));
            bool reroll = Truthy(Get(pub, "rerollVote"));

            object mode = Get(Get(config, "modes"), modeId is string mid ? mid : DataUtils.JsString(modeId));

            object boss = Truthy(Get(pub, "bossId")) ? bossOf(DataUtils.JsString(Get(pub, "bossId"))) : null;
            object bossEnemy = Truthy(boss) ? enemyOf(DataUtils.JsString(Get(boss, "enemyKey"))) : null;
            object bossIconKey = Get(boss, "enemyKey");

            var abilities = new List<object>();
            if (Truthy(boss) && Get(boss, "abilities") is List<object> list)
            {
                abilities.AddRange(list.Take(3));
            }

            object stage = Truthy(Get(pub, "stageId")) ? stageOf(DataUtils.JsString(Get(pub, "stageId"))) : null;
            string stageName = StrOr(Get(stage, "name"), StrOr(Get(pub, "stageId"), "—"));

            var modeStages = Get(mode, "stages") as List<object>;
            int poolN = modeStages?.Count ?? 0;
            string pool = poolN > 1 ? "战场随机（共" + GameLogicShared.JsNum(poolN) + "张）"
                : poolN == 1 ? "战场固定" : "";

            object bossRound = Get(mode, "bossRound");
            if (bossRound == null) bossRound = Get(pub, "lastRound");
            if (bossRound == null) bossRound = 14.0;

            object revision = Get(pub, "setupRevision");
            if (revision == null) revision = 0.0;

            return KitShared.M(
                "solo", solo,
                "players", rows,
                "readyN", (double)readyN,
                "me", me != null,
                "meReady", meReady,
                "reroll", reroll,
                "bossName", StrOr(Get(bossEnemy, "name"), StrOr(Get(boss, "name"), "未知领袖")),
                "bossIconKey", bossIconKey,
                "bossEnemy", bossEnemy != null,
                "bossAbilities", abilities,
                "bossRound", bossRound,
                "stageName", stageName,
                "pool", pool,
                "factions", UiEnemies.FactionTypes(Get(pub, "factions") as List<object>),
                "setupRevision", revision,
                "buttonIcon", meReady ? "check" : me != null ? "play" : "eye",
                "buttonLabel", meReady ? "已就绪" : me != null ? "准备就绪" : "观战中",
                "buttonActive", meReady,
                "buttonDisabled", meReady || me == null || reroll,
                "canReady", !meReady && me != null);
        }
    }
}
