// Stronghold.Sim / Match/MatchBuiltinMeta.cs
//
// 逐行移植自原工程 server/match/builtinMeta.js —— 引擎内置的备战效果：消耗型装备、法术（画卷 / 教鞭）、
// 以及机变默认用的几条持久 EffectRef。装备按官方 buff key 命中，数字全部来自装备的 params（普通 / 精锐记录）。
//
// 处理器体经 `IBuiltinMetaCtx` 读 / 写对局面（与 effectsMeta 的 ctx 同名同义）；注册走 `MatchMetaRegistry`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    using Handler = Dictionary<string, Action<IBuiltinMetaCtx, Dictionary<string, object>>>;

    /// <summary>信标 / 队友面（JS 里 teammate 的 ctx 只用到这几项）。</summary>
    public interface IBuiltinMate
    {
        string PlayerId { get; }
        double BondCount(string bond);
        bool GrantChess(string chessId);
        void GiftTicker(string name, string chessId, string fromPlayerId);
    }

    public sealed class BuiltinGrantOpts
    {
        public bool requirePool = true;
    }

    public sealed class BuiltinRollOpts
    {
        public int? maxTier;
        public int? tier;
        public bool ignoreCounts;
        public Func<string, bool> filter;
        /// <summary>显式允许绕过商店等级门槛的本体形态（数据里 recruitTierExempt）。</summary>
        public List<string> tierExempt;
    }

    /// <summary>内置处理器拿到的上下文（JS 的 `ctx`，只包含 builtinMeta 用到的成员）。</summary>
    public interface IBuiltinMetaCtx
    {
        IMatchGameData gd { get; }
        Rng rng { get; }
        Dictionary<string, object> data { get; }
        Dictionary<string, object> source { get; }
        string name { get; }
        string playerId { get; }

        void toast(object message, string kind);
        void addFunds(double n, string reason);
        void addPendingFunds(double n);
        void addLayers(string bond, double n, Dictionary<string, object> opts);
        List<string> pieceBonds(double uid);
        List<Dictionary<string, object>> shopSlots();
        void setShopSlot(int idx, Dictionary<string, object> slot);
        Dictionary<string, object> grantChess(string id, BuiltinGrantOpts opts = null);
        Dictionary<string, object> grantItem(string id);
        void addEffect(Dictionary<string, object> eff);
        void addDeployCap(double n);
        bool promote(double uid);
        void destroyPiece(double uid);
        void equipDirect(double itemUid, double holderUid);
        string rollChess(BuiltinRollOpts opts);
        void offerChess(List<string> ids, Dictionary<string, object> opts);
        List<Dictionary<string, object>> board();
        List<Dictionary<string, object>> hand();
        List<Dictionary<string, object>> temp();
        Dictionary<string, object> piece(double uid);
        Dictionary<string, object> chessRecord(string id);
        double shopLevel();
        double incCounter(string k, double n = 1);
        double setCounter(string k, double v);
        double counter(string k);
        void setDeployCapAtLeast(double n);
        List<IBuiltinMate> teammates();
        IBuiltinMate player(string pid);
        void removeEffect(string id);
        bool upgradeItem(double uid);
        void transform(double uid, string baseId);
        void addBounty(Dictionary<string, object> card);
        /// <summary>规程 指令：开出指令替换草稿（投机骰子）。</summary>
        void openSkillChangeDraft(string choiceId);
    }

    public static class MatchBuiltinMeta
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static int Int(object v, int dflt = 0)
            => v is double dv && !double.IsNaN(dv) && !double.IsInfinity(dv) ? (int)Math.Truncate(dv) : dflt;

        static Dictionary<string, object> ParamsOf(IBuiltinMetaCtx ctx, Dictionary<string, object> item)
        {
            var rec = item != null ? ctx.gd.Item(Get(item, "id") as string) : null;
            return Obj(rec, "params") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>装备什么都没给（池里没副本 / 没有同盟约干员），但照样销毁：说出原因。</summary>
        static void ToastNothing(IBuiltinMetaCtx ctx, Dictionary<string, object> ev, string chessName = null)
        {
            var who = Get(ctx.gd.Item(Get(Get(ev, "item"), "id") as string), "name") as string ?? "";
            ctx.toast(chessName != null
                ? I18n.Msg("{who}：卡池中已没有{name}", KitShared.M("who", I18n.Dn(who), "name", I18n.Dn(chessName)))
                : I18n.Msg("{who}：没有可获得的同盟约干员", KitShared.M("who", I18n.Dn(who))), "warn");
        }

        /// <summary>与 `bonds` 至少共享一条盟约、tier ≤ maxTier 的随机干员。</summary>
        static string RollSameBond(IBuiltinMetaCtx ctx, List<string> bonds, int maxTier, List<string> exclude = null)
        {
            var set = new HashSet<string>(bonds ?? new List<string>(), StringComparer.Ordinal);
            return ctx.rollChess(new BuiltinRollOpts
            {
                maxTier = maxTier,
                filter = id =>
                {
                    var c = ctx.gd.Chess(id);
                    var cb = Arr(c, "bonds");
                    return c != null && cb != null && cb.OfType<string>().Any(set.Contains)
                        && !(exclude != null && exclude.Contains(id));
                },
            });
        }

        /// <summary>信标：相应盟约人数最多的活着的队友（不含调用者），并列随机。</summary>
        static IBuiltinMate MostBondMate(IBuiltinMetaCtx ctx, List<string> bonds, int minCount = 0)
        {
            var mates = ctx.teammates() ?? new List<IBuiltinMate>();
            if (mates.Count == 0) return null;
            double best = -1;
            var pick = new List<IBuiltinMate>();
            foreach (var t in mates)
            {
                double score = (bonds ?? new List<string>()).Sum(t.BondCount);
                if (score > best) { best = score; pick = new List<IBuiltinMate> { t }; }
                else if (score == best) pick.Add(t);
            }
            return best >= minCount ? ctx.rng.Pick(pick) : null;
        }

        /// <summary>不超过 maxTier 的商店装备里随机一件（排除 exclude）。</summary>
        static string RollShopEquip(IBuiltinMetaCtx ctx, int maxTier, List<string> exclude)
        {
            var list = new List<string>();
            int cap = Math.Max(1, maxTier);
            for (int t = 1; t <= cap; t++)
                foreach (var id in ctx.gd.ShopItemsByTier(t) ?? new List<string>())
                    if (exclude == null || !exclude.Contains(id)) list.Add(id);
            return list.Count > 0 ? ctx.rng.Pick(list) : null;
        }

        static Dictionary<string, object> Mk(string k, object v)
            => new Dictionary<string, object>(StringComparer.Ordinal) { [k] = v };

        // ---- 装备（按 buff key） -------------------------------------------------------------------------------------

        public static readonly Dictionary<string, Handler> ITEM_HANDLERS = BuildItemHandlers();

        static Dictionary<string, Handler> BuildItemHandlers()
        {
            var d = new Dictionary<string, Handler>(StringComparer.Ordinal);

            d["equip_destory_gain_random_coin"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var p = ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>);
                    int lo = Int(Get(p, "min"), 1);
                    int hi = Math.Max(lo, Int(Get(p, "max"), lo));
                    ctx.addFunds(lo + ctx.rng.Int(hi - lo + 1), "item");
                },
            };

            // 投机骰子：按 choice_event 开指令替换草稿（bandCommands.openSkillChangeDraft，经 ctx）。
            // [ASSUMED] 没有指令的策略拿不到草稿；骰子照样消耗。
            d["equip_destory_skill_pool"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var p = ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>);
                    string name = Get(p, "choice_event") as string;
                    ctx.openSkillChangeDraft(string.IsNullOrEmpty(name) ? "skill_change_1" : name);
                },
            };

            d["use_equip_reward_char_chess_bond_layer"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "layer"), 3);
                    foreach (var b in ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid"))))
                        ctx.addLayers(b, n, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["requireActive"] = false, ["reason"] = "item",
                        });
                },
            };

            d["use_equip_reward_random_char_chess_in_shop"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 1));
                    for (int k = 0; k < n; k++)
                    {
                        var slots = ctx.shopSlots() ?? new List<Dictionary<string, object>>();
                        var idx = new List<int>();
                        for (int i = 0; i < slots.Count; i++)
                            if (slots[i] != null && Equals(Get(slots[i], "kind"), "chess") && !Truthy(Get(slots[i], "sold")))
                                idx.Add(i);
                        if (idx.Count == 0) break;
                        int at = ctx.rng.Pick(idx);
                        var id = Get(slots[at], "id") as string;
                        ctx.setShopSlot(at, null);
                        ctx.grantChess(id);
                    }
                },
            };

            d["gain_coin_when_round_start"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var item = Get(ev, "item") as Dictionary<string, object>;
                    int n = Int(Get(ParamsOf(ctx, item), "count"), 1);
                    var rec = ctx.gd.Item(Get(item, "id") as string);
                    ctx.addEffect(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "doll:" + JsNum(Get(item, "uid")),
                        ["key"] = "effect:builtin_round_coin",
                        ["name"] = Truthy(Get(rec, "name")) ? Get(rec, "name") : "精打细算玩偶",
                        ["desc"] = Truthy(Get(rec, "desc")) ? Get(rec, "desc") : "",
                        ["iconKind"] = "item",
                        ["iconId"] = Truthy(Get(rec, "iconId")) ? Get(rec, "iconId") : (Truthy(Get(rec, "id")) ? Get(rec, "id") : Get(item, "id")),
                        ["battle"] = false,
                        ["params"] = Mk("count", (double)n),
                    });
                },
            };

            d["use_equip_reward_char_chess_with_same_bond"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 1));
                    var bonds = ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid")));
                    int got = 0;
                    for (int k = 0; k < n; k++)
                    {
                        var id = RollSameBond(ctx, bonds, (int)ctx.shopLevel());
                        if (id != null && ctx.grantChess(id) != null) got++;
                    }
                    if (got == 0) ToastNothing(ctx, ev);
                },
            };

            d["use_equip_gain_coin_when_next_round_start"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                    ctx.addPendingFunds(Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 2)),
            };

            d["equip_destory_deployment_cnt_change"] = new Handler
            {
                // 0.4：部署上限至少抬到装备参数 count（缺省 9），不再是固定 +1。
                ["onEquip"] = (ctx, ev) => ctx.setDeployCapAtLeast(Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 9)),
            };

            d["use_equip_upgrade_char"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = Get(ev, "target") as Dictionary<string, object>;
                    if (ctx.gd.IsGolden(Get(target, "id") as string))
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "already elite";
                        return;
                    }
                    ctx.promote(Json.Num(Get(target, "uid")));
                },
            };

            d["equip_round_start_upgrade_char"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = Get(ev, "target") as Dictionary<string, object>;
                    if (ctx.gd.IsGolden(Get(target, "id") as string))
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "already elite";
                        return;
                    }
                    ev["keep"] = true;
                },
                ["onRoundStart"] = (ctx, ev) =>
                {
                    var piece = Get(ctx.source, "piece") as Dictionary<string, object>;
                    var holder = Get(ctx.source, "holder") as Dictionary<string, object>;
                    if (piece == null || holder == null) return;
                    ctx.destroyPiece(Json.Num(Get(piece, "uid")));
                    ctx.promote(Json.Num(Get(holder, "uid")));
                },
            };

            d["use_equip_reward_char_chess"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = Get(ev, "target") as Dictionary<string, object>;
                    var baseId = ctx.gd.BaseIdOf(Get(target, "id") as string);
                    int owned = ctx.board().Concat(ctx.hand()).Concat(ctx.temp())
                        .Count(p => p != null && Equals(Get(p, "kind"), "chess") && !Truthy(Get(p, "golden"))
                            && ctx.gd.BaseIdOf(Get(p, "id") as string) == baseId);
                    if (owned >= 2)
                    {
                        if (ctx.grantChess(baseId, new BuiltinGrantOpts { requirePool = false }) == null) ToastNothing(ctx, ev);
                        return;
                    }
                    var bonds = new HashSet<string>(ctx.pieceBonds(Json.Num(Get(target, "uid"))), StringComparer.Ordinal);
                    var id = ctx.rollChess(new BuiltinRollOpts
                    {
                        maxTier = 6, ignoreCounts = true,
                        filter = cid => (Arr(ctx.gd.Chess(cid), "bonds") ?? new List<object>()).OfType<string>().Any(bonds.Contains),
                    });
                    if (id == null || ctx.grantChess(id, new BuiltinGrantOpts { requirePool = false }) == null) ToastNothing(ctx, ev);
                },
            };

            d["use_equip_reward_special_goods_char_chess"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "refresh_cnt"), 3));
                    var bonds = ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid")));
                    var ids = new List<string>();
                    for (int k = 0; k < n; k++)
                    {
                        var id = RollSameBond(ctx, bonds, (int)ctx.shopLevel(), ids);
                        if (id != null) ids.Add(id);
                    }
                    if (ids.Count > 0) ctx.offerChess(ids, Mk("source", "item"));
                    else ToastNothing(ctx, ev);
                },
            };

            d["use_equip_recruit_new_char_and_give_char_to_player_most_bond"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = ctx.piece(Json.Num(Get(Get(ev, "target"), "uid")));
                    if (target == null) return;
                    // 官方文字「无法装备给自编干员」：装备门之外的同一条兜底（act1 / 规程的信标同理）
                    if (ItemRules.ChessIsDiy(ctx.chessRecord(Get(target, "id") as string)))
                    { ev["error"] = "BAD_TARGET"; ev["detail"] = "diy"; return; }
                    int tier = ctx.gd.TierOf(Get(target, "id") as string);
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "refresh_cnt"), 2));
                    var bonds = ctx.pieceBonds(Json.Num(Get(target, "uid")));
                    var original = Get(target, "id") as string;
                    ctx.destroyPiece(Json.Num(Get(target, "uid")));
                    var ids = new List<string>();
                    for (int k = 0; k < n; k++)
                    {
                        string id = null;
                        for (int t = tier; t >= 1 && id == null; t--)
                            id = ctx.rollChess(new BuiltinRollOpts
                            {
                                tier = t, filter = x => !ids.Contains(x),
                            });
                        if (id != null) ids.Add(id);
                    }
                    if (ids.Count > 0)
                        ctx.offerChess(ids, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["source"] = "item", ["tier"] = (double)tier,
                        });
                    var to = Truthy(Get(ctx.chessRecord(original), "diyFor")) ? null : MostBondMate(ctx, bonds);
                    if (to != null)
                        ctx.addEffect(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = "gift:" + JsNum(Get(Get(ev, "item"), "uid")),
                            ["key"] = "effect:builtin_gift",
                            ["hidden"] = true,
                            ["battle"] = false,
                            ["params"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["toPlayerId"] = to.PlayerId,
                                ["chessId"] = original,
                                ["bonds"] = bonds.Cast<object>().ToList(),
                            },
                        });
                },
            };

            d["sell_char_count_gain_equip_owner_bond"] = new Handler
            {
                ["onSold"] = (ctx, ev) =>
                {
                    var piece = Get(ctx.source, "piece") as Dictionary<string, object>;
                    var holder = Get(ctx.source, "holder") as Dictionary<string, object>;
                    if (piece == null || holder == null) return;
                    int need = Math.Max(1, Int(Get(ParamsOf(ctx, piece), "count"), 8));
                    var k = "pack:" + JsNum(Get(piece, "uid"));
                    if (ctx.incCounter(k) >= need)
                    {
                        ctx.setCounter(k, 0);
                        var id = RollSameBond(ctx, ctx.pieceBonds(Json.Num(Get(holder, "uid"))), (int)ctx.shopLevel());
                        if (id != null) ctx.grantChess(id);
                    }
                },
            };

            d["char_chess_transformation_equip"] = new Handler
            {
                ["onBattleResult"] = (ctx, ev) =>
                {
                    var holder = Get(ctx.source, "holder") as Dictionary<string, object>;
                    var piece = Get(ctx.source, "piece") as Dictionary<string, object>;
                    if (piece == null || holder == null || ctx.piece(Json.Num(Get(holder, "uid"))) == null) return;
                    int tier = Math.Min(6, ctx.gd.TierOf(Get(holder, "id") as string) + 1);
                    var id = ctx.rollChess(new BuiltinRollOpts { tier = tier });
                    if (id == null) return;
                    ctx.transform(Json.Num(Get(holder, "uid")), ctx.gd.BaseIdOf(id));
                },
            };

            d["trap_copy_front_char"] = new Handler
            {
                ["onArt"] = (ctx, ev) =>
                {
                    var target = (Arr(ev, "targets") ?? new List<object>()).OfType<Dictionary<string, object>>()
                        .FirstOrDefault(p => Equals(Get(p, "kind"), "chess"));
                    if (target == null)
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "no operator in range";
                        return;
                    }
                    var copy = ctx.grantChess(Get(target, "id") as string, new BuiltinGrantOpts { requirePool = false });
                    if (copy == null)
                    {
                        ev["error"] = "HAND_FULL";
                        return;
                    }
                    foreach (var it in (Arr(target, "items") ?? new List<object>()).OfType<Dictionary<string, object>>())
                    {
                        var itemPiece = ctx.grantItem(Get(it, "id") as string);
                        if (itemPiece != null) ctx.equipDirect(Json.Num(Get(itemPiece, "uid")), Json.Num(Get(copy, "uid")));
                    }
                },
            };

            d["trap_create_self_choice"] = new Handler
            {
                ["onArt"] = (ctx, ev) =>
                {
                    var rec = ctx.gd.Item(Get(Get(ev, "item"), "id") as string);
                    bool perfectOnly = Get(rec, "desc") is string desc && desc.Contains("完美");
                    var all = Arr(Obj(Obj(ctx.data, "choices"), "cards"), "bounty") ?? new List<object>();
                    var cards = all.OfType<Dictionary<string, object>>()
                        .Where(c => Json.Num(Get(c, "tier")) <= 2
                            && (perfectOnly ? Equals(Get(c, "payout"), "perfect") : Equals(Get(c, "payout"), "kill"))
                            && ctx.gd.Enemy(Get(c, "enemyKey") as string) != null
                            && !ctx.gd.InactiveEnemies.Contains(Get(c, "enemyKey") as string))
                        .ToList();
                    var card = ctx.rng.Pick(cards);
                    if (card == null)
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "no bounty available";
                        return;
                    }
                    ctx.addBounty(card);
                },
            };

            // ---- 规程装备的准备期效果（builtinMeta.js 的其余处理器） ------------------------------------------------

            // 商业包装方案: 每 count 次售出 → 获得携带者本体的普通形态
            d["sell_char_count_gain_equip_owner_original"] = new Handler
            {
                ["onSold"] = (ctx, ev) =>
                {
                    var piece = Get(ctx.source, "piece") as Dictionary<string, object>;
                    var holder = Get(ctx.source, "holder") as Dictionary<string, object>;
                    if (piece == null || holder == null) return;
                    int need = Math.Max(1, Int(Get(ParamsOf(ctx, piece), "count"), 8));
                    string key = "pack:" + Convert.ToString(Get(piece, "uid"), System.Globalization.CultureInfo.InvariantCulture);
                    if (ctx.incCounter(key) >= need)
                    {
                        ctx.setCounter(key, 0);
                        ctx.grantChess(ctx.gd.BaseIdOf(Get(holder, "id") as string), null);
                    }
                },
            };

            // 信标（规程 key）: 把携带者送给同盟约人数最多的队友，否则退回本手牌
            d["use_equip_give_char_to_player_most_bond"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = ctx.piece(Json.Num(Get(Get(ev, "target"), "uid")));
                    if (target == null) return;
                    var rec = ctx.chessRecord(Get(target, "id") as string);
                    if (Truthy(Get(rec, "isDiy")) || Get(rec, "diyFor") is string) { ev["error"] = "BAD_TARGET"; ev["detail"] = "diy"; return; }
                    var bonds = ctx.pieceBonds(Json.Num(Get(target, "uid")));
                    var to = MostBondMate(ctx, bonds, 1);
                    ctx.destroyPiece(Json.Num(Get(target, "uid")));
                    if (to != null)
                    {
                        ctx.addEffect(KitShared.M("id", "gift:" + Convert.ToString(Get(Get(ev, "item"), "uid"), System.Globalization.CultureInfo.InvariantCulture),
                            "key", "effect:builtin_gift", "hidden", true, "battle", false,
                            "params", KitShared.M("toPlayerId", to.PlayerId, "chessId", Get(target, "id"), "bonds", bonds.Cast<object>().ToList())));
                    }
                    else ctx.grantChess(Get(target, "id") as string, null);
                },
            };

            // 人事部记录（特殊刷新）: 全店换成携带者同盟约的干员（含冻结位）；不算手动刷新
            d["use_equip_add_goods_rule_with_refresh_shop"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var bonds = ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid")));
                    var slots = ctx.shopSlots();
                    int shopLevel = (int)ctx.shopLevel();
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var id = RollSameBond(ctx, bonds, shopLevel);
                        ctx.setShopSlot(i, id != null ? KitShared.M("kind", "chess", "id", id) : null);
                    }
                },
            };

            // 拟态物质: 拥有 ≥2 张同名普通 → 再发本体一张；否则发同阶普通干员
            d["use_equip_reward_same_tier"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = Get(ev, "target") as Dictionary<string, object>;
                    string baseId = ctx.gd.BaseIdOf(Get(target, "id") as string);
                    int owned = ctx.board().Concat(ctx.hand()).Concat(ctx.temp())
                        .Count(p => p != null && Equals(Get(p, "kind"), "chess")
                            && !Truthy(Get(p, "golden")) && ctx.gd.BaseIdOf(Get(p, "id") as string) == baseId);
                    if (owned >= 2)
                    {
                        if (ctx.grantChess(baseId, new BuiltinGrantOpts { requirePool = false }) == null)
                            ToastNothing(ctx, ev, Get(ctx.gd.Chess(baseId), "name") as string);
                        return;
                    }
                    int tier = ctx.gd.TierOf(Get(target, "id") as string);
                    var id2 = ctx.rollChess(new BuiltinRollOpts
                    {
                        tier = tier, ignoreCounts = true, filter = cid => ctx.gd.TierOf(cid) == tier,
                    });
                    if (id2 == null || ctx.grantChess(id2, new BuiltinGrantOpts { requirePool = false }) == null)
                        ToastNothing(ctx, ev);
                },
            };

            // 人事部文档: 部署上限至少为 count
            d["equip_use_deploy"] = new Handler
            {
                ["onEquip"] = (ctx, ev) => ctx.setDeployCapAtLeast(Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 9)),
            };

            // 寻呼模块: 携带者第一盟约的干员三选一
            d["use_equip_spe_goods_first_bond"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var p = ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>);
                    int n = Math.Max(1, Int(Get(p, "option_count"), 3));
                    int picks = Math.Max(1, Int(Get(p, "select_count"), 1));
                    var bonds = ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid")));
                    string first = bonds.Count > 0 ? bonds[0] : null;
                    if (first == null) { ToastNothing(ctx, ev); return; }
                    var ids = new List<string>();
                    for (int k = 0; k < n; k++)
                    {
                        var id = RollSameBond(ctx, new List<string> { first }, (int)ctx.shopLevel(), ids);
                        if (id != null) ids.Add(id);
                    }
                    if (ids.Count > 0)
                        ctx.offerChess(ids, KitShared.M("source", "item", "picks", (double)Math.Min(picks, ids.Count)));
                    else ToastNothing(ctx, ev);
                },
            };

            // 信标（规程 key）: 毁掉携带者，给同阶干员报价，并在下一个休整期把原干员送给队友
            d["equip_tier_recr_gift"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var target = ctx.piece(Json.Num(Get(Get(ev, "target"), "uid")));
                    if (target == null) return;
                    var rec = ctx.chessRecord(Get(target, "id") as string);
                    if (Truthy(Get(rec, "isDiy")) || Get(rec, "diyFor") is string) { ev["error"] = "BAD_TARGET"; ev["detail"] = "diy"; return; }
                    int tier = ctx.gd.TierOf(Get(target, "id") as string);
                    var p = ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>);
                    int n = Math.Max(1, Int(Get(p, "refresh_cnt"), 2));
                    int picks = Math.Max(1, Int(Get(p, "choice_cnt"), 1));
                    var bonds = ctx.pieceBonds(Json.Num(Get(target, "uid")));
                    string original = Get(target, "id") as string;
                    ctx.destroyPiece(Json.Num(Get(target, "uid")));
                    var ids = new List<string>();
                    for (int k = 0; k < n; k++)
                    {
                        string id = null;
                        for (int t = tier; t >= 1 && id == null; t--)
                            id = ctx.rollChess(new BuiltinRollOpts { tier = t, filter = x => !ids.Contains(x) });
                        if (id != null) ids.Add(id);
                    }
                    if (ids.Count > 0)
                        ctx.offerChess(ids, KitShared.M("source", "item", "tier", (double)tier,
                            "picks", (double)Math.Min(picks, ids.Count)));
                    var to = MostBondMate(ctx, bonds);
                    if (to != null)
                        ctx.addEffect(KitShared.M("id", "gift:" + Convert.ToString(Get(Get(ev, "item"), "uid"), System.Globalization.CultureInfo.InvariantCulture),
                            "key", "effect:builtin_gift", "hidden", true, "battle", false,
                            "params", KitShared.M("toPlayerId", to.PlayerId, "chessId", original, "bonds", bonds.Cast<object>().ToList())));
                },
            };

            // 见钱眼开玩偶: 下回合 +count 资金
            d["use_equip_next_gold"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                    ctx.addPendingFunds(Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 2)),
            };

            // 简易通讯机: 携带者第一盟约、tier ≤ 商店等级；允许被显式标记的本体形态
            d["equip_destory_first_bond_char"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 1));
                    var target = Get(ev, "target") as Dictionary<string, object>;
                    var bonds = ctx.pieceBonds(Json.Num(Get(target, "uid")));
                    string first = bonds.Count > 0 ? bonds[0] : null;
                    string baseId = target != null ? ctx.gd.BaseIdOf(Get(target, "id") as string) : null;
                    int got = 0;
                    if (first != null)
                        for (int k = 0; k < n; k++)
                        {
                            var id = ctx.rollChess(new BuiltinRollOpts
                            {
                                maxTier = (int)ctx.shopLevel(),
                                filter = cid => ctx.gd.Chess(cid) is Dictionary<string, object> c
                                    && (c["bonds"] as List<object> ?? new List<object>()).Contains(first),
                                // 本体形态允许绕过商店等级（recruitTierExempt）
                                tierExempt = baseId != null ? new List<string> { baseId } : null,
                            });
                            if (id != null && ctx.grantChess(id, null) != null) got++;
                        }
                    if (got == 0) ToastNothing(ctx, ev);
                },
            };

            // 紧急调度券: 从商店拿走 count 名干员
            d["use_equip_take_shop"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "count"), 1));
                    for (int k = 0; k < n; k++)
                    {
                        var slots = ctx.shopSlots();
                        var idx = new List<int>();
                        for (int i = 0; i < slots.Count; i++)
                            if (slots[i] != null && Equals(Get(slots[i], "kind"), "chess") && !Truthy(Get(slots[i], "sold"))) idx.Add(i);
                        if (idx.Count == 0) break;
                        int at = ctx.rng.Pick(idx);
                        string id = Get(slots[at], "id") as string;
                        ctx.setShopSlot(at, null);
                        ctx.grantChess(id, null);
                    }
                },
            };

            // 随身身份牌: 携带者的盟约 +layer（无需激活）
            d["use_equip_bond_layer"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    double n = Int(Get(ParamsOf(ctx, Get(ev, "item") as Dictionary<string, object>), "layer"), 3);
                    foreach (var b in ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid"))))
                        ctx.addLayers(b, n, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["requireActive"] = false, ["reason"] = "item",
                        });
                },
            };

            // 卫戍推荐信: 一直装备；休整期末给携带者已激活的盟约 +count 层
            d["prep_end_act_bond"] = new Handler
            {
                ["onPrepEnd"] = (ctx, ev) =>
                {
                    var piece = Get(ctx.source, "piece") as Dictionary<string, object>;
                    var holder = Get(ctx.source, "holder") as Dictionary<string, object>;
                    if (piece == null || holder == null) return;
                    int n = Math.Max(1, Int(Get(ParamsOf(ctx, piece), "count"), 1));
                    foreach (var b in ctx.pieceBonds(Json.Num(Get(holder, "uid"))))
                        ctx.addLayers(b, n, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["requireActive"] = true, ["reason"] = "item",
                        });
                },
            };

            // 定期存折: 装备时销毁，支付面值 + 持有期间涨的总额
            d["equip_destory_gain_coin"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var item = Get(ev, "item") as Dictionary<string, object>;
                    var p = ParamsOf(ctx, item);
                    double grown = ctx.counter("passbook:" + Convert.ToString(Get(item, "uid"), System.Globalization.CultureInfo.InvariantCulture));
                    double pay = Int(Get(p, "value"), 0) + (double.IsNaN(grown) || double.IsInfinity(grown) ? 0 : grown);
                    if (pay > 0) ctx.addFunds(pay, "item");
                },
            };

            // 人事部记录: 重摇整店（干员优先生成携带者第一盟约，装备位重摇）
            d["equip_use_main_bond"] = new Handler
            {
                ["onEquip"] = (ctx, ev) =>
                {
                    var bonds = ctx.pieceBonds(Json.Num(Get(Get(ev, "target"), "uid")));
                    string first = bonds.Count > 0 ? bonds[0] : null;
                    int maxTier = (int)ctx.shopLevel();
                    int n = ctx.shopSlots().Count;
                    int chessCount = (int)Json.Num(Get(ctx.gd.ShopSlots(maxTier), "chess"));
                    var used = new List<string>();
                    for (int i = 0; i < n; i++)
                    {
                        if (i >= chessCount)
                        {
                            var itemId = RollShopEquip(ctx, maxTier, new List<string>());
                            ctx.setShopSlot(i, itemId != null ? KitShared.M("kind", "item", "id", itemId) : null);
                            continue;
                        }
                        string id = first != null
                            ? ctx.rollChess(new BuiltinRollOpts { maxTier = maxTier, filter = x => !used.Contains(x)
                                && (ctx.gd.Chess(x)?["bonds"] as List<object> ?? new List<object>()).Contains(first) })
                            : null;
                        if (id == null)
                            id = ctx.rollChess(new BuiltinRollOpts { maxTier = maxTier, filter = x => !used.Contains(x) });
                        if (id == null) id = ctx.rollChess(new BuiltinRollOpts { maxTier = maxTier });
                        if (id != null) used.Add(id);
                        ctx.setShopSlot(i, id != null ? KitShared.M("kind", "chess", "id", id) : null);
                    }
                },
            };

            return d;
        }

        // ---- 持久 EffectRef -----------------------------------------------------------------------------------------

        public static readonly Dictionary<string, Handler> EFFECT_HANDLERS = BuildEffectHandlers();

        static Dictionary<string, Handler> BuildEffectHandlers()
        {
            var d = new Dictionary<string, Handler>(StringComparer.Ordinal);

            d["builtin_round_coin"] = new Handler
            {
                ["onRoundStart"] = (ctx, ev) =>
                {
                    var refRec = Get(ctx.source, "ref") as Dictionary<string, object>;
                    int n = Int(Get(Obj(refRec, "params"), "count"), 0);
                    if (n > 0) ctx.addFunds(n, "doll");
                },
            };

            d["builtin_gift"] = new Handler
            {
                ["onRoundStart"] = (ctx, ev) =>
                {
                    var refRec = Get(ctx.source, "ref") as Dictionary<string, object>;
                    var p = Obj(refRec, "params") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var rec = Get(p, "chessId") is string cid ? ctx.gd.Chess(cid) : null;
                    if (rec == null) { ctx.removeEffect(Get(refRec, "id") as string); return; }
                    var to = ctx.player(Get(p, "toPlayerId") as string)
                        ?? MostBondMate(ctx, (Arr(p, "bonds") ?? Arr(rec, "bonds") ?? new List<object>()).OfType<string>().ToList());
                    if (to == null) { ctx.removeEffect(Get(refRec, "id") as string); return; }
                    if (!to.GrantChess(Get(p, "chessId") as string)) return;
                    ctx.removeEffect(Get(refRec, "id") as string);
                    to.GiftTicker(ctx.name, Get(p, "chessId") as string, ctx.playerId);
                },
            };

            d["builtin_next_buy_golden_item"] = new Handler
            {
                ["onBuy"] = (ctx, ev) =>
                {
                    var refRec = Get(ctx.source, "ref") as Dictionary<string, object>;
                    var piece = Get(ev, "piece") as Dictionary<string, object>;
                    if (!Equals(Get(ev, "kind"), "item") || piece == null || ctx.gd.IsGolden(Get(piece, "id") as string)) return;
                    if (ctx.upgradeItem(Json.Num(Get(piece, "uid"))))
                    {
                        double counter = Get(refRec, "counter") is double c ? c : 1;
                        refRec["counter"] = Math.Max(0, counter - 1);
                        if ((double)refRec["counter"] <= 0) ctx.removeEffect(Get(refRec, "id") as string);
                    }
                },
            };

            d["builtin_next_buy_elite"] = new Handler
            {
                ["onBuy"] = (ctx, ev) =>
                {
                    var refRec = Get(ctx.source, "ref") as Dictionary<string, object>;
                    var piece = Get(ev, "piece") as Dictionary<string, object>;
                    if (!Equals(Get(ev, "kind"), "chess") || piece == null || ctx.gd.IsGolden(Get(piece, "id") as string)) return;
                    if (ctx.promote(Json.Num(Get(piece, "uid"))))
                    {
                        double counter = Get(refRec, "counter") is double c ? c : 1;
                        refRec["counter"] = Math.Max(0, counter - 1);
                        if ((double)refRec["counter"] <= 0) ctx.removeEffect(Get(refRec, "id") as string);
                    }
                },
            };

            return d;
        }

        /// <summary>0.4 的 BUILTIN_ITEM_BUFF_KEYS 顺序（builtinMeta.js 对象字面量的键序）。</summary>
        public static readonly string[] BUILTIN_ITEM_BUFF_KEYS_ORDER =
        {
            "equip_destory_gain_random_coin", "use_equip_reward_char_chess_bond_layer",
            "use_equip_reward_random_char_chess_in_shop", "gain_coin_when_round_start",
            "use_equip_reward_char_chess_with_same_bond", "use_equip_gain_coin_when_next_round_start",
            "equip_destory_deployment_cnt_change", "use_equip_upgrade_char", "equip_round_start_upgrade_char",
            "use_equip_reward_char_chess", "use_equip_reward_special_goods_char_chess",
            "use_equip_recruit_new_char_and_give_char_to_player_most_bond", "sell_char_count_gain_equip_owner_bond",
            "sell_char_count_gain_equip_owner_original", "use_equip_give_char_to_player_most_bond",
            "use_equip_add_goods_rule_with_refresh_shop", "char_chess_transformation_equip", "trap_copy_front_char",
            "trap_create_self_choice", "use_equip_reward_same_tier", "equip_use_deploy",
            "use_equip_spe_goods_first_bond", "equip_tier_recr_gift", "use_equip_next_gold",
            "equip_destory_first_bond_char", "use_equip_take_shop", "use_equip_bond_layer", "prep_end_act_bond",
            "equip_destory_gain_coin", "use_equip_spe_goods_equip", "equip_destory_skill_pool", "equip_use_main_bond",
        };

        public static List<string> BUILTIN_ITEM_BUFF_KEYS => BUILTIN_ITEM_BUFF_KEYS_ORDER.ToList();
        public static List<string> BUILTIN_EFFECT_KEYS => EFFECT_HANDLERS.Keys.Select(k => "effect:" + k).ToList();

        /// <summary>`itemKey(id)`：去掉 `_a` / `_b` 后缀。</summary>
        public static string ItemKey(string id)
        {
            if (id == null) return "";
            return id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal)
                ? id.Substring(0, id.Length - 2) : id;
        }

        static string JsNum(object v) => v is double d ? GameLogicShared.JsNum(d) : "";

        /// <summary>把内置处理器注册到注册表（内容层同名键会再次注册覆盖它）。</summary>
        public static MatchMetaRegistry RegisterBuiltins(MatchMetaRegistry reg, Dictionary<string, object> data = null)
        {
            var items = Obj(data, "items") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in items)
            {
                var rec = kv.Value as Dictionary<string, object>;
                if (rec == null || !(Get(rec, "buffs") is List<object>)) continue;
                var key = ItemKey(kv.Key);
                if (done.Contains(key)) continue;
                var buffKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var sib in new[] { items.TryGetValue(key + "_a", out var a) ? a : null,
                                             items.TryGetValue(key + "_b", out var b) ? b : null,
                                             items.TryGetValue(key, out var s) ? s : null })
                {
                    foreach (var buff in (Arr(sib, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>())
                        if (Get(buff, "key") is string bk) buffKeys.Add(bk);
                }
                var handlers = buffKeys.Where(ITEM_HANDLERS.ContainsKey).Select(k => ITEM_HANDLERS[k]).ToList();
                if (handlers.Count == 0) continue;
                done.Add(key);
                reg.Register("item:" + key, MergeHandlers(handlers, buffKeys));
            }
            foreach (var kv in EFFECT_HANDLERS)
            {
                var regHandler = ToRegistry(kv.Value);
                if (kv.Key == "builtin_gift") regHandler["afterElimination"] = true;
                reg.Register("effect:" + kv.Key, regHandler);
            }
            // 只有真的带「定期存折」的赛季才需要持有增长
            foreach (var raw in items.Values)
            {
                var rec = raw as Dictionary<string, object>;
                if (rec == null) continue;
                if ((Arr(rec, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>()
                    .Any(b => Equals(Get(b, "key"), "equip_destory_gain_coin")))
                {
                    reg.Global("passbook_hold", PassbookHold());
                    break;
                }
            }
            return reg;
        }

        /// <summary>一个装备家族有多个 buff-key 处理器（博士投影的普通 / 精锐）：按具体记录命中的 key 派发。</summary>
        static Dictionary<string, object> MergeHandlers(List<Handler> handlers, HashSet<string> buffKeys)
        {
            if (handlers.Count == 1) return ToRegistry(handlers[0]);
            var byKey = buffKeys.Where(ITEM_HANDLERS.ContainsKey).Select(k => new KeyValuePair<string, Handler>(k, ITEM_HANDLERS[k])).ToList();
            var hooks = new List<string>();
            foreach (var kv in byKey)
                foreach (var h in kv.Value.Keys)
                    if (h != "__afterElimination" && !hooks.Contains(h)) hooks.Add(h);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var hook in hooks)
            {
                var captured = hook;
                outp[hookedKey(captured)] = (Action<IBuiltinMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var item = Get(ev, "item") as Dictionary<string, object>
                        ?? Get(ctx.source, "piece") as Dictionary<string, object>;
                    var rec = item != null ? ctx.gd.Item(Get(item, "id") as string) : null;
                    var own = new HashSet<string>((Arr(rec, "buffs") ?? new List<object>())
                        .OfType<Dictionary<string, object>>().Select(b => Get(b, "key") as string)
                        .Where(x => x != null), StringComparer.Ordinal);
                    foreach (var kv in byKey)
                        if (own.Contains(kv.Key) && kv.Value.TryGetValue(captured, out var fn) && fn != null)
                            fn(ctx, ev);
                });
            }
            return outp;
        }

        /// <summary>定期存折：还留在手牌 / 临时区时，每个回合开始按 delta×n 记入持有增长。</summary>
        static Dictionary<string, object> PassbookHold()
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["onRoundStart"] = (Action<IBuiltinMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    void Walk(List<Dictionary<string, object>> list)
                    {
                        if (list == null) return;
                        foreach (var p in list)
                        {
                            if (p == null || !Equals(Get(p, "kind"), "item")) continue;
                            var rec = ctx.gd.Item(Get(p, "id") as string);
                            if (rec == null || !(Arr(rec, "buffs") ?? new List<object>()).OfType<Dictionary<string, object>>()
                                .Any(b => Equals(Get(b, "key"), "equip_destory_gain_coin"))) continue;
                            var pars = Obj(rec, "params") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                            double delta = Int(Get(pars, "delta"), 1);
                            double n = Math.Max(1, Int(Get(pars, "n"), 1));
                            double step = delta * n;
                            if (step != 0) ctx.incCounter("passbook:" + Convert.ToString(Get(p, "uid"), System.Globalization.CultureInfo.InvariantCulture), step);
                        }
                    }
                    Walk(ctx.hand());
                    Walk(ctx.temp());
                }),
            };
        }

        static Dictionary<string, object> ToRegistry(Handler h)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in h)
                if (kv.Key != "__afterElimination" && kv.Value != null) outp[kv.Key] = kv.Value;
            return outp;
        }

        static string hookedKey(string hook) => hook;
    }
}
