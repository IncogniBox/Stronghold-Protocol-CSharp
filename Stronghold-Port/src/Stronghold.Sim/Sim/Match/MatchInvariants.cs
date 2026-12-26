// Stronghold.Sim / Match/MatchInvariants.cs
//
// 逐行移植自原工程 server/match/invariants.js —— 引擎不变量（DESIGN §11）的**不抛错**检查：
// `collectViolations(m)` 返回违规清单（全部成立时为空）。测试台与 `tools/matchrun.mjs --check` 都读它。
//
// 覆盖：pool（共享池守恒 / 非池干员不持有 / 100 席按玩家 / 自选库存）、economy（资金 / LP / 商店等级与价格）、
// pieces（uid 唯一、手牌与临时区容量、装备位策略、副本上限、合成即时、召唤物主人已部署）、board（界内 / 合法格 /
// 召唤范围 / 棋盘上不放装备 / 部署上限）、bonds（与 computeBonds 一致）、shop（槽位与布局一致、禁用的干员不进商店 /
// 奖励、自选槽必须有库存）、elim（淘汰玩家不持有任何东西）、choice（教鞭选择只在自己回合的准备期）、
// match（阶段 / teamLp / 首领血池 / 战斗场地与存活者一致）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class MatchBossPoolView
    {
        public double hp, maxHp;
    }

    public sealed class MatchBenchView
    {
        public int hand, temp;
    }

    public static class MatchInvariants
    {
        static readonly HashSet<string> PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.LOBBY, Phase.INFO_CHECK, Phase.BAND_DRAFT, Phase.CUSTOM_CHECK, Phase.BATTLE_CHECK,
            Phase.ROUND_START, Phase.SP_DRAFT, Phase.PREP, Phase.COMBAT, Phase.UNITE, Phase.SETTLE,
            Phase.FINAL_ASSAULT, Phase.HIDDEN_CORE, Phase.RESULT,
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>收集违规（最多 `limit` 条）。</summary>
        public static List<string> CollectViolations(IMatchHost m, int limit = 25)
        {
            var outp = new List<string>();
            void Fail(string msg) { if (outp.Count < limit) outp.Add(msg); }
            var gd = m.GData;
            var held = new Dictionary<string, int>(StringComparer.Ordinal);
            var uids = new HashSet<int>();
            var banned = new HashSet<string>(m.BannedChess ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            void Note(MatchPlayerState ps, Dictionary<string, object> p)
            {
                var uid = Get(p, "uid");
                if (!IsInt(uid) || (double)uid <= 0) Fail(ps.playerId + ": bad uid " + JsN(uid));
                else if (!uids.Add((int)(double)uid)) Fail(ps.playerId + ": duplicate uid " + JsN(uid));
            }

            if (!PHASES.Contains(m.Phase ?? "")) Fail("unknown phase " + (m.Phase ?? "null"));
            if (m.TeamLp.HasValue && !(IsFinite(m.TeamLp.Value) && m.TeamLp.Value >= 0)) Fail("teamLp " + JsN(m.TeamLp.Value));
            var bp = m.BossPool;
            if (bp != null && !(bp.hp >= 0 && bp.hp <= bp.maxHp)) Fail("boss pool " + JsN(bp.hp) + "/" + JsN(bp.maxHp));

            foreach (var ps in m.AllPlayers ?? Enumerable.Empty<MatchPlayerState>())
            {
                var id = ps.playerId;
                var pgd = ps.gd ?? gd;
                var diyHeld = new Dictionary<string, int>(StringComparer.Ordinal);
                if (!IsInt(ps.funds) || ps.funds < 0) Fail(id + ": funds " + JsN(ps.funds));
                if (!IsInt(ps.pendingFunds) || ps.pendingFunds < 0) Fail(id + ": pendingFunds " + JsN(ps.pendingFunds));
                if (!IsFinite(ps.lp)) Fail(id + ": lp " + JsN(ps.lp));
                if (ps.alive && m.Phase != Phase.SETTLE && ps.lp <= 0 && !m.TeamLp.HasValue && m.Round > 0
                    && !string.IsNullOrEmpty(ps.bandId)) Fail(id + ": alive with lp " + JsN(ps.lp));
                var bench = m.BenchSize ?? new MatchBenchView
                {
                    hand = gd?.BenchSize ?? 10,
                    temp = gd != null && gd.TempSize > 0 ? gd.TempSize : (int)Geo.TEMP_SIZE,
                };
                if ((ps.hand?.Count ?? 0) != bench.hand) Fail(id + ": hand has " + (ps.hand?.Count ?? 0) + " slots");
                if ((ps.temp?.Count ?? 0) < bench.temp) Fail(id + ": temp has fewer than " + bench.temp + " visible slots");
                if ((ps.temp?.Count ?? 0) > bench.temp && (ps.EquipHand
                        ? ps.temp.Skip(bench.temp)
                        : ps.temp).Any(x => x == null))
                    Fail(id + ": overflow queue has an unfilled slot");
                // 规程（equipHand）：手牌只放棋子 / 召唤物；整备区可见行只放装备且不过期
                if (ps.EquipHand)
                {
                    if (ps.hand != null && ps.hand.Any(p => Equals(Get(p, "kind"), "item")))
                        Fail(id + ": equipment in the character hand");
                    if (ps.temp != null && ps.temp.Take(bench.temp).Any(p => p != null
                        && (!Equals(Get(p, "kind"), "item")
                            || ps._tempDue.ContainsKey((int)Json.Num(Get(p, "uid"), -1)))))
                        Fail(id + ": invalid equipment row");
                    if (ps.TempPieces().Any(p => ps.HandSlot(Get(p, "kind") as string) >= 0))
                        Fail(id + ": a stash piece waits while its row has space");
                }
                else if (ps.temp != null && ps.temp.Any(x => x != null) && ps.hand != null && ps.hand.Any(x => x == null))
                    Fail(id + ": a temp piece waits while a hand slot is free");
                var shop = ps.shop ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double shopLevel = Json.Num(Get(shop, "level"), double.NaN);
                if (!(shopLevel >= 1 && gd != null && shopLevel <= gd.MaxShopLevel))
                    Fail(id + ": shop level " + JsN(Get(shop, "level")));
                double upgradePrice = Json.Num(Get(shop, "upgradePrice"), double.NaN);
                if (!(upgradePrice >= 0)) Fail(id + ": upgradePrice " + JsN(Get(shop, "upgradePrice")));
                if (!IsInt(Get(shop, "freeRefreshes")) || (double)Get(shop, "freeRefreshes") < 0)
                    Fail(id + ": freeRefreshes " + JsN(Get(shop, "freeRefreshes")));
                double layerCap = Constants.BOND_LAYER_CAP;
                foreach (var kv in ps.layers ?? new Dictionary<string, double>(StringComparer.Ordinal))
                    if (!(IsFinite(kv.Value) && kv.Value >= 0 && (!(layerCap > 0) || kv.Value <= layerCap)))
                        Fail(id + ": " + kv.Key + " layers " + JsN(kv.Value));

                if (!ps.alive)
                {
                    if (ps.board.Count > 0) Fail(id + ": eliminated but keeps " + ps.board.Count + " board pieces");
                    if ((ps.hand?.Any(x => x != null) ?? false) || (ps.temp?.Any(x => x != null) ?? false))
                        Fail(id + ": eliminated but keeps hand/temp pieces");
                    if (Arr(shop, "slots")?.Count > 0 || (ps.offers?.Count ?? 0) > 0 || (ps.bounties?.Count ?? 0) > 0)
                        Fail(id + ": eliminated but keeps shop/offers/bounties");
                    if (ps.funds != 0 || ps.pendingFunds != 0)
                        Fail(id + ": eliminated with funds " + JsN(ps.funds) + "+" + JsN(ps.pendingFunds));
                }
                var pc = ps.personalChoice;
                if (pc != null)
                {
                    double pcRound = Json.Num(Get(pc, "round"), double.NaN);
                    if (!ps.alive || ps.ready || m.Phase != Phase.PREP || pcRound != m.Round)
                        Fail(id + ": a personal choice outside its own prep (" + m.Phase + " R" + m.Round
                            + ", offered in R" + JsN(Get(pc, "round")) + ")");
                    string KeyOf(object c)
                    {
                        var d = c as Dictionary<string, object>;
                        var eff = Get(d, "effectId");
                        return (eff != null && Truthy(eff) ? eff : Get(d, "id")) as string;
                    }
                    var cards = Arr(pc, "cards");
                    var uniq = new HashSet<string>((cards ?? new List<object>()).Select(KeyOf).Where(x => x != null), StringComparer.Ordinal);
                    if (cards == null || cards.Count == 0 || cards.Count > 3 || uniq.Count != cards.Count)
                        Fail(id + ": personal choice of " + (cards?.Count ?? 0) + " cards");
                }

                // pieces
                var all = new List<Dictionary<string, object>>();
                all.AddRange(ps.board.Values);
                all.AddRange((ps.hand ?? new List<Dictionary<string, object>>()).Where(x => x != null));
                all.AddRange((ps.temp ?? new List<Dictionary<string, object>>()).Where(x => x != null));
                var boardChessUids = new HashSet<int>(ps.board.Values
                    .Where(p => Equals(Get(p, "kind"), "chess") && IsInt(Get(p, "uid")))
                    .Select(p => (int)(double)Get(p, "uid")));
                var itemCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                void CountItem(Dictionary<string, object> it)
                {
                    if (Truthy(Get(it, "deferMerge"))) return;
                    var iid = Get(it, "id") as string ?? "";
                    itemCounts[iid] = (itemCounts.TryGetValue(iid, out var n) ? n : 0) + 1;
                }
                foreach (var p in all)
                {
                    Note(ps, p);
                    var kind = Get(p, "kind") as string;
                    if (kind == "chess")
                    {
                        var pid = Get(p, "id") as string;
                        var rec = pgd?.Chess(pid);
                        if (rec == null) { Fail(id + ": unknown chess " + pid); continue; }
                        if (Truthy(Get(rec, "isDiy")) && !Truthy(Get(rec, "diyFor")))
                            Fail(id + ": owns " + pid + ", a 自选 slot it has not filled");
                        if (!(Get(p, "items") is List<object> items))
                            Fail(id + ": " + pid + " carries no item array");
                        else
                        {
                            string mode = Rules.RuleOption(m.Rules, "morphPairing");
                            var policy = MorphSlots.MorphSlotPolicyOf(mode);
                            double cap = policy.slotCap(pgd.EquipSlots(pid));
                            // 已装备物品自带的额外格（源石辅助仪 params.slot_cap）
                            foreach (var raw in items)
                                if (raw is Dictionary<string, object> eq
                                    && KitShared.Get(pgd.Item(Get(eq, "id") as string), "params") is Dictionary<string, object> prm
                                    && prm.TryGetValue("slot_cap", out var sc) && KitShared.Num(sc) > 0)
                                    cap += KitShared.Num(sc);
                            double slots = policy.slotsUsed?.Invoke(items, id2 => pgd.Item(id2 as string)) ?? items.Count;
                            if (slots > cap) Fail(id + ": " + pid + " uses " + JsN(slots) + " equipment slots");
                            if (items.Count > policy.maxItems(cap)) Fail(id + ": " + pid + " carries " + items.Count + " items");
                            int slotless = items.Count(x => policy.isSlotless(pgd.Item((x as Dictionary<string, object>)?.ContainsKey("id") == true
                                ? Get(x, "id") as string : x as string)));
                            if (slotless > 1) Fail(id + ": " + pid + " carries more than one slotless item");
                        }
                        foreach (var it in (Get(p, "items") as List<object> ?? new List<object>()).OfType<Dictionary<string, object>>())
                        {
                            Note(ps, it);
                            if (!Equals(Get(it, "kind"), "item") || pgd.Item(Get(it, "id") as string) == null)
                                Fail(id + ": " + pid + " carries a bad item " + Get(it, "kind") + ":" + Get(it, "id"));
                            else if (!Equals(Get(pgd.Item(Get(it, "id") as string), "itemType"), "EQUIP"))
                                Fail(id + ": " + pid + " carries a non-equipment item " + Get(it, "id"));
                            CountItem(it);
                        }
                        int maxCopies = Truthy(Get(rec, "isGolden")) ? gd.GoldenCopies : 1;
                        var pcopies = Get(p, "poolCopies");
                        if (!IsInt(pcopies) || (double)pcopies < 0 || (double)pcopies > maxCopies)
                            Fail(id + ": " + pid + " holds " + JsN(pcopies) + " copies");
                        var bs = gd.BaseIdOf(pid);
                        var tally = Truthy(Get(rec, "isDiy")) ? diyHeld : held;
                        tally[bs] = (tally.TryGetValue(bs, out var tn) ? tn : 0) + (IsInt(pcopies) ? (int)(double)pcopies : 0);
                    }
                    else if (kind == "item")
                    {
                        if (pgd.Item(Get(p, "id") as string) == null) Fail(id + ": unknown item " + Get(p, "id"));
                        CountItem(p);
                    }
                    else if (kind == "token")
                    {
                        if (pgd?.Token(Get(p, "id") as string) == null) Fail(id + ": unknown token " + Get(p, "id"));
                        var cnt = Get(p, "count");
                        if (!(Json.Num(cnt, double.NaN) >= 1)) Fail(id + ": token stack count " + JsN(cnt));
                        var owner = Get(p, "ownerUid");
                        if (!IsInt(owner) || !boardChessUids.Contains((int)(double)owner))
                            Fail(id + ": token " + Get(p, "uid") + " without a deployed owner (" + JsN(owner) + ")");
                    }
                    else
                    {
                        Fail(id + ": piece of unknown kind " + (kind ?? "null"));
                    }
                }

                // board
                int deployed = 0;
                var dfield = m.DeployFieldOf(ps);
                var dmap = m.DeployMapFor(ps, dfield);
                foreach (var kv in ps.board.Entries)
                {
                    var k = kv.Key;
                    var p = kv.Value;
                    var rc = MatchBoard.ParseKey(k);
                    double r = rc[0], c = rc[1];
                    if (!MatchBoard.InField(r, c)) Fail(id + ": piece outside the board at " + k);
                    var pkind = Get(p, "kind") as string;
                    if (pkind == "item") { Fail(id + ": item " + Get(p, "id") + " stands on the board"); continue; }
                    var rec = pkind == "token" ? pgd?.Token(Get(p, "id") as string) : pgd?.Chess(Get(p, "id") as string);
                    var cls = pkind == "chess" ? MatchBoard.PlaceClass(ps, rec) : MatchBoard.PositionClass(rec);
                    if (rec != null && !MatchBoard.CanPlace(dmap, cls, r, c))
                        Fail(id + ": " + Get(p, "id") + " on an illegal tile " + k);
                    var range = pkind == "token" ? ps.SummonRange(p) : null;
                    if (range != null && !range.Contains(k))
                        Fail(id + ": " + Get(p, "id") + " on " + k + ", outside its owner's attack range");
                    var outside = pkind == "token" ? ps.SummonExcluded(p) : null;
                    if (outside != null && outside.Contains(k))
                        Fail(id + ": " + Get(p, "id") + " on " + k + ", inside its owner's attack range");
                    if (pkind == "chess") deployed++;
                }
                if (deployed > ps.DeployCap) Fail(id + ": " + deployed + " chess deployed > cap " + ps.DeployCap);

                // merges are immediate
                var copies = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var p in all)
                {
                    if (!Equals(Get(p, "kind"), "chess")) continue;
                    var pid = Get(p, "id") as string;
                    if (pgd?.Chess(pid) == null || gd.IsGolden(pid)) continue;
                    var bs = gd.BaseIdOf(pid);
                    copies[bs] = (copies.TryGetValue(bs, out var n) ? n : 0) + 1;
                }
                foreach (var kv in copies)
                {
                    int need = gd.MergeCount(kv.Key);
                    if (need > 1 && gd.GoldenIdOf(kv.Key) != null && kv.Value >= need)
                        Fail(id + ": owns " + kv.Value + " normal copies of " + kv.Key + " (merges at " + need + ")");
                }
                foreach (var kv in itemCounts)
                {
                    var rec = gd.Item(kv.Key);
                    if (rec == null || Truthy(Get(rec, "isGolden")) || !Equals(Get(rec, "itemType"), "EQUIP")
                        || !Truthy(Get(rec, "mergeable"))) continue;
                    int need = IsInt(Get(rec, "upgradeNum")) ? (int)(double)Get(rec, "upgradeNum") : gd.ItemMergeCount;
                    var gid = Get(rec, "upgradeChessId") as string ?? Get(rec, "goldenId") as string;
                    if (need > 1 && need < 100 && gid != null && gd.Item(gid) != null && kv.Value >= need)
                        Fail(id + ": owns " + kv.Value + " copies of item " + kv.Key + " (merges at " + need + ")");
                }

                // bonds are up to date
                try
                {
                    var fresh = MatchBondsMeta.ComputeBonds(pgd, ps);
                    if (JsJson.Stringify(fresh) != JsJson.Stringify(ps.bonds)) Fail(id + ": stale bonds (missing recompute)");
                }
                catch (Exception e)
                {
                    Fail(id + ": computeBonds threw " + e.Message);
                }

                // shop
                if (ps.alive)
                {
                    var layout = Obj(shop, "layout");
                    var slots = Arr(shop, "slots") ?? new List<object>();
                    double lc = Json.Num(Get(layout, "chess"), 0), li = Json.Num(Get(layout, "item"), 0);
                    if (layout != null && slots.Count != (int)(lc + li))
                        Fail(id + ": " + slots.Count + " shop slots for layout " + JsN(lc) + "+" + JsN(li));
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var s = slots[i] as Dictionary<string, object>;
                        if (s == null) continue;
                        var kind = Get(s, "kind") as string;
                        if (kind == "chess" ? gd.Chess(Get(s, "id") as string) == null : gd.Item(Get(s, "id") as string) == null)
                            Fail(id + ": shop slot " + i + " unknown " + kind + " " + Get(s, "id"));
                        if (!IsInt(Get(s, "basePrice")) || (double)Get(s, "basePrice") < 0)
                            Fail(id + ": shop slot " + i + " basePrice " + JsN(Get(s, "basePrice")));
                        if (kind == "chess" && banned.Contains(gd.BaseIdOf(Get(s, "id") as string)))
                            Fail(id + ": banned chess " + Get(s, "id") + " in the shop");
                        if (kind == "chess" && Truthy(Get(gd.Chess(Get(s, "id") as string), "isDiy"))
                            && !(ps.diyStock != null && ps.diyStock.Has(gd.BaseIdOf(Get(s, "id") as string))))
                            Fail(id + ": 自选 slot " + Get(s, "id") + " in the shop without its stock");
                    }
                    foreach (var o in ps.offers ?? new List<Dictionary<string, object>>())
                    {
                        var oslots = Arr(o, "slots") ?? new List<object>();
                        foreach (var sRaw in oslots)
                        {
                            var s = sRaw as Dictionary<string, object>;
                            if (s == null) continue;
                            var kind = Get(s, "kind") as string;
                            if (kind == "item" ? gd.Item(Get(s, "id") as string) == null : gd.Chess(Get(s, "id") as string) == null)
                                Fail(id + ": bad reward slot " + kind + " " + Get(s, "id"));
                            if (kind != "item" && banned.Contains(gd.BaseIdOf(Get(s, "id") as string))
                                && Equals(Get(o, "source"), "merge"))
                                Fail(id + ": banned chess " + Get(s, "id") + " offered as a merge reward");
                            if (kind != "item" && Truthy(Get(gd.Chess(Get(s, "id") as string), "isDiy"))
                                && !(ps.diyStock != null && ps.diyStock.Has(gd.BaseIdOf(Get(s, "id") as string))))
                                Fail(id + ": 自选 slot " + Get(s, "id") + " offered without its stock");
                        }
                        if (oslots.Count == 0 || oslots.Count > 6)
                            Fail(id + ": reward offer with " + oslots.Count + " slots");
                    }
                }

                // 自选 stock accounting
                if (ps.diyStock != null)
                {
                    foreach (var kv in ps.diyStock.entries.Entries)
                    {
                        var e = kv.Value;
                        if (!(e.left <= e.cap)) Fail(id + ": 自选 stock " + kv.Key + ": balance " + e.left + " cap " + e.cap);
                        int h = diyHeld.TryGetValue(kv.Key, out var hn) ? hn : 0;
                        if (e.left + h != e.cap) Fail(id + ": 自选 stock " + kv.Key + ": left " + e.left + " + held " + h + " != cap " + e.cap);
                    }
                }
                foreach (var kv in diyHeld)
                    if (!(ps.diyStock != null && ps.diyStock.Has(kv.Key)) && kv.Value != 0)
                        Fail(id + ": 自选 slot " + kv.Key + " without stock holds " + kv.Value + " copies");
            }

            // shared pool accounting（0.4 无 100 席变体，所有棋手共用 m.pool）
            {
                foreach (var e in m.Pool?.Entries ?? Enumerable.Empty<KeyValuePair<string, MatchPool.SharedPool.Entry>>())
                {
                    if (!(e.Value.left <= e.Value.cap)) Fail("pool " + e.Key + ": balance " + e.Value.left + " cap " + e.Value.cap);
                    int h = held.TryGetValue(e.Key, out var hv) ? hv : 0;
                    if (e.Value.left + h != e.Value.cap)
                        Fail("pool " + e.Key + ": left " + e.Value.left + " + held " + h + " != cap " + e.Value.cap);
                }
                foreach (var kv in held)
                    if (!(m.Pool != null && m.Pool.Has(kv.Key)) && kv.Value != 0)
                        Fail("non-pool chess " + kv.Key + " holds " + kv.Value + " copies");
            }

            // 物品库存（固定赠礼可以超拿，其余保留上限）
            if (m.RawItemPool != null && gd?.Raw is Dictionary<string, object> rawData)
            {
                var items = Obj(rawData, "items") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in items)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    if (rec == null || Truthy(Get(rec, "isGolden"))) continue;
                    var cap = m.RawItemPool.Cap(kv.Key);
                    if (!cap.HasValue) continue;
                    int h = m.RawItemPool.Held(kv.Key);
                    int over = Math.Max(0, h - cap.Value);
                    int debt = m.RawItemPool.DebtOf(kv.Key);
                    if (debt > over) Fail("item " + kv.Key + ": debt " + debt + " > overage " + over + " (held " + h + ", cap " + cap.Value + ")");
                    if (!gd.IsUnlimitedGiftItem(kv.Key) && over > debt)
                        Fail("item " + kv.Key + ": held " + h + " > cap " + cap.Value + " without debt " + debt);
                }
            }

            // combat fields
            if (m.Phase == Phase.COMBAT)
            {
                var fieldIds = new HashSet<string>(m.FieldIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
                var alive = (m.OrderPlayers ?? Enumerable.Empty<MatchPlayerState>())
                    .Where(p => p.alive || (p.left && fieldIds.Contains("n:" + p.playerId)))
                    .Select(p => "n:" + p.playerId).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var ids = fieldIds.OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (string.Join(",", alive) != string.Join(",", ids))
                    Fail("combat fields " + string.Join(",", ids) + " != alive " + string.Join(",", alive));
            }
            return outp;
        }

        static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>JS 的数字显示（整数无小数点）。</summary>
        static string JsN(object v)
        {
            if (v is double d) return double.IsNaN(d) ? "NaN" : double.IsInfinity(d) ? (d > 0 ? "Infinity" : "-Infinity") : GameLogicShared.JsNum(d);
            return v == null ? "null" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
