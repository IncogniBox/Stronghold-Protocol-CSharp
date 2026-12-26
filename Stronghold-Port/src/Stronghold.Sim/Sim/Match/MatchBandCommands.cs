// Stronghold.Sim / Match/MatchBandCommands.cs
//
// 逐行移植自原工程 server/match/bandCommands.js（规程 指令：策略技能链、拥有态、准备期目标与替换草稿）。
// 没有赛季 / id 开关：没有 skills 的策略照旧走原来的策略实现。
// [ASSUMED] ROUND_RESET 在进入休整期时回满；冷却 N 在 R 回合用掉后 R+N 回合就绪。换走再换回保留指令的费用、
// 冷却与全场库存，所以 ALL_LIMIT 指令不能靠草稿补充。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条指令技能的使用状态。</summary>
    public sealed class CommandRecord
    {
        public double currentCost, used, round, readyRound, totalUsed;
    }

    /// <summary>规程 指令的拥有态（JS 的 `ps.command`）。</summary>
    public sealed class MatchCommandState
    {
        public string bandId;
        public string currentEffectId;
        public Dictionary<string, CommandRecord> records = new Dictionary<string, CommandRecord>(StringComparer.Ordinal);
        public bool swapped;
    }

    /// <summary>指令替换草稿（JS 的 `ps.commandDrafts[i]`）。</summary>
    public sealed class CommandDraft
    {
        public string id;
        public string choiceId;
        public List<string> cards = new List<string>();
    }

    public static class MatchBandCommands
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>`{ ...b.bb, ...b.bbStr }`。</summary>
        public static Dictionary<string, object> ParamsOf(Dictionary<string, object> b)
        {
            var p = new Dictionary<string, object>(StringComparer.Ordinal);
            var bb = Obj(b, "bb");
            if (bb != null) foreach (var kv in bb) p[kv.Key] = kv.Value;
            var bs = Obj(b, "bbStr");
            if (bs != null) foreach (var kv in bs) p[kv.Key] = kv.Value;
            return p;
        }

        /// <summary>`skillRows(ps)`：数据里所有策略的 skills 行。</summary>
        public static List<Dictionary<string, object>> SkillRows(MatchPlayerState ps)
        {
            var outp = new List<Dictionary<string, object>>();
            if (!(Get(ps.gd.Raw, "bands") is Dictionary<string, object> bands)) return outp;
            foreach (var band in bands.Values)
            {
                if (!(band is Dictionary<string, object> bd)) continue;
                foreach (var raw in Arr(bd, "skills") ?? new List<object>())
                    if (raw is Dictionary<string, object> row) outp.Add(row);
            }
            return outp;
        }

        public static Dictionary<string, object> CommandSkill(MatchPlayerState ps)
        {
            if (ps.command == null) return null;
            string id = ps.command.currentEffectId;
            return SkillRows(ps).FirstOrDefault(s => Equals(Get(s, "effectId"), id));
        }

        /// <summary>战斗输入与盟约 / 指令显示都读的效果 id 映射。</summary>
        public static Dictionary<string, string> CommandBondOverrides(MatchPlayerState ps)
        {
            var overrides = new Dictionary<string, string>(StringComparer.Ordinal);
            void Apply(List<object> buffs)
            {
                foreach (var raw in buffs ?? new List<object>())
                {
                    if (!(raw is Dictionary<string, object> b)) continue;
                    if (!Equals(Get(b, "key"), "auto_chess_effect_replace")) continue;
                    foreach (var kv in ParamsOf(b))
                        if (kv.Value is string sv) overrides[kv.Key] = sv;
                }
            }
            if (ps != null)
            {
                Apply(Arr(ps.bandId != null ? ps.gd.Band(ps.bandId) : null, "buffs"));
                Apply(Arr(CommandSkill(ps), "buffs"));
            }
            return overrides;
        }

        /// <summary>结束时是否保留余钱（指令里有 coin_carry_over，或这条策略原本就保留）。</summary>
        public static bool KeepsFunds(MatchPlayerState ps)
        {
            if (ps.command != null)
                return (Arr(CommandSkill(ps), "buffs") ?? new List<object>()).Any(raw =>
                    raw is Dictionary<string, object> b && Equals(Get(b, "key"), "coin_carry_over"));
            return ps.gd.LeftoverKeptBands.Contains(ps.bandId);
        }

        static CommandRecord NewRecord(Dictionary<string, object> skill, double round) => new CommandRecord
        {
            currentCost = Num(Get(skill, "cost")), used = 0, round = round, readyRound = 0, totalUsed = 0,
        };

        /// <summary>选中的草稿效果会重建记录（0.4.2 #1023）；升级路径仍保留原记录。</summary>
        static void Activate(MatchPlayerState ps, Dictionary<string, object> skill, bool fresh = false)
        {
            var c = ps.command;
            string effectId = Get(skill, "effectId") as string;
            c.currentEffectId = effectId;
            if (fresh) c.records[effectId] = NewRecord(skill, ps.m.Round);
            else if (!c.records.ContainsKey(effectId)) c.records[effectId] = NewRecord(skill, ps.m.Round);
            var state = c.records[effectId];
            if (state.round != ps.m.Round) { state.round = ps.m.Round; state.used = 0; }
            ps.Dirty();
        }

        /// <summary>状态转移调用，视图永不调用。升级是单调的，包括盟约人数解锁。</summary>
        public static void SyncCommand(MatchPlayerState ps)
        {
            var band = ps.bandId != null ? ps.gd.Band(ps.bandId) : null;
            var skills = Arr(band, "skills");
            if (skills == null || skills.Count == 0) { if (ps.command != null) ps.command = null; return; }
            if (ps.command == null || ps.command.bandId != ps.bandId)
            {
                ps.command = new MatchCommandState { bandId = ps.bandId, currentEffectId = null };
                Activate(ps, skills[0] as Dictionary<string, object>);
            }
            for (int guard = 0; guard < 74; guard++)
            {
                var s = CommandSkill(ps);
                if (s == null || Get(s, "next") == null) break;
                var unlock = Arr(s, "unlockParam") ?? new List<object>();
                string a = unlock.Count > 0 ? Convert.ToString(unlock[0], CultureInfo.InvariantCulture) : null;
                string b = unlock.Count > 1 ? Convert.ToString(unlock[1], CultureInfo.InvariantCulture) : null;
                string unlockType = Get(s, "unlockType") as string;
                bool unlocked = unlockType == "band_skill_load_by_round" ? ps.m.Round >= Num(a)
                    : unlockType == "band_skill_load_by_shop_lv" ? ShopLevel(ps) >= Num(a)
                    : unlockType == "band_skill_load_by_coin_cost" ? Num(Get(ps.stats, "gold")) >= Num(a)
                    : unlockType == "band_skill_load_by_bond_act_count"
                        ? (Obj(ps.bonds, a) is Dictionary<string, object> bs ? Num(Get(bs, "count")) : 0) >= Num(b)
                        : false;
                if (!unlocked) break;
                string nextId = Get(s, "next") as string;
                var next = SkillRows(ps).FirstOrDefault(row => Equals(Get(row, "effectId"), nextId));
                if (next == null) break;
                var old = ps.command.records.TryGetValue(Get(s, "effectId") as string ?? "", out var o) ? o : null;
                Activate(ps, next);
                // [ASSUMED] 升级只提高本回合额度，不返还本回合已用掉的次数。
                if (old != null && old.round == ps.m.Round
                    && ps.command.records.TryGetValue(nextId, out var nextState))
                    nextState.used = old.used;
            }
        }

        public static void BeginCommandPrep(MatchPlayerState ps)
        {
            SyncCommand(ps);
            if (ps.command == null) return;
            foreach (var state in ps.command.records.Values)
                if (state.round != ps.m.Round) { state.round = ps.m.Round; state.used = 0; }
            // [ASSUMED] 标记撑过本回合的普通战斗与它的联防，然后过期；宝箱留到被碰到。
            ps.commandMarks = (ps.commandMarks ?? new List<Dictionary<string, object>>())
                .Where(mark => Truthy(Get(mark, "persistent")) || Num(Get(mark, "round"), -1) == ps.m.Round).ToList();
        }

        /// <summary>在下一块场地构建前应用已验证的战果（被碰掉的宝箱不在联防里回来）。</summary>
        public static void ReconcileCommandChests(MatchPlayerState ps, object result)
        {
            var chests = Arr(result as Dictionary<string, object>, "commandChests");
            if (chests == null) return;
            var lost = new HashSet<object>(chests.OfType<Dictionary<string, object>>()
                .Where(c => !Truthy(Get(c, "alive"))).Select(c => Get(c, "id")));
            if (lost.Count == 0) return;
            ps.commandMarks = (ps.commandMarks ?? new List<Dictionary<string, object>>())
                .Where(m => !lost.Contains(Get(m, "id"))).ToList();
        }

        static double ShopLevel(MatchPlayerState ps) => Num(Get(ps.shop, "level"), 1);

        static List<Dictionary<string, object>> ShopSlotsOf(MatchPlayerState ps)
            => (Get(ps.shop, "slots") as List<object>)?.Select(x => x as Dictionary<string, object>).ToList()
                ?? new List<Dictionary<string, object>>();

        static bool HasBuff(List<object> buffs, string key)
            => (buffs ?? new List<object>()).Any(raw => raw is Dictionary<string, object> b && Equals(Get(b, "key"), key));

        /// <summary>自己棋盘 / 整备区的干员、商店报价或地块。这些服务端校验过的目标驱动客户端高亮。</summary>
        public static List<object> CommandTargets(MatchPlayerState ps, Dictionary<string, object> skill = null)
        {
            skill = skill ?? CommandSkill(ps);
            if (skill == null) return new List<object>();
            var buffs = Arr(skill, "buffs") ?? new List<object>();
            bool Has(string key) => HasBuff(buffs, key);
            string targetType = Get(skill, "targetType") as string;
            if (targetType == "NO_TARGET") return new List<object> { new Dictionary<string, object>(StringComparer.Ordinal) };
            if (targetType == "COMMON_CHESS")
            {
                var pieces = ps.board.Values.Concat(ps.hand.Where(p => p != null)).ToList();
                var outp = new List<object>();
                foreach (var p in pieces)
                {
                    if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                    string id = Get(p, "id") as string;
                    bool markGoldCond = buffs.Any(raw => raw is Dictionary<string, object> b
                        && Equals(Get(b, "key"), "skill_mark_char_inst_tag")
                        && Equals(Get(ParamsOf(b), "cond"), "gold"));
                    if (Has("skill_upgrade_char") || markGoldCond)
                    {
                        if (ps.gd.IsGolden(id) || ps.gd.GoldenIdOf(id) == null) continue;
                    }
                    if (Has("skill_trigger_garr_event") || Has("skill_garr_event_extra_exec"))
                    {
                        var buff = buffs.OfType<Dictionary<string, object>>()
                            .FirstOrDefault(b => Equals(Get(b, "key"), "skill_trigger_garr_event")
                                || Equals(Get(b, "key"), "skill_garr_event_extra_exec"));
                        string ev = buff != null ? Get(ParamsOf(buff), "event") as string : null;
                        var rec = ps.gd.Chess(id);
                        var gids = Arr(rec, "garrisonIds") ?? new List<object>();
                        bool any = gids.Any(gid => Equals(Get(ps.gd.Garrison(gid as string), "eventType"), ev));
                        if (!any) continue;
                    }
                    outp.Add(KitShared.M("uid", Get(p, "uid")));
                }
                return outp;
            }
            if (targetType == "SHOP_SLOT")
            {
                var outp = new List<object>();
                var slots = ShopSlotsOf(ps);
                for (int slot = 0; slot < slots.Count; slot++)
                {
                    var s = slots[slot];
                    if (s == null || Truthy(Get(s, "sold"))) continue;
                    string wantKind = Get(skill, "targetFilterType") as string == "EQUIP" ? "item" : "chess";
                    if (!Equals(Get(s, "kind"), wantKind)) continue;
                    if (Has("skill_mark_shop_equip_tag"))
                    {
                        var item = ps.gd.Item(Get(s, "id") as string);
                        if (item == null || !Equals(Get(item, "itemType"), "EQUIP")
                            || (Convert.ToString(Get(item, "desc"), CultureInfo.InvariantCulture) ?? "").Contains("装备时销毁")) continue;
                    }
                    outp.Add(KitShared.M("slot", (double)slot));
                }
                return outp;
            }
            if (targetType != "MAP_TILE") return new List<object>();
            var stage = ps.gd.Stage(ps.m.StageId);
            var field = ps.m.DeployFieldOf(ps);
            var deploy = ps.DeployMap();
            var res = new List<object>();
            for (int row = 9; row <= 12; row++)
                for (int col = 2; col <= 10; col++)
                {
                    var rc = MatchBoard.FieldTile(field, row, col);
                    var rows = Arr(stage, "rows");
                    object tileKey = null;
                    if (rows != null && rc[0] >= 0 && rc[0] < rows.Count)
                    {
                        // 地图行是字符串（每个字符一个地块键）；也兼容数组形状
                        if (rows[rc[0]] is string rowStr)
                        {
                            if (rc[1] >= 0 && rc[1] < rowStr.Length) tileKey = rowStr[rc[1]].ToString();
                        }
                        else if (rows[rc[0]] is List<object> rowArr && rc[1] >= 0 && rc[1] < rowArr.Count)
                            tileKey = rowArr[rc[1]];
                    }
                    var tiles = Obj(stage, "tiles");
                    var tile = tileKey != null && tiles != null && tiles.TryGetValue(Convert.ToString(tileKey, CultureInfo.InvariantCulture), out var tv)
                        ? tv as Dictionary<string, object> : null;
                    if (!MatchBoard.InField(row, col) || tile == null
                        || !Equals(Get(tile, "passable"), "ALL")) continue;
                    if (Get(skill, "targetFilterType") as string == "PASSABLE_AND_BUILDABLE"
                        && (!deploy.ContainsKey(MatchBoard.TileKey(row, col)) || ps.board.Has(MatchBoard.TileKey(row, col)))) continue;
                    if ((ps.commandMarks ?? new List<Dictionary<string, object>>()).Any(m =>
                        Num(Get(m, "row"), -1) == row && Num(Get(m, "col"), -1) == col
                        && (Truthy(Get(m, "persistent")) || Num(Get(m, "round"), -1) == ps.m.Round))) continue;
                    res.Add(KitShared.M("row", (double)row, "col", (double)col));
                }
            return res;
        }

        public static Dictionary<string, object> CommandView(MatchPlayerState ps)
        {
            var s = CommandSkill(ps);
            if (s == null) return null;
            string effectId = Get(s, "effectId") as string;
            var state = ps.command.records.TryGetValue(effectId, out var st) ? st : new CommandRecord();
            double used = state.round == ps.m.Round ? state.used : 0;
            string availType = Get(s, "availType") as string;
            double availCount = Num(Get(s, "availCount"));
            object usesLeft = availType == "ALL_LIMIT" ? (object)Math.Max(0, availCount - state.totalUsed)
                : availType == "ROUND_RESET" ? (object)Math.Max(0, availCount - used) : null;
            double cooldown = Math.Max(0, state.readyRound - ps.m.Round);
            bool specialRecruit = Truthy(Get(s, "unusableAtSpecialRecruit")) && ps.offers.Count > 0;
            string type = Get(s, "type") as string;
            var band = BandOfSkill(ps, effectId);
            bool ezhan = band != null && Equals(Get(band, "bandId"), StardustBondsMeta.BAND_EZHAN);
            string reason = type == "NONE" ? "locked" : type != "ACTIVE" ? "passive"
                : cooldown > 0 ? "cooldown" : (usesLeft is double l && l == 0) ? "exhausted" : specialRecruit ? "specialRecruit"
                : ps.funds < state.currentCost ? "funds" : null;
            if (ezhan && type == "ACTIVE" && StardustBondsMeta.EzhanCount(ps) < 2) reason = "locked";
            var outp = KitShared.M(
                "effectId", effectId,
                "bandId", Get(band, "bandId"),
                "iconId", Get(band, "iconId"),
                "type", type,
                "baseCost", Num(Get(s, "cost")),
                "currentCost", state.currentCost,
                "availType", availType,
                "usesLeft", usesLeft,
                "cooldown", cooldown,
                "reason", reason,
                "usable", reason == null && ps.Gate() == null,
                "unlockType", Get(s, "unlockType"),
                "unlockParam", new List<object>(Arr(s, "unlockParam") ?? new List<object>()),
                "next", Get(s, "next"),
                "targetType", Get(s, "targetType"),
                "targetFilterType", Get(s, "targetFilterType"),
                "targetTip", Get(s, "targetTip"),
                "desc", Get(s, "desc"),
                "descRaw", Get(s, "descRaw"),
                "targets", type == "ACTIVE" ? CommandTargets(ps, s) : new List<object>());
            if (ezhan)
            {
                outp["counter"] = StardustBondsMeta.EzhanCount(ps);
                outp["counterMax"] = (double)StardustBondsMeta.EzhanCap(ps);
            }
            return outp;
        }

        static Dictionary<string, object> BandOfSkill(MatchPlayerState ps, string effectId)
        {
            if (!(Get(ps.gd.Raw, "bands") is Dictionary<string, object> bands)) return null;
            foreach (var band in bands.Values)
            {
                if (!(band is Dictionary<string, object> bd)) continue;
                if ((Arr(bd, "skills") ?? new List<object>()).Any(raw =>
                    raw is Dictionary<string, object> row && Equals(Get(row, "effectId"), effectId))) return bd;
            }
            return null;
        }

        /// <summary>先校验，再备好所有随机抽取，最后一次性付费并提交效果。</summary>
        public static Dictionary<string, object> UseCommand(MatchPlayerState ps, string effectId,
            Dictionary<string, object> target)
        {
            var gate = ps.Gate();
            if (gate != null) return gate;
            SyncCommand(ps);
            var s = CommandSkill(ps);
            var view = CommandView(ps);
            if (s == null || !Equals(Get(s, "effectId"), effectId)) return MatchCommon.Fail("BAD_TARGET");
            string reason = Get(view, "reason") as string;
            if (reason != null) return MatchCommon.Fail(reason == "funds" ? "NO_FUNDS" : "BAD_TARGET", reason);
            bool targetOk = target != null && (Get(view, "targets") as List<object> ?? new List<object>()).Any(t =>
                t is Dictionary<string, object> td && td.Count == target.Count
                && td.All(kv => target.TryGetValue(kv.Key, out var v) && Equals(v, kv.Value)));
            if (!targetOk) return MatchCommon.Fail("BAD_TARGET");
            var plan = MatchBandCommandEffects.Plan(ps, s, target ?? new Dictionary<string, object>(StringComparer.Ordinal),
                RngOf(ps));
            if (plan == null) return MatchCommon.Fail("BAD_TARGET");
            var state = ps.command.records[effectId];
            double cost = state.currentCost;
            ps.Spend(cost);
            state.used++;
            state.totalUsed++;
            if (Equals(Get(s, "availType"), "COOLDOWN"))
                state.readyRound = ps.m.Round + (plan.cooldown ?? Num(Get(s, "availCount")));
            foreach (var raw in Arr(s, "buffs") ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> b)) continue;
                string key = Get(b, "key") as string;
                if (key == "skill_cost_round_grow_reset_on_use" || key == "skill_cost_reduce_on_buy_bond"
                    || key == "stardust_band_hundun")
                    state.currentCost = Num(Get(s, "cost"));
                if (key == "skill_cost_grow_per_use") state.currentCost += Num(Get(ParamsOf(b), "count"));
            }
            plan.apply?.Invoke();
            ps.AfterSpend(cost, "command");
            ps.Recompute();
            return MatchCommon.Ok();
        }

        internal static Rng RngOf(MatchPlayerState ps) => ps.m.MetaRng ?? ps.m.ShopRng;

        // ---- 0.4.2 草稿链规则（#1023）：起始行、可否作为卡片、当前链的一行 --------------------------------------
        static readonly HashSet<string> PREP_STARTED_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            "PREP", "COMBAT", "UNITE", "SETTLE", "FINAL_ASSAULT", "HIDDEN_CORE", "RESULT",
        };

        static bool RoundGrantMissed(MatchPlayerState ps, Dictionary<string, object> buff)
        {
            var p = ParamsOf(buff);
            if (!p.TryGetValue("round", out var rv) || rv == null) return false;
            double round;
            try { round = Convert.ToDouble(rv, CultureInfo.InvariantCulture); }
            catch { return false; }
            if (double.IsNaN(round) || double.IsInfinity(round)) return false;
            return ps.m.Round > round || (ps.m.Round == round && PREP_STARTED_PHASES.Contains(ps.m.Phase));
        }

        /// <summary>昆图斯：开头的无 buff NONE 回合门在其下一行是 ACTIVE 且授予升阶时被跳过。</summary>
        static Dictionary<string, object> DraftStart(List<Dictionary<string, object>> rows)
        {
            if (rows.Count == 0) return null;
            var first = rows[0];
            var firstBuffs = Arr(first, "buffs") ?? new List<object>();
            if (!Equals(Get(first, "type"), "NONE")
                || !Equals(Get(first, "unlockType"), "band_skill_load_by_round") || firstBuffs.Count > 0) return first;
            var next = rows.FirstOrDefault(r => Equals(Get(r, "effectId"), Get(first, "next")));
            if (next != null && Equals(Get(next, "type"), "ACTIVE")
                && (Arr(next, "buffs") ?? new List<object>()).Any(raw =>
                    raw is Dictionary<string, object> b && Equals(Get(b, "key"), "skill_transform_char_up_tier")))
                return next;
            return first;
        }

        static bool BondPlayable(MatchPlayerState ps, string bondId)
            => !string.IsNullOrEmpty(bondId) && ps.gd.Bond(bondId) != null
                && !ps.gd.ModeInactiveBonds.Contains(bondId);

        static bool Draftable(MatchPlayerState ps, Dictionary<string, object> row)
        {
            var buffs = (Arr(row, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            if (Equals(Get(row, "type"), "PASSIVE") && buffs.Count == 0) return false;
            if (buffs.Any(b => Equals(Get(b, "key"), "gain_band_skill_from_pool_in_prep"))) return false;
            var grants = buffs.Where(b => Equals(Get(b, "key"), "preparation_start_gain_chess_from_round")).ToList();
            var other = buffs.Where(b => !Equals(Get(b, "key"), "preparation_start_gain_chess_from_round")
                && !Equals(Get(b, "key"), "auto_chess_effect_replace")
                && !Equals(Get(b, "key"), "gain_band_skill_from_pool_in_prep")).ToList();
            if (grants.Count > 0 && other.Count == 0 && grants.All(b => RoundGrantMissed(ps, b))) return false;
            if (!buffs.Any(b => Equals(Get(b, "key"), "auto_chess_effect_replace"))) return true;
            var rest = buffs.Where(b => !Equals(Get(b, "key"), "auto_chess_effect_replace")).ToList();
            if (rest.Count == 0 || rest.Any(b => !Equals(Get(b, "key"), "skill_gain_bond_char"))) return false;
            return rest.All(b => BondPlayable(ps, ParamsOf(b).TryGetValue("bond", out var bv) ? bv as string : null));
        }

        /// <summary>一条策略指令链在当前解锁层会提供的那一行（不在本链时）。</summary>
        static Dictionary<string, object> PoolRow(MatchPlayerState ps, Dictionary<string, object> band)
        {
            var rows = (Arr(band, "skills") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            if (rows.Count == 0 || ps.command == null) return null;
            if (rows.Any(r => Equals(Get(r, "effectId"), ps.command.currentEffectId))) return null;
            var cur = DraftStart(rows);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int n = 0; cur != null && Get(cur, "next") != null && n < 74; n++)
            {
                string eid = Get(cur, "effectId") as string;
                if (eid == null || !seen.Add(eid)) break;
                var unlock = Arr(cur, "unlockParam") ?? new List<object>();
                string unlockType = Get(cur, "unlockType") as string;
                bool ok = unlockType switch
                {
                    "band_skill_load_by_round" => ps.m.Round >= Num(unlock.ElementAtOrDefault(0)),
                    "band_skill_load_by_bond_count" => BondCount(ps) >= Num(unlock.ElementAtOrDefault(0)),
                    "band_skill_load_by_use_count" => (ps.command.records.TryGetValue(eid, out var st) ? st.totalUsed : 0)
                        >= Num(unlock.ElementAtOrDefault(0)),
                    _ => true,
                };
                if (!ok) break;
                var next = rows.FirstOrDefault(r => Equals(Get(r, "effectId"), Get(cur, "next")));
                if (next == null) break;
                cur = next;
            }
            if (cur == null) return null;
            string type = Get(cur, "type") as string;
            if (type != "ACTIVE" && type != "PASSIVE") return null;
            return Draftable(ps, cur) ? cur : null;
        }

        static double BondCount(MatchPlayerState ps) => ps.bonds != null ? ps.bonds.Count : 0;

        /// <summary>投机骰子的指令替换草稿：skill_change_1 三选、skill_change_2 两选。</summary>
        public static bool OpenSkillChangeDraft(MatchPlayerState ps, string choiceId, Rng rng = null)
        {
            if (choiceId != "skill_change_1" && choiceId != "skill_change_2") return false;
            SyncCommand(ps);
            if (ps.command == null) return false;
            var pool = new List<Dictionary<string, object>>();
            if (Get(ps.gd.Raw, "bands") is Dictionary<string, object> bands)
                foreach (var band in bands.Values)
                    if (band is Dictionary<string, object> bd && PoolRow(ps, bd) is Dictionary<string, object> row) pool.Add(row);
            var cards = (rng ?? ps.m.MetaRng ?? ps.m.ShopRng)?.Shuffle(pool).Take(choiceId == "skill_change_1" ? 3 : 2)
                .Select(s => Get(s, "effectId") as string).ToList() ?? new List<string>();
            if (cards.Count == 0) return false;
            ps.commandDrafts = ps.commandDrafts ?? new List<CommandDraft>();
            ps.commandDrafts.Add(new CommandDraft { id = "command." + ps.m.NextUid(), choiceId = choiceId, cards = cards });
            ps.Dirty();
            return true;
        }

        public static Dictionary<string, object> PickCommandDraft(MatchPlayerState ps, string id, int idx)
        {
            var gate = ps.Gate();
            if (gate != null) return gate;
            var draft = ps.commandDrafts != null && ps.commandDrafts.Count > 0 ? ps.commandDrafts[0] : null;
            if (draft == null || draft.id != id || idx < 0 || idx >= draft.cards.Count) return MatchCommon.Fail("BAD_TARGET");
            var skill = SkillRows(ps).FirstOrDefault(s => Equals(Get(s, "effectId"), draft.cards[idx]));
            if (skill == null) return MatchCommon.Fail("BAD_TARGET");
            Activate(ps, skill, true);
            ps.command.swapped = true;
            ps.commandDrafts.RemoveAt(0);
            SyncCommand(ps);
            ps.Dirty();
            return MatchCommon.Ok();
        }

        public static Dictionary<string, object> CommandDraftView(MatchPlayerState ps)
        {
            var draft = ps.commandDrafts != null && ps.commandDrafts.Count > 0 ? ps.commandDrafts[0] : null;
            if (draft == null) return null;
            var cards = new List<object>();
            foreach (var id in draft.cards)
            {
                var s = SkillRows(ps).FirstOrDefault(row => Equals(Get(row, "effectId"), id));
                cards.Add(KitShared.M("effectId", id, "desc", Get(s, "desc"), "descRaw", Get(s, "descRaw"), "cost", Get(s, "cost")));
            }
            return KitShared.M("id", draft.id, "choiceId", draft.choiceId, "cards", cards);
        }

        /// <summary>只有战斗用的输入：临时标记不会晋升或装备任何已拥有的棋子。</summary>
        public static Dictionary<string, object> CommandBattleInput(MatchPlayerState ps, List<object> units)
        {
            var skill = CommandSkill(ps);
            if (skill == null) return new Dictionary<string, object>(StringComparer.Ordinal);
            var marks = (ps.commandMarks ?? new List<Dictionary<string, object>>())
                .Where(m => Truthy(Get(m, "persistent")) || Num(Get(m, "round"), -1) == ps.m.Round)
                .Select(m => new Dictionary<string, object>(m, StringComparer.Ordinal)).ToList();
            var reserves = new List<object>();
            foreach (var mark in marks)
            {
                object markUid = Get(mark, "uid");
                var unit = units.OfType<Dictionary<string, object>>()
                    .FirstOrDefault(u => Equals(Get(u, "uid"), markUid));
                if (unit != null && Num(Get(mark, "layerCapBonus")) > 0)
                    unit["commandLayerCapBonus"] = Num(Get(unit, "commandLayerCapBonus")) + Num(Get(mark, "layerCapBonus"));
                if (unit != null && Truthy(Get(mark, "stardustSplash")))
                    unit["stardustSplash"] = true;
                foreach (var raw in Arr(ps.gd.Effect(Get(mark, "tag") as string), "buffs") ?? new List<object>())
                {
                    if (!(raw is Dictionary<string, object> b)) continue;
                    string bkey = Get(b, "key") as string;
                    if (bkey == "auto_chess_battle_chess_upgrade" && unit != null)
                    {
                        string chessId = ps.gd.GoldenIdOf(Get(unit, "chessId") as string) ?? Get(unit, "chessId") as string;
                        unit["chessId"] = chessId;
                        var lo = ps.LoadoutFor(ps.gd.Chess(chessId));
                        unit["skillIndex"] = Get(lo, "skillIndex");
                        unit["moduleId"] = Get(lo, "moduleId");
                    }
                    if (bkey == "auto_chess_battle_give_all_equip" && Get(mark, "itemId") != null)
                    {
                        foreach (var u in units.OfType<Dictionary<string, object>>())
                        {
                            if (!Equals(Get(u, "kind"), "chess")) continue;
                            var items = Get(u, "items") as List<object> ?? new List<object>();
                            double cap = ps.gd.EquipSlots(Get(u, "chessId") as string);
                            if (items.Count < cap) { items.Add(Get(mark, "itemId")); u["items"] = items; }
                        }
                    }
                    if (Equals(Get(ParamsOf(b), "key"), "act3autochess_band22_buff") && unit != null)
                    {
                        // [ASSUMED] 开战时读整备区，选最右边一名能在目标格合法落位的干员。
                        var p = Enumerable.Reverse(ps.hand).FirstOrDefault(x => x != null
                            && Equals(Get(x, "kind"), "chess")
                            && ps.Legal(x, Get(unit, "row"), Get(unit, "col")));
                        if (p == null) continue;
                        var rec = ps.gd.Chess(Get(p, "id") as string);
                        var lo = ps.LoadoutFor(rec);
                        var reserve = KitShared.M(
                            "uid", Get(p, "uid"), "kind", "chess", "chessId", Get(p, "id"),
                            "row", Get(unit, "row"), "col", Get(unit, "col"), "dir", Get(unit, "dir"),
                            "items", (Get(p, "items") as List<object> ?? new List<object>())
                                .Select(it => (object)Get(it as Dictionary<string, object>, "id")).ToList(),
                            "skillIndex", Get(lo, "skillIndex"), "moduleId", Get(lo, "moduleId"),
                            "commandReserveFor", Get(unit, "uid"));
                        var pick = ps.DiyPickOf(Get(p, "id") as string);
                        if (pick != null) reserve["diy"] = pick;
                        else if (ps.FieldsStandIn(rec)) reserve["standIn"] = true;
                        else
                        {
                            var cv = ps.CultivationFor(rec);
                            if (cv != null)
                            {
                                reserve["potential"] = cv.Value.Item1;
                                reserve["cultivate"] = cv.Value.Item2;
                            }
                        }
                        reserves.Add(reserve);
                    }
                }
            }
            // auto_chess_effect_replace 双向映射效果 id；盟约模块读选中的记录。
            return KitShared.M(
                "commandEffectId", Get(skill, "effectId"),
                "commandMarks", marks.Cast<object>().ToList(),
                "commandReserves", reserves,
                "bondEffectOverrides", CommandBondOverrides(ps));
        }

        /// <summary>0.4 `bandProgress.js`：策略进度（只显示已有计数，写入仍归内容处理器）。</summary>
        public static Dictionary<string, object> ProgressView(Dictionary<string, object> band,
            Dictionary<string, object> counters, double round)
        {
            var buff = (Arr(band, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>()
                .FirstOrDefault(b => Equals(Get(b, "key"), "refresh_shop_count_gain_coin_bond_char_chess"));
            if (buff == null) return null;
            var p = ParamsOf(buff);
            // `positive` / `count` 只认数字（数字字符串不算），与 JS 的 Number.isFinite 一致。
            double? Positive(object v) => v is double n && !double.IsNaN(n) && !double.IsInfinity(n) && Math.Truncate(n) > 0
                ? (double?)Math.Truncate(n) : null;
            double Count(string key) => counters != null && counters.TryGetValue(key, out var v)
                && v is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? Math.Max(0, Math.Truncate(n)) : 0;
            double? total = Positive(Get(p, "refresh_count"));
            double? limit = Positive(Get(p, "max_count"));
            if (total == null) return null;
            // 回合计数由内容处理器懒重置；读视图不能重置它。
            double rewards = counters != null && counters.TryGetValue("band:chiave:r", out var rv)
                && rv is double r && r == round ? Count("band:chiave") : 0;
            var outp = KitShared.M("progress", KitShared.M(
                "current", Count("band:chiave:refreshes") % total.Value, "total", total.Value));
            if (limit != null) outp["roundProgress"] = KitShared.M("current", rewards, "total", limit.Value);
            return outp;
        }

        /// <summary>策略进度（bandProgress.js 0.4.2）：只显示已有计数，写入仍归内容处理器。</summary>
        public static Dictionary<string, object> BandProgressView(MatchPlayerState ps)
        {
            var skill = ps.command != null ? CommandSkill(ps) : null;
            var source = ps.command != null ? (Dictionary<string, object>)skill
                : (ps.bandId != null ? ps.gd.Band(ps.bandId) : null);
            if (source == null) return null;

            Dictionary<string, object> Params(string key)
            {
                var b = (Arr(source, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>()
                    .FirstOrDefault(x => Equals(Get(x, "key"), key));
                return b != null ? ParamsOf(b) : null;
            }
            double Count(string key) => ps.counters != null && ps.counters.TryGetValue(key, out var v)
                && v is double n && !double.IsNaN(n) && !double.IsInfinity(n) ? Math.Max(0, Math.Truncate(n)) : 0;
            double RoundCount(string key) => Get(ps.roundStats, key + ":r") is double r && r == ps.m.Round
                ? Count(key) : 0;
            double? Positive(object v) => v is double n && !double.IsNaN(n) && !double.IsInfinity(n)
                && Math.Truncate(n) > 0 ? Math.Truncate(n) : null;
            Dictionary<string, object> Progress(double current, double total) => KitShared.M("current", current, "total", total);
            Dictionary<string, object> Capped(string progressType, double current, double total)
                => KitShared.M("progressType", progressType, "progress", Progress(Math.Min(current, total), total));
            double CommandRoundCount(string key) => Num(Get(ps.roundStats, "command:" + key));

            if (ps.bandId == StardustBondsMeta.BAND_EZHAN)
            {
                double cap = StardustBondsMeta.EzhanCap(ps);
                return KitShared.M("progressType", "ezhan-count",
                    "progress", Progress(Math.Min(StardustBondsMeta.EzhanCount(ps), cap), cap));
            }

            Dictionary<string, object> p;
            if ((p = Params("refresh_shop_count_gain_coin_bond_char_chess")) != null)
            {
                double? total = Positive(Get(p, "refresh_count"));
                double? limit = Positive(Get(p, "max_count"));
                if (total == null) return null;
                double awarded = RoundCount("band:chiave");
                var cfg = Get(ps.gd.Raw, "config");
                bool regulation = Equals(Get(Get(cfg, "version"), "family"), "regulation");
                double refreshes = regulation ? Num(Get(ps.roundStats, "refreshes")) : Count("band:chiave:refreshes");
                double current = regulation && limit != null && awarded >= limit.Value ? total.Value : refreshes % total.Value;
                var outp = KitShared.M("progress", Progress(current, total.Value));
                if (limit != null) outp["roundProgress"] = Progress(awarded, limit.Value);
                return outp;
            }
            if ((p = Params("gain_bond_cnt_shop_up_discount")) != null)
            {
                double? total = Positive(Get(p, "count"));
                double level = Num(Get(ps.shop, "level"), 1);
                return total != null && level < ps.gd.MaxShopLevel
                    ? Capped("shop-discount", Count("command:discount:" + ((int)level).ToString(CultureInfo.InvariantCulture)), total.Value)
                    : null;
            }
            if ((p = Params("buy_bond_char_cnt_gain_equip")) != null)
            {
                double? total = Positive(Get(p, "count"));
                return total != null
                    ? KitShared.M("progressType", "purchase",
                        "progress", Progress(Count("command:buy:" + (Get(source, "effectId") as string)) % total.Value, total.Value))
                    : null;
            }
            if ((p = Params("n_round_refresh_cnt_gain_coin")) != null)
            {
                double? total = Positive(Get(p, "refresh_count"));
                double every = Num(Get(p, "round"));
                return total != null && every != 0 && ps.m.Round % every == 0
                    ? Capped("refresh-income", Num(Get(ps.roundStats, "refreshes")), total.Value) : null;
            }
            if ((p = Params("promote_char_extra_award")) != null)
            {
                double? total = Positive(Get(p, "n"));
                return total != null ? Capped("promotion", CommandRoundCount("promote"), total.Value) : null;
            }
            if ((p = Params("promote_equip_extra_award")) != null)
            {
                double? total = Positive(Get(p, "n"));
                return total != null ? Capped("equipment-merge", CommandRoundCount("equip"), total.Value) : null;
            }
            if (Params("sell_char_swap_shop_char") != null)
                return Capped("exchange", CommandRoundCount("swap"), 1);
            if (skill != null && Get(skill, "next") != null && Equals(Get(skill, "unlockType"), "band_skill_load_by_coin_cost"))
            {
                var unlock = Arr(skill, "unlockParam");
                double? total = Positive(unlock != null && unlock.Count > 0 ? unlock[0] : null);
                return total != null ? Capped("spend", Num(Get(ps.stats, "gold")), total.Value) : null;
            }
            if (skill == null) return null;
            if ((p = Params("buy_bond_char_gain_coin")) != null)
            {
                double? total = Positive(Get(p, "max_count"));
                return total != null
                    ? KitShared.M("progressType", "income", "progress", Progress(RoundCount("band:mlynar"), total.Value))
                    : null;
            }
            if (Params("round_buy_bond_char_price") != null)
                return KitShared.M("progressType", "discount",
                    "progress", Progress(Get(ps.roundStats, "band:sciurus:r") is double sr && sr == ps.m.Round ? 1 : 0, 1));
            if (Params("shop_up_bond_refresh_once") != null)
                return KitShared.M("progressType", "special-refresh", "remaining", Count("band:pepe:special"));
            return null;
        }

        /// <summary>commandDisplay.js：当前指令行 + 被替换的盟约效果行 + 保留的起始被动行。</summary>
        public static List<object> DisplayEffects(MatchPlayerState ps, Dictionary<string, object> command)
        {
            if (ps.bandId == null || command == null) return null;
            return CommandDisplay.Effects(
                Get(ps.gd.Raw, "bands"), ps.bandId, Get(command, "effectId") as string,
                id => ps.gd.Effect(id),
                BandProgressView(ps), Get(command, "type") as string,
                Get(ps.gd.Raw, "bonds"), ps.bonds, CommandBondOverrides(ps));
        }

        /// <summary>指令的被动钩子（bandCommandEffects.js 的 commandPassive 键集合）。</summary>
        public static readonly string[] PASSIVE_HOOKS =
        {
            "onBattleResult", "onPrepStart", "onPrepEnd", "onGain", "onPrice", "onBuy", "onRefresh", "onMerge", "onSold",
        };

        /// <summary>把策略的 meta 处理器与当前指令的被动钩子合并（bandCommands.js commandMetaHandler）。</summary>
        public static Dictionary<string, object> MetaHandler(MatchPlayerState ps, Dictionary<string, object> registryHandler)
        {
            var s = CommandSkill(ps);
            if (s == null) return registryHandler;
            // 指令生效时，准备期钩子来自“当前技能行”的 buffs（起始策略的整体处理器不再参与），
            // 与上游 bandMetaHandler(ps.bandId, s) 一致。
            var old = ContentBandsMeta.BandMetaHandler(ps.bandId, s);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (old != null) foreach (var kv in old) outp[kv.Key] = kv.Value;
            foreach (var hook in PASSIVE_HOOKS)
            {
                string h = hook;
                object oldFn = old != null && old.TryGetValue(h, out var of) ? of : null;
                outp[h] = (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (oldFn is Action<IBandMetaCtx, Dictionary<string, object>> f) f(ctx, ev);
                    MatchBandCommandEffects.Passive(ps, s, h, ctx, ev);
                });
            }
            return outp;
        }
    }
}
