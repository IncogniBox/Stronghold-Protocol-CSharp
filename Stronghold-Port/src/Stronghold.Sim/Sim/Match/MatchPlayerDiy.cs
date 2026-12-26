// Stronghold.Sim / Match/MatchPlayerDiy.cs
//
// 逐行移植自原工程 server/match/player/diy.js —— 自选编队（0.2.0 DIY）：
//   · setDiy（座位选择按本局数据 / 套件复核后固定；槽位的普通 / 精锐合成记录）
//   · DiyGameDataView（这位玩家的 GameData 视图：chess / token / placeableTokens 走自选记录）
//   · 自选库存 MatchDiyStock（每个槽位自己的副本；本局盟约全关的槽位没有库存）
//   · 商店 / 奖励 / 随机发放的抽签条目与 diyPickOf。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一位玩家的自选库存：每个槽位自己的副本（has / cap / left / take / give）。</summary>
    public sealed class MatchDiyStock : IPiecePool
    {
        public sealed class Entry
        {
            public int cap, left, tier, shopLevel;
        }

        public readonly JsMap<Entry> entries = new JsMap<Entry>();
        public bool Has(string baseId) => entries.Has(baseId);
        public int Cap(string baseId) => entries.Get(baseId)?.cap ?? 0;
        public int Left(string baseId) => Math.Max(0, entries.Get(baseId)?.left ?? 0);

        /// <summary>取最多 n 份；返回真的取到的份数（没有库存 → 0）。</summary>
        public int Take(string baseId, int n = 1, bool overdraw = false)
        {
            var e = entries.Get(baseId);
            if (e == null || n <= 0) return 0;
            int k = overdraw ? n : Math.Min(Math.Max(0, e.left), n);
            e.left -= k;
            return k;
        }

        /// <summary>归还 n 份（被容量截断）；返回真的还回去的份数。</summary>
        public int Give(string baseId, int n = 1)
        {
            var e = entries.Get(baseId);
            if (e == null || n <= 0) return 0;
            int k = Math.Min(e.cap - e.left, n);
            e.left += k;
            return k;
        }

        /// <summary>{ baseId: left } 快照（测试 / 诊断）。</summary>
        public Dictionary<string, int> Snapshot()
        {
            var o = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in entries.Entries) o[kv.Key] = Math.Max(0, kv.Value.left);
            return o;
        }
    }

    /// <summary>这位玩家的 GameData 视图：自选槽位的正常 / 精锐 id 返回合成记录，其余查询落回对局的数据。</summary>
    public sealed class DiyGameDataView : IMatchGameData
    {
        readonly IMatchGameData gd;
        readonly Dictionary<string, Dictionary<string, object>> records;
        readonly IDiyData data;
        readonly Dictionary<string, object> diyTokens;

        public DiyGameDataView(IMatchGameData gd, Dictionary<string, Dictionary<string, object>> records, IDiyData data)
        {
            this.gd = gd;
            this.records = records;
            this.data = data;
            var backups = KitShared.Get(gd.Raw, "backups") as Dictionary<string, object>;
            diyTokens = KitShared.Get(backups, "tokens") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        Dictionary<string, object> TokenOf(string id)
            => id != null && diyTokens.TryGetValue(id, out var t) && t is Dictionary<string, object> td ? td : null;

        static int PosIntOr(object v, int d)
            => MatchBoard.IsInteger(MatchBoard.JsNumber(v)) && MatchBoard.JsNumber(v) > 0
                ? (int)MatchBoard.JsNumber(v) : d;

        public int Difficulty => gd.Difficulty;
        public void Bans(out int core, out int addon) => gd.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => gd.ModeInactiveBonds;
        public List<string> BondIds => gd.BondIds;
        public Dictionary<string, object> Bond(string id) => gd.Bond(id);
        public List<string> VisibleChess => gd.VisibleChess;

        public Dictionary<string, object> Chess(string id)
            => id != null && records.TryGetValue(id, out var rec) ? rec : gd.Chess(id);

        public int PoolCopies(string id) => gd.PoolCopies(id);
        public int TierOf(string id) => gd.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => gd.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => gd.Item(id);
        public int? ItemPoolCopies(string id) => gd.ItemPoolCopies(id);
        public bool IsGolden(string id) => gd.IsGolden(id);
        public string BaseIdOf(string id) => gd.BaseIdOf(id);

        public Dictionary<string, object> Token(string id) => gd.Token(id) ?? TokenOf(id);

        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
        {
            if (!(chessId != null && records.TryGetValue(chessId, out var rec))) return gd.PlaceableTokens(chessId, loadout);
            var owner = Diy.DiyTokenOwner(KitShared.Get(rec, "charId") as string,
                KitShared.Get(rec, "status") as Dictionary<string, object>);
            var outp = new List<Dictionary<string, object>>();
            foreach (var raw in KitShared.Get(rec, "tokens") as List<object> ?? new List<object>())
            {
                if (!(raw is string tid)) continue;
                var t = TokenOf(tid);
                if (t == null || !Equals(KitShared.Get(t, "kind"), "summon")
                    || !(KitShared.Get(t, "placeable") is bool pl && pl)) continue;
                Dictionary<string, object> v = null;
                if (KitShared.Get(t, "variants") is Dictionary<string, object> variants)
                {
                    var variant = KitShared.Get(variants, owner) as Dictionary<string, object>;
                    v = Potential.AtPotential(variant, KitShared.Get(loadout, "potential") is double pot ? pot : (double?)null);
                }
                if (v != null)
                {
                    var alt = loadout != null && MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(loadout, "skillIndex")))
                        && KitShared.Get(v, "bySkill") is Dictionary<string, object> bySkill
                        ? KitShared.Get(bySkill, MatchBoard.JsStr(KitShared.Get(loadout, "skillIndex"))) as Dictionary<string, object>
                        : null;
                    var src = KitShared.Get(alt, "sources") as List<object> ?? KitShared.Get(v, "sources") as List<object>
                        ?? new List<object>();
                    if (!src.Any(s => Equals(s, "talent")) && !src.Any(s => Equals(s, "skill"))) continue;
                }
                var module = KitShared.Get(rec, "module") as Dictionary<string, object>;
                string mid = module != null && MatchBoard.Truthy(KitShared.Get(module, "active"))
                    ? KitShared.Get(module, "id") as string : null;
                var vm = v != null && mid != null && KitShared.Get(v, "byModule") is Dictionary<string, object> byModule
                    ? KitShared.Get(byModule, mid) as Dictionary<string, object> : null;
                int count = Math.Min(PosIntOr(KitShared.Get(KitShared.Get(vm, "stats") as Dictionary<string, object>, "deployLimit"),
                    PosIntOr(KitShared.Get(KitShared.Get(v, "stats") as Dictionary<string, object>, "deployLimit"),
                        PosIntOr(KitShared.Get(t, "deployLimit"), 1))), 9);
                outp.Add(KitShared.M("tokenId", tid, "count", (double)count));
            }
            return outp;
        }

        public int DeployCap => gd.DeployCap;
        public object Raw => gd.Raw;
        public Dictionary<string, object> StandIn(string chessId) => gd.StandIn(chessId);
        public int MergeCount(string chessId) => gd.MergeCount(chessId);
        public string GoldenIdOf(string chessId) => gd.GoldenIdOf(chessId);
        public int GoldenCopies => gd.GoldenCopies;
        public int ItemMergeCount => gd.ItemMergeCount;
        public bool IsUnlimitedGiftItem(string itemId) => gd.IsUnlimitedGiftItem(itemId);
        public Dictionary<string, object> RewardOffer() => gd.RewardOffer();
        public int MaxShopLevel => gd.MaxShopLevel;
        public Dictionary<string, object> ShopSlots(int level) => gd.ShopSlots(level);
        public double ChessPrice(string id) => gd.ChessPrice(id);
        public double ItemPrice(string id) => gd.ItemPrice(id);
        public double SellPrice(string id) => gd.SellPrice(id);
        public double RefreshPrice => gd.RefreshPrice;
        public double? UpgradeBase(int level) => gd.UpgradeBase(level);
        public string ModeId => gd.ModeId;
        public string ItemKey(string id) => gd.ItemKey(id);
        public int EquipPerChess => gd.EquipPerChess;
        public int MaxArtsPerRound => gd.MaxArtsPerRound;
        public double Income(int round) => gd.Income(round);
        public List<string> LeftoverKeptBands => gd.LeftoverKeptBands;
        public Dictionary<string, object> Band(string id) => gd.Band(id);
        public Dictionary<string, object> Effect(string id) => gd.Effect(id);
    }

    public sealed partial class MatchPlayerState
    {
        /// <summary>对局原本的 GameData（视图装配的底）。</summary>
        public IMatchGameData _matchGd;
        /// <summary>这位玩家的自选库存（initDiyStock 之后）。</summary>
        public MatchDiyStock diyStock;

        public static IDiyData DiyDataOf(IMatchGameData gd)
        {
            var raw = gd.Raw as Dictionary<string, object>;
            return new DiyData
            {
                chess = KitShared.Get(raw, "chess") as Dictionary<string, object>,
                backups = KitShared.Get(raw, "backups") as Dictionary<string, object>,
            };
        }

        /// <summary>固定自选选择（座位里的选择复核后留下合法的槽）；有选择时 `gd` 变成玩家数据视图。</summary>
        public bool SetDiy(object picks, Func<string, bool> kitted = null, bool allowBot = false)
        {
            if (isBot && !allowBot) return false;
            var matchGd = _matchGd ?? gd;
            var data = DiyDataOf(matchGd);
            var res = UiDiyModel.CheckDiyPicks(picks, data, kitted ?? (id => m.IsKittedChar(id)));
            if (!MatchBoard.Truthy(KitShared.Get(res, "ok")))
            {
                m.Warn("[match " + m.RoomCode + "] 自选 picks of " + playerId + " ignored: "
                    + Convert.ToString(KitShared.Get(res, "detail")));
                return false;
            }
            var kept = new Dictionary<string, object>(StringComparer.Ordinal);
            var records = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var kv in KitShared.Get(res, "picks") as Dictionary<string, object>
                     ?? new Dictionary<string, object>())
            {
                string slotId = kv.Key;
                var pick = kv.Value as Dictionary<string, object>;
                var slot = Diy.DiySlot(slotId, data);
                Dictionary<string, object> normal = null, golden = null;
                try
                {
                    normal = Diy.DiyRecord(slotId, pick, data, false);
                    golden = Diy.DiyRecord(slotId, pick, data, true);
                }
                catch { normal = null; golden = null; }
                if (slot == null || normal == null || golden == null) continue;
                records[slot.baseId] = normal;
                records[slot.goldenId] = golden;
                kept[slot.baseId] = KitShared.M("charId", KitShared.Get(pick, "charId"),
                    "skillIndex", KitShared.Get(pick, "skillIndex"),
                    "uniEquipId", KitShared.Get(pick, "uniEquipId"));
            }
            diy = kept;
            _diyRecords = new JsMap<Dictionary<string, object>>();
            foreach (var kv in records) _diyRecords.Set(kv.Key, kv.Value);
            _matchGd = matchGd;
            RebuildPlayerView();
            return true;
        }

        /// <summary>视图装配：有自选时 `gd` 变成玩家数据视图（0.4：不再叠干员冲突兼容层）。</summary>
        public void RebuildPlayerView()
        {
            var matchGd = _matchGd ?? gd;
            _matchGd = matchGd;
            IMatchGameData view = matchGd;
            if (_diyRecords.Count > 0)
            {
                var map = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
                foreach (var kv in _diyRecords.Entries) map[kv.Key] = kv.Value;
                view = new DiyGameDataView(matchGd, map, DiyDataOf(matchGd));
            }
            gd = view;
        }

        /// <summary>本局${盟约关闭}看下来每个槽位的自选库存（不影响玩家自身，便于重摇统一提交）。</summary>
        public (MatchDiyStock stock, List<string> banned) BuildDiyStock(HashSet<string> off)
        {
            var stock = new MatchDiyStock();
            var banned = new List<string>();
            var matchGd = m?.GData ?? _matchGd ?? gd;
            off = off ?? new HashSet<string>(StringComparer.Ordinal);
            var limits = matchGd.DiyBringLimits;
            HashSet<string> bring = limits != null && diyBring != null
                ? new HashSet<string>(diyBring, StringComparer.Ordinal) : null;
            var data = DiyDataOf(matchGd);
            foreach (var slotId in diy.Keys)
            {
                var rec = _diyRecords.Get(slotId);
                var slot = Diy.DiySlot(slotId, data);
                if (rec == null || slot == null) continue;
                if (matchGd.BondsExclude(rec, off)) { banned.Add(slotId); continue; }
                // 选择自编没有确认这个槽（或确认的是别的组合）：它只是缺席，不算被禁
                if (limits != null && (bring == null || !bring.Contains(slotId))) continue;
                int cap = matchGd.PoolCopies(slotId);
                if (!(cap > 0)) continue;
                stock.entries.Set(slotId, new MatchDiyStock.Entry
                {
                    cap = cap, left = cap, tier = matchGd.TierOf(slotId), shopLevel = (int)slot.shopLevel,
                });
            }
            return (stock, banned);
        }

        /// <summary>自持干员的首个可组成技能（0、1、2，顺序试；不带模组）；都不行返回 null。</summary>
        static Dictionary<string, object> OwnedPick(IDiyData data, string slotId, string charId)
        {
            foreach (var skillIndex in new[] { 0.0, 1.0, 2.0 })
            {
                var pick = KitShared.M("charId", charId, "skillIndex", skillIndex, "uniEquipId", null);
                try { if (Diy.DiyRecord(slotId, pick, data) != null) return pick; }
                catch { /* missing form */ }
            }
            return null;
        }

        /// <summary>
        /// 给空盟约名单的机器人合成本局「选择自编」名单：每档取有 kits 且未被禁的池成员，
        /// 按活跃盟约数、charId 排序带到上限，写进该档最前面的槽位；5 档先于 6 档。无随机。
        /// 本局没有自选上限时返回 false 且不改名单。
        /// </summary>
        public bool SynthesizeBotRoster(HashSet<string> off, Dictionary<int, double> limits)
        {
            if (limits == null) return false;
            var matchGd = m?.GData ?? _matchGd ?? gd;
            var pickedData = DiyDataOf(matchGd);
            off = off ?? new HashSet<string>(StringComparer.Ordinal);
            var usedOwned = new HashSet<string>(StringComparer.Ordinal);
            var picks = new Dictionary<string, object>(StringComparer.Ordinal);
            var slotIds = Diy.DiySlotIds(pickedData);
            var tiers = limits.Keys.OrderBy(x => x).ToList();
            foreach (var tier in tiers)
            {
                double cap = limits[tier];
                if (!(cap > 0)) continue;
                var slots = slotIds.Where(id => Diy.DiySlot(id, pickedData)?.tier == tier).ToList();
                if (slots.Count == 0) continue;
                var candidates = new List<(string charId, bool proto, int count)>();
                foreach (var charId in Diy.DiyPool(tier, pickedData, id => m == null || m.IsKittedChar(id)))
                {
                    bool proto = Diy.IsPrototypePick(pickedData, tier, charId);
                    if (!proto && usedOwned.Contains(charId)) continue;
                    var probe = proto
                        ? KitShared.M("charId", charId)
                        : OwnedPick(pickedData, slots[0], charId);
                    if (probe == null) continue;
                    Dictionary<string, object> rec = null;
                    try { rec = Diy.DiyRecord(slots[0], probe, pickedData); }
                    catch { rec = null; }
                    if (rec == null || matchGd.BondsExclude(rec, off)) continue;
                    var bonds = KitShared.Get(rec, "bonds") as List<object> ?? new List<object>();
                    candidates.Add((charId, proto, bonds.Count(b => b is string s && !off.Contains(s))));
                }
                candidates.Sort((a, b) =>
                {
                    int c = b.count.CompareTo(a.count);
                    if (c != 0) return c;
                    return string.CompareOrdinal(a.charId, b.charId);
                });
                int n = 0;
                foreach (var c in candidates)
                {
                    if (n >= cap) break;
                    string slotId = n < slots.Count ? slots[n] : null;
                    if (slotId == null) break;
                    var pick = c.proto ? KitShared.M("charId", c.charId) : OwnedPick(pickedData, slotId, c.charId);
                    if (pick == null) continue;
                    Dictionary<string, object> rec = null;
                    try { rec = Diy.DiyRecord(slotId, pick, pickedData); }
                    catch { rec = null; }
                    if (rec == null || matchGd.BondsExclude(rec, off)) continue;
                    picks[slotId] = pick;
                    if (!c.proto) usedOwned.Add(c.charId);
                    n += 1;
                }
            }
            return SetDiy(picks, id => m == null || m.IsKittedChar(id), allowBot: true);
        }

        /// <summary>本局禁用画完后建立自选库存。</summary>
        public void InitDiyStock(HashSet<string> off = null)
        {
            var (stock, banned) = BuildDiyStock(off);
            diyStock = stock;
            diyBanned = banned;
        }

        /// <summary>商店抽签里并进的自选库存（调度中心达到槽位的 shopLevel 才进）。</summary>
        public List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyStockEntriesForShop()
        {
            if (diyStock == null || diyStock.entries.Count == 0) return null;
            var outp = new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            foreach (var kv in diyStock.entries.Entries)
            {
                var e = kv.Value;
                if (e.left > 0 && ShopNum("level") >= e.shopLevel)
                    outp.Add(new KeyValuePair<string, MatchPool.SharedPool.Entry>(kv.Key,
                        new MatchPool.SharedPool.Entry { cap = e.cap, left = e.left, tier = e.tier }));
            }
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>随机发放 / 晋升奖励并进的自选库存（不看调度中心等级）。</summary>
        public List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyStockEntries()
        {
            if (diyStock == null || diyStock.entries.Count == 0) return null;
            var outp = new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            foreach (var kv in diyStock.entries.Entries)
            {
                var e = kv.Value;
                if (e.left > 0)
                    outp.Add(new KeyValuePair<string, MatchPool.SharedPool.Entry>(kv.Key,
                        new MatchPool.SharedPool.Entry { cap = e.cap, left = e.left, tier = e.tier }));
            }
            return outp.Count > 0 ? outp : null;
        }
    }
}
