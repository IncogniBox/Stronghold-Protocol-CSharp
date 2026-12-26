// Stronghold.Sim / Match/MatchChoices.cs
//
// 逐行移植自原工程 server/match/choices.js 的**抽卡生成**部分：机变（SP 抽签）的家族权重、悬赏决策的官方
// 结构化抽签（initial / boss / hunter）、道具补给 / 机密商店 / 战术决策 / 重构决策的卡面生成，以及公开的
// `cardView`。`applyCard`（选中后落地：注册表 `choice:<id>` → 家族默认 → EffectRef）要 Match 的派发器与玩家
// 写入面，留给后续批次。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`generateDraft` 的可选参数。</summary>
    public sealed class ChoiceDraftOpts
    {
        public string stageId;
        public Func<string, bool> bondAvailable;
        public Func<string, bool> itemAvailable;
    }

    /// <summary>`tacticDraftCards` 的可选参数。</summary>
    public sealed class ChoiceTacticOpts
    {
        public string stageId;
        public Func<string, bool> bondAvailable;
        public int? round;
    }

    public static partial class MatchChoices
    {
        public static readonly Dictionary<string, string> FAMILY_NAMES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bounty"] = "悬赏决策", ["supply"] = "道具补给", ["shop"] = "机密商店",
            ["tactic"] = "战术决策",
        };

        /// <summary>多轮悬赏卡持续几场战斗（业主口述：不记得有多轮悬赏，按两场处理）。</summary>
        public const int MULTI_ROUND_BOUNTY_BATTLES = 2;

        static readonly string[] N_ZH = { "", "一", "两", "三", "四", "五" };

        static readonly Regex MULTI_ROUND_RICH = new Regex(
            "(?:之后的|后续的?)<@ba\\.vdown>每场</>作战", RegexOptions.CultureInvariant);
        static readonly Regex MULTI_ROUND_PLAIN = new Regex(
            "(?:之后的|后续的?)每场作战", RegexOptions.CultureInvariant);

        // ---- 助手 ----------------------------------------------------------------------------------------------------

        static Dictionary<string, object> M(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        static bool Truthy(object v) => Json.Truthy(v);

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>`weightedPick`（waves.js）：按 [item, weight] 对取；空表 → null。</summary>
        static object Weighted(Rng rng, List<KeyValuePair<object, object>> pairs)
        {
            if (pairs == null || pairs.Count == 0) return null;
            double total = 0;
            foreach (var p in pairs) total += Math.Max(0, Json.Num(p.Value));
            if (total <= 0) return pairs[0].Key;
            double r = rng.Next() * total;
            foreach (var p in pairs)
            {
                r -= Math.Max(0, Json.Num(p.Value));
                if (r < 0) return p.Key;
            }
            return pairs[pairs.Count - 1].Key;
        }

        /// <summary>`Number(weights[i]) || 1`，再 `Math.max(0, …)`。</summary>
        static double WeightAt(List<object> weights, int i)
        {
            object raw = weights != null && i < weights.Count ? weights[i] : null;
            double n = Json.Num(raw, double.NaN);
            if (double.IsNaN(n) || n == 0) n = 1;
            return Math.Max(0, n);
        }

        // ---- 多轮悬赏文本 --------------------------------------------------------------------------------------------

        /// <summary>多轮悬赏卡（`multiRound` 或数据 `rounds` ≥ 90）。</summary>
        public static bool IsMultiRoundBounty(object c)
            => c is Dictionary<string, object> d && (Equals(Get(d, "multiRound"), true) || Json.Num(Get(d, "rounds")) >= 90);

        /// <summary>悬赏卡的敌人来几场战斗（多轮卡取 `MULTI_ROUND_BOUNTY_BATTLES`，1–99）。</summary>
        public static double BountyBattles(object c)
        {
            if (IsMultiRoundBounty(c)) return MULTI_ROUND_BOUNTY_BATTLES;
            double r = Json.Num(Get(c as Dictionary<string, object>, "rounds"));
            return Math.Max(1, Math.Min(99, IsInt(r) ? r : 1));
        }

        /// <summary>多轮卡的「之后的 / 后续每场作战」改写成「接下来两场作战」。</summary>
        public static string BountyText(string text, object c)
        {
            if (text == null || text.Length == 0 || !IsMultiRoundBounty(c)) return text;
            int n = MULTI_ROUND_BOUNTY_BATTLES;
            string battles = (n >= 0 && n < N_ZH.Length ? N_ZH[n] : GameLogicShared.JsNum(n)) + "场作战";
            var outp = MULTI_ROUND_RICH.Replace(text, "接下来<@ba.vup>" + battles + "</>");
            return MULTI_ROUND_PLAIN.Replace(outp, "接下来" + battles);
        }

        // ---- 抽卡 ----------------------------------------------------------------------------------------------------

        static string NonEmpty(string s) => string.IsNullOrEmpty(s) ? null : s;

        static Dictionary<string, object> Own(Dictionary<string, object> map, int key)
            => map != null && map.TryGetValue(GameLogicShared.JsNum(key), out var v) ? v as Dictionary<string, object> : null;

        static Dictionary<string, object> ScheduleFor(IMatchGameData gd, int round)
        {
            var sch = Obj(Obj(gd.Choices, "schedule"), gd.ModeId);
            var r = Own(Obj(sch, "rounds"), round);
            if (r != null) return r;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["families"] = new List<object> { M("family", "supply", "weight", 1.0) },
                ["cards"] = (double)(gd.IsSolo ? 3 : 6),
                ["supplyTiers"] = new List<object> { 1.0, (double)Math.Min(6, 1 + (int)Math.Floor(round / 3.0)) },
            };
        }

        /// <summary>官方悬赏决策的种类：R8 前 initial、R8–R10 boss、R11 起 hunter。</summary>
        public static string BountyDraftKind(int round)
            => round < 8 ? "initial" : round < 11 ? "boss" : "hunter";

        static int FormatCount(IMatchGameData gd)
        {
            var f = Obj(gd.Choices, "format") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double multi = IsInt(Get(Obj(f, "multi"), "cards")) ? (double)Get(Obj(f, "multi"), "cards") : 6;
            double solo = IsInt(Get(Obj(f, "solo"), "cards")) ? (double)Get(Obj(f, "solo"), "cards") : 3;
            return (int)(gd.IsSolo ? solo : multi);
        }

        static List<string> EligibleItems(IMatchGameData gd, int lo, int hi)
        {
            var outp = new List<string>();
            for (int t = lo; t <= hi; t++) outp.AddRange(gd.ShopItemsByTier(t));
            return outp;
        }

        static Dictionary<string, object> ItemCard(IMatchGameData gd, string id)
        {
            var it = gd.Item(id);
            string name = NonEmpty(Get(it, "name") as string) ?? id;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "item",
                ["id"] = id,
                ["name"] = name,
                ["desc"] = NonEmpty(Get(it, "desc") as string) ?? "",
                ["tier"] = it != null && IsInt(Get(it, "tier")) ? Get(it, "tier") : 1.0,
                ["price"] = 0.0,
            };
        }

        // ---- 抽签 ----------------------------------------------------------------------------------------------------

        /// <summary>为 SP 回合生成一桌卡。</summary>
        public static Dictionary<string, object> GenerateDraft(IMatchGameData gd, Rng rng, int round,
            ChoiceDraftOpts opts = null)
        {
            opts = opts ?? new ChoiceDraftOpts();
            var sch = ScheduleFor(gd, round);
            var famList = Arr(sch, "families");
            var fams = famList != null && famList.Count > 0
                ? famList.OfType<Dictionary<string, object>>()
                    .Select(f => new KeyValuePair<object, object>(Get(f, "family") as string, Get(f, "weight"))).ToList()
                : new List<KeyValuePair<object, object>>
                {
                    new KeyValuePair<object, object>("supply", 1.0),
                };
            string family = (Weighted(rng, fams) as string) ?? "supply";
            int n = IsInt(Get(sch, "cards")) && (double)Get(sch, "cards") > 0
                ? (int)Math.Min((double)Get(sch, "cards"), 6) : FormatCount(gd);
            var cards = BuildCards(gd, rng, family, n, sch, round, opts);
            if (cards.Count == 0 && family != "supply")
            {
                family = "supply";
                cards = BuildCards(gd, rng, family, n, sch, round, opts);
            }
            if (cards.Count == 0) return null;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = (Dictionary<string, object>)cards[i];
                c["idx"] = (double)i;
                c["family"] = family;
            }
            var famInfo = Obj(Obj(gd.Choices, "families"), family);
            var events = Arr(Obj(sch, "events"), family) ?? new List<object>();
            string eventId = events.Count > 0 ? events[(int)Math.Floor(rng.Next() * events.Count)] as string : null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["family"] = family,
                ["name"] = Truthy(Get(famInfo, "name")) ? Get(famInfo, "name")
                    : (FAMILY_NAMES.TryGetValue(family, out var fname) ? fname : family),
                ["desc"] = Truthy(Get(famInfo, "desc")) ? Get(famInfo, "desc") : "",
                ["eventId"] = eventId,
                ["cards"] = cards,
            };
        }

        /// <summary>驰援卡（single_special_choice_gain_bond_chess）授予的盟约。</summary>
        public static string ReinforcementBond(IMatchGameData gd, string effectId)
        {
            var eff = gd.Effect(effectId);
            var buffs = Arr(eff, "buffs") ?? new List<object>();
            var b = buffs.OfType<Dictionary<string, object>>()
                .FirstOrDefault(x => Equals(Get(x, "key"), "single_special_choice_gain_bond_chess"));
            var bond = Get(Obj(b, "bbStr"), "bond");
            return bond as string;
        }

        /// <summary>只作用于这些盟约的战术卡（其余卡对任何局面都有用 ⇒ null）。</summary>
        public static List<string> CardTargetBonds(IMatchGameData gd, string effectId)
        {
            var eff = gd.Effect(effectId);
            var buffs = (Arr(eff, "buffs") ?? new List<object>()).Where(b => Truthy(b)).ToList();
            if (buffs.Count == 0) return null;
            var outp = new List<string>();
            foreach (var bRaw in buffs)
            {
                var b = bRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var bs = Obj(b, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var key = Get(b, "key") as string;
                if (key == "single_special_choice_gain_bond_chess" && Get(bs, "bond") is string bond) outp.Add(bond);
                else if (key == "global_special_choice_bond_addlayer")
                    outp.AddRange(Convert.ToString(Get(bs, "bond_list") ?? "")
                        .Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
                else return null;
            }
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>悬赏决策可提供的卡（排除战术特训 / 鸭爵 / 官方抽签没出现过的）。</summary>
        public static bool DraftBounty(Dictionary<string, object> c, string kind = null)
        {
            if (c == null) return false;
            if (kind != null && Get(c, "draftPool") is string pool && pool != kind) return false;
            if (Get(c, "draft") is bool b) return b;
            return !Equals(Get(c, "payout"), "perfect");
        }

        /// <summary>cards.bounty 条目的抽卡卡面。</summary>
        public static Dictionary<string, object> BountyCard(IMatchGameData gd, Dictionary<string, object> c)
        {
            var eff = gd.Effect(Get(c, "effectId") as string);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "bounty",
                ["id"] = Get(c, "effectId"),
                ["name"] = Get(c, "name"),
                ["desc"] = BountyText(NonEmpty(Get(c, "desc") as string) ?? "", c),
                ["descRaw"] = BountyText(NonEmpty(Get(eff, "descRaw") as string), c),
                ["tier"] = Get(c, "tier"),
                ["coin"] = Get(c, "coin"),
                ["payout"] = Get(c, "payout"),
                ["rounds"] = BountyBattles(c),
                ["enemyKey"] = Get(c, "enemyKey"),
                ["count"] = Get(c, "count"),
            };
        }

        /// <summary>`list` 里不在 `taken` 的最多 k 张，乱序。</summary>
        static List<object> DrawDistinct(Rng rng, List<object> list, int k, HashSet<object> taken)
        {
            var outp = new List<object>();
            foreach (var c in rng.Shuffle(list.ToList()))
            {
                if (outp.Count >= k) break;
                if (taken.Contains(c)) continue;
                outp.Add(c);
                taken.Add(c);
            }
            return outp;
        }

        /// <summary>按权重逐个抽 k 张不同的（缺 / 坏的权重按 1）。</summary>
        static List<object> DrawWeighted(Rng rng, List<object> list, List<object> weights, int k)
        {
            var pool = list.Select((c, i) => new KeyValuePair<object, object>(c, WeightAt(weights, i))).ToList();
            var outp = new List<object>();
            while (outp.Count < k && pool.Count > 0)
            {
                var c = Weighted(rng, pool);
                outp.Add(c);
                int idx = pool.FindIndex(p => ReferenceEquals(p.Key, c));
                if (idx >= 0) pool.RemoveAt(idx);
            }
            return outp;
        }

        /// <summary>R3 未见过那一组（spec.rule）的卡。</summary>
        static List<object> InitialRuleSet(Rng rng, Dictionary<string, object> rule, List<object> all)
        {
            var outp = new List<object>();
            int perSeries = IsInt(Get(rule, "perSeries")) ? (int)(double)Get(rule, "perSeries") : 1;
            string SeriesOf(object c) => GameLogicShared.JsNum(Json.Num(Get(c as Dictionary<string, object>, "series")));
            int OfSeries(string s) => outp.Count(c => SeriesOf(c) == s);
            var prefer = new HashSet<string>((Arr(rule, "prefer") ?? new List<object>()).OfType<string>(), StringComparer.Ordinal);
            var series = new HashSet<string>((Arr(rule, "series") ?? new List<object>()).Select(x => GameLogicShared.JsNum(Json.Num(x))), StringComparer.Ordinal);
            var prefTiers = new HashSet<string>(all.OfType<Dictionary<string, object>>()
                .Where(c => prefer.Contains(Get(c, "effectId") as string))
                .Select(c => GameLogicShared.JsNum(Json.Num(Get(c, "tier")))), StringComparer.Ordinal);
            var tiers = rng.Shuffle((Arr(rule, "tiers") ?? new List<object>()).ToList());
            bool Ok(object cRaw, object tier)
            {
                var c = cRaw as Dictionary<string, object>;
                if (c == null) return false;
                var s = GameLogicShared.JsNum(Json.Num(Get(c, "series")));
                return !outp.Any(x => ReferenceEquals(x, cRaw))
                    && Equals(Get(c, "tier"), tier)
                    && series.Contains(s) && OfSeries(s) < perSeries;
            }
            var ordered = tiers.Where(t => prefTiers.Contains(GameLogicShared.JsNum(Json.Num(t))))
                .Concat(tiers.Where(t => !prefTiers.Contains(GameLogicShared.JsNum(Json.Num(t))))).ToList();
            foreach (var tier in ordered)
            {
                var pref = all.Where(c => prefer.Contains(Get(c as Dictionary<string, object>, "effectId") as string) && Ok(c, tier)).ToList();
                var pick = pref.Count > 0 ? rng.Pick(pref) : rng.Pick(all.Where(c => Ok(c, tier)).ToList());
                if (pick != null) outp.Add(pick);
            }
            return outp;
        }

        /// <summary>R11 未见事件 / 见过组补 `open` 张。</summary>
        static List<object> HunterFill(Rng rng, Dictionary<string, object> rule, List<object> list,
            Dictionary<string, Dictionary<string, object>> byId)
        {
            var outp = list.ToList();
            int size = IsInt(Get(rule, "size")) ? (int)(double)Get(rule, "size") : 7;
            var giants = (Arr(rule, "giants") ?? new List<object>())
                .Select(id => byId.TryGetValue(id as string ?? "", out var c) ? c : null).Where(c => c != null).Cast<object>().ToList();
            var onePer = new HashSet<string>((Arr(rule, "onePerSeries") ?? new List<object>())
                .Select(x => GameLogicShared.JsNum(Json.Num(x))), StringComparer.Ordinal);
            int max16 = IsInt(Get(rule, "maxSeries16")) ? (int)(double)Get(rule, "maxSeries16") : 2;
            bool Has(object c) => outp.Any(x => ReferenceEquals(x, c));
            bool IsGiant(object c) => giants.Any(g => ReferenceEquals(g, c));
            string SeriesOf(object c) => GameLogicShared.JsNum(Json.Num(Get(c as Dictionary<string, object>, "series")));
            bool Is16(object c) => Json.Num(Get(c as Dictionary<string, object>, "series")) == 16;
            if (outp.Count < size && !outp.Any(IsGiant))
            {
                var g = rng.Pick(giants.Where(c => !Has(c)).ToList());
                if (g != null) outp.Add(g);
            }
            bool Fits(object c) => !Has(c) && (onePer.Contains(SeriesOf(c))
                ? !outp.Any(x => SeriesOf(x) == SeriesOf(c))
                : !Is16(c) || outp.Count(x => Is16(x) && !IsGiant(x)) < max16);
            var candidates = (Arr(rule, "cards") ?? new List<object>())
                .Select(id => byId.TryGetValue(id as string ?? "", out var c) ? c : null).Where(c => c != null)
                .Cast<object>().ToList();
            foreach (var c in rng.Shuffle(candidates))
            {
                if (outp.Count >= size) break;
                if (Fits(c)) outp.Add(c);
            }
            return outp;
        }

        /// <summary>按 choices.json `bountyDrafts[kind]` 的官方牌组抽一桌悬赏卡。</summary>
        static List<object> StructuredBounty(Rng rng, string kind, Dictionary<string, object> spec,
            Dictionary<string, Dictionary<string, object>> byId)
        {
            int count = IsInt(Get(spec, "count")) ? (int)(double)Get(spec, "count") : 6;
            var groups = (Arr(spec, "groups") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            Dictionary<string, object> group = null;
            if (Equals(Get(spec, "pick"), "seen"))
            {
                group = Weighted(rng, groups.Select(g =>
                {
                    var seen = Arr(g, "seen");
                    double w = seen != null ? seen.Count(IsInt) : 0;
                    return new KeyValuePair<object, object>(g, w == 0 ? 1.0 : w);
                }).ToList()) as Dictionary<string, object>;
            }
            else
            {
                int slots = Math.Max(groups.Count, IsInt(Get(spec, "slots")) ? (int)(double)Get(spec, "slots") : 0);
                int slot = slots > 0 ? rng.Int(slots) : 0;
                group = slot < groups.Count ? groups[slot] : null;
            }
            var rule = Obj(spec, "rule") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            List<object> list;
            List<object> weights = null;
            if (group != null)
            {
                var ids = Arr(group, "cards") ?? new List<object>();
                var groupWeights = Arr(group, "weights");
                list = new List<object>();
                weights = new List<object>();
                for (int i = 0; i < ids.Count; i++)
                {
                    if (!byId.TryGetValue(ids[i] as string ?? "", out var c)) continue;
                    list.Add(c);
                    weights.Add(groupWeights != null ? groupWeights[i] : 1.0);
                }
                if (kind == "hunter" && Json.Num(Get(group, "open")) > 0)
                {
                    var rule2 = new Dictionary<string, object>(rule, StringComparer.Ordinal)
                    {
                        ["size"] = (double)(list.Count + (int)Json.Num(Get(group, "open"))),
                    };
                    list = HunterFill(rng, rule2, list, byId);
                }
            }
            else if (kind == "initial")
            {
                list = InitialRuleSet(rng, rule, byId.Values.Cast<object>().ToList());
            }
            else if (kind == "hunter")
            {
                list = HunterFill(rng, rule, new List<object>(), byId);
            }
            else
            {
                list = new List<object>();
            }
            return DrawWeighted(rng, list, weights, count);
        }

        /// <summary>第 `round` 回合的 `n` 张悬赏决策卡。</summary>
        static List<object> BountyDraftCards(IMatchGameData gd, Rng rng, int n, Dictionary<string, object> sch, int round)
        {
            string kind = Get(sch, "bountyDraft") as string ?? BountyDraftKind(round);
            var all = Arr(Obj(gd.Choices, "cards"), "bounty") ?? new List<object>();
            var eligible = all.OfType<Dictionary<string, object>>()
                .Where(c => DraftBounty(c, kind) && gd.Enemy(Get(c, "enemyKey") as string) != null).ToList();
            var byId = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var c in eligible)
                if (Get(c, "effectId") is string eid && !byId.ContainsKey(eid)) byId[eid] = c;
            var spec = Obj(Obj(gd.Choices, "bountyDrafts"), kind);
            var outp = spec != null ? StructuredBounty(rng, kind, spec, byId) : new List<object>();
            var taken = new HashSet<object>(outp, RefEq.Instance);
            if (outp.Count < n) outp.AddRange(DrawDistinct(rng, eligible.Cast<object>().ToList(), n - outp.Count, taken));
            while (outp.Count < n && eligible.Count > 0 && n > 6) outp.Add(rng.Pick(eligible.Cast<object>().ToList()));
            var shuffled = rng.Shuffle(outp.ToList()).Take(n).ToList();
            return shuffled.Select(c => (object)BountyCard(gd, (Dictionary<string, object>)c)).ToList();
        }

        /// <summary>机密商店的卡（choices.json `shopDraft`；每一格独立抽，可重复）。</summary>
        public static List<object> ShopDraftCards(IMatchGameData gd, Rng rng, int n, int? round = null,
            Func<string, bool> itemAvailable = null)
        {
            var spec = Obj(gd.Choices, "shopDraft");
            var slots = (Arr(spec, "slots") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
            if (slots.Count == 0) return null;
            if (Arr(spec, "rounds") is List<object> rounds
                && !(round is int rv && rounds.Any(x => Json.Num(x) == rv))) return null;
            var w = Obj(spec, "itemWeights") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string coin = Get(spec, "coin") is string cv && gd.Item(cv) != null ? cv : null;
            List<string> Free(List<string> list) => itemAvailable == null ? list : list.Where(itemAvailable).ToList();
            List<string> OfTier(int t)
            {
                for (int k = t; k >= 1; k--)
                {
                    var list = Free(gd.ShopItemsByTier(k));
                    if (list.Count > 0) return list;
                }
                return Free(EligibleItems(gd, 1, 6));
            }
            var outp = new List<object>();
            foreach (var slot in slots)
            {
                var kinds = slot.Where(kv => kv.Key == "coin" ? coin != null : IsInt(ParseNum(kv.Key)))
                    .Select(kv => new KeyValuePair<object, object>(kv.Key, kv.Value)).ToList();
                var kind = Weighted(rng, kinds) as string;
                if (kind == null) continue;
                var list = kind == "coin" ? new List<string> { coin } : OfTier((int)ParseNum(kind));
                var id = Weighted(rng, list.Select(x => new KeyValuePair<object, object>(x,
                    w.ContainsKey(x) ? w[x] : 1.0)).ToList()) as string;
                if (id != null) outp.Add(ItemCard(gd, id));
            }
            return rng.Shuffle(outp).Take(Math.Max(0, n)).ToList();
        }

        static double ParseNum(string s)
            => double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

        /// <summary>cards.tactic 条目的抽卡卡面。</summary>
        public static Dictionary<string, object> TacticCard(Dictionary<string, object> c)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "tactic",
                ["id"] = Get(c, "effectId"),
                ["name"] = Get(c, "name"),
                ["desc"] = NonEmpty(Get(c, "desc") as string) ?? "",
                ["tier"] = null,
                ["team"] = Truthy(Get(c, "team")),
                ["tacticKind"] = Get(c, "kind"),
            };
        }

        /// <summary>战术决策卡（R11 只出 `kinds` 里的友方卡，其余回合全池）。</summary>
        public static List<object> TacticDraftCards(IMatchGameData gd, Rng rng, int n, ChoiceTacticOpts opts = null)
        {
            opts = opts ?? new ChoiceTacticOpts();
            bool BondOk(Dictionary<string, object> c)
            {
                if (opts.bondAvailable == null) return true;
                var bonds = CardTargetBonds(gd, Get(c, "effectId") as string);
                return bonds == null || bonds.Any(opts.bondAvailable);
            }
            var list = Arr(Obj(gd.Choices, "cards"), "tactic") ?? new List<object>();
            var pool = list.OfType<Dictionary<string, object>>()
                .Where(c => Equals(Get(c, "kind"), "terrain") == false
                    || (!string.IsNullOrEmpty(opts.stageId) && Equals(Get(c, "stageId"), opts.stageId)))
                .Where(c => gd.Effect(Get(c, "effectId") as string) != null && BondOk(c))
                .ToList();
            var spec = Obj(gd.Choices, "tacticDraft");
            var rounds = Arr(spec, "rounds");
            bool official = spec != null && (rounds == null
                || (opts.round is int rv && rounds.Any(x => Json.Num(x) == rv)));
            var kinds = official && (Arr(spec, "kinds")?.Count ?? 0) > 0 ? Arr(spec, "kinds") : null;
            var w = official && Obj(spec, "weights") is Dictionary<string, object> wd
                ? wd : new Dictionary<string, object>(StringComparer.Ordinal);
            var ofKinds = kinds != null
                ? pool.Where(c => kinds.Any(k => Equals(k, Get(c, "kind")))).ToList()
                : pool;
            var pairs = (ofKinds.Count > 0 ? ofKinds : pool)
                .Select(c =>
                {
                    string eid = Get(c, "effectId") as string ?? "";
                    return new KeyValuePair<object, object>(c, w.ContainsKey(eid) ? w[eid] : 1.0);
                }).ToList();
            var outp = new List<object>();
            for (int i = 0; i < n && pairs.Count > 0; i++)
                outp.Add(TacticCard(Weighted(rng, pairs) as Dictionary<string, object>));
            return outp;
        }

        static List<object> BuildCards(IMatchGameData gd, Rng rng, string family, int n,
            Dictionary<string, object> sch, int round, ChoiceDraftOpts opts)
        {
            if (family == "bounty") return BountyDraftCards(gd, rng, n, sch, round);
            if (family == "shop")
            {
                var cards = ShopDraftCards(gd, rng, n, round, opts.itemAvailable);
                if (cards != null) return cards;
            }
            if (family == "supply" || family == "shop")
            {
                int lo = 1, hi = 6;
                var tiers = Arr(sch, "supplyTiers");
                if (family == "supply" && tiers != null && tiers.Count == 2)
                {
                    lo = (int)Json.Num(tiers[0]);
                    hi = (int)Json.Num(tiers[1]);
                }
                var list = EligibleItems(gd, lo, hi);
                if (opts.itemAvailable != null) list = list.Where(opts.itemAvailable).ToList();
                if (list.Count == 0) list = EligibleItems(gd, 1, 6);
                if (opts.itemAvailable != null) list = list.Where(opts.itemAvailable).ToList();
                var outp = new List<object>();
                for (int i = 0; i < n && list.Count > 0; i++)
                    outp.Add(ItemCard(gd, list[(int)Math.Floor(rng.Next() * list.Count)]));
                return outp;
            }
            if (family == "tactic")
                return TacticDraftCards(gd, rng, n, new ChoiceTacticOpts
                {
                    stageId = opts.stageId, bondAvailable = opts.bondAvailable, round = round,
                });
            return new List<object>();
        }

        /// <summary>公开卡面（客户端视图）。</summary>
        public static Dictionary<string, object> CardView(Dictionary<string, object> c)
        {
            var v = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["idx"] = Get(c, "idx"),
                ["kind"] = Get(c, "kind"),
                ["id"] = Get(c, "id"),
                ["name"] = Get(c, "name"),
                ["desc"] = Get(c, "desc"),
                ["tier"] = Get(c, "tier") ?? null,
            };
            if (Equals(Get(c, "kind"), "bounty"))
            {
                v["descRaw"] = Get(c, "descRaw") ?? null;
                v["coin"] = Get(c, "coin");
                v["payout"] = Get(c, "payout");
                v["rounds"] = Get(c, "rounds");
                v["enemyKey"] = Get(c, "enemyKey");
                v["count"] = Get(c, "count");
            }
            if (Equals(Get(c, "kind"), "item")) v["price"] = 0.0;
            if (Equals(Get(c, "kind"), "tactic"))
            {
                v["team"] = Get(c, "team");
                v["tacticKind"] = Get(c, "tacticKind");
            }
            return v;
        }
    }
}
