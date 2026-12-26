// Stronghold.Sim / Match/MatchGameData.cs
//
// 逐行移植自原工程 server/match/gamedata.js —— 对局引擎读数据的**带默认值的类型化视图**：
// 每次查询都是 own-property 查找（id 来自客户端意图），永不抛错、未知 id 返回 null；调参来自
// data/config.json，缺项时落 DEFAULTS（研究 00-INDEX §2–§8）。
//
// 0.4：口径 / 变体层（DESIGN §28.39）与形态投影（§28.41）都已随 shared/variants.js、shared/formProjection.js
// 退场：部署位只读 config.economy.deployCap，Chess 直接读原表。tuning.json 只覆盖结算评语。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class MatchGameData : IMatchGameData
    {
        // ---- 常量 / 默认值 ------------------------------------------------------------------------------------------

        /// <summary>战斗中的游戏秒 / 真实秒（强制 2 倍速）。</summary>
        public const double COMBAT_TIME_SCALE = 2;

        public static readonly Dictionary<string, object> DEFAULTS = BuildDefaults();

        static Dictionary<string, object> Tiers(params double[] xs)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i < xs.Length; i++) d[(i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)] = xs[i];
            return d;
        }

        static Dictionary<string, object> BuildDefaults()
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["income"] = new List<object>
                {
                    0.0, 4.0, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0, 11.0, 12.0, 12.0, 12.0, 12.0, 12.0, 12.0, 12.0,
                },
                ["incomeCap"] = 12.0,
                ["chessPrice"] = Tiers(2, 3, 3, 3, 4, 4),
                ["sellPrice"] = 1.0,
                ["refreshPrice"] = 1.0,
                ["poolCopies"] = Tiers(12, 14, 18, 16, 8, 5),
                ["mergeCount"] = 3.0,
                ["goldenCopies"] = 3.0,
                ["itemMergeCount"] = 2.0,
                ["benchSize"] = 10.0,
                ["tempSize"] = 5.0,
                ["deployCap"] = 8.0,
                ["equipPerChess"] = 2.0,
                ["maxArtsPerRound"] = 2.0,
                ["rewardOffer"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = 3.0, ["tierOffset"] = 1.0, ["maxTier"] = 6.0, ["price"] = 0.0,
                },
                ["upgradePrices"] = new List<object> { 5.0, 8.0, 11.0, 12.0, 13.0 },
                ["maxShopLevel"] = 6.0,
                ["shopSlots"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["1"] = Slot(3, 1), ["2"] = Slot(4, 1), ["3"] = Slot(4, 1),
                    ["4"] = Slot(5, 1), ["5"] = Slot(5, 1), ["6"] = Slot(5, 1),
                },
                ["defaultBandId"] = "band_bldsk",
                ["defaultStartLp"] = 28.0,
                ["lpCapPerRound"] = 10.0,
                ["bossOvertimeAfter"] = 150.0,
                ["bossOvertimeDrainPerSec"] = 1.0,
                ["hiddenCore"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["single"] = 350.0, ["multi"] = 1200.0, ["minTeamLpExclusive"] = 1.0,
                    ["difficulties"] = new List<object> { "NORMAL", "HARD", "ABYSS" },
                },
                ["dp"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["init"] = 10.0, ["perSec"] = 1.0, ["max"] = 99.0,
                },
                ["unite"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["maxHelpers"] = 2.0,
                    ["templates"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["1"] = "act1autochess_escaped_single",
                        ["2"] = "act1autochess_escaped_multi",
                    },
                },
                ["timers"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["infoCheck"] = 25.0, ["bandDraft"] = 50.0, ["bandTurn"] = 30.0, ["battleCheck"] = 3.0,
                    ["spFirst"] = 30.0, ["spTurn"] = 16.0,
                },
                ["bans"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["FUNNY"] = BanPair(0, 1), ["NORMAL"] = BanPair(3, 4),
                    ["HARD"] = BanPair(3, 4), ["ABYSS"] = BanPair(3, 4),
                },
                ["bandDraft"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skipsPerPlayer"] = 1.0, ["timeoutBandId"] = "band_bldsk",
                },
                ["leftoverFundsKeptByBands"] = new List<object> { "band_cannot" },
            };
            return d;
        }

        static Dictionary<string, object> Slot(double chess, double item)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["chess"] = chess, ["item"] = item };

        static Dictionary<string, object> BanPair(double core, double addon)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["core"] = core, ["addon"] = addon };

        // ---- 数值助手（对齐 JS） ------------------------------------------------------------------------------------

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(Dictionary<string, object> o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static List<object> Arr(Dictionary<string, object> o, string k) => Get(o, k) as List<object>;

        static bool IsNum(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        /// <summary>`numOr`：只有 number 且有限才取，否则默认。</summary>
        static double NumOr(object v, double dflt) => IsNum(v) ? (double)v : dflt;
        /// <summary>`Number.isInteger`。</summary>
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        /// <summary>`posIntOr`：正整数，否则默认。</summary>
        static double PosIntOr(object v, double dflt) => IsInt(v) && (double)v > 0 ? (double)v : dflt;
        /// <summary>JS `Math.round`（正数半进位）。</summary>
        static double JsRound(double v) => Math.Floor(v + 0.5);
        static string Key(double v) => GameLogicShared.JsNum(v);

        /// <summary>`own(map, id)`：id 是字符串、map 是普通对象、own-property 且值是对象。</summary>
        static Dictionary<string, object> Own(Dictionary<string, object> map, string id)
        {
            if (map == null || id == null) return null;
            return map.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        }

        // ---- 构造 --------------------------------------------------------------------------------------------------

        public Dictionary<string, object> raw;
        public Dictionary<string, object> config;
        public string modeId;
        public Dictionary<string, object> mode;
        /// <summary>开发者模式（「全量模拟」）的商店位覆盖：level → { chess?, item? }；缺省 null。</summary>
        public Dictionary<string, object> shopSlotOverride;
        public Dictionary<string, object> economy;
        public List<string> visibleChess;
        public Dictionary<string, List<string>> shopItemsByTier;
        public List<string> bondIds;
        public HashSet<string> modeInactiveBonds;
        public HashSet<string> inactiveEnemies;
        public Dictionary<string, object> tuning;

        Dictionary<string, object> _chess;
        Dictionary<string, object> _items;
        Dictionary<string, object> _bonds;
        HashSet<string> _fixedGiftItems;
        readonly Dictionary<string, List<string>> _bandBonds = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        readonly Dictionary<string, Dictionary<string, object>> _standIns = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        readonly HashSet<string> _standInResolved = new HashSet<string>(StringComparer.Ordinal);

        public MatchGameData(Dictionary<string, object> data, string modeId)
        {
            raw = data ?? new Dictionary<string, object>(StringComparer.Ordinal);
            config = Obj(raw, "config") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            this.modeId = modeId;
            // getMode：`config.modes[modeId]`（官方键）。
            var modes = Obj(config, "modes");
            mode = modeId != null && modes != null && modes.TryGetValue(modeId, out var modeRaw)
                ? modeRaw as Dictionary<string, object>
                : null;
            mode = mode ?? new Dictionary<string, object>(StringComparer.Ordinal);
            // 模式级全局逐字段继承；缺省模式永远不改它的 config 对象。
            var overrides = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in config.Keys)
                if (k != "modes" && mode.ContainsKey(k)) overrides[k] = mode[k];
            if (overrides.Count > 0) config = DataUtils.MergeData(config, overrides);

            shopSlotOverride = null;

            economy = Obj(config, "economy") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            _chess = Obj(raw, "chess") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            _items = Obj(raw, "items") ?? new Dictionary<string, object>(StringComparer.Ordinal);

            // 固定赠礼家族（SERVER_GAIN_EQUIP 的 bbStr.chess 列表里、真的存在的装备）。
            _fixedGiftItems = new HashSet<string>(StringComparer.Ordinal);
            if (Obj(raw, "garrisons") is Dictionary<string, object> garrisons)
            {
                foreach (var g in garrisons.Values.OfType<Dictionary<string, object>>())
                {
                    if (!Equals(Get(g, "effectKey"), "SERVER_GAIN_EQUIP")) continue;
                    var s = Json.Get(Json.Get(g, "bbStr") as Dictionary<string, object>, "chess") as string;
                    if (s == null) s = "";
                    foreach (var part in s.Split(','))
                    {
                        var id = part.Trim();
                        if (id.Length > 0 && _items.ContainsKey(id)) _fixedGiftItems.Add(id);
                    }
                }
            }

            _bonds = Obj(raw, "bonds") ?? new Dictionary<string, object>(StringComparer.Ordinal);

            visibleChess = _chess.Keys.Where(id =>
            {
                var c = _chess[id] as Dictionary<string, object>;
                return c != null && Json.Truthy(Get(c, "visible"))
                    && !Json.Truthy(Get(c, "isGolden")) && !Json.Truthy(Get(c, "isDiy"))
                    && !Json.Truthy(Get(c, "isHidden")) && IsInt(Get(c, "tier"));
            }).OrderBy(id => id, StringComparer.Ordinal).ToList();

            // 商店装备（simdata.isShopItem）：普通 EQUIP、不在商店隐藏、不是只给效果的那些。
            shopItemsByTier = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var kv in _items)
            {
                var it = kv.Value as Dictionary<string, object>;
                if (!SimData.IsShopItem(it)) continue;
                var key = Key((double)Get(it, "tier"));
                if (!shopItemsByTier.TryGetValue(key, out var list))
                    shopItemsByTier[key] = list = new List<string>();
                list.Add(kv.Key);
            }
            foreach (var list in shopItemsByTier.Values) list.Sort(StringComparer.Ordinal);

            bondIds = _bonds.Keys
                .OrderBy(id => NumOr(Get(_bonds[id] as Dictionary<string, object>, "identifier"), 99))
                .ThenBy(id => id, StringComparer.Ordinal)
                .ToList();
            var inactiveBonds = Arr(mode, "inactiveBondIds") ?? new List<object>();
            modeInactiveBonds = new HashSet<string>(inactiveBonds.OfType<string>(), StringComparer.Ordinal);
            var inactiveEnemies = Arr(mode, "inactiveEnemyKeys") ?? new List<object>();
            this.inactiveEnemies = new HashSet<string>(inactiveEnemies.OfType<string>(), StringComparer.Ordinal);
            tuning = Obj(raw, "tuning") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        // ---- 首领 / 评语 --------------------------------------------------------------------------------------------

        /// <summary>已废弃的调参倍率（官方恒 1）。</summary>
        public double BossHpMul(string bossId) => 1;

        public double BossPoolHp(string bossId, double aliveCount)
            => MatchFinalAssault.BossPoolHp(this, bossId, aliveCount);

        public double BossPoolShare(double aliveCount)
            => MatchFinalAssault.BossPoolShareOf(Obj(mode, "bossHpScale"), Obj(config, "bossHpScale"),
                IsSolo, aliveCount);

        /// <summary>config.titles 叠加 tuning 的 stat / rule 覆盖。</summary>
        public List<object> Titles
        {
            get
            {
                var list = Arr(config, "titles") ?? new List<object>();
                var ov = Obj(tuning, "titles") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var outp = new List<object>();
                foreach (var o in list)
                {
                    var t = o as Dictionary<string, object>;
                    if (t == null || !(Get(t, "id") is string id) || !(Get(ov, id) is Dictionary<string, object> o2))
                    {
                        outp.Add(o);
                        continue;
                    }
                    var copy = new Dictionary<string, object>(t, StringComparer.Ordinal);
                    if (Get(o2, "stat") is string st) copy["stat"] = st;
                    var rule = Get(o2, "rule") as string;
                    if (rule == "max" || rule == "min") copy["rule"] = rule;
                    outp.Add(copy);
                }
                return outp;
            }
        }

        // ---- ids ----------------------------------------------------------------------------------------------------

        public Dictionary<string, object> Chess(string id) => Own(_chess, id);
        public Dictionary<string, object> Item(string id) => Own(_items, id);

        HashSet<string> _fusedItems;
        /// <summary>`gd.fusedItemIds()`：所有 `canFuse` 记录的 `fuseResult`（二合一后的装备 id）。懒加载缓存。</summary>
        public HashSet<string> FusedItemIds()
        {
            if (_fusedItems != null) return _fusedItems;
            _fusedItems = new HashSet<string>(StringComparer.Ordinal);
            foreach (var it in _items.Values)
                if (it is Dictionary<string, object> d && Equals(Get(d, "canFuse"), true)
                    && Get(d, "fuseResult") is string fid) _fusedItems.Add(fid);
            return _fusedItems;
        }
        public Dictionary<string, object> Bond(string id) => Own(_bonds, id);
        public Dictionary<string, object> Band(string id) => Own(Obj(raw, "bands"), id);
        public Dictionary<string, object> Garrison(string id) => Own(Obj(raw, "garrisons"), id);
        public Dictionary<string, object> Effect(string id) => Own(Obj(raw, "effects"), id);
        public Dictionary<string, object> Enemy(string key) => Own(Obj(raw, "enemies"), key);
        public Dictionary<string, object> Wave(string id) => Own(Obj(raw, "waves"), id);
        public Dictionary<string, object> Stage(string id) => Own(Obj(raw, "stages"), id);
        public Dictionary<string, object> Boss(string id) => Own(Obj(raw, "bosses"), id);
        public Dictionary<string, object> Token(string id) => Own(Obj(raw, "tokens"), id);
        public Dictionary<string, object> Choices => Obj(raw, "choices") ?? new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> Factions => Obj(raw, "factions") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>补位记录（记忆化；不可用的补位是 null）。</summary>
        public Dictionary<string, object> StandIn(string id)
        {
            if (id == null) return null;
            if (_standInResolved.Contains(id)) return _standIns.TryGetValue(id, out var cached) ? cached : null;
            var c = Chess(id);
            var backups = Obj(raw, "backups");
            Dictionary<string, object> rec;
            try { rec = c != null && backups != null ? Stronghold.Sim.StandIn.StandInRecord(c, backups) : null; }
            catch { rec = null; }
            if (rec != null) _standIns[id] = rec;
            _standInResolved.Add(id);
            return rec;
        }

        public string BaseIdOf(string id)
        {
            var c = Chess(id);
            if (c == null) return id != null ? StripSuffix(id, "_b", "_a") : null;
            var baseId = Get(c, "baseId") as string;
            if (!string.IsNullOrEmpty(baseId)) return baseId;
            return Truthy(Get(c, "isGolden")) ? StripSuffix(id, "_b", "_a") : id;
        }

        public string GoldenIdOf(string id)
        {
            var c = Chess(BaseIdOf(id));
            if (c != null && Get(c, "goldenId") is string gid && gid.Length > 0 && Chess(gid) != null) return gid;
            var alt = id != null ? StripSuffix(id, "_a", "_b") : null;
            return alt != null && Chess(alt) != null ? alt : null;
        }

        static string StripSuffix(string s, string from, string to)
            => s.EndsWith(from, StringComparison.Ordinal) ? s.Substring(0, s.Length - from.Length) + to : s;

        static bool Truthy(object v) => Json.Truthy(v);

        public bool IsGolden(string id)
        {
            var c = Chess(id) ?? Item(id);
            return c != null && Truthy(Get(c, "isGolden"));
        }

        public int TierOf(string id)
        {
            var c = Chess(id) ?? Item(id);
            return c != null && IsInt(Get(c, "tier")) ? (int)(double)Get(c, "tier") : 1;
        }

        // ---- 经济 ----------------------------------------------------------------------------------------------------

        public double Income(int round)
        {
            var arr = Arr(economy, "income") ?? (List<object>)DEFAULTS["income"];
            double cap = NumOr(Get(economy, "incomeCap"), (double)DEFAULTS["incomeCap"]);
            if (round >= 0 && round < arr.Count)
            {
                var v = arr[round];
                if (IsNum(v) && (double)v >= 0) return (double)v;
            }
            return Math.Max(0, Math.Min(cap, 3 + round));
        }

        static object TierRow(Dictionary<string, object> map, int tier, out bool isObj)
        {
            var row = Json.Get(map, Key(tier));
            isObj = row is Dictionary<string, object>;
            return row;
        }

        public double ChessPrice(string id)
        {
            var c = Chess(id);
            int tier = TierOf(id);
            bool golden = c != null && Truthy(Get(c, "isGolden"));
            var modeRow = Json.Get(Obj(Obj(Obj(mode, "economy"), "chessPrice"), Key(tier)), golden ? "golden" : "normal");
            if (IsNum(modeRow) && (double)modeRow >= 0) return (double)modeRow;
            if (c != null && IsNum(Get(c, "price")) && (double)Get(c, "price") >= 0) return (double)Get(c, "price");
            var row = TierRow(Obj(economy, "chessPrice"), tier, out bool isObj);
            if (isObj && row is Dictionary<string, object> rowObj)
                return NumOr(Get(rowObj, golden ? "golden" : "normal"), NumOr(Json.Get(DEFAULTS["chessPrice"] as Dictionary<string, object>, Key(tier)), 3));
            return NumOr(Json.Get(DEFAULTS["chessPrice"] as Dictionary<string, object>, Key(tier)), 3);
        }

        public double SellPrice(string id)
        {
            var c = Chess(id);
            int tier = TierOf(id);
            var modeRow = Json.Get(Obj(Obj(Obj(mode, "economy"), "chessSell"), Key(tier)),
                c != null && Truthy(Get(c, "isGolden")) ? "golden" : "normal");
            if (IsNum(modeRow) && (double)modeRow >= 0) return (double)modeRow;
            if (c != null && IsNum(Get(c, "sellPrice")) && (double)Get(c, "sellPrice") >= 0) return (double)Get(c, "sellPrice");
            var row = TierRow(Obj(economy, "chessSell"), tier, out bool isObj);
            if (isObj && row is Dictionary<string, object> rowObj)
                return NumOr(Get(rowObj, c != null && Truthy(Get(c, "isGolden")) ? "golden" : "normal"),
                    (double)DEFAULTS["sellPrice"]);
            return (double)DEFAULTS["sellPrice"];
        }

        public double ItemPrice(string id)
        {
            var it = Item(id);
            return it != null && IsNum(Get(it, "price")) && (double)Get(it, "price") >= 0 ? (double)Get(it, "price") : 2;
        }

        public double RefreshPrice => Math.Max(0, NumOr(Get(economy, "refreshPrice"), (double)DEFAULTS["refreshPrice"]));
        public int BenchSize => (int)PosIntOr(Get(economy, "benchSize"), (double)DEFAULTS["benchSize"]);
        public int TempSize => (int)PosIntOr(Get(economy, "tempSize"), (double)DEFAULTS["tempSize"]);

        /// <summary>部署位：config.economy.deployCap → DEFAULTS（0.4：口径轴 deploy 已退场）。</summary>
        public int DeployCap => (int)PosIntOr(Get(economy, "deployCap"), (double)DEFAULTS["deployCap"]);

        public int EquipPerChess => (int)PosIntOr(Get(economy, "equipPerChess"), (double)DEFAULTS["equipPerChess"]);

        /// <summary>`gd.equipSlots(id)`：该形态自己的装备格数（`itemRules.equipmentCapacity`），否则 equipPerChess。</summary>
        public double EquipSlots(string id) => ItemRules.EquipmentCapacity(Chess(id), EquipPerChess);

        public int MaxArtsPerRound => (int)PosIntOr(Get(economy, "maxArtsPerRound"), (double)DEFAULTS["maxArtsPerRound"]);
        public int GoldenCopies => (int)PosIntOr(Get(economy, "goldenCopies"), (double)DEFAULTS["goldenCopies"]);
        public int ItemMergeCount => (int)PosIntOr(Get(economy, "itemMergeCount"), (double)DEFAULTS["itemMergeCount"]);

        /// <summary>休整期结束时保留余钱的盟约：配置的那些 + 效果型盟约（effectRef 命中）。</summary>
        public List<string> LeftoverKeptBands
        {
            get
            {
                var ids = (Arr(economy, "leftoverFundsKeptByBands") ?? (List<object>)DEFAULTS["leftoverFundsKeptByBands"])
                    .OfType<string>().ToList();
                var extra = new List<string>();
                if (Obj(raw, "bands") is Dictionary<string, object> bands)
                    foreach (var b in bands.Values.OfType<Dictionary<string, object>>())
                    {
                        var refId = Get(b, "effectRef") as string;
                        if (refId != null && ids.Contains(refId) && Get(b, "bandId") is string bid) extra.Add(bid);
                    }
                return extra.Count > 0 ? ids.Concat(extra).ToList() : ids;
            }
        }

        public string DefaultBandId => Get(economy, "defaultBandId") is string s ? s : (string)DEFAULTS["defaultBandId"];
        public int DefaultStartLp => (int)PosIntOr(Get(economy, "defaultStartLp"), (double)DEFAULTS["defaultStartLp"]);

        public Dictionary<string, object> RewardOffer()
        {
            var r = Obj(economy, "rewardOffer") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var d = (Dictionary<string, object>)DEFAULTS["rewardOffer"];
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["count"] = Math.Min(PlayerCommon.MAX_OFFER_SLOTS, PosIntOr(Get(r, "count"), (double)d["count"])),
                ["tierOffset"] = IsInt(Get(r, "tierOffset")) ? (double)Get(r, "tierOffset") : (double)d["tierOffset"],
                ["maxTier"] = PosIntOr(Get(r, "maxTier"), (double)d["maxTier"]),
                ["price"] = Math.Max(0, NumOr(Get(r, "price"), 0)),
            };
        }

        /// <summary>共享池里基础干员的副本数（多人模式 × coopPoolMultiplier）。</summary>
        public int PoolCopies(string baseId)
        {
            var ov = Obj(economy, "poolCopiesOverrides");
            int tier = TierOf(baseId);
            var pc = Obj(economy, "poolCopies");
            object v = ov != null && ov.TryGetValue(baseId, out var ovv) && IsInt(ovv) && (double)ovv >= 0
                ? ovv
                : Json.Get(pc, Key(tier));
            double baseVal = IsInt(v) && (double)v >= 0
                ? (double)v
                : NumOr(Json.Get(DEFAULTS["poolCopies"] as Dictionary<string, object>, Key(tier)), 10);
            double multiplier = IsSolo ? 1 : PosIntOr(Get(economy, "coopPoolMultiplier"), 1);
            return (int)(baseVal * multiplier);
        }

        /// <summary>共享池里的普通装备副本数；只给效果的那些没有商店库存上限（null）。</summary>
        public int? ItemPoolCopies(string id)
        {
            var baseId = BaseIdOf(id);
            var rec = Item(baseId);
            if (rec == null || !SimData.IsShopItem(rec)) return null;
            var ov = Obj(economy, "itemPoolCopiesOverrides");
            object count = null;
            if (ov != null) ov.TryGetValue(baseId, out count);
            if (count == null) count = Json.Get(Obj(economy, "itemPoolCopies"), Key((double)Get(rec, "tier")));
            return IsInt(count) && (double)count >= 0 ? (int)(double)count : (int?)null;
        }

        public bool IsUnlimitedGiftItem(string id) => _fixedGiftItems.Contains(BaseIdOf(id));

        /// <summary>合成需要几个普通副本（0 = 永不合成：精锐）。</summary>
        public int MergeCount(string chessId)
        {
            var c = Chess(chessId);
            if (c == null || Truthy(Get(c, "isGolden"))) return 0;
            if (IsInt(Get(c, "upgradeNum")) && (double)Get(c, "upgradeNum") > 0) return (int)(double)Get(c, "upgradeNum");
            var ov = Obj(economy, "mergeCountOverrides");
            if (ov != null && ov.TryGetValue(chessId, out var ovv) && IsInt(ovv)) return (int)(double)ovv;
            return (int)PosIntOr(Get(economy, "mergeCount"), (double)DEFAULTS["mergeCount"]);
        }

        // ---- 模式 ----------------------------------------------------------------------------------------------------

        public bool IsSolo => Equals(Get(mode, "type"), "SINGLE")
            || (modeId != null && modeId.StartsWith("mode_single_", StringComparison.Ordinal));

        public string DifficultyName
        {
            get
            {
                if (Get(mode, "difficulty") is string d && d.Length > 0) return d;
                if (!string.IsNullOrEmpty(modeId))
                {
                    var parts = modeId.Split('_');
                    return parts[parts.Length - 1].ToUpperInvariant();
                }
                return "NORMAL";
            }
        }

        /// <summary>接口占位（gamedata 的 difficulty 是名字，读 DifficultyName）。</summary>
        public int Difficulty => 0;

        /// <summary>「全量模拟」对局：回合数无限、不排首领/隐秘核心、出怪只来自开发者面板。</summary>
        public bool DevMode;

        public int LastRound => DevMode ? 99
            : IsInt(Get(mode, "lastRound")) && (double)Get(mode, "lastRound") > 0
                ? (int)(double)Get(mode, "lastRound")
                : (modeId == "mode_single_funny" ? 9 : 14);

        public int BossRound => DevMode ? 99
            : IsInt(Get(mode, "bossRound")) && (double)Get(mode, "bossRound") > 0
                ? (int)(double)Get(mode, "bossRound") : LastRound;

        public int? HiddenRound => DevMode ? null
            : IsInt(Get(mode, "hiddenRound")) && (double)Get(mode, "hiddenRound") > 0
                ? (int?)(double)Get(mode, "hiddenRound") : null;

        public int MaxShopLevel => (int)PosIntOr(Get(mode, "maxShopLevel"), (double)DEFAULTS["maxShopLevel"]);

        public Dictionary<string, object> RoundCfg(int r)
            => Own(Obj(mode, "rounds"), Key(r));

        public List<double> SpRounds()
        {
            var list = Arr(mode, "spRounds");
            return list == null ? new List<double>() : list.Where(IsInt).Select(v => (double)v).ToList();
        }

        public List<double> UpgradePrices()
        {
            var arr = Arr(mode, "upgradePrices") ?? (List<object>)DEFAULTS["upgradePrices"];
            return arr.Select(v => Math.Max(0, NumOr(v, 99))).ToList();
        }

        /// <summary>从 `level` 升到 level+1 的基价（满级 null）。</summary>
        public double? UpgradeBase(int level)
        {
            if (level >= MaxShopLevel) return null;
            var arr = UpgradePrices();
            return level - 1 >= 0 && level - 1 < arr.Count ? arr[level - 1] : 99.0;
        }

        public Dictionary<string, object> ShopSlots(int level)
        {
            var dflt = Obj(DEFAULTS["shopSlots"] as Dictionary<string, object>, Key(level))
                ?? Obj(DEFAULTS["shopSlots"] as Dictionary<string, object>, "6");
            var ov = Own(shopSlotOverride, Key(level));
            if (ov != null)
            {
                double c = IsInt(Get(ov, "chess")) && (double)Get(ov, "chess") >= 0 ? (double)Get(ov, "chess") : (double)dflt["chess"];
                double it = IsInt(Get(ov, "item")) && (double)Get(ov, "item") >= 0 ? (double)Get(ov, "item") : (double)dflt["item"];
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["chess"] = Math.Min(c, 8), ["item"] = Math.Min(it, 4),
                };
            }
            var s = Own(Obj(mode, "shopSlots"), Key(level));
            if (s == null) return new Dictionary<string, object>(dflt, StringComparer.Ordinal);
            double chess = IsInt(Get(s, "chess")) && (double)Get(s, "chess") >= 0 ? (double)Get(s, "chess") : (double)dflt["chess"];
            double item = IsInt(Get(s, "item")) && (double)Get(s, "item") >= 0 ? (double)Get(s, "item") : (double)dflt["item"];
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["chess"] = Math.Min(chess, 8), ["item"] = Math.Min(item, 4),
            };
        }

        /// <summary>第 r 回合的准备计时（真实秒；null = 不计时）。</summary>
        public double? PrepTime(int r)
        {
            var rc = RoundCfg(r);
            if (rc == null) return IsSolo ? (double?)null : 90;
            var v = Get(rc, "prepTime");
            return IsNum(v) && (double)v > 0 ? (double)v : (double?)null;
        }

        /// <summary>数据里的 `maxPlayTime`（真实秒）。</summary>
        public double CombatTimeLimitReal(int r)
        {
            var rc = RoundCfg(r);
            var v = rc != null ? Get(rc, "combatTimeLimit") : null;
            if (IsNum(v) && (double)v > 0) return (double)v;
            var m = Json.Get(Obj(mode, "combatTimeLimit"), Key(r));
            return IsNum(m) && (double)m > 0 ? (double)m : 60;
        }

        /// <summary>战斗时限（游戏秒 = 真实秒 × 强制倍速）。</summary>
        public double CombatTimeLimit(int r) => CombatTimeLimitReal(r) * CombatTimeScale;

        public double CombatTimeScale
        {
            get
            {
                double k = NumOr(Get(config, "combatTimeScale"), COMBAT_TIME_SCALE);
                return k > 0 ? k : COMBAT_TIME_SCALE;
            }
        }

        /// <summary>首领回合的 `levelMaxPlayTime`（真实秒；没有则 null）。</summary>
        public double? BossLevelTime(int r)
        {
            var rc = RoundCfg(r);
            var v = rc != null ? Get(rc, "levelMaxPlayTime") : null;
            return IsNum(v) && (double)v > 0 ? (double)v : (double?)null;
        }

        /// <summary>第 r 回合的官方敌人倍率（PRTS 表 + 终极速度）。</summary>
        public Dictionary<string, object> BaseEnemyScale(int r)
        {
            var e = Own(Obj(mode, "enemyScale"), Key(r));
            if (e == null)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hpMul"] = 1.0, ["atkMul"] = 1.0, ["speedMul"] = 1.0,
                };
            double supply = NumOr(Get(e, "supplyHp"), 1);
            double aspdAdd = NumOr(Get(e, "aspdAdd"), 0);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hpMul"] = Math.Max(0.01, NumOr(Get(e, "hp"), 1)),
                ["atkMul"] = Math.Max(0, NumOr(Get(e, "atk"), 1)),
                ["speedMul"] = Math.Max(0.01, NumOr(Get(e, "speed"), 1)),
            };
            if (supply > 0 && supply != 1) outp["supplyHpMul"] = supply;
            if (aspdAdd != 0) outp["aspdAdd"] = aspdAdd;
            if (Get(e, "excludeEffect") is string ex) outp["roundEnemyExcludeEffect"] = ex;
            return outp;
        }

        public Dictionary<string, object> EnemyScale(int r) => BaseEnemyScale(r);

        public double Timer(string key)
        {
            var t = Json.Get(Obj(config, "timers"), key);
            if (IsNum(t) && (double)t > 0) return (double)t;
            return NumOr(Json.Get(DEFAULTS["timers"] as Dictionary<string, object>, key), 10);
        }

        public int LpCapPerRound => (int)PosIntOr(Get(config, "lpCapPerRound"), (double)DEFAULTS["lpCapPerRound"]);

        public double BossOvertimeAfterReal => Math.Max(0, NumOr(Get(config, "bossOvertimeAfter"), (double)DEFAULTS["bossOvertimeAfter"]));
        public double BossOvertimeDrainReal => Math.Max(0, NumOr(Get(config, "bossOvertimeDrainPerSec"), (double)DEFAULTS["bossOvertimeDrainPerSec"]));
        public double BossOvertimeAfter => BossOvertimeAfterReal * CombatTimeScale;
        public double BossOvertimeDrain => BossOvertimeDrainReal / CombatTimeScale;

        /// <summary>首领场时钟读到 `gt` 游戏秒时，超时抽血已经拿走了多少团队生命。</summary>
        public double BossOvertimeDue(double gt, double? afterReal = null)
        {
            double over = (double.IsNaN(gt) ? 0 : gt) / CombatTimeScale - (afterReal ?? BossOvertimeAfterReal);
            return over >= 1 ? Math.Floor(over) * BossOvertimeDrainReal : 0;
        }

        public Dictionary<string, object> Dp
        {
            get
            {
                var d = Obj(config, "dp") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var def = (Dictionary<string, object>)DEFAULTS["dp"];
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["dpInit"] = NumOr(Get(d, "init"), (double)def["init"]),
                    ["dpPerSec"] = NumOr(Get(d, "perSec"), (double)def["perSec"]),
                    ["dpMax"] = NumOr(Get(d, "max"), (double)def["max"]),
                };
            }
        }

        public Dictionary<string, object> Unite
        {
            get
            {
                var u = Obj(config, "unite") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var def = (Dictionary<string, object>)DEFAULTS["unite"];
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["maxHelpers"] = PosIntOr(Get(u, "maxHelpers"), (double)def["maxHelpers"]),
                    ["templates"] = Obj(u, "templates") ?? def["templates"],
                };
            }
        }

        public Dictionary<string, object> HiddenCore
        {
            get
            {
                var h = Obj(config, "hiddenCore") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var def = (Dictionary<string, object>)DEFAULTS["hiddenCore"];
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["single"] = NumOr(Get(h, "single"), (double)def["single"]),
                    ["multi"] = NumOr(Get(h, "multi"), (double)def["multi"]),
                    ["minTeamLpExclusive"] = NumOr(Get(h, "minTeamLpExclusive"), (double)def["minTeamLpExclusive"]),
                    ["difficulties"] = Arr(h, "difficulties") ?? def["difficulties"],
                };
            }
        }

        public void Bans(out int core, out int addon) => BansOf(DifficultyName, out core, out addon);

        /// <summary>`gd.bans(difficulty)` 的具名版本（dump 侧逐个难度对拍）。</summary>
        public void BansOf(string difficulty, out int core, out int addon)
        {
            var b = Json.Get(Json.Get(config, "bans") as Dictionary<string, object>, difficulty) as Dictionary<string, object>;
            var d = Json.Get(DEFAULTS["bans"] as Dictionary<string, object>, difficulty) as Dictionary<string, object>
                ?? BanPair(0, 0);
            if (b == null)
            {
                core = (int)(double)d["core"];
                addon = (int)(double)d["addon"];
                return;
            }
            core = IsInt(Get(b, "core")) && (double)Get(b, "core") >= 0 ? (int)(double)Get(b, "core") : (int)(double)d["core"];
            addon = IsInt(Get(b, "addon")) && (double)Get(b, "addon") >= 0 ? (int)(double)Get(b, "addon") : (int)(double)d["addon"];
        }

        public Dictionary<string, object> BandDraft
        {
            get
            {
                var b = Obj(config, "bandDraft") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var def = (Dictionary<string, object>)DEFAULTS["bandDraft"];
                var timeout = Get(b, "timeoutBandId") as string;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skipsPerPlayer"] = IsInt(Get(b, "skipsPerPlayer")) && (double)Get(b, "skipsPerPlayer") >= 0
                        ? (double)Get(b, "skipsPerPlayer") : (double)def["skipsPerPlayer"],
                    ["timeoutBandId"] = timeout != null && Band(timeout) != null ? timeout : DefaultBandId,
                };
            }
        }

        /// <summary>首领回合 / 隐藏回合的首领权重（只保留存在的、权重大于 0 的）。</summary>
        public List<KeyValuePair<string, object>> BossWeights(bool hidden = false)
        {
            var w = Obj(mode, hidden ? "hiddenBossWeights" : "bossWeights");
            var outp = new List<KeyValuePair<string, object>>();
            if (w == null) return outp;
            foreach (var kv in w)
                if (Boss(kv.Key) != null && Json.Num(kv.Value) > 0)
                    outp.Add(new KeyValuePair<string, object>(kv.Key, kv.Value));
            return outp;
        }

        /// <summary>这条盟约在本模式类型里可用吗。</summary>
        public bool BandAllowed(string bandId)
        {
            var b = Band(bandId);
            if (b == null) return false;
            var list = Get(b, "modeTypeList") as List<object>;
            if (list == null) return true;
            return list.OfType<string>().Contains(IsSolo ? "SINGLE" : "MULTI");
        }

        public List<string> BandIds()
        {
            var bands = Obj(raw, "bands") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            return bands.Keys.Where(BandAllowed)
                .OrderBy(id => NumOr(Get(bands[id] as Dictionary<string, object>, "sortId"), 99))
                .ThenBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        public int StartLp(string bandId)
        {
            var b = Band(bandId);
            return b != null && IsInt(Get(b, "totalHp")) && (double)Get(b, "totalHp") > 0
                ? (int)(double)Get(b, "totalHp") : DefaultStartLp;
        }

        /// <summary>策略围绕的盟约（band.bondIds 里真的存在的那些，按 bondIds 顺序）。</summary>
        public List<string> BandBondIds(string bandId)
        {
            // JS `band(null)` → undefined → []（Dictionary 不接受 null 键）
            if (bandId == null) return new List<string>();
            if (_bandBonds.TryGetValue(bandId, out var cached)) return cached;
            var listed = Arr(Band(bandId), "bondIds") ?? new List<object>();
            var set = new HashSet<string>(listed.OfType<string>(), StringComparer.Ordinal);
            var outp = bondIds.Where(set.Contains).ToList();
            _bandBonds[bandId] = outp;
            return outp;
        }

        /// <summary>
        /// 干员上场时送进手牌的召唤物：`[{ tokenId, count }]`（可手动部署的召唤物；count 取部署上限）。
        /// </summary>
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout = null)
        {
            var c = Chess(chessId);
            var outp = new List<Dictionary<string, object>>();
            if (c == null || !(Get(c, "tokens") is List<object> tokens)) return outp;
            foreach (var tRaw in tokens)
            {
                var tid = tRaw as string;
                if (tid == null) continue;
                var t = Token(tid);
                if (t == null || !Equals(Get(t, "kind"), "summon") || !Equals(Get(t, "placeable"), true)) continue;
                var vs = Obj(t, "variants") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                Dictionary<string, object> v = null;
                if (vs.TryGetValue(chessId, out var vv)) v = vv as Dictionary<string, object>;
                if (v == null && vs.TryGetValue(chessId != null ? StripSuffix(chessId, "_b", "_a") : "", out var v2))
                    v = v2 as Dictionary<string, object>;
                if (v != null)
                {
                    List<object> src = null;
                    var bySkill = Get(v, "bySkill") as Dictionary<string, object>;
                    if (loadout != null && IsInt(Get(loadout, "skillIndex")) && bySkill != null)
                    {
                        var alt = Json.Get(bySkill, Key((double)Get(loadout, "skillIndex"))) as Dictionary<string, object>;
                        src = Arr(alt, "sources");
                    }
                    if (src == null) src = Arr(v, "sources");
                    if (src == null) src = new List<object>();
                    if (!src.OfType<string>().Contains("talent") && !src.OfType<string>().Contains("skill")) continue;
                }
                double count = PosIntOr(Get(Obj(v, "stats"), "deployLimit"), PosIntOr(Get(t, "deployLimit"), 1));
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tokenId"] = tid,
                    ["count"] = Math.Min(count, 9),
                });
            }
            return outp;
        }

        // ---- IMatchGameData（显式形状） -----------------------------------------------------------------------------

        public List<string> BondIds => bondIds;
        public List<string> VisibleChess => visibleChess;
        public List<string> ShopItemsByTier(int tier)
            => shopItemsByTier.TryGetValue(Key(tier), out var list) ? list : new List<string>();

        public object Raw => raw;
        public Dictionary<string, object> Config => config;
        public Dictionary<string, object> Mode => mode;
        public HashSet<string> ModeInactiveBonds => modeInactiveBonds;
        public HashSet<string> InactiveEnemies => inactiveEnemies;
        public string ModeId => modeId;

        /// <summary>`gd.regulationBondDraw`（`config.version.rules.bondDraw === 'regulation'`）。</summary>
        public bool RegulationBondDraw
            => Get(Get(Get(config, "version"), "rules"), "bondDraw") as string == "regulation";

        /// <summary>是否为「重返星尘」版本（`config.version.id === 'act3autochess@V3_1_stardust'`）。</summary>
        public bool IsStardust
            => Equals(Get(Get(config, "version"), "id") as string, "act3autochess@V3_1_stardust");

        /// <summary>`gd.regulationLayers`：规程的 noStack 盟约不从任何来源获得层数。</summary>
        public bool RegulationLayers
            => Get(Get(config, "version"), "family") as string == "regulation";

        /// <summary>`bossLayerGainsEnabled(gd)`：最终攻势 / 隐秘核心是否保留永久 IN_BATTLE 层数（规程 true）。</summary>
        public bool FinalAssaultLayerGains
            => Get(Get(config, "finalAssault"), "layerGainsEnabled") is bool b && b;

        /// <summary>`config.version?.rules?.benchEquip !== false`：规程可按版本禁止在整备区（非棋盘）装备。</summary>
        public bool BenchEquipAllowed
            => !(Get(Get(Get(config, "version"), "rules"), "benchEquip") is bool b && !b);

        /// <summary>`gd.equipHand`（`config.version.rules.equipHand === true`）：手牌只放棋子 / 召唤物，装备有自己的整备区一行。</summary>
        public bool EquipHand
            => Get(Get(Get(config, "version"), "rules"), "equipHand") is bool h && h;

        /// <summary>`gd.diyBringLimits`（shared/diyBring.js 的上限表；没有 CUSTOM_CHECK 步时为 null）。</summary>
        public Dictionary<int, double> DiyBringLimits => DiyBring.LimitsOf(config);

        /// <summary>`gd.customCheckSeconds()`：`timers.enterSteps` 里 CUSTOM_CHECK 的 `time`，否则 30。</summary>
        public double CustomCheckSeconds()
        {
            var steps = Get(Get(config, "timers"), "enterSteps") as List<object>;
            var step = steps?.OfType<Dictionary<string, object>>()
                .FirstOrDefault(s => Equals(Get(s, "step"), "CUSTOM_CHECK"));
            var t = NumOr(Get(step, "time"), double.NaN);
            return !double.IsNaN(t) && t > 0 ? t : 30;
        }

        /// <summary>
        /// `gd.bondsExclude(rec, off)`：规程下由核心盟约决定（没有核心才看全部）；
        /// 盟约版沿用「每条盟约都被禁」的判定。
        /// </summary>
        public bool BondsExclude(Dictionary<string, object> rec, HashSet<string> off)
        {
            // 星尘：缪尔赛思（char_249_mlyss）的出场不受【莱茵生命】盟约禁用影响
            if (IsStardust && Equals(Get(rec, "charId") as string, "char_249_mlyss")) return false;
            var bonds = Arr(Get(rec, "bonds")) ?? new List<object>();
            var ids = bonds.OfType<string>().ToList();
            if (!RegulationBondDraw) return ids.Count > 0 && ids.All(b => off != null && off.Contains(b));
            var core = ids.Where(b => Truthy(Get(Bond(b), "isCore"))).ToList();
            var relevant = core.Count > 0 ? core : ids;
            return relevant.Count > 0 && relevant.All(b => off != null && off.Contains(b));
        }

        /// <summary>`gd.raw.stages` 的键。</summary>
        public IEnumerable<string> StageIds
        {
            get
            {
                var stages = Obj(raw, "stages");
                return stages == null ? null : stages.Keys.ToList();
            }
        }

        /// <summary>`itemKey(id)`：去掉 `_a` / `_b` 后缀。</summary>
        public string ItemKey(string id)
        {
            if (id == null) return "";
            if (id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal))
                return id.Substring(0, id.Length - 2);
            return id;
        }
    }
}
