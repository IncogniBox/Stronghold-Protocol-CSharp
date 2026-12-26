// Stronghold.Sim / Content/BandsCommands.cs
//
// 逐行移植自原工程 server/sim/content/bands/commands.js（规程 指令的战斗标记）：
//   目标随服务端 PlayerBattleInput 的 commandMarks 到来，本文件按标记的 tag 取效果记录并分发；
//   “模拟宝藏”按 enemyId 安装成场地装置，战斗结束时回报 commandChests 并结算资金。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BandsCommands
    {
        /// <summary>“模拟宝藏”的黑板 enemy_id（判定看这个 id，不是 band id）。</summary>
        public const string CHEST_ENEMY = "enemy_9038_achest";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static string S(object v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        static Unit FindOp(PlayerState ps, object uid)
            => ps.units.FirstOrDefault(u => Equals(u.uid, uid) && ContentSupport.IsOp(u));

        static readonly Dictionary<string, Action<Battle, PlayerState, Dictionary<string, object>, Dictionary<string, object>>> MARKS =
            new Dictionary<string, Action<Battle, PlayerState, Dictionary<string, object>, Dictionary<string, object>>>(StringComparer.Ordinal)
            {
                // 不屈者：标记干员被击倒时按次数原地复活，并可开局即倒
                ["act3autochess_band12_buff"] = (b, ps, mark, p) =>
                {
                    var unit = FindOp(ps, G(mark, "uid"));
                    if (unit == null) return;
                    double left = Num(G(p, "max_respawn_cnt")) + (Json.Truthy(G(p, "start_dead")) ? 1 : 0);
                    b.On("death", (ctx, _) =>
                    {
                        var c = ctx as Dictionary<string, object>;
                        if (c == null || !ReferenceEquals(G(c, "unit"), unit)) return;
                        if (left > 0 && ContentItems.ReviveNow(b, c, "command")) left--;
                    }, 12);
                    if (Json.Truthy(G(p, "start_dead")))
                        b.On("battleStart", (_, __) => { if (ContentSupport.OnField(unit)) b.Kill(unit); });
                },

                // 药枚：标记干员每次攻击按概率获得 1 层护盾
                ["act1autochess_band17_buff"] = (b, ps, mark, p) =>
                {
                    var unit = FindOp(ps, G(mark, "uid"));
                    if (unit == null) return;
                    string key = "command:shield:" + S(G(mark, "id"));
                    b.On("attack", (ctx, _) =>
                    {
                        var c = ctx as Dictionary<string, object>;
                        var atk = c != null ? G(c, "attacker") as Unit : null;
                        if (atk == null || !ReferenceEquals(atk, unit) || !ContentSupport.OnField(unit)) return;
                        if (b.Rng() < Num(G(p, "prob"))) ContentItems.AddShieldLayer(b, unit, key, 1);
                    });
                },

                // 溃心领域：战斗开始后首次经过该地块的敌人获得恐惧
                ["act3autochess_band19_buff"] = (b, ps, mark, p) =>
                {
                    var tile = b.MapTile(ps, Num(G(mark, "row")), Num(G(mark, "col")));
                    int r = (int)tile[0], c = (int)tile[1];
                    bool used = false;
                    // 恐惧地块本身的表现：客户端 `fearTile` = 程序化光晕 + 官方地块特效（地块改写标记）。
                    void EmitTile() => b.Fx("fearTile", KitShared.M(
                        "x", (double)c, "y", (double)r, "key", "fearTile:" + c + "," + r));
                    EmitTile();
                    b.Every(2.5, (_, __) => EmitTile());
                    b.On("tick", (_, __) =>
                    {
                        if (used) return;
                        var enemy = b.enemies.FirstOrDefault(e => e.alive && Body.BodyOnTile(e, r, c));
                        if (enemy == null) return;
                        used = true;
                        b.ApplyStatus(enemy, "fear", new StatusOpts { duration = Num(G(p, "fear")), source = null });
                        ContentSupport.FxOn(b, "fear", enemy, "command:" + S(G(mark, "id")), G(mark, "tag") as string);
                    });
                },

                // 替补：标记干员首次受伤即退场，预备干员原地顶上
                ["act3autochess_band22_buff"] = (b, ps, mark, p) =>
                {
                    var unit = FindOp(ps, G(mark, "uid"));
                    if (unit == null) return;
                    Unit reserve = null;
                    foreach (var u in ps.units)
                        if (Equals(u.commandReserveFor, G(mark, "uid"))) { reserve = u; break; }
                    bool used = false;
                    b.On("damaged", (ctx, _) =>
                    {
                        var c = ctx as DamagedCtx;
                        if (used || c == null || !ReferenceEquals(c.target, unit) || !(c.amount > 0)) return;
                        used = true;
                        if (unit.alive) b.Kill(unit);
                        if (reserve == null) return;
                        // [ASSUMED] 上场的预备干员在本场剩下的时间里占据被击倒者的格子；
                        // 自有棋盘 / 整备区不动，上面的普通击倒钩子照常跑。
                        if (unit.alive) b.Retreat(unit, "retreat", true);
                        unit.removed = true;
                        unit.respawnAt = double.PositiveInfinity;
                        reserve.deferDeploy = false;
                        b.Redeploy(reserve, true);
                    }, -100);
                },
            };

        static void InstallChest(Battle b, PlayerState ps, Dictionary<string, object> mark)
        {
            var tile = b.MapTile(ps, Num(G(mark, "row")), Num(G(mark, "col")));
            int r = (int)tile[0], c = (int)tile[1];
            // touched = 本场有敌人碰到过这一格（标记不应回来）；spawned = 装置站住了
            bool touched = false, spawned = false;
            Unit chest = null;
            b.On("battleStart", (_, __) =>
            {
                var rec = b.data != null ? b.data.RawEnemy(CHEST_ENEMY) : null;
                var st = G(rec, "stats") as Dictionary<string, object>;
                double hp = Num(G(st, "maxHp"));
                if (!(hp > 0)) hp = 100;
                // 友方装置，不是 spawnEnemy：触碰扫描只走 battle.enemies，不能看见宝箱自己。
                // [ASSUMED] blockCnt 保持 0。敌人记录里是 1，但装置阻挡会把敌人挡在半径 0.4472 处，
                // 而规则写的是“触碰”不是“阻挡”。敌人会走上这一格。
                chest = b.SpawnDevice(CHEST_ENEMY, r, c, KitShared.M(
                    "hp", hp, "atk", 0.0, "blockCnt", 0.0, "name", G(rec, "name")));
                if (chest == null) return;
                spawned = true;
                b.AddBuff(chest, KitShared.M("key", "command:chest", "flags", KitShared.M(
                    "untargetable", true, "invulnerable", true, "noMove", true), "persist", true));
            });
            b.On("tick", (_, __) =>
            {
                if (touched || !spawned) return;
                // [ASSUMED] 触碰 = bodyInRangeTile。点状敌人的 0.1 圆与宝箱格重叠；巨型敌人的矩形也会。
                if (!b.enemies.Any(e => !e.hidden && (e.alive || e.deathAt == b.time) && Body.BodyInRangeTile(e, r, c))) return;
                touched = true;
                if (chest != null && chest.alive) b.Retreat(chest, "retreat", true);
            });
            b.On("battleEnd", (ctx, _) =>
            {
                var c = ctx as Dictionary<string, object>;
                var res = c != null ? G(c, "result") as Dictionary<string, object> : null;
                var per = res != null ? G(res, "perPlayer") as Dictionary<string, object> : null;
                string key = Convert.ToString(ps.playerId, CultureInfo.InvariantCulture);
                if (per == null || !(per.TryGetValue(key, out var pv)) || !(pv is Dictionary<string, object> pp)) return;
                bool standing = spawned && !touched && chest != null && chest.alive;
                // [ASSUMED] 从没生成过的装置不算被碰过：标记留到下一场，也不结算收益。
                var list = pp.TryGetValue("commandChests", out var raw) && raw is List<object> l ? l : new List<object>();
                list.Add(KitShared.M("id", G(mark, "id"), "alive", standing || !spawned));
                pp["commandChests"] = list;
                if (!standing) return;
                double n = Math.Truncate(Num(G(mark, "coin")));
                if (n > 0)
                {
                    b.AddCoins(ps.playerId, n);
                    // 战果是 BuildResult 的快照：battleEnd 里发放的资金也要写回这一份
                    var ppStats = b.PP(ps.playerId);
                    if (ppStats != null) pp["coins"] = ppStats.coins;
                }
            });
        }

        /// <summary>安装本场所有玩家输入里的指令标记（battle.js `installCommandMarks`）。</summary>
        public static void Install(Battle b)
        {
            if (b?.players == null) return;
            foreach (var ps in b.players)
            {
                if (!(G(ps.input, "commandMarks") is List<object> marks)) continue;
                foreach (var raw in marks)
                {
                    if (!(raw is Dictionary<string, object> mark)) continue;
                    if (S(G(mark, "enemyId")) == CHEST_ENEMY) InstallChest(b, ps, mark);
                    if (!(G(mark, "tag") is string tag)) continue;
                    foreach (var bf in ContentSupport.BuffsOf(ContentSupport.EffectRecord(b, tag)))
                    {
                        string bbKey = G(bf, "bbKey") as string;
                        if (bbKey == null || !MARKS.TryGetValue(bbKey, out var fn)) continue;
                        try { fn(b, ps, mark, O(bf, "p") ?? new Dictionary<string, object>(StringComparer.Ordinal)); }
                        catch (Exception e) { b.HandlerError("command:" + tag, null, e); }
                    }
                }
            }
        }
    }
}
