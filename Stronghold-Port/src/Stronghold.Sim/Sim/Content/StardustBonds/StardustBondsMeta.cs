// Stronghold.Sim / Content/StardustBonds/StardustBondsMeta.cs
//
// 「规程·序列Ⅰ（重返星尘）」盟约的备战侧效果（比赛层钩子；不走 meta registry，避免污染官方注册表对拍）。
//
// 颂乐人偶（aveMujica）：
//   1 人：每回合首次出售干员时获得 1 次免费刷新
//   2 人：休整期结束时，所有已激活盟约层数 +1
//   3 人：进入休整期时额外获得 1 资金
//   5 人：以上效果翻倍（战斗侧已在 AveMujicaBond 里翻倍）
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class StardustBondsMeta
    {
        const string C_SELL_ROUND = "stardust:ave:sellRound";
        const string C_HEYAK_ROUND = "stardust:heyak:itemRound";
        const string C_AVE_SPECIAL = "stardust:ave:specialRefresh";
        const string C_DISCOUNT_USES = "stardust:discount:uses";
        const string C_DISCOUNT_AMOUNT = "stardust:discount:amount";
        /// <summary>只对【莱塔尼亚】生效的折扣（车尔尼售出时）。</summary>
        const string C_BOND_DISC_USES = "stardust:discount:bond:uses";
        const string C_BOND_DISC_AMOUNT = "stardust:discount:bond:amount";
        const string BOND_DISCOUNT = "lethaniaShip";
        const string C_SARGON_DISC_USES = "stardust:discount:sargon:uses";
        const string C_SARGON_DISC_AMOUNT = "stardust:discount:sargon:amount";
        const string C_MALIST_TIMES = "stardust:malist:times";
        const string C_LUX_GAIN_ROUND = "stardust:lux:gainRound";
        const string C_LUX_GAIN_COUNT = "stardust:lux:gainCount";
        const string C_HALO2_SPEND_ROUND = "stardust:halo2:spendRound";
        const string C_HALO2_SPEND = "stardust:halo2:spend";
        const string C_HALO2_ITEM_ROUND = "stardust:halo2:itemRound";
        const string C_HALO2_ITEM = "stardust:halo2:item";
        const string C_TMORIS_ROUND = "stardust:tmoris:round";
        const string C_TMORIS_GAIN = "stardust:tmoris:gain";
        const string C_CTABLE_SOLD = "stardust:ctable:sold";
        const string C_DEVICE_ONE = "stardust:device:one";
        const string C_DEVICE_SIX = "stardust:device:six";
        const string C_DEVICE_POOL = "stardust:devicePool";
        const string DEVICE_INHERITED_KEY = "stardust:deviceInherited";

        const string BAND_KAITUO = "band_stardust_kaituo";
        const string BAND_WUYOU = "band_stardust_wuyou";
        const string BAND_HUNDUN = "band_stardust_hundun";
        public const string BAND_EZHAN = "band_stardust_ezhan";
        const string BAND_MIO = "band_stardust_mio";
        const string C_KAITUO = "stardust:band:kaituo";
        const string C_WUYOU_ROUND = "stardust:band:wuyouRound";
        const string C_EZHAN_ROUND = "stardust:band:ezhanRound";
        const string C_EZHAN_COUNT = "stardust:band:ezhanCount";
        const string C_MIO_SOLD = "stardust:band:mioSold";
        const string C_GYUKI_ROUND = "stardust:gyuki:round";

        const string JESCA = "char_1034_jesca2";
        const string HEYAK = "char_4027_heyak";
        const string NASTI = "char_4212_nasti";
        const string FROSTL = "char_193_frostl";
        const string HALO = "char_135_halo";
        const string HALO2 = "char_1047_halo2";
        const string CLOSUR = "char_4228_closur";
        const string DOLRIS = "char_4184_dolris";
        const string AMORIS = "char_4185_amoris";
        const string TMORIS = "char_4186_tmoris";
        const string ROBRTA = "char_484_robrta";
        const string CELLO = "char_245_cello";
        const string SWIRE2 = "char_1033_swire2";
        const string FANG2 = "char_1036_fang2";
        const string GLIDER = "char_449_glider";
        const string HPSTS = "char_163_hpsts";
        const string CUTTABLE = "char_497_ctable";
        const string NCDEER = "char_4019_ncdeer";
        const string THUMPY = "char_4235_thumpy";
        const string SAVAGE = "char_230_savage";
        const string KAFKA = "char_214_kafka";
        const string SHI = "char_308_swire";
        const string BLAZE2 = "char_1040_blaze2";
        const string ITEM_BOND_COIN = "chess_item_1_03_e_a";
        const string C_SHI_COINS = "stardust:shi:coins";
        const string PIANST = "char_4047_pianst";
        const string TEXAS = "char_102_texas";
        const string KALTS2 = "char_1052_kalts2";
        const string MALIST = "char_4054_malist";
        const string PASNGR = "char_472_pasngr";
        const string HAMONI = "char_297_hamoni";
        const string SVASH2 = "char_1045_svash2";
        const string GHOST2 = "char_1023_ghost2";
        const string TOLEDO = "char_393_toledo";
        const string INDIGO = "char_469_indigo";
        const string GYUKI = "char_289_gyuki";
        const string SAGA = "char_362_saga";
        const string KIRARA = "char_478_kirara";
        const string SUZURAN = "char_358_lisa";
        const string FIRWHL = "char_493_firwhl";

        const string C_CUTTER_TOTAL = "stardust:cutter:total";
        const string C_CUTTER_TIMES = "stardust:cutter:times";
        const string C_TEXAS_SOLD = "stardust:texas:sold";
        const string C_FMOUT_SOLD = "stardust:fmout:sold";
        const string FMOUT = "char_109_fmout";

        const string ITEM_DEVICE = "chess_item_stardust_device";
        const string ITEM_SANDBOX_A = "chess_item_stardust_sandboxa_a";
        const string ITEM_SANDBOX_B = "chess_item_stardust_sandboxb_a";
        const string ITEM_DOCTOR = "chess_item_5_04_e";
        const string ITEM_MORPH = "chess_item_6_03_e";
        const string ITEM_GREENCAN = "chess_item_stardust_greencan_a";
        const string ITEM_PINE_TICKET = "chess_item_stardust_pineticket";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double N(object v, double d = 0) => KitShared.Num(v, d);
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        static Dictionary<string, object> BondOf(MatchPlayerState ps, string id)
            => ps?.bonds != null && ps.bonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

        static bool Active(MatchPlayerState ps, string id)
        {
            var b = BondOf(ps, id);
            return b != null && Truthy(G(b, "active"));
        }

        static double TierOf(MatchPlayerState ps, string id) => N(G(BondOf(ps, id), "tier"));

        static double LayersOf(MatchPlayerState ps, string id)
            => ps?.layers != null && ps.layers.TryGetValue(id, out var lv) ? lv : 0;

        /// <summary>在比赛的每个备战钩子上调用；只处理星尘版本存在的盟约。</summary>
        public static void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev = null)
        {
            if (ps == null || hook == null) return;
            switch (hook)
            {
                case "onRoundStart": break;
                case "onPrepStart": RevertPlatnmBattleGrants(ps); PrepStart(ps); Blaze2PrepStart(ps); DeviceInherit(ps); DeerDiscount(ps); PasngrPrepStart(ps); ToledoPrepStart(ps); SuzuranPrepStart(ps); HeyakPrepStart(ps); RobrtaPrepStart(ps); PineTicketPrepStart(ps); FirwhlPrepStart(ps); VulcanPrepStart(ps); break;
                case "onPrepEnd":
                    PrepEnd(ps); JescaPrepEnd(ps); GliderPrepEnd(ps);
                    ClosurPrepEnd(ps); HaloPrepEnd(ps); Halo2PrepEnd(ps); HamoniPrepEnd(ps);
                    SagaPrepEnd(ps); KaltsitPrepEnd(ps); RobrtaPrepEnd(ps); CelloPrepEnd(ps); break;
                case "onSold": Sold(ps); EzhanSold(ps); MioSold(ps); SoldTraits(ps, ev); break;
                case "onGain":
                    NastiGain(ps, ev); WuyouGain(ps, ev);
                    FrostlGain(ps, ev); DolorisGain(ps, ev); ClosurGain(ps, ev); Svash2Gain(ps, ev); Ghost2Gain(ps, ev);
                    Halo2Gain(ps, ev); Swire2Gain(ps, ev); break;
                case "onActiveBonds": KaituoActivate(ps); ColumbiaActivate(ps); break;
                case "onRefresh": TmorisRefresh(ps); AveSpecialRefresh(ps); break;
                case "onBuy": HundunCostDown(ps, ev); ConsumeDiscount(ps, ev); break;
                case "onPrice": ApplyDiscount(ps, ev); break;
                case "onSpend": Halo2Spend(ps, ev); break;
            }
        }

        static bool HasBond(MatchPlayerState ps, string chessId, string bond)
        {
            var rec = ps.gd?.Chess(chessId);
            var list = KitShared.Get(rec, "bonds") as List<object>;
            return list != null && list.Any(x => x is string s && s == bond);
        }

        static string CharOf(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            var rec = ps.gd?.Chess(KitShared.Get(piece, "id") as string);
            return KitShared.Get(rec, "charId") as string;
        }

        static bool IsGolden(MatchPlayerState ps, Dictionary<string, object> piece)
            => Truthy(KitShared.Get(ps.gd?.Chess(KitShared.Get(piece, "id") as string), "isGolden"));

        /// <summary>棋子当前的盟约：自身 + 变形同构体授予 + 棋子级追加（白金），与结算口径一致。</summary>
        static List<string> BondsOfPiece(MatchPlayerState ps, Dictionary<string, object> piece)
            => MatchBondsMeta.PieceBonds(ps.gd, piece, ps.m?.Rules, (ps.m as MatchSession)?.UnionBannedBonds());

        static bool Owns(MatchPlayerState ps, string charId)
            => ps.AllChess().Any(p => CharOf(ps, p) == charId);

        static int BoardDistinct(MatchPlayerState ps, string bond)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in ps.board.Entries)
            {
                var piece = kv.Value;
                if (piece == null) continue;
                var cid = CharOf(ps, piece);
                if (cid != null && HasBond(ps, KitShared.Get(piece, "id") as string, bond)) set.Add(cid);
            }
            return set.Count;
        }

        /// <summary>随机抽一名不超过 maxTier 的干员（可按盟约过滤）。</summary>
        static string RollChess(MatchPlayerState ps, int maxTier, string bond = null)
        {
            var pool = ps.MainPool();
            var rng = MatchBandCommands.RngOf(ps);
            if (pool == null || rng == null) return null;
            var opts = new MatchPool.SharedPool.RollOpts
            {
                maxTier = maxTier,
                filter = (cid, e) => bond == null || HasBond(ps, cid, bond),
                extra = ps.DiyRollEntries(),
            };
            return pool.Roll(rng, opts);
        }

        static void SetCounter(MatchPlayerState ps, string key, double v)
        {
            if (ps.counters != null) ps.counters[key] = v;
        }

        static double GetCounter(MatchPlayerState ps, string key)
            => ps.counters != null && ps.counters.TryGetValue(key, out var v) ? N(v) : 0;

        // =============================================================================================================
        // 开拓大地

        /// <summary>开拓大地：首次激活雷姆必拓的当帧立即发放精锐雷姆必拓干员。</summary>
        static void KaituoActivate(MatchPlayerState ps)
        {
            if (ps.bandId != BAND_KAITUO) return;
            double got = GetCounter(ps, C_KAITUO);
            if (got > 0 || !Active(ps, StardustBonds.RIMBILLITON)) return;
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            string id = RollChess(ps, tier, StardustBonds.RIMBILLITON);
            if (id == null) return;
            id = ps.gd?.GoldenIdOf(id) ?? id;
            ps.AcquireChess(id, "band:kaituo", false, false);
            SetCounter(ps, C_KAITUO, 1);
        }

        /// <summary>哥伦比亚：首次激活获得 1 件源石辅助仪；在场 6 名不同成员时再获得 1 件。</summary>
        static void ColumbiaActivate(MatchPlayerState ps)
        {
            if (!Active(ps, StardustBonds.COLUMBIA)) return;
            if (GetCounter(ps, C_DEVICE_ONE) == 0)
            {
                ps.AcquireItem(ITEM_DEVICE + "_a", "bond:columbiaShip");
                SetCounter(ps, C_DEVICE_ONE, 1);
            }
            if (TierOf(ps, StardustBonds.COLUMBIA) >= 6 && GetCounter(ps, C_DEVICE_SIX) == 0)
            {
                ps.AcquireItem(ITEM_DEVICE + "_a", "bond:columbiaShip");
                SetCounter(ps, C_DEVICE_SIX, 1);
            }
        }

        /// <summary>源石辅助仪：进入休整期时吸收并销毁携带者其余装备（博士投影与变形同构体除外）。
        /// 所有源石辅助仪（普通/进阶）共用玩家级继承池，池内记录被吸收装备的原始 id（含进阶标记）。</summary>
        static void DeviceInherit(MatchPlayerState ps)
        {
            if (ps?.gd == null) return;
            var pool = DevicePool(ps);
            foreach (var piece in ps.AllChess())
            {
                var devices = DevicesOf(ps, piece);
                if (devices.Count == 0) continue;
                var items = KitShared.Get(piece, "items") as List<object>;
                if (items == null || items.Count <= devices.Count) continue;
                var taken = ps.TakeEquippedItems(piece, it =>
                {
                    string key = ps.gd.ItemKey(KitShared.Get(it, "id") as string);
                    return key != ITEM_DEVICE && key != ITEM_DOCTOR && key != ITEM_MORPH;
                });
                if (taken == null || taken.Count == 0) continue;
                foreach (var it in taken) pool.Add(KitShared.Get(it, "id"));
            }
            SyncDeviceMeta(ps, pool);
        }

        /// <summary>玩家级共享继承池：被源石辅助仪吸收的装备 id（可重复，重复即叠加）。</summary>
        public static List<object> PeekDevicePool(MatchPlayerState ps)
            => ps?.counters != null && ps.counters.TryGetValue(C_DEVICE_POOL, out var raw) && raw is List<object> l
                ? l : null;

        public static List<object> DevicePool(MatchPlayerState ps)
        {
            if (ps == null) return new List<object>();
            var existing = PeekDevicePool(ps);
            if (existing != null) return existing;
            var list = new List<object>();
            // 兼容旧对局：若池尚未建立，从已有的棋子/装备 meta 迁移一次
            foreach (var piece in ps.AllChess())
            {
                if (KitShared.Get(piece, "meta") is Dictionary<string, object> pm
                    && pm.TryGetValue(DEVICE_INHERITED_KEY, out var pr) && pr is List<object> pl)
                    foreach (var x in pl) if (!list.Contains(x)) list.Add(x);
                if (KitShared.Get(piece, "items") is List<object> its)
                    foreach (var it in its.OfType<Dictionary<string, object>>())
                        if (KitShared.Get(it, "meta") is Dictionary<string, object> im
                            && im.TryGetValue(DEVICE_INHERITED_KEY, out var ir) && ir is List<object> il)
                            foreach (var x in il) if (!list.Contains(x)) list.Add(x);
            }
            if (ps.counters != null) ps.counters[C_DEVICE_POOL] = list;
            return list;
        }

        public static bool IsDevice(MatchPlayerState ps, string itemId)
            => ps?.gd != null && !string.IsNullOrEmpty(itemId) && ps.gd.ItemKey(itemId) == ITEM_DEVICE;

        static List<Dictionary<string, object>> DevicesOf(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            var outp = new List<Dictionary<string, object>>();
            if (ps?.gd == null || piece == null) return outp;
            foreach (var it in KitShared.Get(piece, "items") as List<object> ?? new List<object>())
                if (it is Dictionary<string, object> d && IsDevice(ps, KitShared.Get(d, "id") as string)) outp.Add(d);
            return outp;
        }

        public static bool PieceHasDevice(MatchPlayerState ps, Dictionary<string, object> piece)
            => DevicesOf(ps, piece).Count > 0;

        static bool GoldenItem(MatchPlayerState ps, Dictionary<string, object> item)
        {
            string id = KitShared.Get(item, "id") as string;
            var rec = ps?.gd?.Item(id);
            return (rec != null && Truthy(G(rec, "isGolden"))) || ContentSupport.IsGoldenId(id);
        }

        static double DeviceRatio(MatchPlayerState ps, Dictionary<string, object> device)
        {
            string id = KitShared.Get(device, "id") as string;
            var rec = ps?.gd?.Item(id);
            var prm = KitShared.Get(rec, "params") as Dictionary<string, object>;
            double per = prm != null && prm.TryGetValue("inherit_ratio_per_layer", out var rv) && N(rv) != 0
                ? N(rv) : (GoldenItem(ps, device) ? 0.01 : 0.005);
            string bond = prm != null && prm.TryGetValue("ratio_bond", out var bv) ? bv as string : null;
            if (string.IsNullOrEmpty(bond)) bond = StardustBonds.COLUMBIA;
            return Math.Max(0, LayersOf(ps, bond) * per);
        }

        /// <summary>某枚棋子所携带源石辅助仪的最高继承比例（多台取最高）。</summary>
        public static double DeviceRatioForPiece(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            double best = 0;
            foreach (var dev in DevicesOf(ps, piece)) best = Math.Max(best, DeviceRatio(ps, dev));
            return best;
        }

        /// <summary>玩家所有源石辅助仪中的最高继承比例（哥伦比亚 6 人共享给未携带辅助仪的干员时使用）。</summary>
        public static double PlayerDeviceRatio(MatchPlayerState ps)
        {
            double best = 0;
            if (ps?.gd == null) return 0;
            foreach (var piece in ps.AllChess())
                foreach (var dev in DevicesOf(ps, piece)) best = Math.Max(best, DeviceRatio(ps, dev));
            return best;
        }

        // =============================================================================================================
        // 白金：战斗开始时获得身前一格干员（普通限卡西米尔）的附加盟约，并计入对应盟约人数。
        // 在开战前把授予写进棋子 bondGrants 并重算玩家盟约（盟约条 / 人数与战斗输入同步），下一休整期开始时撤销。

        const string PLATNM_CHAR = "char_204_platnm";
        const string PLATNM_BATTLE_KEY = "stardust:platnmBattleGrants";

        public static void ApplyPlatnmBattleGrants(MatchPlayerState ps)
        {
            if (ps?.gd == null || ps.board == null || ps.hand == null || ps.temp == null) return;
            bool changed = false;
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
            {
                var piece = e.piece;
                if (piece == null || !Equals(KitShared.Get(piece, "kind"), "chess")) continue;
                string chessId = KitShared.Get(piece, "id") as string;
                var rec = ps.gd.Chess(chessId);
                if (rec == null || !Equals(KitShared.Get(rec, "charId") as string, PLATNM_CHAR)) continue;
                var meta = KitShared.Get(piece, "meta") as Dictionary<string, object>;
                if (meta != null && meta.ContainsKey(PLATNM_BATTLE_KEY)) continue;
                var cell = Dir.FrontOf((int)e.r, (int)e.c, MatchBoard.PieceDir(piece), 1);
                var ally = ps.board.Get(MatchBoard.TileKey(cell.r, cell.c));
                if (ally == null || !Equals(KitShared.Get(ally, "kind"), "chess")) continue;
                var off = (ps.m as MatchSession)?.UnionBannedBonds();
                var allyBonds = MatchBondsMeta.PieceBonds(ps.gd, ally, ps.m?.Rules, off);
                bool golden = ps.gd.IsGolden(chessId);
                if (!golden && !allyBonds.Contains("kazimierzShip")) continue;
                var own = MatchBondsMeta.PieceBonds(ps.gd, piece, ps.m?.Rules, off);
                var grants = allyBonds.Where(id => !own.Contains(id)).Where(id =>
                {
                    var brec = ps.gd.Bond(id);
                    return brec != null && !Truthy(G(brec, "isCore"));
                }).Distinct().ToList();
                if (grants.Count == 0) continue;
                if (!(KitShared.Get(piece, "bondGrants") is List<object> list))
                {
                    list = new List<object>();
                    piece["bondGrants"] = list;
                }
                foreach (var id in grants) if (!list.Contains(id)) list.Add(id);
                if (meta == null)
                {
                    meta = new Dictionary<string, object>(StringComparer.Ordinal);
                    piece["meta"] = meta;
                }
                meta[PLATNM_BATTLE_KEY] = grants.Cast<object>().ToList();
                changed = true;
            }
            if (changed) RecomputeBonds(ps);
        }

        public static void RevertPlatnmBattleGrants(MatchPlayerState ps)
        {
            if (ps?.gd == null || ps.board == null || ps.hand == null || ps.temp == null) return;
            bool changed = false;
            foreach (var piece in ps.AllChess())
            {
                if (!(KitShared.Get(piece, "meta") is Dictionary<string, object> meta)
                    || !meta.TryGetValue(PLATNM_BATTLE_KEY, out var raw)
                    || !(raw is List<object> added)) continue;
                meta.Remove(PLATNM_BATTLE_KEY);
                if (KitShared.Get(piece, "bondGrants") is List<object> list)
                {
                    foreach (var id in added) list.Remove(id);
                    if (list.Count == 0) piece.Remove("bondGrants");
                }
                changed = true;
            }
            if (changed) RecomputeBonds(ps);
        }

        static void RecomputeBonds(MatchPlayerState ps)
        {
            ps.bonds = MatchBondsMeta.ComputeBonds(ps.gd, ps);
            if (ps.m != null) ps.Dirty();
        }

        static void SyncDeviceMeta(MatchPlayerState ps, List<object> pool)
        {
            foreach (var piece in ps.AllChess())
            {
                if (KitShared.Get(piece, "meta") is Dictionary<string, object> pm) pm.Remove(DEVICE_INHERITED_KEY);
                foreach (var it in KitShared.Get(piece, "items") as List<object> ?? new List<object>())
                    if (it is Dictionary<string, object> d
                        && KitShared.Get(d, "meta") is Dictionary<string, object> im) im.Remove(DEVICE_INHERITED_KEY);
            }
            if (pool == null || pool.Count == 0) return;
            foreach (var piece in ps.AllChess())
            {
                var devices = DevicesOf(ps, piece);
                if (devices.Count == 0) continue;
                if (!(KitShared.Get(piece, "meta") is Dictionary<string, object> meta))
                {
                    meta = new Dictionary<string, object>(StringComparer.Ordinal);
                    piece["meta"] = meta;
                }
                meta[DEVICE_INHERITED_KEY] = new List<object>(pool);
                foreach (var dev in devices)
                {
                    if (!(KitShared.Get(dev, "meta") is Dictionary<string, object> dmeta))
                    {
                        dmeta = new Dictionary<string, object>(StringComparer.Ordinal);
                        dev["meta"] = dmeta;
                    }
                    dmeta[DEVICE_INHERITED_KEY] = new List<object>(pool);
                }
            }
        }

        /// <summary>无忧梦呓：出售换取颂乐人偶（每回合首次获得颂乐人偶时，获得 1 位调度中心等级的随机干员）。</summary>
        static void WuyouGain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ps.bandId != BAND_WUYOU) return;
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (!HasBond(ps, KitShared.Get(piece, "id") as string, StardustBonds.AVEMUJICA)) return;
            double round = N(ps.m?.Round ?? 0);
            double used = GetCounter(ps, C_WUYOU_ROUND);
            if (used == round) return;
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            string id = RollChess(ps, tier);
            if (id == null) return;
            SetCounter(ps, C_WUYOU_ROUND, round);
            ps.AcquireChess(id, "band:wuyou", false, false);
        }

        /// <summary>恶斩百业的计数上限：等同于当前调度中心等级（1~6）。</summary>
        public static int EzhanCap(MatchPlayerState ps)
            => (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps?.shop, "level"), 1)));

        /// <summary>恶斩百业当前计数（用于指令解锁判断与进度显示）。</summary>
        public static double EzhanCount(MatchPlayerState ps)
            => Math.Max(0, Math.Floor(GetCounter(ps, C_EZHAN_COUNT)));

        /// <summary>写入恶斩百业计数（不小于 0）。</summary>
        public static void SetEzhanCount(MatchPlayerState ps, double n)
        {
            if (ps?.counters == null) return;
            ps.counters[C_EZHAN_COUNT] = Math.Max(0, Math.Floor(n));
            ps.Dirty();
        }

        /// <summary>恶斩百业（斩业星熊）：每回合首次出售干员时计数 +1，上限 = 当前调度中心等级。</summary>
        static void EzhanSold(MatchPlayerState ps)
        {
            if (ps.bandId != BAND_EZHAN) return;
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_EZHAN_ROUND) == round) return;
            SetCounter(ps, C_EZHAN_ROUND, round);
            double cur = EzhanCount(ps);
            if (cur < EzhanCap(ps)) SetEzhanCount(ps, cur + 1);
        }

        /// <summary>金石冷月（澪）：每出售 3 名干员，随机获得 1 名干员（等阶不高于当前调度中心）。</summary>
        static void MioSold(MatchPlayerState ps)
        {
            if (ps.bandId != BAND_MIO) return;
            int sold = (int)GetCounter(ps, C_MIO_SOLD) + 1;
            SetCounter(ps, C_MIO_SOLD, sold);
            if (sold % 3 != 0) return;
            int lvl = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            string id = RollChess(ps, lvl);
            if (id != null) ps.AcquireChess(id, "band:mio", false, false);
        }

        // =============================================================================================================
        // 逐人特质（备战侧）

        /// <summary>琳琅诗怀雅：获得时获得 1/2 件“盟约之币”。</summary>
        static void Swire2Gain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != SWIRE2) return;
            int n = IsGolden(ps, piece) ? 2 : 1;
            for (int i = 0; i < n; i++) ps.AcquireItem(ITEM_BOND_COIN, "trait:swire2");
        }

        /// <summary>霜叶：获得时使已激活的【雷姆必拓】【灵巧】+2/+4。</summary>
        static void FrostlGain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != FROSTL) return;
            int n = IsGolden(ps, piece) ? 4 : 2;
            ps.AddLayers(StardustBonds.RIMBILLITON, n, true, "trait:frostl");
            ps.AddLayers("skillfulShip", n, true, "trait:frostl");
        }

        /// <summary>三角初华：获得时下一名干员购买价格 -1/-2。</summary>
        static void DolorisGain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != DOLRIS) return;
            AddDiscount(ps, IsGolden(ps, piece) ? 2 : 1);
        }

        /// <summary>九色鹿：进入休整期时下一名干员购买价格 -1/-2（整备区也生效）。</summary>
        static void DeerDiscount(MatchPlayerState ps)
        {
            var deer = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == NCDEER);
            if (deer == null) return;
            AddDiscount(ps, IsGolden(ps, deer) ? 2 : 1);
        }

        static void AddDiscount(MatchPlayerState ps, int amount)
        {
            SetCounter(ps, C_DISCOUNT_USES, GetCounter(ps, C_DISCOUNT_USES) + 1);
            SetCounter(ps, C_DISCOUNT_AMOUNT, Math.Max(GetCounter(ps, C_DISCOUNT_AMOUNT), amount));
        }

        /// <summary>事件里那名干员的棋子 id（onBuy 带 piece，onPrice 只带 id）。</summary>
        static string ChessIdOfEv(Dictionary<string, object> ev)
        {
            if (ev == null) return null;
            if (KitShared.Get(ev, "piece") is Dictionary<string, object> piece
                && KitShared.Get(piece, "id") is string pid && pid.Length > 0) return pid;
            return KitShared.Get(ev, "id") as string;
        }

        static void ApplyDiscount(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            double price = N(KitShared.Get(ev, "price"));
            if (GetCounter(ps, C_DISCOUNT_USES) > 0)
                price = Math.Max(0, price - GetCounter(ps, C_DISCOUNT_AMOUNT));
            // 车尔尼：只对【莱塔尼亚】干员的购买生效
            if (GetCounter(ps, C_BOND_DISC_USES) > 0
                && HasBond(ps, ChessIdOfEv(ev), BOND_DISCOUNT))
                price = Math.Max(0, price - GetCounter(ps, C_BOND_DISC_AMOUNT));
            // 至简：只对【萨尔贡】干员的购买生效
            if (GetCounter(ps, C_SARGON_DISC_USES) > 0
                && HasBond(ps, ChessIdOfEv(ev), "sargonShip"))
                price = Math.Max(0, price - GetCounter(ps, C_SARGON_DISC_AMOUNT));
            ev["price"] = price;
        }

        static void ConsumeDiscount(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            double uses = GetCounter(ps, C_DISCOUNT_USES);
            if (uses > 0)
            {
                uses -= 1;
                SetCounter(ps, C_DISCOUNT_USES, uses);
                if (uses <= 0) SetCounter(ps, C_DISCOUNT_AMOUNT, 0);
            }
            double bondUses = GetCounter(ps, C_BOND_DISC_USES);
            if (bondUses > 0 && HasBond(ps, ChessIdOfEv(ev), BOND_DISCOUNT))
            {
                bondUses -= 1;
                SetCounter(ps, C_BOND_DISC_USES, bondUses);
                if (bondUses <= 0) SetCounter(ps, C_BOND_DISC_AMOUNT, 0);
            }
            double sargonUses = GetCounter(ps, C_SARGON_DISC_USES);
            if (sargonUses > 0 && HasBond(ps, ChessIdOfEv(ev), "sargonShip"))
            {
                sargonUses -= 1;
                SetCounter(ps, C_SARGON_DISC_USES, sargonUses);
                if (sargonUses <= 0) SetCounter(ps, C_SARGON_DISC_AMOUNT, 0);
            }
        }

        /// <summary>可露希尔：本回合每获得过一名干员计数，休整期结束给【投资人】【调度员】+2/+4。</summary>
        static void ClosurGain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_LUX_GAIN_ROUND) != round)
            {
                SetCounter(ps, C_LUX_GAIN_ROUND, round);
                SetCounter(ps, C_LUX_GAIN_COUNT, 0);
            }
            SetCounter(ps, C_LUX_GAIN_COUNT, GetCounter(ps, C_LUX_GAIN_COUNT) + 1);
        }

        static void ClosurPrepEnd(MatchPlayerState ps)
        {
            var rec = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == CLOSUR);
            if (rec == null) return;
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_LUX_GAIN_ROUND) != round) return;
            int gained = (int)GetCounter(ps, C_LUX_GAIN_COUNT);
            if (gained <= 0) return;
            bool elite = IsGolden(ps, rec);
            int n = Math.Min(elite ? 32 : 16, gained * (elite ? 4 : 2));
            ps.AddLayers("investShip", n, true, "trait:closur");
            ps.AddLayers("traderShip", n, true, "trait:closur");
        }

        /// <summary>星源：休整期结束时自身及层数最多的盟约 +2/+4（整备区也生效）。</summary>
        static void HaloPrepEnd(MatchPlayerState ps)
        {
            var rec = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == HALO);
            if (rec == null) return;
            int n = IsGolden(ps, rec) ? 4 : 2;
            if (rec != null)
            {
                var ids = (KitShared.Get(ps.gd.Chess(KitShared.Get(rec, "id") as string), "bonds") as List<object>)
                    ?.OfType<string>().ToList() ?? new List<string>();
                foreach (var id in ids) ps.AddLayers(id, n, true, "trait:halo");
            }
            string top = null; double topL = -1;
            foreach (var kv in ps.bonds)
            {
                if (!Truthy(G(kv.Value, "active"))) continue;
                double l = LayersOf(ps, kv.Key);
                if (l > topL) { topL = l; top = kv.Key; }
            }
            if (top != null) ps.AddLayers(top, n, true, "trait:halo");
        }

        /// <summary>溯光星源：本回合每消耗 3 资金，哥伦比亚与奥术 +2/+4（至多 +18/+36）。</summary>
        static void Halo2Spend(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (!Owns(ps, HALO2)) return;
            double amount = N(KitShared.Get(ev, "amount"));
            if (amount <= 0) return;
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_HALO2_SPEND_ROUND) != round)
            {
                SetCounter(ps, C_HALO2_SPEND_ROUND, round);
                SetCounter(ps, C_HALO2_SPEND, 0);
            }
            SetCounter(ps, C_HALO2_SPEND, GetCounter(ps, C_HALO2_SPEND) + amount);
        }

        /// <summary>溯光星源：本回合每获得过一件装备计数，休整期结束给已激活的【哥伦比亚】+3/+6（至多 12/24）。</summary>
        static void Halo2Gain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (!Owns(ps, HALO2)) return;
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "item")) return;
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_HALO2_ITEM_ROUND) != round)
            {
                SetCounter(ps, C_HALO2_ITEM_ROUND, round);
                SetCounter(ps, C_HALO2_ITEM, 0);
            }
            SetCounter(ps, C_HALO2_ITEM, GetCounter(ps, C_HALO2_ITEM) + 1);
        }

        static void Halo2PrepEnd(MatchPlayerState ps)
        {
            var rec = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == HALO2);
            if (rec == null) return;
            bool elite = IsGolden(ps, rec);
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_HALO2_SPEND_ROUND) == round)
            {
                int steps = (int)Math.Floor(GetCounter(ps, C_HALO2_SPEND) / 3);
                if (steps > 0)
                {
                    int per = elite ? 4 : 2;
                    int cap = elite ? 32 : 16;
                    int add = Math.Min(cap, steps * per);
                    ps.AddLayers(StardustBonds.RHINE, add, true, "trait:halo2");
                    ps.AddLayers("arcaneShip", add, true, "trait:halo2");
                }
            }
            if (GetCounter(ps, C_HALO2_ITEM_ROUND) == round)
            {
                int items = (int)GetCounter(ps, C_HALO2_ITEM);
                if (items > 0)
                {
                    int per = elite ? 6 : 3;
                    int cap = elite ? 24 : 12;
                    int add = Math.Min(cap, items * per);
                    ps.AddLayers(StardustBonds.COLUMBIA, add, true, "trait:halo2");
                }
            }
        }

        /// <summary>涤火杰西卡：场上每有一名携带装备的干员，使已激活的【哥伦比亚】【维多利亚】【坚守】+2/+4。</summary>
        static void JescaPrepEnd(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == JESCA);
            if (piece == null) return;
            int count = 0;
            foreach (var kv in ps.board.Entries)
            {
                var it = KitShared.Get(kv.Value, "items") as List<object>;
                if (it != null && it.Count > 0) count++;
            }
            if (count <= 0) return;
            int n = count * (IsGolden(ps, piece) ? 4 : 2);
            ps.AddLayers(StardustBonds.COLUMBIA, n, true, "trait:jesca");
            ps.AddLayers("victoriaShip", n, true, "trait:jesca");
            ps.AddLayers("steadShip", n, true, "trait:jesca");
        }

        /// <summary>火神：进入休整期时，身后一格干员每携带 1 件装备，使其已激活的盟约层数 +2/+4。</summary>
        static void VulcanPrepStart(MatchPlayerState ps)
        {
            if (ps?.board == null) return;
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == HPSTS && OnBoard(ps, p));
            if (piece == null) return;
            VulcanEffect(ps, piece, piece);
        }

        static void VulcanEffect(MatchPlayerState ps, Dictionary<string, object> piece, Dictionary<string, object> self)
        {
            if (ps?.board == null || piece == null || self == null) return;
            Dictionary<string, object> other = null;
            foreach (var kv in ps.board.Entries)
            {
                if (!ReferenceEquals(kv.Value, self)) continue;
                MatchBoard.ParseKey(kv.Key, out var r, out var c);
                var behind = Dir.FrontOf((int)r, (int)c, MatchBoard.PieceDir(self), -1);
                other = ps.board.Get(MatchBoard.TileKey(behind.r, behind.c));
                break;
            }
            if (other == null || ReferenceEquals(other, self) || !Equals(KitShared.Get(other, "kind"), "chess")) return;
            int items = (KitShared.Get(other, "items") as List<object>)?.Count ?? 0;
            if (items <= 0) return;
            int n = items * (IsGolden(ps, piece) ? 4 : 2);
            foreach (var b in BondsOfPiece(ps, other))
                if (Active(ps, b)) ps.AddLayers(b, n, true, "trait:vulcan");
        }

        /// <summary>蜜莓：休整期结束时场上每有 1 名不同【雷姆必拓】干员，自身已激活盟约 +3/+4（至多 12/24）。</summary>
        static void GliderPrepEnd(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == GLIDER);
            if (piece == null) return;
            int distinct = BoardDistinct(ps, StardustBonds.RIMBILLITON);
            if (distinct <= 0) return;
            bool elite = IsGolden(ps, piece);
            int add = Math.Min(elite ? 24 : 12, distinct * (elite ? 4 : 3));
            var ids = (KitShared.Get(ps.gd.Chess(KitShared.Get(piece, "id") as string), "bonds") as List<object>)
                ?.OfType<string>().ToList() ?? new List<string>();
            foreach (var id in ids) ps.AddLayers(id, add, true, "trait:glider");
        }

        /// <summary>八幡海铃：每次刷新使自身已激活盟约 +2/+4（每回合至多 4/8）。</summary>
        static void TmorisRefresh(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == TMORIS);
            if (piece == null) return;
            bool elite = IsGolden(ps, piece);
            double round = N(ps.m?.Round ?? 0);
            if (GetCounter(ps, C_TMORIS_ROUND) != round)
            {
                SetCounter(ps, C_TMORIS_ROUND, round);
                SetCounter(ps, C_TMORIS_GAIN, 0);
            }
            int cap = elite ? 8 : 4;
            int got = (int)GetCounter(ps, C_TMORIS_GAIN);
            if (got >= cap) return;
            int add = Math.Min(elite ? 4 : 2, cap - got);
            var ids = (KitShared.Get(ps.gd.Chess(KitShared.Get(piece, "id") as string), "bonds") as List<object>)
                ?.OfType<string>().ToList() ?? new List<string>();
            int applied = 0;
            foreach (var id in ids)
            {
                if (Truthy(G(BondOf(ps, id), "active"))) applied = Math.Max(applied, (int)add);
            }
            if (applied <= 0) return;
            foreach (var id in ids) ps.AddLayers(id, add, true, "trait:tmoris");
            SetCounter(ps, C_TMORIS_GAIN, got + applied);
        }

        /// <summary>祐天寺若麦：售出时下次刷新至少出现 1/2 名颂乐人偶；暴行的保证刷新也在此结算。</summary>
        static void AveSpecialRefresh(MatchPlayerState ps)
        {
            int n = (int)GetCounter(ps, C_AVE_SPECIAL);
            if (n > 0)
            {
                SetCounter(ps, C_AVE_SPECIAL, 0);
                ReplaceSlots(ps, n, StardustBonds.AVEMUJICA);
            }
            int savage = (int)GetCounter(ps, "stardust:savageRefresh");
            if (savage > 0)
            {
                SetCounter(ps, "stardust:savageRefresh", 0);
                ReplaceSlots(ps, savage, StardustBonds.RIMBILLITON);
            }
        }

        static void ReplaceSlots(MatchPlayerState ps, int n, string bond)
        {
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            var slots = KitShared.Get(ps.shop, "slots") as List<object>;
            if (slots == null) return;
            for (int i = 0; i < slots.Count && n > 0; i++)
            {
                string id = RollChess(ps, tier, bond);
                if (id == null) break;
                slots[i] = KitShared.M("kind", "chess", "id", id, "basePrice", ps.gd.ChessPrice(id),
                    "frozen", false, "sold", false);
                n--;
            }
        }

        /// <summary>售出时类特质（也供「蕈菇幻觉」直接触发）。</summary>
        public static void TriggerSoldTraits(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (ps == null || piece == null) return;
            string charId = CharOf(ps, piece);
            bool elite = IsGolden(ps, piece);
            if (charId == CUTTABLE)
            {
                double sold = GetCounter(ps, C_CTABLE_SOLD);
                SetCounter(ps, C_CTABLE_SOLD, sold + 1);
                ps.AddLayers("traderShip", sold <= 0 ? 4 : 8, true, "trait:ctable");
            }
            else if (charId == TEXAS)
            {
                // 德克萨斯：售出时【调度员】+4，触发 1 次后升级为 +8（与晓歌同一套规则）。
                double sold = GetCounter(ps, C_TEXAS_SOLD);
                SetCounter(ps, C_TEXAS_SOLD, sold + 1);
                ps.AddLayers("traderShip", sold <= 0 ? 4 : 8, true, "trait:texas");
            }
            else if (charId == FMOUT)
            {
                // 远山：售出时【调度员】+2（每触发 2 次升级一次，每次升级 +2，至多 +8）。
                double sold = GetCounter(ps, C_FMOUT_SOLD);
                SetCounter(ps, C_FMOUT_SOLD, sold + 1);
                double add = Math.Min(8, 2 + 2 * Math.Floor(sold / 2));
                ps.AddLayers("traderShip", add, true, "trait:fmout");
            }
            else if (charId == AMORIS)
            {
                SetCounter(ps, C_AVE_SPECIAL, GetCounter(ps, C_AVE_SPECIAL) + (elite ? 2 : 1));
            }
            else if (charId == SAVAGE)
            {
                // 暴行：售出时已激活盟约 +5/+10，获得雷姆必拓罐头，极小概率（3.25%）博士投影。
                int n = elite ? 10 : 5;
                foreach (var kv in ps.bonds)
                    if (kv.Value is Dictionary<string, object> bs && Truthy(G(bs, "active")))
                        ps.AddLayers(kv.Key, n, true, "trait:savage");
                ps.AcquireItem(ITEM_GREENCAN, "trait:savage");
                var rng = MatchBandCommands.RngOf(ps);
                if (rng != null && rng.Next() < 0.0325) ps.AcquireItem(ITEM_DOCTOR + "_a", "trait:savage");
            }
            else if (charId == KAFKA)
            {
                // 卡夫卡：售出时自身所属盟约 +6/+12（无需激活）。
                int n = elite ? 12 : 6;
                foreach (var b in BondsOfPiece(ps, piece))
                    ps.AddLayers(b, n, false, "trait:kafka");
            }
            else if (charId == SHI)
            {
                // 诗怀雅：售出时获得一枚“盟约之币”（触发3次后升级，至多获得三枚）。
                double got = GetCounter(ps, C_SHI_COINS);
                if (got >= 3) return;
                ps.AcquireItem(ITEM_BOND_COIN, "trait:shi");
                SetCounter(ps, C_SHI_COINS, got + 1);
            }
            else if (charId == PIANST)
            {
                // 车尔尼：售出时下一名（精锐下两名）【莱塔尼亚】干员购买价格 -2。
                SetCounter(ps, C_BOND_DISC_USES, GetCounter(ps, C_BOND_DISC_USES) + (elite ? 2 : 1));
                SetCounter(ps, C_BOND_DISC_AMOUNT, 2);
            }
            else if (charId == MALIST)
            {
                // 至简：售出时下一名购买的【萨尔贡】干员价格 -1（触发2次后升级，至多 -3）。
                double times = GetCounter(ps, C_MALIST_TIMES);
                SetCounter(ps, C_MALIST_TIMES, times + 1);
                double amount = Math.Min(3, 1 + Math.Floor(times / 2));
                SetCounter(ps, C_SARGON_DISC_USES, GetCounter(ps, C_SARGON_DISC_USES) + 1);
                SetCounter(ps, C_SARGON_DISC_AMOUNT, Math.Max(GetCounter(ps, C_SARGON_DISC_AMOUNT), amount));
            }
            else if (charId == INDIGO)
            {
                // 深靛：售出时获得 1/2 次免费刷新；伊比利亚达到 50 层时翻倍（2/4）。
                int n = elite ? 2 : 1;
                if (LayersOf(ps, "iberiaShip") >= 50) n *= 2;
                if (ps.shop != null)
                    ps.shop["freeRefreshes"] = N(G(ps.shop, "freeRefreshes")) + n;
            }
            else if (charId == FANG2)
            {
                // 历阵锐枪芬：售出时获得 1 次免费刷新（触发2次后升级，至多获得3次）。
                double fired = GetCounter(ps, "stardust:fang2:fired");
                SetCounter(ps, "stardust:fang2:fired", fired + 1);
                int give = (int)Math.Min(3, 1 + Math.Floor(fired / 2));
                if (ps.shop != null)
                    ps.shop["freeRefreshes"] = N(G(ps.shop, "freeRefreshes")) + give;
            }
            else if (charId == GYUKI)
            {
                // 缠丸：售出时与调度中心中随机一名干员交换（每回合仅一次；精锐优先交换【东】盟约干员）。
                double round = N(ps.m?.Round ?? 0);
                if (GetCounter(ps, C_GYUKI_ROUND) == round) return;
                var slots = KitShared.Get(ps.shop, "slots") as List<object>;
                if (slots == null) return;
                var cand = new List<Dictionary<string, object>>();
                foreach (var raw in slots)
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null || !Equals(G(s, "kind"), "chess")) continue;
                    if (Truthy(G(s, "sold"))) continue;
                    var sid = G(s, "id") as string;
                    if (string.IsNullOrEmpty(sid) || ps.gd?.Chess(sid) == null) continue;
                    cand.Add(s);
                }
                if (cand.Count == 0) return;
                if (elite)
                {
                    var east = cand.Where(s => HasBond(ps, G(s, "id") as string, StardustBonds.HIGASHI)).ToList();
                    if (east.Count > 0) cand = east;
                }
                var rng = MatchBandCommands.RngOf(ps);
                if (rng == null) return;
                var pick = rng.Pick(cand);
                if (pick == null) return;
                string shopId = G(pick, "id") as string;
                string myId = G(piece, "id") as string;
                pick["id"] = myId;
                pick["basePrice"] = ps.gd.ChessPrice(myId);
                pick["frozen"] = false;
                pick["sold"] = false;
                SetCounter(ps, C_GYUKI_ROUND, round);
                ps.AcquireChess(shopId, "trait:gyuki");
                ps.Dirty();
            }
            else if (charId == KIRARA)
            {
                // 绮良：售出时获得随机一件（精锐为所有）当前调度中心出现的装备。
                var slots = KitShared.Get(ps.shop, "slots") as List<object>;
                if (slots == null) return;
                var items = new List<Dictionary<string, object>>();
                foreach (var raw in slots)
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null || !Equals(G(s, "kind"), "item")) continue;
                    if (Truthy(G(s, "sold"))) continue;
                    var sid = G(s, "id") as string;
                    if (string.IsNullOrEmpty(sid) || ps.gd?.Item(sid) == null) continue;
                    items.Add(s);
                }
                if (items.Count == 0) return;
                if (!elite)
                {
                    var rng = MatchBandCommands.RngOf(ps);
                    if (rng == null) return;
                    var pick = rng.Pick(items);
                    if (pick != null) items = new List<Dictionary<string, object>> { pick };
                }
                foreach (var s in items)
                {
                    string iid = G(s, "id") as string;
                    var got = ps.AcquireItem(iid, "trait:kirara", false, false, false, true, true);
                    if (got != null) s["sold"] = true;
                }
                ps.Dirty();
            }
            else if (charId == THUMPY)
            {
                // 珊比：售出时随机获得一名场上的【雷姆必拓】干员（不高于调度中心等级、不能是自身）；
                // 精锐获得一名“开拓心”干员（棋盘上最后一名【雷姆必拓】干员，即战斗中的开拓心持有者）。
                int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
                string pick = null;
                if (elite && ps.board != null)
                {
                    Dictionary<string, object> holder = null;
                    foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                    {
                        var p = e.piece;
                        if (p == null || !Equals(KitShared.Get(p, "kind"), "chess")) continue;
                        if (BondsOfPiece(ps, p).Contains(StardustBonds.RIMBILLITON)) holder = p;
                    }
                    if (holder != null)
                    {
                        string hid = KitShared.Get(holder, "id") as string;
                        string baseId = ps.gd.BaseIdOf(hid);
                        if (baseId != null && ps.gd.Chess(baseId) != null) pick = baseId;
                    }
                }
                if (pick == null && ps.board != null)
                {
                    var cands = new List<string>();
                    foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
                    {
                        var p = e.piece;
                        if (p == null || !Equals(KitShared.Get(p, "kind"), "chess")) continue;
                        if (CharOf(ps, p) == THUMPY) continue;
                        if (!BondsOfPiece(ps, p).Contains(StardustBonds.RIMBILLITON)) continue;
                        string pid = KitShared.Get(p, "id") as string;
                        var rec = ps.gd.Chess(pid);
                        if (rec == null) continue;
                        int ptier = (int)Math.Max(1, N(KitShared.Get(rec, "tier"), 1));
                        if (ptier > tier) continue;
                        string baseId = ps.gd.BaseIdOf(pid);
                        if (baseId != null && ps.gd.Chess(baseId) != null && !cands.Contains(baseId)) cands.Add(baseId);
                    }
                    if (cands.Count > 0)
                    {
                        var rng = MatchBandCommands.RngOf(ps);
                        pick = rng != null ? rng.Pick(cands) : cands[0];
                    }
                }
                if (pick != null) ps.AcquireChess(pick, "trait:thumpy");
            }
        }

        /// <summary>嵯峨：休整期结束时本回合每售出一名干员，已激活的【东】【迅捷】+3/+6（每回合至多 12/24）。</summary>
        static void SagaPrepEnd(MatchPlayerState ps)
        {
            if (ps == null) return;
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == SAGA && IsGolden(ps, p))
                ?? ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == SAGA);
            if (piece == null) return;
            double sold = 0;
            if (ps.roundStats != null && ps.roundStats.TryGetValue("sells", out var sv)) sold = N(sv);
            if (sold <= 0) return;
            bool elite = IsGolden(ps, piece);
            int n = elite ? 6 : 3;
            int cap = elite ? 24 : 12;
            int add = (int)Math.Min(cap, sold * n);
            if (add <= 0) return;
            foreach (var bondId in new[] { StardustBonds.HIGASHI, "swiftShip" })
            {
                if (!Active(ps, bondId)) continue;
                ps.AddLayers(bondId, add, true, "trait:saga");
            }
        }

        /// <summary>德·托莱多：进入休整期时身前一格干员售出价格 +1/+2（同一干员累计至多 +3/+6）。</summary>
        static void ToledoPrepStart(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == TOLEDO);
            if (piece == null) return;
            ToledoEffect(ps, piece, piece);
        }

        static void ToledoEffect(MatchPlayerState ps, Dictionary<string, object> piece, Dictionary<string, object> self)
        {
            if (ps?.board == null || piece == null || self == null) return;
            bool elite = IsGolden(ps, piece);
            int add = elite ? 2 : 1;
            int cap = elite ? 6 : 3;
            foreach (var kv in ps.board.Entries)
            {
                if (!ReferenceEquals(kv.Value, self)) continue;
                MatchBoard.ParseKey(kv.Key, out var r, out var c);
                var cell = Dir.FrontOf((int)r, (int)c, MatchBoard.PieceDir(self), 1);
                var front = ps.board.Get(MatchBoard.TileKey(cell.r, cell.c));
                if (front == null || ReferenceEquals(front, self)) return;
                double uid = KitShared.Num(KitShared.Get(front, "uid"), double.NaN);
                if (double.IsNaN(uid)) return;
                string key = "stardust:toledo:" + Str(uid);
                double used = GetCounter(ps, key);
                int room = cap - (int)used;
                if (room <= 0) return;
                int gain = Math.Min(add, room);
                if (gain <= 0) return;
                var meta = KitShared.Get(front, "meta") as Dictionary<string, object>;
                if (meta == null)
                {
                    meta = new Dictionary<string, object>(StringComparer.Ordinal);
                    front["meta"] = meta;
                }
                double cur = meta.TryGetValue("sellPrice", out var sv) && !double.IsNaN(N(sv, double.NaN))
                    ? N(sv) : ps.gd.SellPrice(KitShared.Get(front, "id") as string);
                double bonus = meta.TryGetValue("sellBonus", out var sb) ? N(sb) : 0;
                meta["sellPrice"] = cur + gain;
                meta["sellBonus"] = bonus + gain;
                SetCounter(ps, key, used + gain);
                return;
            }
        }

        /// <summary>塑心：休整期结束时使已激活的联合盟约层数 +10/+20。</summary>
        static void CelloPrepEnd(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == CELLO && IsGolden(ps, p))
                ?? ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == CELLO);
            if (piece == null) return;
            int n = IsGolden(ps, piece) ? 20 : 10;
            ps.AddLayers("unionShip", n, true, "trait:cello");
        }

        /// <summary>凯尔希·思衡托：休整期结束时复制整备区最左侧一名干员的“进入休整期时”类特质并触发一次（精锐在整备区也生效）。</summary>
        static void KaltsitPrepEnd(MatchPlayerState ps)
        {
            if (ps == null) return;
            var kaltsit = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == KALTS2 && IsGolden(ps, p))
                ?? ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == KALTS2);
            if (kaltsit == null) return;
            bool elite = IsGolden(ps, kaltsit);
            if (!elite && !OnBoard(ps, kaltsit)) return;
            Dictionary<string, object> target = null;
            foreach (var p in ps.hand ?? new List<Dictionary<string, object>>())
            {
                if (p != null && Equals(KitShared.Get(p, "kind"), "chess")) { target = p; break; }
            }
            if (target == null || ReferenceEquals(target, kaltsit)) return;
            if (CharOf(ps, target) == KALTS2) return;
            // 数据特质：以凯尔希为自身触发一次目标干员的“进入休整期时” garrison
            (ps.m as MatchSession)?.TriggerGarrisons(ps, target, "SERVER_PREP_START", KitShared.M("asPiece", kaltsit));
            // 代码特质：按目标干员的品质（普通/精锐）以凯尔希为自身触发一次
            TriggerPrepStartTrait(ps, target, kaltsit);
        }

        /// <summary>以 self 为自身触发一枚棋子代码实现的“进入休整期时”特质。</summary>
        static void TriggerPrepStartTrait(MatchPlayerState ps, Dictionary<string, object> piece, Dictionary<string, object> self)
        {
            if (ps == null || piece == null || self == null) return;
            switch (CharOf(ps, piece))
            {
                case BLAZE2: Blaze2Effect(ps, piece); break;
                case PASNGR: PasngrEffect(ps, piece); break;
                case TOLEDO: ToledoEffect(ps, piece, self); break;
                case SUZURAN: SuzuranEffect(ps, piece, self); break;
                case FIRWHL: FirwhlEffect(ps, piece); break;
                case HPSTS: VulcanEffect(ps, piece, self); break;
            }
        }

        /// <summary>铃兰：进入休整期时触发身前一格（精锐为身前两格）其他干员的“获得时”与“售出时”类效果。</summary>
        static void SuzuranPrepStart(MatchPlayerState ps)
        {
            if (ps?.board == null) return;
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == SUZURAN && IsGolden(ps, p))
                ?? ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == SUZURAN);
            if (piece == null) return;
            SuzuranEffect(ps, piece, piece);
        }

        static void SuzuranEffect(MatchPlayerState ps, Dictionary<string, object> piece, Dictionary<string, object> self)
        {
            if (ps?.board == null || piece == null || self == null) return;
            int range = IsGolden(ps, piece) ? 2 : 1;
            foreach (var kv in ps.board.Entries)
            {
                if (!ReferenceEquals(kv.Value, self)) continue;
                MatchBoard.ParseKey(kv.Key, out var r, out var c);
                for (int k = 1; k <= range; k++)
                {
                    var cell = Dir.FrontOf((int)r, (int)c, MatchBoard.PieceDir(self), k);
                    var other = ps.board.Get(MatchBoard.TileKey(cell.r, cell.c));
                    if (other == null || ReferenceEquals(other, self)) continue;
                    if (!Equals(KitShared.Get(other, "kind"), "chess")) continue;
                    // 代码实现的特质：数据 garrison 的那部分由 SERVER_TRIGGER_ANOTHER / SERVER_TRIGGER_FRONT_COUNT 触发
                    TriggerGainTrait(ps, other);
                    TriggerSoldTraits(ps, other);
                }
                break;
            }
        }

        /// <summary>触发一枚棋子代码实现的“获得时”特质（按 charId 分派，避免波及其他干员 / 盟约 / 指令）。</summary>
        static void TriggerGainTrait(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (piece == null || !Equals(KitShared.Get(piece, "kind"), "chess")) return;
            var ev = KitShared.M("piece", piece, "kind", "chess", "source", "trait:suzuran");
            switch (CharOf(ps, piece))
            {
                case NASTI: NastiGain(ps, ev); break;
                case FROSTL: FrostlGain(ps, ev); break;
                case DOLRIS: DolorisGain(ps, ev); break;
                case CLOSUR: ClosurGain(ps, ev); break;
                case SVASH2: Svash2Gain(ps, ev); break;
                case GHOST2: Ghost2Gain(ps, ev); break;
            }
        }

        /// <summary>混沌本质：每次购买【哥伦比亚】干员，指令消耗资金 -1。</summary>
        static void HundunCostDown(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ps.bandId != BAND_HUNDUN) return;
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (!HasBond(ps, KitShared.Get(piece, "id") as string, StardustBonds.COLUMBIA)) return;
            var recs = ps.command?.records;
            if (recs == null || !recs.TryGetValue("aceffect_stardust_hundun_use", out var st) || st == null) return;
            st.currentCost = Math.Max(0, st.currentCost - 1);
        }

        // =============================================================================================================
        // 获得 / 休整期钩子

        /// <summary>娜斯提：获得时获得 1 件阶级等于调度中心的随机装备（精锐为进阶装备）。</summary>
        static void NastiGain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != NASTI) return;
            var pool = ps.MainPool();
            var rng = MatchBandCommands.RngOf(ps);
            if (pool == null || rng == null) return;
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            string id = pool.RollItem(rng, tier);
            if (id == null) return;
            if (IsGolden(ps, piece)) id = ps.gd?.GoldenIdOf(id) ?? id;
            ps.AcquireItem(id, "trait:nasti");
        }

        /// <summary>随机获得一件指定阶级的装备（从该阶级起向下回退，取首个有货的阶级）。</summary>
        static string RollItemTier(MatchPlayerState ps, int tier)
        {
            var rng = MatchBandCommands.RngOf(ps);
            if (ps?.gd == null || rng == null) return null;
            for (int t = Math.Min(6, Math.Max(1, tier)); t >= 1; t--)
            {
                var list = ps.gd.ShopItemsByTier(t);
                if (list != null && list.Count > 0)
                    return list[(int)Math.Floor(rng.Next() * list.Count)];
            }
            return null;
        }

        /// <summary>霍尔海雅：进入休整期时获得 1/2 件与自身携带装备最高阶级相同的装备。</summary>
        static void HeyakPrepStart(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == HEYAK);
            if (piece == null) return;
            var items = KitShared.Get(piece, "items") as List<object>;
            if (items == null || items.Count == 0) return;
            int maxTier = 0;
            foreach (var raw in items)
            {
                string iid = raw as string ?? (raw is Dictionary<string, object> it ? G(it, "id") as string : null);
                var rec = ps.gd?.Item(iid);
                int t = (int)Math.Max(0, N(KitShared.Get(rec, "tier"), 0));
                if (t > maxTier) maxTier = t;
            }
            if (maxTier <= 0) return;
            int n = IsGolden(ps, piece) ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                string id = RollItemTier(ps, maxTier);
                if (id == null) break;
                ps.AcquireItem(id, "trait:heyak");
            }
        }

        /// <summary>罗比菈塔所在行（棋盘上的棋子）；不在场返回 null。</summary>
        static List<Dictionary<string, object>> RobrtaRow(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (ps?.board == null || piece == null) return null;
            int row = -1;
            foreach (var kv in ps.board.Entries)
            {
                if (!ReferenceEquals(kv.Value, piece)) continue;
                MatchBoard.ParseKey(kv.Key, out var r, out var c);
                row = (int)r;
                break;
            }
            if (row < 0) return null;
            var outp = new List<Dictionary<string, object>>();
            foreach (var kv in ps.board.Entries)
            {
                if (!(kv.Value is Dictionary<string, object> p) || !Equals(KitShared.Get(p, "kind"), "chess")) continue;
                MatchBoard.ParseKey(kv.Key, out var r, out var c);
                if ((int)r == row) outp.Add(p);
            }
            return outp;
        }

        /// <summary>罗比菈塔：休整期结束时同一行每有 1 名干员，使同一行干员已激活的盟约层数 +1/+2。</summary>
        static void RobrtaPrepEnd(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == ROBRTA);
            if (piece == null) return;
            var rowOps = RobrtaRow(ps, piece);
            if (rowOps == null || rowOps.Count == 0) return;
            int add = rowOps.Count * (IsGolden(ps, piece) ? 2 : 1);
            foreach (var op in rowOps)
                foreach (var kv in ps.bonds)
                {
                    if (kv.Value is Dictionary<string, object> st && Truthy(G(st, "active")))
                        ps.AddLayers(kv.Key, add, true, "trait:robrta");
                }
        }

        /// <summary>红松林竞技票券：装备者携带时，进入休整期时获得一名【红松林】干员（不高于调度中心等级）。</summary>
        static void PineTicketPrepStart(MatchPlayerState ps)
        {
            if (ps?.gd == null) return;
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            foreach (var piece in ps.AllChess())
            {
                var items = KitShared.Get(piece, "items") as List<object>;
                if (items == null) continue;
                bool has = items.OfType<Dictionary<string, object>>().Any(it =>
                    ps.gd.ItemKey(KitShared.Get(it, "id") as string) == ITEM_PINE_TICKET);
                if (!has) continue;
                string id = RollChess(ps, tier, StardustBonds.PINE);
                if (id != null) ps.AcquireChess(id, "item:pineticket", false, false);
            }
        }

        /// <summary>罗比菈塔：进入休整期时随机获得一件阶级等同于同一行干员数量的装备（普通不高于调度中心等级）。</summary>
        static void RobrtaPrepStart(MatchPlayerState ps)
        {
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == ROBRTA);
            if (piece == null) return;
            var rowOps = RobrtaRow(ps, piece);
            if (rowOps == null || rowOps.Count == 0) return;
            int tier = Math.Min(6, rowOps.Count);
            if (!IsGolden(ps, piece))
                tier = Math.Min(tier, (int)Math.Max(1, N(KitShared.Get(ps.shop, "level"), 1)));
            string id = RollItemTier(ps, tier);
            if (id != null) ps.AcquireItem(id, "trait:robrta");
        }

        static bool OnBoard(MatchPlayerState ps, Dictionary<string, object> piece)
            => ps?.board != null && piece != null && ps.board.Entries.Any(kv => ReferenceEquals(kv.Value, piece));

        /// <summary>烛煌：进入休整期时按炎/维多利亚层数高低随机获得炎干员或装备（1/2 个）。</summary>
        static void Blaze2PrepStart(MatchPlayerState ps)
        {
            if (ps == null) return;
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == BLAZE2);
            if (piece == null || !OnBoard(ps, piece)) return;
            Blaze2Effect(ps, piece);
        }

        static void Blaze2Effect(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (ps == null || piece == null) return;
            double yan = LayersOf(ps, "yanShip"), vic = LayersOf(ps, "victoriaShip");
            int n = IsGolden(ps, piece) ? 2 : 1;
            int tier = (int)Math.Max(1, Math.Min(6, N(KitShared.Get(ps.shop, "level"), 1)));
            if (Active(ps, "yanShip") && yan > vic)
            {
                for (int i = 0; i < n; i++)
                {
                    string id = RollChess(ps, tier, "yanShip");
                    if (id == null) break;
                    ps.AcquireChess(id, "trait:blaze2", false, false);
                }
            }
            else if (Active(ps, "victoriaShip") && vic > yan)
            {
                var pool = ps.MainPool();
                var rng = MatchBandCommands.RngOf(ps);
                if (pool == null || rng == null) return;
                for (int i = 0; i < n; i++)
                {
                    string id = pool.RollItem(rng, tier);
                    if (id == null) break;
                    ps.AcquireItem(id, "trait:blaze2");
                }
            }
        }

        /// <summary>归溟幽灵鲨：获得时获得一次特殊刷新，下次刷新至少出现 1/2 名【深海猎人】或【阿戈尔】干员。</summary>
        static void Ghost2Gain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != GHOST2) return;
            if (ps.shop == null) return;
            int n = IsGolden(ps, piece) ? 2 : 1;
            if (!(KitShared.Get(ps.shop, "bondRefresh") is List<object> list))
            {
                list = new List<object>();
                ps.shop["bondRefresh"] = list;
            }
            list.Add(KitShared.M("bond", "deepseaShip,egirShip", "count", (double)n));
            ps.Dirty();
        }

        /// <summary>凛御银灰：获得时获得一次特殊刷新，下次刷新至少出现 1/2 名已激活且人数最多盟约的干员。</summary>
        static void Svash2Gain(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null || !Equals(KitShared.Get(ev, "kind"), "chess")) return;
            if (!(KitShared.Get(ev, "piece") is Dictionary<string, object> piece)) return;
            if (CharOf(ps, piece) != SVASH2) return;
            if (ps.bonds == null || ps.shop == null) return;
            int n = IsGolden(ps, piece) ? 2 : 1;
            double best = 0;
            var bestBonds = new List<string>();
            foreach (var kv in ps.bonds)
            {
                var rec = kv.Value as Dictionary<string, object>;
                if (rec == null || !Truthy(G(rec, "active"))) continue;
                double c = N(G(rec, "count"));
                if (c > best) { best = c; bestBonds.Clear(); bestBonds.Add(kv.Key); }
                else if (c == best && c > 0) bestBonds.Add(kv.Key);
            }
            if (bestBonds.Count == 0) return;
            string bond = bestBonds[0];
            if (bestBonds.Count > 1)
            {
                var rng = MatchBandCommands.RngOf(ps);
                if (rng != null) bond = rng.Pick(bestBonds);
            }
            if (string.IsNullOrEmpty(bond)) return;
            if (!(KitShared.Get(ps.shop, "bondRefresh") is List<object> list))
            {
                list = new List<object>();
                ps.shop["bondRefresh"] = list;
            }
            list.Add(KitShared.M("bond", bond, "count", (double)n));
            ps.Dirty();
        }

        /// <summary>和弦：休整期结束时整备区最左侧干员已激活的盟约 +3/+6（此干员在整备区也生效）。</summary>
        static void HamoniPrepEnd(MatchPlayerState ps)
        {
            if (ps == null) return;
            var holder = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == HAMONI);
            if (holder == null) return;
            Dictionary<string, object> leftmost = null;
            foreach (var p in ps.hand ?? new List<Dictionary<string, object>>())
            {
                if (p != null && Equals(KitShared.Get(p, "kind"), "chess")) { leftmost = p; break; }
            }
            if (leftmost == null) return;
            int n = IsGolden(ps, holder) ? 6 : 3;
            foreach (var b in BondsOfPiece(ps, leftmost))
                if (Active(ps, b)) ps.AddLayers(b, n, true, "trait:hamoni");
        }

        /// <summary>异客：进入休整期时在场【萨尔贡】干员已激活的盟约层数 +3/+6（同一盟约至多叠加 15/30）。</summary>
        static void PasngrPrepStart(MatchPlayerState ps)
        {
            if (ps?.board == null) return;
            var holder = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == PASNGR && OnBoard(ps, p));
            if (holder == null) return;
            PasngrEffect(ps, holder);
        }

        static void PasngrEffect(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (ps?.board == null || piece == null) return;
            bool elite = IsGolden(ps, piece);
            int n = elite ? 6 : 3;
            int cap = elite ? 30 : 15;
            var addByBond = new Dictionary<string, int>(StringComparer.Ordinal);
            var seen = new HashSet<double>();
            foreach (var kv in ps.board.Entries)
            {
                var p = kv.Value;
                if (p == null) continue;
                double uid = KitShared.Num(KitShared.Get(p, "uid"), double.NaN);
                if (!double.IsNaN(uid) && !seen.Add(uid)) continue;
                var bonds = BondsOfPiece(ps, p);
                if (!bonds.Contains("sargonShip")) continue;
                foreach (var b in bonds)
                {
                    if (!Active(ps, b)) continue;
                    addByBond.TryGetValue(b, out var cur);
                    addByBond[b] = Math.Min(cap, cur + n);
                }
            }
            foreach (var kv in addByBond)
                if (kv.Value > 0) ps.AddLayers(kv.Key, kv.Value, true, "trait:pasngr");
        }

        /// <summary>火哨：进入休整期时，已激活且层数最高的核心盟约与附加盟约层数 +2/+4（此干员在整备区也生效）。</summary>
        static void FirwhlPrepStart(MatchPlayerState ps)
        {
            if (ps?.gd == null) return;
            var piece = ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == FIRWHL && IsGolden(ps, p))
                ?? ps.AllChess().FirstOrDefault(p => CharOf(ps, p) == FIRWHL);
            if (piece == null) return;
            FirwhlEffect(ps, piece);
        }

        static void FirwhlEffect(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (ps?.gd == null || ps.bonds == null || piece == null) return;
            int n = IsGolden(ps, piece) ? 4 : 2;
            string core = null, extra = null;
            double coreL = -1, extraL = -1;
            foreach (var id in ps.gd.BondIds)
            {
                if (!Active(ps, id)) continue;
                double l = LayersOf(ps, id);
                var rec = ps.gd.Bond(id);
                bool isCore = rec != null && Truthy(G(rec, "isCore"));
                if (isCore)
                {
                    if (l > coreL) { coreL = l; core = id; }
                }
                else if (l > extraL) { extraL = l; extra = id; }
            }
            if (core != null) ps.AddLayers(core, n, true, "trait:firwhl");
            if (extra != null) ps.AddLayers(extra, n, true, "trait:firwhl");
        }

        static void PrepStart(MatchPlayerState ps)
        {
            if (!Active(ps, StardustBonds.AVEMUJICA)) return;
            double tier = TierOf(ps, StardustBonds.AVEMUJICA);
            if (tier < 3) return;
            ps.AddFunds(tier >= 5 ? 2 : 1);
        }

        static void PrepEnd(MatchPlayerState ps)
        {
            if (!Active(ps, StardustBonds.AVEMUJICA)) return;
            double tier = TierOf(ps, StardustBonds.AVEMUJICA);
            if (tier < 2) return;
            double add = tier >= 5 ? 2 : 1;
            foreach (var kv in ps.bonds)
                if (kv.Value is Dictionary<string, object> bs && Truthy(G(bs, "active")))
                    ps.AddLayers(kv.Key, add, true, "bond:aveMujica");
        }

        static void Sold(MatchPlayerState ps)
        {
            if (!Active(ps, StardustBonds.AVEMUJICA)) return;
            double tier = TierOf(ps, StardustBonds.AVEMUJICA);
            if (tier < 1) return;
            double round = N(ps.m?.Round ?? 0);
            double used = GetCounter(ps, C_SELL_ROUND);
            if (used == round) return;
            SetCounter(ps, C_SELL_ROUND, round);
            if (ps.shop != null)
                ps.shop["freeRefreshes"] = N(G(ps.shop, "freeRefreshes")) + (tier >= 5 ? 2 : 1);
        }

        static void SoldTraits(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            if (ev == null) return;
            if (KitShared.Get(ev, "piece") is Dictionary<string, object> piece)
                TriggerSoldTraits(ps, piece);
        }
    }
}
