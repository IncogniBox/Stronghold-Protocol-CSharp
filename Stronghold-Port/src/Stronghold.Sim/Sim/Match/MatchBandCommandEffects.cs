// Stronghold.Sim / Match/MatchBandCommandEffects.cs
//
// 逐行移植自原工程 server/match/bandCommandEffects.js（规程 指令的准备期效果）：
// 官方键 / 黑板选择行为，不复用策略 id；commandPlan 只做不落地的计划（随机抽取在此发生），
// 指令付费之后再 apply；commandPassive 是被动钩子。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class CommandPlan
    {
        public double? cooldown;
        public Action apply;
    }

    public static class MatchBandCommandEffects
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        static double ShopLevel(MatchPlayerState ps) => Num(Get(ps.shop, "level"), 1);

        static List<object> ShopSlots(MatchPlayerState ps) => Get(ps.shop, "slots") as List<object> ?? new List<object>();

        static List<int> ChessSlotIndices(MatchPlayerState ps)
        {
            var outp = new List<int>();
            var slots = ShopSlots(ps);
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] is Dictionary<string, object> s && Equals(Get(s, "kind"), "chess") && !Truthy(Get(s, "sold")))
                    outp.Add(i);
            return outp;
        }

        static Dictionary<string, object> ChessSlot(MatchPlayerState ps, string id)
            => KitShared.M("kind", "chess", "id", id, "basePrice", ps.gd.ChessPrice(id),
                "frozen", Truthy(Get(ps.shop, "frozen")), "sold", false);

        static Dictionary<string, object> ItemSlot(MatchPlayerState ps, string id)
            => KitShared.M("kind", "item", "id", id, "basePrice", ps.gd.ItemPrice(id),
                "frozen", Truthy(Get(ps.shop, "frozen")), "sold", false);

        static void SetShopSlot(MatchPlayerState ps, int index, object slot)
        {
            var slots = ShopSlots(ps);
            if (index < 0) return;
            while (slots.Count <= index) slots.Add(null);
            slots[index] = slot;
            ps.shop["slots"] = slots;
            ps.Dirty();
        }

        static void Replace(MatchPlayerState ps, int slot, string id) => SetShopSlot(ps, slot, ChessSlot(ps, id));

        static void Mark(MatchPlayerState ps, Dictionary<string, object> data)
        {
            ps.commandMarks = ps.commandMarks ?? new List<Dictionary<string, object>>();
            var m = new Dictionary<string, object>(data, StringComparer.Ordinal)
            {
                ["id"] = (double)ps.m.NextUid(), ["round"] = (double)ps.m.Round,
            };
            ps.commandMarks.Add(m);
        }

        static bool MatchesBond(MatchPlayerState ps, string chessId, string bond)
        {
            var rec = ps.gd.Chess(chessId);
            return rec != null && (Arr(rec, "bonds") ?? new List<object>())
                .Any(b => b is string bs && bs == bond);
        }

        static List<Dictionary<string, object>> BuffsOfSkill(Dictionary<string, object> s, string key)
            => (Arr(s, "buffs") ?? new List<object>())
                .OfType<Dictionary<string, object>>()
                .Where(b => Equals(Get(b, "key"), key))
                .Select(MatchBandCommands.ParamsOf).ToList();

        static CommandRecord StateOf(MatchPlayerState ps, Dictionary<string, object> s)
        {
            string id = Get(s, "effectId") as string;
            if (!ps.command.records.TryGetValue(id, out var st))
            {
                st = new CommandRecord { currentCost = Num(Get(s, "cost")), round = ps.m.Round };
                ps.command.records[id] = st;
            }
            return st;
        }

        static double RoundCount(MatchPlayerState ps, string key)
            => Num(Get(ps.roundStats, "command:" + key));

        static double Bump(MatchPlayerState ps, string key)
        {
            double v = RoundCount(ps, key) + 1;
            ps.roundStats["command:" + key] = v;
            return v;
        }

        static string RollChess(MatchPlayerState ps, int? tier, int? maxTier, string bond, Func<string, bool> filter)
        {
            var opts = new MatchPool.SharedPool.RollOpts
            {
                maxTier = maxTier ?? 6,
                tier = tier,
                filter = (cid, e) => (bond == null || MatchesBond(ps, cid, bond)) && (filter == null || filter(cid)),
                extra = ps.DiyRollEntries(),
            };
            var pool = ps.MainPool();
            var rng = MatchBandCommands.RngOf(ps);
            return pool != null && rng != null ? pool.Roll(rng, opts) : null;
        }

        sealed class Stock : IMatchItemStock
        {
            readonly IItemPool _pool;
            public Stock(IItemPool pool) { _pool = pool; }
            public bool CanGain(string id) => _pool == null || _pool.CanGain(id);
            public string Pick(Rng rng, List<string> list)
                => list != null && list.Count > 0 ? list[(int)Math.Floor(rng.Next() * list.Count)] : null;
        }

        static string RollItem(MatchPlayerState ps, int maxTier, List<string> exclude = null)
        {
            var pool = ps.MainPool();
            var rng = MatchBandCommands.RngOf(ps);
            if (pool == null || rng == null) return null;
            for (int i = 0; i < 16; i++)
            {
                var id = pool.RollItem(rng, maxTier, new Stock(ps.m.ItemPool));
                if (id == null) return null;
                if (exclude == null || !exclude.Contains(id)) return id;
            }
            return null;
        }

        /// <summary>不落地地建计划。这里只做带种子的抽取；apply 在指令付费之后执行。</summary>
        public static CommandPlan Plan(MatchPlayerState ps, Dictionary<string, object> skill,
            Dictionary<string, object> target, Rng rng)
        {
            var piece = Get(target, "uid") != null
                ? (ps.Find(Num(Get(target, "uid"))) is Dictionary<string, object> loc ? Obj(loc, "piece") : null) : null;
            var slot = Get(target, "slot") != null ? ShopSlots(ps).ElementAtOrDefault((int)Num(Get(target, "slot"))) : null;
            foreach (var raw in Arr(skill, "buffs") ?? new List<object>())
            {
                if (!(raw is Dictionary<string, object> b)) continue;
                var p = MatchBandCommands.ParamsOf(b);
                string key = Get(b, "key") as string;
                switch (key)
                {
                    case "stardust_band_hundun":
                    {
                        string id = rng != null && rng.Chance(0.5) ? "chess_item_stardust_sandboxb_a" : "chess_item_stardust_sandboxa_a";
                        return new CommandPlan { apply = () => ps.AcquireItem(id, "band:hundun") };
                    }
                    case "stardust_band_wuyou":
                    {
                        if (piece == null) return null;
                        int lvl = (int)Math.Max(1, Math.Min(6, ShopLevel(ps)));
                        string id = RollChess(ps, null, lvl, StardustBonds.AVEMUJICA, null);
                        if (id == null) return null;
                        int tier = ps.gd.TierOf(id);
                        double uid = Num(Get(piece, "uid"));
                        return new CommandPlan
                        {
                            cooldown = tier,
                            apply = () =>
                            {
                                ps.Sell(uid);
                                ps.AcquireChess(id, "band:wuyou");
                            },
                        };
                    }
                    case "stardust_band_ezhan_use":
                    {
                        // 恶斩百业：计数≥2 解锁；使用后计数-2，获得一名等阶等同于（使用前）计数的【东】干员。
                        int count = (int)StardustBondsMeta.EzhanCount(ps);
                        if (count < 2) return null;
                        int tier = Math.Min(6, count);
                        // 目标等阶的【东】干员被本局禁用 / 无库存时逐级回退到不高于计数的【东】干员，避免指令空转。
                        string id = RollChess(ps, tier, tier, StardustBonds.HIGASHI, null)
                            ?? RollChess(ps, tier, null, StardustBonds.HIGASHI, null)
                            ?? RollChess(ps, 6, null, StardustBonds.HIGASHI, null);
                        if (id == null) return null;
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                StardustBondsMeta.SetEzhanCount(ps, count - 2);
                                ps.AcquireChess(id, "band:ezhan", false, false);
                            },
                        };
                    }
                    case "stardust_band_mogu":
                        return piece != null
                            ? new CommandPlan { apply = () => StardustBondsMeta.TriggerSoldTraits(ps, piece) }
                            : null;
                    case "stardust_band_meimeng":
                        return piece != null
                            ? new CommandPlan { apply = () => Mark(ps, KitShared.M("uid", Get(piece, "uid"), "stardustSplash", true)) }
                            : null;
                    case "skill_mark_char_inst_tag":
                        return new CommandPlan { apply = () => Mark(ps, KitShared.M("uid", Get(piece, "uid"), "tag", Get(p, "tag"))) };
                    case "skill_mark_pos_grow_use_cnt":
                    {
                        var data = new Dictionary<string, object>(target, StringComparer.Ordinal) { ["tag"] = Get(p, "tag") };
                        return new CommandPlan { apply = () => Mark(ps, data) };
                    }
                    case "skill_add_pos_effect_enemy":
                    {
                        var data = new Dictionary<string, object>(target, StringComparer.Ordinal)
                        {
                            ["enemyId"] = Get(p, "enemy_id"), ["coin"] = Get(p, "coin"), ["persistent"] = true,
                        };
                        return new CommandPlan { apply = () => Mark(ps, data) };
                    }
                    case "skill_next_equip_buy_discount":
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                ps.commandDiscounts = ps.commandDiscounts ?? new List<Dictionary<string, object>>();
                                ps.commandDiscounts.Add(KitShared.M("remaining", Num(Get(p, "times")), "amount", Num(Get(p, "count"))));
                            },
                        };
                    case "skill_transform_char_same_tier":
                    {
                        string id = RollChess(ps, ps.gd.TierOf(Get(slot, "id") as string), null, null, null);
                        int slotIdx = (int)Num(Get(target, "slot"), -1);
                        return id != null ? new CommandPlan { apply = () => Replace(ps, slotIdx, id) } : null;
                    }
                    case "skill_copy_char_with_equip":
                    {
                        if (piece == null) return null;
                        string id = Get(piece, "id") as string;
                        var items = (Get(piece, "items") as List<object> ?? new List<object>())
                            .Select(it => Get(it as Dictionary<string, object>, "id") as string).Where(x => x != null).ToList();
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                var copy = ps.AcquireChess(id, "command");
                                foreach (var itemId in items)
                                {
                                    var item = ps.AcquireItem(itemId, "command", false, false, true, true, true);
                                    if (item != null && copy != null)
                                        ps.Equip(Num(Get(item, "uid")), Num(Get(copy, "uid")), null);
                                }
                            },
                        };
                    }
                    case "skill_act_bond_grow_garr_cnt":
                    {
                        if (piece == null) return null;
                        var active = MatchBondsMeta.PieceBonds(ps.gd, piece, ps.m.Rules, (ps.m as MatchSession)?.UnionBannedBonds())
                            .Where(id => Obj(ps.bonds, id) is Dictionary<string, object> bd && Truthy(Get(bd, "active"))).ToList();
                        if (active.Count == 0) return null;
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                foreach (var id in active)
                                    ps.AddLayers(id, Num(Get(p, "initial_count")), requireActive: true, reason: "command");
                            },
                        };
                    }
                    case "skill_upgrade_char":
                        return piece != null ? new CommandPlan { apply = () => ps.Promote(piece) } : null;
                    case "skill_gain_gold_cd_by_gold":
                    {
                        int min = (int)Num(Get(p, "mingold"));
                        int max = (int)Num(Get(p, "maxgold"), min);
                        double gold = min + rng.Int(max - min + 1);
                        return new CommandPlan { cooldown = gold, apply = () => ps.AddFunds(gold) };
                    }
                    case "skill_trigger_garr_event":
                        return piece != null
                            ? new CommandPlan { apply = () => ps.m.TriggerGarrisons(ps, piece, Get(p, "event") as string) }
                            : null;
                    case "skill_garr_event_extra_exec":
                        return piece != null
                            ? new CommandPlan { apply = () => Mark(ps, KitShared.M("uid", Get(piece, "uid"),
                                "event", Get(p, "event"), "count", Get(p, "count"))) }
                            : null;
                    case "skill_transform_char_up_tier":
                    {
                        if (piece == null) return null;
                        int tier = Math.Min(6, ps.gd.TierOf(Get(piece, "id") as string) + 1);
                        string id = RollChess(ps, tier, null, null, null);
                        return id != null ? new CommandPlan { apply = () => ps.TransformChess(piece, id) } : null;
                    }
                    case "skill_drop_hp_to_low_gain_coin":
                    {
                        var others = (ps.m.AllPlayers ?? Enumerable.Empty<MatchPlayerState>())
                            .Where(o => o != ps && o.alive)
                            .OrderBy(o => o.lp).ThenBy(o => o.seat).ToList();
                        var other = others.FirstOrDefault();
                        if (other == null || other.lp >= ps.lp) return null;
                        double lost = ps.lp - other.lp;
                        double gold = Math.Min(Num(Get(p, "max_count")), lost);
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                ps.lp = other.lp;
                                ps.stats["lpLost"] = Num(Get(ps.stats, "lpLost")) + lost;
                                ps.AddFunds(gold);
                                Mark(ps, KitShared.M("healPlayerId", other.playerId, "heal", lost));
                                ps.m.MarkPublic();
                            },
                        };
                    }
                    case "skill_take_shop_char":
                    case "skill_gain_all_shop_char":
                    {
                        var pool = MatchBandCommands.RngOf(ps).Shuffle(ChessSlotIndices(ps));
                        int take = key == "skill_take_shop_char" ? (int)Num(Get(p, "count")) : int.MaxValue;
                        var indices = pool.Take(Math.Min(take, pool.Count)).ToList();
                        if (indices.Count == 0) return null;
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                foreach (var i in indices)
                                {
                                    var s = ShopSlots(ps).ElementAtOrDefault(i) as Dictionary<string, object>;
                                    if (s == null) continue;
                                    string id = Get(s, "id") as string;
                                    SetShopSlot(ps, i, null);
                                    ps.AcquireChess(id, "command");
                                }
                            },
                        };
                    }
                    case "skill_sell_char_bond_layer":
                    {
                        if (piece == null) return null;
                        double tier = ps.gd.TierOf(Get(piece, "id") as string);
                        var active = ps.bonds.Keys.Where(id =>
                            Obj(ps.bonds, id) is Dictionary<string, object> bd && Truthy(Get(bd, "active"))).ToList();
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                ps.Sell(Num(Get(piece, "uid")));
                                foreach (var id in active) ps.AddLayers(id, tier, reason: "command");
                            },
                        };
                    }
                    case "skill_refresh_shop_high_tier":
                    case "skill_refresh_shop_bond_char":
                    case "skill_refresh_shop_board_char":
                    {
                        var boardIds = new HashSet<string>(ps.board.Values
                            .Where(x => Equals(Get(x, "kind"), "chess"))
                            .Select(x => ps.gd.BaseIdOf(Get(x, "id") as string)), StringComparer.Ordinal);
                        int count = Get(p, "count") != null
                            ? (int)Num(Get(p, "count"))
                            : (int)Num(Get(ps.gd.ShopSlots((int)ShopLevel(ps)), "chess"));
                        var ids = new List<string>();
                        for (int i = 0; i < count; i++)
                        {
                            string id = key == "skill_refresh_shop_high_tier"
                                ? RollChess(ps, Math.Min(6, (int)ShopLevel(ps) + (int)Num(Get(p, "lv_up"))), null, null, null)
                                : key == "skill_refresh_shop_bond_char"
                                    ? RollChess(ps, null, (int)ShopLevel(ps), Get(p, "bond") as string, null)
                                    : RollChess(ps, null, (int)ShopLevel(ps), null, cid => boardIds.Contains(ps.gd.BaseIdOf(cid)));
                            if (id != null) ids.Add(id);
                        }
                        if (key == "skill_refresh_shop_high_tier" && ids.Count < count) return null;
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                ps.RollShop(false, skipBondRefresh: true);
                                var slots = ChessSlotIndices(ps);
                                for (int i = 0; i < ids.Count && i < slots.Count; i++) Replace(ps, slots[i], ids[i]);
                            },
                        };
                    }
                    case "skill_change_shop_equip":
                    {
                        var layoutD = Obj(ps.shop, "layout");
                        int i = layoutD != null ? (int)Num(Get(layoutD, "chess"))
                            : (int)Num(Get(ps.gd.ShopSlots((int)ShopLevel(ps)), "chess"));
                        var cur = ShopSlots(ps).ElementAtOrDefault(i) as Dictionary<string, object>;
                        string id = RollItem(ps, (int)ShopLevel(ps), cur != null ? new List<string> { Get(cur, "id") as string } : null);
                        return id != null ? new CommandPlan { apply = () => SetShopSlot(ps, i, ItemSlot(ps, id)) } : null;
                    }
                    case "skill_mark_shop_equip_tag":
                    {
                        string itemId = Get(slot, "id") as string;
                        int slotIdx = (int)Num(Get(target, "slot"), -1);
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                SetShopSlot(ps, slotIdx, null);
                                Mark(ps, KitShared.M("tag", Get(p, "tag"), "itemId", itemId));
                            },
                        };
                    }
                    case "skill_layer_limit_grow_round":
                        return piece != null
                            ? new CommandPlan { apply = () => Mark(ps, KitShared.M("uid", Get(piece, "uid"),
                                "layerCapBonus", (double)ps.m.Round)) }
                            : null;
                    case "skill_remove_gain_bond_char":
                    {
                        bool inShop = Truthy(Get(p, "in_shop"));
                        string fromId = inShop ? Get(slot, "id") as string : Get(piece, "id") as string;
                        if (fromId == null) return null;
                        string id = RollChess(ps, null, ps.gd.TierOf(fromId), Get(p, "bond") as string, null);
                        int slotIdx = (int)Num(Get(target, "slot"), -1);
                        if (id == null) return null;
                        return new CommandPlan
                        {
                            apply = () =>
                            {
                                if (inShop) Replace(ps, slotIdx, id);
                                else if (piece != null) ps.TransformChess(piece, id);
                            },
                        };
                    }
                    case "skill_gain_bond_char":
                    {
                        var ids = new List<string>();
                        foreach (var _ in Enumerable.Range(0, Math.Max(0, (int)Num(Get(p, "count")))))
                        {
                            string id = RollChess(ps, null, (int)ShopLevel(ps), Get(p, "bond") as string, null);
                            if (id != null) ids.Add(id);
                        }
                        if (ids.Count == 0) return null;
                        return new CommandPlan
                        {
                            apply = () => { foreach (var id in ids) ps.AcquireChess(id, "command"); },
                        };
                    }
                    default:
                        break; // 成对的被动 / 费用修正由状态机与下面的钩子处理
                }
            }
            return null;
        }

        /// <summary>指令的被动钩子。</summary>
        public static void Passive(MatchPlayerState ps, Dictionary<string, object> s, string hook,
            IBandMetaCtx ctx, Dictionary<string, object> ev)
        {
            switch (hook)
            {
                case "onBattleResult":
                    MatchBandCommands.ReconcileCommandChests(ps, Get(ev, "result"));
                    var unite = Obj(ev, "unite");
                    var per = unite != null ? Obj(unite, "perPlayer") : null;
                    if (per != null && per.TryGetValue(ps.playerId, out var mine))
                        MatchBandCommands.ReconcileCommandChests(ps, mine);
                    break;

                case "onPrepStart":
                    foreach (var p in BuffsOfSkill(s, "prep_start_random_equip_in_round"))
                    {
                        if (Num(Get(p, "round"), -1) != ps.m.Round) continue;
                        // [ASSUMED] 恰为当前商店阶级的普通装备池（官方文案）。
                        string id = RollItem(ps, (int)ShopLevel(ps));
                        if (id != null) ps.AcquireItem(id, "command");
                    }
                    // 原策略在选定指令替换当前行之后，仍会开出自己的草稿。
                    foreach (var raw in Arr(ps.gd.Band(ps.bandId), "buffs") ?? new List<object>())
                    {
                        if (!(raw is Dictionary<string, object> b)) continue;
                        if (!Equals(Get(b, "key"), "gain_band_skill_from_pool_in_prep")) continue;
                        var p = MatchBandCommands.ParamsOf(b);
                        string choice = Get(p, "choice_event") as string;
                        MatchBandCommands.OpenSkillChangeDraft(ps, string.IsNullOrEmpty(choice) ? "skill_change_1" : choice);
                    }
                    break;

                case "onPrepEnd":
                    foreach (var p in BuffsOfSkill(s, "skill_cost_round_grow_reset_on_use"))
                    {
                        var st = StateOf(ps, s);
                        st.currentCost = Math.Max(0, st.currentCost - Num(Get(p, "delta")));
                    }
                    foreach (var m in ps.commandMarks ?? new List<Dictionary<string, object>>())
                    {
                        if (Num(Get(m, "round"), -1) != ps.m.Round || Truthy(Get(m, "prepApplied"))) continue;
                        if (Get(m, "event") != null)
                            for (int i = 0; i < (int)Num(Get(m, "count")); i++)
                            {
                                var piece = ps.Find(Num(Get(m, "uid"))) is Dictionary<string, object> loc
                                    ? Obj(loc, "piece") : null;
                                if (piece != null) ps.m.TriggerGarrisons(ps, piece, Get(m, "event") as string);
                            }
                        if (Get(m, "healPlayerId") != null)
                        {
                            var other = (ps.m.AllPlayers ?? Enumerable.Empty<MatchPlayerState>())
                                .FirstOrDefault(o => Equals(o.playerId, Get(m, "healPlayerId")));
                            if (other != null && other.alive)
                            {
                                other.lp = Math.Min(ps.gd.StartLp(other.bandId), other.lp + Num(Get(m, "heal")));
                                other.Dirty();
                                ps.m.MarkPublic();
                            }
                        }
                        m["prepApplied"] = true;
                    }
                    break;

                case "onGain":
                {
                    if (!Equals(Get(ev, "kind"), "chess")) break;
                    var piece = Obj(ev, "piece");
                    string id = Get(piece, "id") as string;
                    foreach (var p in BuffsOfSkill(s, "gain_bond_cnt_shop_up_discount"))
                    {
                        string bond = Get(p, "bond") as string;
                        if (bond == null || !MatchesBond(ps, id, bond)) continue;
                        // [ASSUMED] 获得计数在每个商店等级重新开始；奖励 / 发放也算获得。
                        string key = "command:discount:" + ((int)ShopLevel(ps)).ToString(CultureInfo.InvariantCulture);
                        double n = Num(Get(ps.counters, key)) + 1;
                        ps.counters[key] = n;
                        if (n == Num(Get(p, "count")))
                            ps.shop["upgradePrice"] = Math.Max(0, Num(Get(ps.shop, "upgradePrice")) - Num(Get(p, "value")));
                    }
                    break;
                }

                case "onPrice":
                {
                    if (!Equals(Get(ev, "kind"), "item")) break;
                    double discount = (ps.commandDiscounts ?? new List<Dictionary<string, object>>())
                        .Where(d => Num(Get(d, "remaining")) > 0).Sum(d => Num(Get(d, "amount")));
                    if (discount > 0) ev["price"] = Math.Max(0, Num(Get(ev, "price")) - discount);
                    break;
                }

                case "onBuy":
                {
                    if (Equals(Get(ev, "kind"), "item"))
                    {
                        foreach (var d in ps.commandDiscounts ?? new List<Dictionary<string, object>>())
                            if (Num(Get(d, "remaining")) > 0) d["remaining"] = Num(Get(d, "remaining")) - 1;
                        break;
                    }
                    string slotId = Get(Obj(ev, "slot"), "id") as string;
                    foreach (var p in BuffsOfSkill(s, "skill_cost_reduce_on_buy_bond"))
                    {
                        if (!MatchesBond(ps, slotId, Get(p, "bond") as string)) continue;
                        var st = StateOf(ps, s);
                        st.currentCost = Math.Max(0, st.currentCost - Num(Get(p, "count")));
                    }
                    foreach (var p in BuffsOfSkill(s, "buy_bond_char_cnt_gain_equip"))
                    {
                        if (!MatchesBond(ps, slotId, Get(p, "bond") as string)) continue;
                        string key = "command:buy:" + (Get(s, "effectId") as string ?? "");
                        double n = Num(Get(ps.counters, key)) + 1;
                        ps.counters[key] = n;
                        if (n % Math.Max(1, Num(Get(p, "count"))) == 0)
                            for (int i = 0; i < Num(Get(p, "count2")); i++)
                            {
                                string id = RollItem(ps, (int)ShopLevel(ps));
                                if (id != null) ps.AcquireItem(id, "command");
                            }
                    }
                    break;
                }

                case "onRefresh":
                    foreach (var p in BuffsOfSkill(s, "n_round_refresh_cnt_gain_coin"))
                    {
                        if (Math.Abs(Num(Get(p, "round"))) < 1e-9) continue;
                        if (ps.m.Round % (int)Num(Get(p, "round")) == 0
                            && Num(Get(ps.roundStats, "refreshes")) <= Num(Get(p, "refresh_count")))
                            ps.AddFunds(Num(Get(p, "coin")));
                    }
                    break;

                case "onMerge":
                {
                    if (Equals(Get(ev, "kind"), "chess"))
                    {
                        foreach (var p in BuffsOfSkill(s, "promote_char_extra_award"))
                        {
                            if (Bump(ps, "promote") > Num(Get(p, "n"))) continue;
                            for (int i = 0; i < Num(Get(p, "count")); i++) ps.PushRewardOffer("command");
                        }
                    }
                    if (Equals(Get(ev, "kind"), "item"))
                    {
                        foreach (var p in BuffsOfSkill(s, "promote_equip_extra_award"))
                        {
                            if (Bump(ps, "equip") > Num(Get(p, "n"))) continue;
                            var ids = new List<string>();
                            // [ASSUMED] 不超过商店等级 + 1 的普通装备；免费报价抽互不相同的条目。
                            for (int i = 0; i < Num(Get(p, "count")); i++)
                            {
                                string id = RollItem(ps, Math.Min(6, (int)ShopLevel(ps) + 1), ids);
                                if (id != null) ids.Add(id);
                            }
                            for (int i = 0; i < Num(Get(p, "select_count")) && ids.Count > 0; i++)
                                ps.PushItemOffer(ids, "command");
                        }
                    }
                    break;
                }

                case "onSold":
                {
                    var piece = Obj(ev, "piece");
                    foreach (var p in BuffsOfSkill(s, "sell_char_swap_shop_char"))
                    {
                        if (ps.gd.IsGolden(Get(piece, "id") as string) || RoundCount(ps, "swap") > 0) continue;
                        var slots = MatchBandCommands.RngOf(ps).Shuffle(ChessSlotIndices(ps))
                            .Take((int)Num(Get(p, "count"))).ToList();
                        if (slots.Count == 0) continue;
                        Bump(ps, "swap");
                        foreach (var i in slots)
                        {
                            var s0 = ShopSlots(ps).ElementAtOrDefault(i) as Dictionary<string, object>;
                            if (s0 == null) continue;
                            string id = Get(s0, "id") as string;
                            Replace(ps, i, Get(piece, "id") as string);
                            ps.AcquireChess(id, "command");
                        }
                        ev["gain"] = 0.0;
                    }
                    break;
                }
            }
        }
    }
}
