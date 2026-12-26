// Stronghold.Sim / Match/MatchViewPrep.cs
//
// 逐行移植自原工程 server/match/match/views.js 的**备战侦察落位助手**：
//   * `_diyInfo(ps, piece)` —— 自选棋子的选择（scout 的卡面按它拼干员）；
//   * `prepMapChars(ps)` —— 休整期场上那枚「外勤医疗」预备干员与「模拟宝藏」（准备阶段才有）；
//   * `_onBossHalf(u, side)` —— 把一枚棋子放到首领场地（0.4 只有 bossFieldPlacement 一种）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`prepMapChars` 要读的一局。</summary>
    public interface IMatchViewPrepHost
    {
        string Phase { get; }
        IMatchGameData Gd { get; }
        /// <summary>`this.stage`（地图记录；缺省 null）。</summary>
        Dictionary<string, object> Stage { get; }
        /// <summary>`this.round`（“模拟宝藏”看标记是不是这一回合的）。</summary>
        int Round { get; }
        /// <summary>`this.teamMedicGranted()`。</summary>
        bool TeamMedicGranted();
    }

    /// <summary>`_bossMateOf` 的返回：搭档与它的半场。</summary>
    public sealed class MatchMateRef
    {
        public MatchPlayerState Mate;
        public string Side;
    }

    /// <summary>配对视图（`bossMateView`）要读的一局。</summary>
    public interface IMatchViewMateHost : IMatchViewPrepHost
    {
        /// <summary>首领回合的分场；不是首领回合时 null。</summary>
        List<MatchBossWaveGroup> BossWaves { get; }
        /// <summary>`this.fields.length > 0`（场上已经开打了）。</summary>
        bool HasFields { get; }
        MatchPlayerState PlayerById(string id);
    }

    /// <summary>备战侦察的 `m.field`（`prepFieldMeta`）要读的一局。</summary>
    public interface IMatchViewFieldMetaHost : IMatchViewMateHost
    {
        string StageId { get; }
        List<object> NextEnemiesFor(MatchPlayerState ps);
    }

    public static class MatchViewPrep
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static double Num(object v) => Json.Num(v);

        /// <summary>JS 的 `String(v)`（只用于 `/multi_only/` 的别名判定）。</summary>
        static string JsString(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d)
                return double.IsNaN(d) ? "NaN" : double.IsInfinity(d) ? (d > 0 ? "Infinity" : "-Infinity")
                    : d.ToString("R", CultureInfo.InvariantCulture);
            return v.ToString();
        }

        /// <summary>自选棋子的选择（像 sim 的 `UnitInfo.diy`）：没有选择 ⇒ null。</summary>
        public static Dictionary<string, object> DiyInfo(string kind, string pieceId,
            Func<string, Dictionary<string, object>> diyPickOf)
        {
            var p = kind == "chess" && diyPickOf != null ? diyPickOf(pieceId) : null;
            if (p == null) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["charId"] = Get(p, "charId"),
                ["skillIndex"] = Get(p, "skillIndex"),
                ["uniEquipId"] = Get(p, "uniEquipId"),
            };
        }

        /// <summary>
        /// 外勤医疗的预备干员：休整期场上那枚 `char_605_cmedic`（只在准备阶段、且本局有医疗盟约时给）。
        /// 开战时 Touch 才会替换它，所以备战的侦察视图恒用这枚预备干员。
        /// </summary>
        public static List<object> PrepMapChars(IMatchViewPrepHost m, IMatchViewPlayer ps)
        {
            var outp = new List<object>();
            if (ps == null || !ps.Alive || m.Phase != "PREP") return outp;
            string id = "char_605_cmedic";
            Dictionary<string, object> slot = null;
            var mapChars = Get(m.Stage, "mapChars") as List<object>;
            if (mapChars != null && m.TeamMedicGranted())
            {
                foreach (var raw in mapChars)
                {
                    var mc = raw as Dictionary<string, object>;
                    if (mc == null) continue;
                    if (!Equals(Get(mc, "key"), id)) continue;
                    var pos = Get(mc, "pos") as List<object>;
                    if (pos == null || pos.Count < 2) continue;
                    double pr = Num(pos[0]), pc = Num(pos[1]);
                    if (!(pr >= 9 && pr <= 12 && pc >= 0 && pc <= 10)) continue;
                    if (Regex.IsMatch(JsString(Get(mc, "alias")), "multi_only")) continue;
                    slot = mc;
                    break;
                }
            }
            var rec = slot != null ? m.Gd?.Token(id) : null;
            if (slot != null && rec != null)
            {
                var pos2 = (List<object>)Get(slot, "pos");
                string dir = Get(slot, "dir") as string;
                if (string.IsNullOrEmpty(dir)) dir = "RIGHT";
                var assets = Get(rec, "assets") as Dictionary<string, object>;
                var stats = Get(rec, "stats") as Dictionary<string, object>;
                double maxHp = Num(Get(stats, "maxHp"));
                if (maxHp == 0 || double.IsNaN(maxHp)) maxHp = 1;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = (double)(-ps.Seat - 1),
                    ["uid"] = (double)(-ps.Seat - 1),
                    ["kind"] = "token",
                    ["side"] = "ally",
                    ["ownerId"] = ps.PlayerId,
                    ["defId"] = id,
                    ["area"] = "board",
                    ["name"] = Get(rec, "name") is string nm && nm.Length > 0 ? nm : id,
                    ["tier"] = 1.0,
                    ["golden"] = false,
                    ["spine"] = Get(assets, "spine") is string sp && sp.Length > 0 ? sp : id,
                    ["avatar"] = Get(assets, "avatar") is string av && av.Length > 0 ? av : id,
                    ["x"] = pos2[1],
                    ["y"] = pos2[0],
                    ["dir"] = dir,
                    ["facing"] = dir == "LEFT" ? -1.0 : 1.0,
                    ["maxHp"] = maxHp,
                });
            }
            // “模拟宝藏”一直站在它的棋盘格上，直到被敌人碰到：和预备医疗一样是只读的备战单位
            foreach (var mark in ps.CommandMarks ?? new List<Dictionary<string, object>>())
            {
                if (!Equals(Get(mark, "enemyId"), "enemy_9038_achest") || !MatchBoard.IsInteger(MatchBoard.JsNumber(Get(mark, "id")))) continue;
                if (!(Json.Truthy(Get(mark, "persistent")) || MatchBoard.JsNumber(Get(mark, "round")) == m.Round)) continue;
                if (!MatchBoard.IsInteger(MatchBoard.JsNumber(Get(mark, "row"))) || !MatchBoard.IsInteger(MatchBoard.JsNumber(Get(mark, "col")))) continue;
                var markRec = m.Gd?.Enemy(Get(mark, "enemyId") as string);
                var stats2 = Get(markRec, "stats") as Dictionary<string, object>;
                double chestHp = Json.Num(Get(stats2, "maxHp"), double.NaN);
                double uid = -(MatchBoard.JsNumber(Get(mark, "id")) + 16);
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = uid,
                    ["uid"] = uid,
                    ["kind"] = "enemy",
                    ["side"] = "ally",
                    ["ownerId"] = ps.PlayerId,
                    ["defId"] = Get(mark, "enemyId"),
                    ["area"] = "board",
                    ["name"] = Get(markRec, "name") is string cn && cn.Length > 0 ? cn : Get(mark, "enemyId"),
                    ["tier"] = 1.0,
                    ["golden"] = false,
                    ["spine"] = Get(markRec, "spine") is string cs && cs.Length > 0 ? cs : Get(mark, "enemyId"),
                    ["avatar"] = Get(markRec, "iconId") is string ci && ci.Length > 0 ? ci
                        : Get(markRec, "spine") is string cs2 && cs2.Length > 0 ? cs2 : Get(mark, "enemyId"),
                    ["x"] = MatchBoard.JsNumber(Get(mark, "col")),
                    ["y"] = MatchBoard.JsNumber(Get(mark, "row")),
                    ["dir"] = "RIGHT",
                    ["facing"] = 1.0,
                    ["maxHp"] = !double.IsNaN(chestHp) && !double.IsInfinity(chestHp) && chestHp > 0 ? chestHp : 100.0,
                });
            }
            return outp;
        }

        /// <summary>
        /// 一位棋手棋盘上的棋子（备战侦察的 `board` 单位，也用于首领搭档的半场）：每枚棋子一行 UnitInfo。
        /// `area: 'board'`（整备区的棋子写 'hand' / 'temp'，见 prepFieldMeta）。
        /// </summary>
        public static List<object> PrepBoardUnits(IMatchViewPrepHost m, MatchPlayerState ps)
        {
            var units = PrepMapChars(m, ps);
            // 这位棋手自己视角的数据（自选编队：它挑中的自选位就是它的干员）
            var gd = ps.gd ?? m.Gd;
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
            {
                var piece = e.piece;
                string kind = Get(piece, "kind") as string;
                string pieceId = Get(piece, "id") as string;
                var chess = kind == "token" ? null : gd.Chess(pieceId);
                var rec = kind == "token" ? gd.Token(pieceId) : ps.FieldRecord(chess);
                var assets = Get(rec, "assets") as Dictionary<string, object>;
                // 这位玩家的干员用的是哪个技能 / 模组；模组只给精英；潜能 < 6 与练度
                var lo = kind == "chess" && chess != null ? ps.LoadoutFor(chess) : null;
                var diy = DiyInfo(kind, pieceId, ps.DiyPickOf);
                var stats = Get(rec, "stats") as Dictionary<string, object>;
                double mh = Json.Num(Get(stats, "maxHp"), double.NaN);
                object maxHp = rec != null && stats != null && !double.IsNaN(mh) && !double.IsInfinity(mh) ? (object)mh : 1.0;
                string charId = rec != null ? Get(rec, "charId") as string : null;
                object tier = Get(rec, "tier") is double td && MatchBoard.IsInteger(td) ? (object)td : 1.0;
                string spine = Get(assets, "spine") as string;
                if (string.IsNullOrEmpty(spine)) spine = charId;
                if (string.IsNullOrEmpty(spine)) spine = pieceId;
                string avatar = Get(assets, "avatar") as string;
                if (string.IsNullOrEmpty(avatar)) avatar = charId;
                if (string.IsNullOrEmpty(avatar)) avatar = pieceId;
                string dir = MatchBoard.PieceDir(piece);
                object itemsOut = null;
                var items = Get(piece, "items") as List<object>;
                if (kind == "chess" && items != null && items.Count > 0)
                    itemsOut = items.Select(it => (object)Get(it, "id")).ToList();
                // 皮肤：召唤物跟随主人（tokenSkin），棋子按自己的干员（自选 / 补位也算）
                string skin = kind == "token" ? ps.TokenSkin(piece)
                    : ps.SkinFor(rec, diy != null ? Get(diy, "charId") as string : null);
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = Get(piece, "uid"),
                    ["uid"] = Get(piece, "uid"),
                    ["kind"] = kind == "token" ? "token" : "op",
                    ["side"] = "ally",
                    ["ownerId"] = ps.playerId,
                    ["defId"] = pieceId,
                    ["area"] = "board",
                    ["name"] = rec != null ? Get(rec, "name") : pieceId,
                    ["tier"] = tier,
                    ["golden"] = rec != null && Json.Truthy(Get(rec, "isGolden")),
                    ["spine"] = spine,
                    ["avatar"] = avatar,
                    ["x"] = (double)e.c,
                    ["y"] = (double)e.r,
                    ["dir"] = dir,
                    ["facing"] = dir == "LEFT" ? -1.0 : 1.0,
                    ["maxHp"] = maxHp,
                    ["skillIndex"] = lo != null && Get(lo, "skillIndex") is double sk && MatchBoard.IsInteger(sk) ? (object)sk : null,
                    ["moduleId"] = lo != null && Get(lo, "moduleId") is string mid ? mid : null,
                    ["items"] = itemsOut,
                    ["itemProgress"] = EquippedItemProgress(ps, piece),
                    ["progress"] = kind == "item" ? (object)ItemProgress(ps, piece) : null,
                    ["standInFor"] = rec != null && Json.Truthy(Get(rec, "standInFor")) ? Get(rec, "standInFor") : null,
                    ["diy"] = diy,
                    ["skin"] = string.IsNullOrEmpty(skin) ? null : skin,
                };
                foreach (var kv in MatchViews.CultivationInfo(lo)) row[kv.Key] = kv.Value;
                AddShowTags(row, ps, piece, kind);
                units.Add(row);
            }
            return units;
        }

        /// <summary>0.4.1：官方卡面占位符的实时值（特质 / 装备），缺省不建键（JS undefined）。</summary>
        static void AddShowTags(Dictionary<string, object> row, MatchPlayerState ps,
            Dictionary<string, object> piece, string kind)
        {
            // JS 对象字面量里两个键始终存在（缺省值 undefined），对拍编码器把 undefined 记为 null。
            row["garrisonTags"] = MatchShowTags.GarrisonShowTags(ps, piece);
            row["showTag"] = kind == "item"
                ? MatchShowTags.ItemShowTags(ps, piece)?.Cast<object>().ToList()
                : null;
        }

        /// <summary>`itemProgress(ps, item)`：装备 / 藏品上既有的计数器（0.4 `server/match/itemProgress.js`）。</summary>
        public static Dictionary<string, object> ItemProgress(MatchPlayerState ps, Dictionary<string, object> item)
            => ItemProgressOf(ps.gd?.Item(Get(item, "id") as string), ps.counters, Get(item, "uid"));

        /// <summary>`itemProgress` 的纯部分：记录 + 计数器 + uid。</summary>
        public static Dictionary<string, object> ItemProgressOf(Dictionary<string, object> rec,
            Dictionary<string, object> counters, object uid)
        {
            bool has = false;
            if (Get(rec, "buffs") is List<object> buffs)
            {
                foreach (var b in buffs)
                {
                    if (!(b is Dictionary<string, object> bd)) continue;
                    if (Equals(Get(bd, "key"), "sell_char_count_gain_equip_owner_bond")
                        || Equals(Get(bd, "key"), "sell_char_count_gain_equip_owner_original"))
                    {
                        has = true;
                        break;
                    }
                }
            }
            if (!has) return null;
            var prm = Get(rec, "params") as Dictionary<string, object>;
            double total = Get(prm, "count") is double pc && !double.IsNaN(pc) && !double.IsInfinity(pc) ? Math.Truncate(pc) : 8;
            if (total < 1) total = 1;
            string key = "pack:" + JsString(uid);
            // `Number.isFinite(count)`：只认数字计数器（数字字符串不算）。
            double count = counters != null && counters.TryGetValue(key, out var cv) && cv is double cd
                && !double.IsNaN(cd) && !double.IsInfinity(cd) ? cd : double.NaN;
            double current = !double.IsNaN(count) && !double.IsInfinity(count) ? Math.Max(0, Math.Truncate(count)) : 0;
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["current"] = current, ["total"] = total };
        }

        /// <summary>`equippedItemProgress(ps, piece)`：几件装备的计数器行（没有就 undefined）。</summary>
        public static List<object> EquippedItemProgress(MatchPlayerState ps, Dictionary<string, object> piece)
            => EquippedItemProgressOf(piece, id => ps.gd?.Item(id), ps.counters);

        /// <summary>`equippedItemProgress` 的纯部分。</summary>
        public static List<object> EquippedItemProgressOf(Dictionary<string, object> piece,
            Func<string, Dictionary<string, object>> itemOf, Dictionary<string, object> counters)
        {
            var rows = new List<object>();
            if (Get(piece, "items") is List<object> items)
            {
                foreach (var raw in items)
                {
                    var it = raw as Dictionary<string, object>;
                    if (it == null) continue;
                    var pr = ItemProgressOf(itemOf != null ? itemOf(Get(it, "id") as string) : null, counters, Get(it, "uid"));
                    if (pr == null) continue;
                    var row = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = Get(it, "uid"), ["id"] = Get(it, "id"),
                    };
                    foreach (var kv in pr) row[kv.Key] = kv.Value;
                    rows.Add(row);
                }
            }
            return rows.Count > 0 ? rows : null;
        }

        /// <summary>
        /// 首领回合的配对：另一位玩家（`{ mate, side }`）。不是首领回合 / 场上已经开打 / 只有一个人时 null。
        /// </summary>
        public static MatchMateRef BossMateOf(IMatchViewMateHost m, MatchPlayerState ps)
        {
            if (ps == null || !ps.alive || m.BossWaves == null || m.HasFields) return null;
            var g = MatchViewEnemies.BossGroupOf(m.BossWaves, ps.playerId);
            string pid = g != null && g.Players.Count > 1
                ? g.Players.FirstOrDefault(x => x != ps.playerId) : null;
            var mate = pid != null ? m.PlayerById(pid) : null;
            return mate != null ? new MatchMateRef { Mate = mate, Side = g.Side == "R" ? "L" : "R" } : null;
        }

        /// <summary>
        /// m.private `bossMate`：首领回合的休整期，把搭档的棋盘按开战时的落位（右半场镜像、RIGHT ↔ LEFT）摆到另一半。
        /// </summary>
        public static Dictionary<string, object> BossMateView(IMatchViewMateHost m, MatchPlayerState ps)
        {
            var mr = ps != null && ps.alive ? BossMateOf(m, ps) : null;
            if (mr == null) return null;
            var units = new List<object>();
            foreach (var raw in PrepBoardUnits(m, mr.Mate))
                units.Add(OnBossHalf(mr.Side, (Dictionary<string, object>)raw));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = mr.Mate.playerId,
                ["side"] = mr.Side,
                ["units"] = units,
            };
        }

        /// <summary>
        /// 一位棋手棋盘 + 整备区 / 临时整备区的 UnitInfo（备战侦察的 `m.field`）：棋盘上的棋子按格摆，
        /// 手牌按整备区那一行、临时区按临时行摆（没有朝向，整备区的棋子朝右），装备也带上。
        /// 首领回合把棋子摆到这位棋手那半场（地图自绘的 boss 场地走自己的矩形），搭档摆到另一半。
        /// </summary>
        public static Dictionary<string, object> PrepFieldMeta(IMatchViewFieldMetaHost m, MatchPlayerState ps)
        {
            var units = PrepBoardUnits(m, ps);
            var gd = ps.gd ?? m.Gd;

            void BenchUnit(Dictionary<string, object> piece, int i, int y, string area)
            {
                string kind = Get(piece, "kind") as string;
                string pieceId = Get(piece, "id") as string;
                var rec = kind == "item" ? gd.Item(pieceId) : kind == "token" ? gd.Token(pieceId) : gd.Chess(pieceId);
                var standIn = kind == "chess" && rec != null && ps.FieldsStandIn(rec)
                    ? gd.StandIn(Get(rec, "chessId") as string) : null;
                var body = standIn ?? rec;
                var assets = Get(body, "assets") as Dictionary<string, object>;
                var lo = kind == "chess" && rec != null ? ps.LoadoutFor(rec) : null;
                var diy = DiyInfo(kind, pieceId, ps.DiyPickOf);
                var stats = Get(body, "stats") as Dictionary<string, object>;
                double mh = Json.Num(Get(stats, "maxHp"), double.NaN);
                object maxHp = body != null && stats != null && !double.IsNaN(mh) && !double.IsInfinity(mh) ? (object)mh : 1.0;
                string charId = body != null ? Get(body, "charId") as string : null;
                object tier = Get(rec, "tier") is double td && MatchBoard.IsInteger(td) ? (object)td : 1.0;
                string spine = Get(assets, "spine") as string;
                if (string.IsNullOrEmpty(spine)) spine = charId;
                if (string.IsNullOrEmpty(spine)) spine = pieceId;
                string avatar = Get(assets, "avatar") as string;
                if (string.IsNullOrEmpty(avatar)) avatar = charId;
                if (string.IsNullOrEmpty(avatar)) avatar = pieceId;
                object itemsOut = null;
                var items = Get(piece, "items") as List<object>;
                if (kind == "chess" && items != null && items.Count > 0)
                    itemsOut = items.Select(it => (object)Get(it, "id")).ToList();
                string skin = kind == "token" ? ps.TokenSkin(piece)
                    : ps.SkinFor(rec, diy != null ? Get(diy, "charId") as string : null);
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = Get(piece, "uid"),
                    ["uid"] = Get(piece, "uid"),
                    ["kind"] = kind == "token" ? "token" : kind == "item" ? "item" : "op",
                    ["side"] = "ally",
                    ["ownerId"] = ps.playerId,
                    ["defId"] = pieceId,
                    ["area"] = area,
                    ["name"] = body != null ? Get(body, "name") : pieceId,
                    ["tier"] = tier,
                    ["golden"] = rec != null && Json.Truthy(Get(rec, "isGolden")),
                    ["spine"] = spine,
                    ["avatar"] = avatar,
                    ["x"] = (double)i,
                    ["y"] = (double)y,
                    ["maxHp"] = maxHp,
                    ["skillIndex"] = lo != null && Get(lo, "skillIndex") is double sk && MatchBoard.IsInteger(sk) ? (object)sk : null,
                    ["moduleId"] = lo != null && Get(lo, "moduleId") is string mid ? mid : null,
                    ["items"] = itemsOut,
                    ["itemProgress"] = EquippedItemProgress(ps, piece),
                    ["progress"] = kind == "item" ? (object)ItemProgress(ps, piece) : null,
                    ["standInFor"] = standIn != null && Json.Truthy(Get(standIn, "standInFor")) ? Get(standIn, "standInFor") : null,
                    ["diy"] = diy,
                    ["skin"] = string.IsNullOrEmpty(skin) ? null : skin,
                };
                foreach (var kv in MatchViews.CultivationInfo(lo)) row[kv.Key] = kv.Value;
                AddShowTags(row, ps, piece, kind);
                units.Add(row);
            }

            // 0.4：整备区恒在 HAND_ROW 这一行，临时整备区恒在 TEMP_ROW 的 TEMP_C0 起的 TEMP_SIZE 格
            var hand = ps.hand ?? new List<Dictionary<string, object>>();
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i] == null) continue;
                BenchUnit(hand[i], i, Geo.HAND_ROW, "hand");
            }
            var temp = ps.temp ?? new List<Dictionary<string, object>>();
            int tempCount = Math.Min(temp.Count, Geo.TEMP_SIZE);
            for (int i = 0; i < tempCount; i++)
            {
                if (temp[i] == null) continue;
                BenchUnit(temp[i], Geo.TEMP_C0 + i, Geo.TEMP_ROW, "temp");
            }

            var nextEnemies = m.NextEnemiesFor(ps);
            var meta = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "m.field",
                ["fieldId"] = "n:" + ps.playerId,
                ["kind"] = "normal",
                ["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = 9.0, ["r1"] = 12.0, ["c0"] = 0.0, ["c1"] = 10.0,
                },
                ["stageId"] = m.StageId,
                ["units"] = units,
                ["effects"] = ps.EffectsView(),
                ["prep"] = true,
                ["nextEnemies"] = nextEnemies,
            };
            var g = m.HasFields ? null : MatchViewEnemies.BossGroupOf(m.BossWaves, ps.playerId);
            if (g == null) return meta;
            var mate = BossMateView(m, ps);
            // 0.4：首领场地固定 GEO.BOSS_RECT，只有两半（side），没有 area / seat / 每位棋手自己的矩形
            var own = units.Select(u => (object)OnBossHalf(g.Side, (Dictionary<string, object>)u)).ToList();
            var outp = new Dictionary<string, object>(meta, StringComparer.Ordinal)
            {
                ["kind"] = "boss",
                ["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = 0.0, ["r1"] = 5.0, ["c0"] = 0.0, ["c1"] = 20.0,
                },
                ["side"] = g.Side,
            };
            if (mate != null)
            {
                var all = new List<object>(own);
                all.AddRange((List<object>)mate["units"]);
                outp["units"] = all;
                outp["mate"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = mate["playerId"],
                    ["side"] = mate["side"],
                };
            }
            else outp["units"] = own;
            return outp;
        }

        /// <summary>把一枚备战 UnitInfo 放到首领场地：官方两半走 `bossFieldPlacement`（0.4 只有这一种）。</summary>
        public static Dictionary<string, object> OnBossHalf(string side, Dictionary<string, object> u)
        {
            int y = (int)Num(Get(u, "y")), x = (int)Num(Get(u, "x"));
            string udir = Get(u, "dir") as string;
            if (string.IsNullOrEmpty(udir)) udir = "RIGHT";
            var p = MatchFinalAssault.BossFieldPlacement(side, y, x, udir);
            int row = p.row, col = p.col;
            string dir = p.dir;
            var v = new Dictionary<string, object>(u, StringComparer.Ordinal) { ["x"] = (double)col, ["y"] = (double)row };
            // 盘上的棋子朝向相对领袖保持不变（右半场镜像）；整备区的棋子没有存朝向（像自己的备战整备区一样朝右）
            if (Get(u, "dir") is string d && d.Length > 0)
            {
                v["dir"] = dir;
                v["facing"] = dir == "LEFT" ? -1.0 : 1.0;
            }
            return v;
        }
    }
}
