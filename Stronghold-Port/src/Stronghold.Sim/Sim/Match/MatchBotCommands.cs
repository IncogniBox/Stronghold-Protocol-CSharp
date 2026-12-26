// Stronghold.Sim / Match/MatchBotCommands.cs
//
// 逐行移植自上游 0.4 `server/match/bot.js` 的 `botUseCommand`：机器人在备战里是否、对谁使用策略指令。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        static readonly string[] COMMAND_MARK_KEYS =
        {
            "skill_mark_char_inst_tag", "skill_mark_pos_grow_use_cnt", "skill_add_pos_effect_enemy",
            "skill_mark_shop_equip_tag", "skill_layer_limit_grow_round", "skill_garr_event_extra_exec",
        };

        /// <summary>
        /// `botUseCommand(m, ps, battleMarks)`：可用的指令才用；标记类指令只在 `battleMarks` 那一轮用；
        /// 跳过不可逆的扣血 / 卖干员层数指令与买不起的商店装备折扣。
        /// </summary>
        public static bool BotUseCommand(IMatchBotPrepHost m, MatchPlayerState ps, bool battleMarks = false)
        {
            var skill = MatchBandCommands.CommandSkill(ps);
            var view = MatchBandCommands.CommandView(ps);
            if (skill == null || view == null || !Truthy(Get(view, "usable"))) return false;
            var targets = Get(view, "targets") as List<object> ?? new List<object>();
            if (targets.Count == 0) return false;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in Get(skill, "buffs") as List<object> ?? new List<object>())
                if (Get(raw, "key") is string k) keys.Add(k);
            bool mark = COMMAND_MARK_KEYS.Any(keys.Contains);
            if (mark != battleMarks) return false;
            // [ASSUMED] 不可逆的扣血 / 卖干员层数指令不用；买不起的商店装备折扣也不用
            if (keys.Contains("skill_drop_hp_to_low_gain_coin") || keys.Contains("skill_sell_char_bond_layer"))
                return false;
            if (keys.Contains("skill_next_equip_buy_discount") && ps.funds < Num(Get(view, "currentCost")) + 1)
                return false;
            object target = targets[0];
            if (Equals(Get(view, "targetType"), "COMMON_CHESS"))
            {
                bool transform = keys.Contains("skill_transform_char_up_tier")
                    || keys.Contains("skill_remove_gain_bond_char");
                Func<object, double> score = t =>
                {
                    var p = ps.Find(Num(Get(t, "uid"), double.NaN));
                    if (p == null) return 0;
                    return ps.gd.TierOf(Get(p, "id") as string) * 10
                        + ((Get(p, "items") as List<object>)?.Count ?? 0)
                        + (ps.board.Values.Any(x => ReferenceEquals(x, p)) ? 100 : 0);
                };
                target = transform ? targets.OrderBy(score).First() : targets.OrderByDescending(score).First();
            }
            if (keys.Contains("skill_add_pos_effect_enemy") && Equals(Get(view, "targetType"), "MAP_TILE"))
            {
                // [ASSUMED] 优先选这一回合敌人路线（地面 + 飞行）之外的第一个合法格
                HashSet<string> path = null;
                try
                {
                    path = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var route in Field(m, ps).routes)
                        foreach (var k in route.tiles) path.Add(k);
                }
                catch { path = null; }
                if (path != null && path.Count > 0)
                {
                    var off = targets.FirstOrDefault(t =>
                        MatchBoard.IsInteger(MatchBoard.JsNumber(Get(t, "row")))
                        && MatchBoard.IsInteger(MatchBoard.JsNumber(Get(t, "col")))
                        && !path.Contains(MatchBoard.TileKey(Get(t, "row"), Get(t, "col"))));
                    if (off != null) target = off;
                }
            }
            var res = MatchBandCommands.UseCommand(ps, Get(view, "effectId") as string,
                target as Dictionary<string, object>);
            return Truthy(Get(res, "ok"));
        }
    }
}
