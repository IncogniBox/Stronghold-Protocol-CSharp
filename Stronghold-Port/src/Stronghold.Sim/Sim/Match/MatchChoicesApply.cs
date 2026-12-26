// Stronghold.Sim / Match/MatchChoicesApply.cs
//
// 逐行移植自原工程 server/match/choices.js 的**落地侧**：`applyCard`（注册表 `choice:<id>` 优先 → 家族默认）
// 与 `applyDefault`（悬赏 / 装备 / 战术四类效果）。为便于对拍与宿主接线，玩家与对局面都按最小接口抽象
// （`IChoicePlayer` / `IChoiceApplyHost`）；生产侧用 `ChoicePlayerAdapter` 包一个 `MatchPlayerState`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>落地侧需要的一名玩家（JS 的 `ps`）。</summary>
    public interface IChoicePlayer
    {
        string PlayerId { get; }
        bool Alive { get; }
        IMatchGameData GData { get; }
        Dictionary<string, object> Shop { get; }
        List<Dictionary<string, object>> Effects { get; }
        Dictionary<string, bool> DeviceOverrides { get; }
        void AddFunds(double n);
        void AddLayers(string bondId, double n, bool requireActive, string reason);
        void AcquireItem(string itemId, string source);
        void AcquireChess(string chessId, string source);
        void Dirty();
        void Recompute();
        void InvalidateDeployMap();
        int NextUid();
        MatchPool.SharedPool MainPool();
        List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyStockEntries();
    }

    /// <summary>落地侧需要的一局（JS 的 `m`）。</summary>
    public interface IChoiceApplyHost
    {
        IMatchGameData GData { get; }
        Rng RngMeta { get; }
        MatchPool.SharedPool Pool { get; }
        IEnumerable<IChoicePlayer> AlivePlayers();
        bool RunKey(IChoicePlayer ps, string key, string hook, Dictionary<string, object> ctx, Dictionary<string, object> ev);
        void Dispatch(IChoicePlayer ps, string hook, Dictionary<string, object> ev, string skipKey);
        void AddBounty(IChoicePlayer ps, Dictionary<string, object> src);
        string RollItemId(Dictionary<string, object> opts);
    }

    /// <summary>`MatchPlayerState` 的落地侧适配器。</summary>
    public sealed class ChoicePlayerAdapter : IChoicePlayer
    {
        readonly MatchPlayerState ps;
        public ChoicePlayerAdapter(MatchPlayerState ps) { this.ps = ps; }
        /// <summary>被包住的那位（宿主侧解包用）。</summary>
        public MatchPlayerState Ps => ps;
        public string PlayerId => ps.playerId;
        public bool Alive => ps.alive;
        public IMatchGameData GData => ps.gd;
        public Dictionary<string, object> Shop => ps.shop;
        public List<Dictionary<string, object>> Effects => ps.effects;
        public Dictionary<string, bool> DeviceOverrides => ps.deviceOverrides;
        public void AddFunds(double n) => ps.AddFunds(n);
        public void AddLayers(string bondId, double n, bool requireActive, string reason) => ps.AddLayers(bondId, n, requireActive, reason);
        public void AcquireItem(string itemId, string source) => ps.AcquireItem(itemId, source);
        public void AcquireChess(string chessId, string source) => ps.AcquireChess(chessId, source);
        public void Dirty() => ps.Dirty();
        public void Recompute() => ps.Recompute();
        public void InvalidateDeployMap() => ps.InvalidateDeployMap();
        public int NextUid() => ps.m.NextUid();
        public MatchPool.SharedPool MainPool() => ps.MainPool();
        public List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyStockEntries() => ps.DiyStockEntries();
    }

    public static partial class MatchChoices
    {
        static Dictionary<string, object> Shallow(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d != null) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>落地一张选中的卡：注册表处理器优先，否则走家族默认；队伍卡对每位存活队友同样生效。</summary>
        public static void ApplyCard(IChoiceApplyHost m, IChoicePlayer ps, Dictionary<string, object> card)
        {
            bool team = Equals(Get(card, "kind"), "tactic") && Truthy(Get(card, "team"));
            var targets = new List<IChoicePlayer> { ps };
            if (team)
                foreach (var p in m.AlivePlayers() ?? Enumerable.Empty<IChoicePlayer>())
                    if (!ReferenceEquals(p, ps)) targets.Add(p);
            var id = Get(card, "id") as string;
            foreach (var p in targets)
            {
                var ev = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["card"] = Shallow(card),
                    ["family"] = Get(card, "family"),
                    ["picker"] = ps.PlayerId,
                    ["forTeammate"] = !ReferenceEquals(p, ps),
                };
                bool handled = m.RunKey(p, "choice:" + id, "onChoicePick",
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "choice", ["card"] = card }, ev);
                if (!handled) ApplyDefault(m, p, card);
                m.Dispatch(p, "onChoicePick", ev, "choice:" + id);
                p.Recompute();
            }
        }

        /// <summary>家族默认：悬赏 → 奖励报价；装备 → 手牌；战术 → 按效果键分发。</summary>
        public static void ApplyDefault(IChoiceApplyHost m, IChoicePlayer ps, Dictionary<string, object> card)
        {
            var gd = m.GData;
            var kind = Get(card, "kind") as string;
            var id = Get(card, "id") as string;
            if (kind == "bounty")
            {
                var list = Arr(Obj(gd.Choices, "cards"), "bounty") ?? new List<object>();
                var src = list.OfType<Dictionary<string, object>>().FirstOrDefault(c => Equals(Get(c, "effectId"), id)) ?? card;
                m.AddBounty(ps, src);
                return;
            }
            if (kind == "item")
            {
                ps.AcquireItem(id, "choice");
                return;
            }
            if (kind != "tactic") return;
            var eff = gd.Effect(id);
            var buffs = Arr(eff, "buffs") ?? new List<object>();
            bool handled = false;
            bool battle = false;
            foreach (var bRaw in buffs.OfType<Dictionary<string, object>>())
            {
                var bb = Obj(bRaw, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var bs = Obj(bRaw, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double count = IsInt(Get(bb, "count")) ? (double)Get(bb, "count") : 1;
                var key = Get(bRaw, "key") as string;
                switch (key)
                {
                    case "global_special_choice_gain_equip":
                    {
                        double gain = Math.Min(PluginLimits.PLUGIN_GAIN_COUNT_MAX, count);
                        for (int i = 0; i < gain; i++)
                        {
                            var iid = m.RollItemId(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pool"] = Get(bs, "pool"),
                            });
                            if (iid != null) ps.AcquireItem(iid, "choice");
                        }
                        handled = true;
                        break;
                    }
                    case "global_special_choice_bond_addlayer":
                    {
                        var bonds = Convert.ToString(Get(bs, "bond_list") ?? "").Split(',')
                            .Select(x => x.Trim()).Where(x => x.Length > 0);
                        foreach (var bid in bonds) ps.AddLayers(bid, count, false, "choice");
                        handled = true;
                        break;
                    }
                    case "global_special_choice_gain_coin":
                        ps.AddFunds(count);
                        handled = true;
                        break;
                    case "global_special_choice_refresh_free":
                        ps.Shop["freeRefreshes"] = NumOrZero(Get(ps.Shop, "freeRefreshes")) + count;
                        ps.Dirty();
                        handled = true;
                        break;
                    case "single_special_choice_gloden_equip_chess":
                        AddRef(m, ps, card, eff, "effect:builtin_next_buy_golden_item", count, false);
                        handled = true;
                        break;
                    case "single_special_choice_gloden_char_chess":
                        AddRef(m, ps, card, eff, "effect:builtin_next_buy_elite", count, false);
                        handled = true;
                        break;
                    case "single_special_choice_gain_bond_chess":
                    {
                        var pgd = ps.GData ?? gd;
                        var drawPool = ps.MainPool() ?? m.Pool;
                        bool HasBond(string cid)
                        {
                            var bonds = Arr(pgd.Chess(cid), "bonds") ?? new List<object>();
                            return bonds.OfType<string>().Contains(Get(bs, "bond") as string);
                        }
                        double gain = Math.Min(PluginLimits.PLUGIN_GAIN_COUNT_MAX, count);
                        for (int i = 0; i < gain; i++)
                        {
                            var extra = ps.DiyStockEntries();
                            double shopLevel = NumOrZero(Get(ps.Shop, "level"));
                            var drawn = drawPool?.Roll(m.RngMeta, new MatchPool.SharedPool.RollOpts
                            {
                                maxTier = (int)Math.Max(1, shopLevel), filter = (cid, _) => HasBond(cid), extra = extra,
                            }) ?? drawPool?.Roll(m.RngMeta, new MatchPool.SharedPool.RollOpts
                            {
                                maxTier = 6, filter = (cid, _) => HasBond(cid), extra = extra,
                            });
                            if (drawn != null) ps.AcquireChess(drawn, "choice");
                        }
                        handled = true;
                        break;
                    }
                    case "auto_chess_change_map":
                        foreach (var kv in bb)
                            if (kv.Key.Contains("#"))
                                ps.DeviceOverrides[kv.Key] = NumOrZero(kv.Value) != 0;
                        ps.InvalidateDeployMap();
                        battle = true;
                        break;
                    case "global_special_choice_all_activated":
                        break;
                    default:
                        battle = true;
                        break;
                }
            }
            if (battle || !handled) AddRef(m, ps, card, eff, "choice:" + id, null, true);
        }

        static void AddRef(IChoiceApplyHost m, IChoicePlayer ps, Dictionary<string, object> card, Dictionary<string, object> eff,
            string key, double? counter, bool battle)
        {
            var id = Get(card, "id") as string;
            object iconId = Truthy(Get(eff, "decoIconId")) ? Get(eff, "decoIconId") : id;
            ps.Effects.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id + "#" + ps.NextUid(),
                ["key"] = key,
                ["name"] = Get(card, "name"),
                ["desc"] = Get(card, "desc"),
                ["iconKind"] = Truthy(Get(card, "team")) ? "team" : "choice",
                ["iconId"] = iconId,
                ["counter"] = counter,
                ["battle"] = battle,
                ["params"] = Shallow(Obj(eff, "params")),
                ["data"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["effectId"] = id,
                    ["tacticKind"] = Get(card, "tacticKind"),
                },
            });
            ps.Dirty();
        }

        static double NumOrZero(object v)
        {
            double n = Json.Num(v, double.NaN);
            return double.IsNaN(n) ? 0 : n;
        }
    }
}
