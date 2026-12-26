// Stronghold.Sim / Kits/TokenKitsInstall.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的 **battle 级装载**（install）与几个对外生成函数：
//   · install(battle)：每人上一名干员、每主人部署上限、召唤物击杀事件、战术家援军配对、通用 kit 的技能召唤 / 夕 点睛兜底
//   · spawnWolfLord / spawnYanyou / spawnMapChar（bonds / bands 之后要用）
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class TokenKits
    {
        /// <summary>技能召唤物的落点（tokens.js SKILL_SUMMONS）。</summary>
        static readonly Dictionary<string, string> SKILL_SUMMONS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TokenCore.TOKEN_IDS["healDrone"]] = "ally",
            [TokenCore.TOKEN_IDS["curseDoll"]] = "enemy",
            [TokenCore.TOKEN_IDS["obelisk"]] = "melee",
            [TokenCore.TOKEN_IDS["paperDoll"]] = "adjacent",
            [TokenCore.TOKEN_IDS["goldenOath"]] = "adjacent",
            [TokenCore.TOKEN_IDS["radiantSword"]] = "plus",
            [TokenCore.TOKEN_IDS["rosmonGear"]] = "melee",
        };

        /// <summary>一次技能放几个（默认 1）。</summary>
        static readonly Dictionary<string, double> SKILL_SUMMON_PER_CAST = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [TokenCore.TOKEN_IDS["rosmonGear"]] = 2,
            [TokenCore.TOKEN_IDS["goldenOath"]] = 8,
        };

        /// <summary>不受每主人部署上限约束的技能召唤物。</summary>
        static readonly HashSet<string> SKILL_SUMMON_UNCAPPED = new HashSet<string>(StringComparer.Ordinal)
        {
            TokenCore.TOKEN_IDS["goldenOath"],
        };

        /// <summary>替换引擎通用援军的战术家天赋 token。</summary>
        static readonly HashSet<string> TACTICIAN_TOKENS = new HashSet<string>(StringComparer.Ordinal)
        {
            TokenCore.TOKEN_IDS["wolfPack"], TokenCore.TOKEN_IDS["manifold"],
        };

        static List<string> TokenIdsOf(Unit u)
        {
            var outp = new List<string>();
            if (u?.def == null) return outp;
            var toks = KitShared.Get(u.def, "tokens") as List<object>;
            if (toks == null) return outp;
            foreach (var t in toks)
            {
                if (t is string s) outp.Add(s);
                else if (t is Dictionary<string, object> td && KitShared.Get(td, "tokenId") is string ts) outp.Add(ts);
            }
            return outp;
        }

        /// <summary>`owner`（其棋子与选中技能 / 模组）怎么产出 `tokenId`：owner 变体的 `sources`。</summary>
        static List<object> TokenSources(Battle battle, string tokenId, Unit owner)
        {
            var own = TokenCore.OwnVariant(battle.data?.RawToken(tokenId), owner);
            if (own == null) return new List<object>();
            var d = battle.TokenDef(tokenId, owner, null);
            return KitShared.Get(d, "sources") as List<object> ?? KitShared.Get(own, "sources") as List<object>
                   ?? new List<object>();
        }

        static double DeployLimitOf(Unit u)
        {
            var v = TokenCore.VariantOf(u);
            object dep = v != null ? (KitShared.Get(KitShared.Get(v, "stats"), "deployLimit") ?? KitShared.Get(v, "deployLimit")) : null;
            if (dep == null)
            {
                var raw = KitShared.Get(u.def, "raw");
                dep = KitShared.Get(raw, "deployLimit") ?? KitShared.Get(KitShared.Get(raw, "stats"), "deployLimit");
            }
            return dep != null ? KitShared.Num(dep, double.PositiveInfinity) : double.PositiveInfinity;
        }

        static bool MemTruthy(Unit u, string key)
            => u != null && u.mem.TryGetValue(key, out var v) && Json.Truthy(v);

        /// <summary>确保战术家的援军是真正的天赋 token（手牌棋子，或战术点上新召唤的一只）。</summary>
        static Unit EnsureReinforcement(Battle battle, Unit owner, string tokenId)
        {
            var mine = battle.allyUnits.Where(t => t.kind == "token" && t.defId == tokenId
                && ReferenceEquals(t.ownerUnit, owner) && !MemTruthy(t, "isClone") && !MemTruthy(t, "mlyssClone")).ToList();
            var live = mine.FirstOrDefault(t => t.alive);
            if (live != null) { owner.trait["reinforcement"] = live; return live; }
            // 战术点形态的狼群仍是场上的援军：它自己的计时器会带它回来
            var tac = mine.FirstOrDefault(t => TokenHolds.WolfTacticalPoint(t) != null);
            if (tac != null) { owner.trait["reinforcement"] = tac; return tac; }
            var waiting = mine.FirstOrDefault(t => !t.alive && !t.removed);
            if (waiting != null && battle.Redeploy(waiting, true)) { owner.trait["reinforcement"] = waiting; return waiting; }
            // 玩家选的战术点（手牌棋子的格，否则上一只的），仍可用时用它；否则共享实现
            var inRange = new HashSet<int>(owner.baseRangeKeys ?? owner.rangeKeys ?? new List<int>());
            int[] prev = null;
            foreach (var t in mine.OrderByDescending(t => t.uid != null).ThenByDescending(t => t.deploySeq))
            {
                int r = t.homeR, c = t.homeC;
                if (inRange.Contains(r * Constants.COLS + c) && TokenCore.TileFree(battle, r, c)
                    && battle.grid.CanStand(r, c, true)) { prev = new[] { r, c }; break; }
            }
            var best = prev ?? battle.FindTacticalPoint(owner);
            if (best == null) return null;
            var spawned = battle.SpawnToken(owner, tokenId, best[0], best[1]);
            if (spawned != null) owner.trait["reinforcement"] = spawned;
            return spawned;
        }

        /// <summary>tokens.js 的 install(battle)：部署上限 / 击杀归账 / 上一名干员 / 战术家配对 / 通用 kit 兜底。</summary>
        public static void Install(Battle battle)
        {
            // 放好的技能召唤物在各自的格子上等技能（用户试玩 #6，见 tokens.js 头注释）
            SkillSummons.DockSkillSummons(battle);

            // 每人上一名部署的干员（“耀阳” 的 卡西米尔 判定）—— token 不算干员
            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = KitShared.Get(c, "unit") as Unit;
                if (u != null && u.kind == "op" && u.side == "ally") LastOp(battle)[u.ownerId ?? KitShared6.NULL_KEY] = u;
            }, -100);

            // 每主人部署上限（数据 deployLimit）：新召唤物撤掉最早的一只
            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = KitShared.Get(c, "unit") as Unit;
                if (u == null || u.kind != "token" || u.ownerUnit == null || MemTruthy(u, "isClone")) return;
                var kit = u.kit as Dictionary<string, object>;
                if (!(kit != null && Json.Truthy(KitShared.Get(kit, "fromTokens")))) return;
                if (SKILL_SUMMON_UNCAPPED.Contains(u.defId)) return;
                double lim = DeployLimitOf(u);
                if (!(lim >= 1) || double.IsInfinity(lim)) return;
                var same = battle.allyUnits.Where(t => t.alive && t.kind == "token" && t.defId == u.defId
                    && ReferenceEquals(t.ownerUnit, u.ownerUnit) && !MemTruthy(t, "isClone")
                    && t.kit is Dictionary<string, object> tk && Json.Truthy(KitShared.Get(tk, "fromTokens"))).ToList();
                int over = same.Count - (int)Math.Floor(lim);
                if (over <= 0) return;
                same.Sort((a, b) => a.deploySeq.CompareTo(b.deploySeq));
                foreach (var t in same.Take(over))
                {
                    if (ReferenceEquals(t, u)) continue;
                    t.mem["replaced"] = true; // 被上限撤走：不再刷新（否则两只轮流上场没完）
                    battle.Retreat(t, "expired", true);
                }
            }, -90);

            // 召唤物击杀（夕 化境 等）：主人的 kit 监听 `summonKill`
            battle.On("kill", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var k = KitShared.Get(c, "killer") as Unit;
                var v = KitShared.Get(c, "victim") as Unit;
                if (k != null && k.kind == "token" && k.ownerUnit != null && v != null && v.side == "enemy")
                    battle.Emit("summonKill", M("token", k, "owner", k.ownerUnit, "victim", v));
            }, -100);

            foreach (var owner in battle.allyUnits.ToList())
            {
                if (owner.kind != "op") continue;
                var toks = TokenIdsOf(owner);
                if (toks.Count == 0) continue;
                string baseId = TokenCore.BaseKey(
                    (owner.def != null ? KitShared.Get(owner.def, "baseId") as string : null) ?? owner.defId);

                // 战术家援军 = 它的天赋 token：手牌优先；引擎默认援军在场时替换它
                var tac = toks.FirstOrDefault(t => TACTICIAN_TOKENS.Contains(t));
                if (tac != null && owner.profile != null && owner.profile.sub == "tactician")
                {
                    bool engineDefault = owner.profile.install != null && owner.profile.installName == "installTactician";
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), owner)) return;
                        if (engineDefault) { EnsureReinforcement(battle, owner, tac); return; }
                        // 手写 kit 自己召唤援军，除非已有一只站着：先把玩家的手牌棋子带进来
                        var piece = battle.allyUnits.FirstOrDefault(t => t.kind == "token" && t.defId == tac
                            && ReferenceEquals(t.ownerUnit, owner) && t.uid != null && !MemTruthy(t, "isClone"));
                        bool initial = Json.Truthy(KitShared.Get(c, "initial"));
                        if (piece != null && initial && !piece.alive && !piece.removed && piece.deploySeq == 0)
                            battle.Redeploy(piece, true);
                        if (piece != null && piece.alive) owner.trait["reinforcement"] = piece;
                    }, 50, owner);
                }

                // 通用 kit 的兜底（手写 kit 取代它们）；选中技能回落到通用 spec 时技能召唤物也照跑
                var kit = owner.kit as Dictionary<string, object>;
                bool kitGeneric = kit != null && Json.Truthy(KitShared.Get(kit, "generic"));
                bool skillGeneric = kit != null && (KitShared.Get(kit, "skillSource") as string) == "generic";
                if (kitGeneric || skillGeneric)
                {
                    var skillSummons = toks.Where(t => SKILL_SUMMONS.ContainsKey(t)
                        && TokenSources(battle, t, owner).Contains("skill")).ToList();
                    if (skillSummons.Count > 0)
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "unit"), owner)) return;
                            foreach (var t in skillSummons)
                            {
                                // 手牌（医疗探机 / 诅咒娃娃）部署在玩家放的格 —— 没放就没有
                                if (Json.Truthy(KitShared.Get(battle.data?.RawToken(t), "placeable")))
                                {
                                    SkillSummons.ReleaseSkillSummon(battle, owner, t);
                                    continue;
                                }
                                int per = SKILL_SUMMON_PER_CAST.TryGetValue(t, out var n) ? (int)Math.Floor(n) : 1;
                                for (int i = 0; i < per; i++)
                                    if (TokenCore.SummonToken(battle, owner, t, SKILL_SUMMONS[t]) == null) break;
                            }
                        }, 0, owner);
                }
                if (!kitGeneric) continue;
                if (toks.Contains(TokenCore.TOKEN_IDS["duskDragon"]) && baseId == "chess_char_5_12")
                {
                    double life = 0;
                    var talents = KitShared.Get(owner.def, "talents") as List<object>;
                    foreach (var t in talents ?? new List<object>())
                        if (t is Dictionary<string, object> td
                            && (KitShared.Get(td, "tokenKey") as string) == TokenCore.TOKEN_IDS["duskDragon"])
                            life = KitShared.Num(KitShared.Get(KitShared.Get(td, "bb"), "attack@tokenduration"));
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), owner)) owner.mem["duskPending"] = true;
                    }, 0, owner);
                    battle.On("attack", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "attacker"), owner) || !MemTruthy(owner, "duskPending")) return;
                        var targets = KitShared.Get(c, "targets") as List<Unit>;
                        var t = targets?.FirstOrDefault(x => x != null && x.side == "enemy");
                        if (t == null) return;
                        owner.mem["duskPending"] = false;
                        var tile = TokenCore.FindSummonTile(battle, owner, "near",
                            M("melee", true, "at", M("x", t.x, "y", t.y)));
                        if (tile == null) return;
                        var d = battle.SpawnToken(owner, TokenCore.TOKEN_IDS["duskDragon"], tile[0], tile[1],
                            life > 0 ? M("duration", life) : M());
                        if (d != null) battle.Fx("duskDragon", M("x", d.x, "y", d.y, "id", (double)d.id));
                    }, 0, owner);
                }
            }
        }

        // =============================================================================================================
        // 对外生成函数

        /// <summary>叙拉古 9 名的「狼之主」：用狼群召唤物承接（[ASSUMED] 文本没有写明属性）。</summary>
        public static Unit SpawnWolfLord(Battle battle, Unit owner, double atk = 0, double hp = 0)
        {
            if (battle == null || owner == null) return null;
            var rec = battle.data?.RawToken(TokenCore.TOKEN_IDS["wolfPack"]);
            var baseStats = KitShared.Get(rec, "stats") as Dictionary<string, object>;
            var stats = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!double.IsNaN(atk) && !double.IsInfinity(atk) && atk > 0)
                stats["atk"] = KitShared.Num(KitShared.Get(baseStats, "atk"), 0) + atk;
            if (!double.IsNaN(hp) && !double.IsInfinity(hp) && hp > 0)
                stats["maxHp"] = KitShared.Num(KitShared.Get(baseStats, "maxHp"), 1) + hp;
            var tile = TokenCore.FindSummonTile(battle, owner, "melee");
            if (tile == null)
            {
                // 满场时退到「战场矩形内任意可站、无人的格子」，且只在召唤者自己那半场
                var R = battle.rect;
                var ps = owner.player as PlayerState ?? battle.GetPlayer(owner.ownerId);
                int[] span = battle.players.Count > 1 && ps != null ? HalfColSpan(battle, ps) : new[] { R.c0, R.c1 };
                var occ = new HashSet<int>(battle.allyUnits.Where(a => a.alive)
                    .Select(a => (int)Math.Round((double)a.tileR) * Constants.COLS + (int)Math.Round((double)a.tileC)));
                for (int r = R.r1; r >= R.r0 && tile == null; r--)
                    for (int c = span[0]; c <= span[1]; c++)
                    {
                        if (occ.Contains(r * Constants.COLS + c) || !battle.grid.CanStand(r, c, false)) continue;
                        tile = new[] { r, c };
                        break;
                    }
            }
            if (tile == null) return null;
            return battle.SpawnToken(owner, TokenCore.TOKEN_IDS["wolfPack"], tile[0], tile[1], M("stats", stats));
        }

        /// <summary>炎 bond 的 炎佑（enemy_9012_acloon 当友方）：atk / hp 相加、倍率与减伤做成持久 buff。</summary>
        public static List<Unit> SpawnYanyou(Battle battle, object playerId, double atk = 0, double hp = 0,
            double atkMul = 1, double dmgTakenMul = 1, double count = 1)
        {
            var outp = new List<Unit>();
            var rec = battle.data?.RawToken(TokenCore.TOKEN_IDS["yanyou"]) ?? battle.data?.RawEnemy(TokenCore.TOKEN_IDS["yanyou"]);
            if (rec == null) return outp;
            Dictionary<string, object> fallback = null;
            if (battle.data?.GetToken(TokenCore.TOKEN_IDS["yanyou"]) == null)
                fallback = battle.data?.RawEnemy(TokenCore.TOKEN_IDS["yanyou"]);
            double n = Math.Max(0, Math.Min(Math.Floor(KitShared.Num(count, 1)),
                Math.Max(1, Math.Floor(KitShared.Num(KitShared.Get(rec, "deployLimit")
                    ?? KitShared.Get(KitShared.Get(rec, "stats"), "deployLimit"), 2)))));
            var taken = new HashSet<int>();
            var baseStats = KitShared.Get(rec, "stats") as Dictionary<string, object>;
            var stats = new Dictionary<string, object>(StringComparer.Ordinal);
            if (KitShared.Num(atk, -1) >= 0) stats["atk"] = KitShared.Num(KitShared.Get(baseStats, "atk"), 0) + KitShared.Num(atk);
            if (KitShared.Num(hp) > 0) stats["maxHp"] = KitShared.Num(KitShared.Get(baseStats, "maxHp"), 0) + KitShared.Num(hp);
            var ps = battle.GetPlayer(playerId);
            for (int i = 0; i < (int)n; i++)
            {
                var tile = AirTile(battle, playerId, taken);
                if (tile == null) break;
                taken.Add(tile[0] * Constants.COLS + tile[1]);
                var opts = M("stats", stats, "dir", ps != null ? ps.dir : "RIGHT");
                if (fallback != null) opts["def"] = fallback;
                var u = battle.SpawnToken(playerId, TokenCore.TOKEN_IDS["yanyou"], tile[0], tile[1], opts);
                if (u == null) continue;
                var mods = M();
                if (KitShared.Num(atkMul, 1) != 1 && KitShared.Num(atkMul, 1) >= 0) mods["atkMul"] = KitShared.Num(atkMul, 1);
                if (KitShared.Num(dmgTakenMul, 1) != 1 && KitShared.Num(dmgTakenMul, 1) >= 0)
                    mods["dmgTakenMul"] = KitShared.Num(dmgTakenMul, 1);
                if (mods.Count > 0)
                    battle.AddBuff(u, M("key", "bond:yanyou", "persist", true, "allowDead", true, "mods", mods));
                // 第二只悬停在第一只旁边
                u.mem["hoverDy"] = outp.Count == 0 ? 0.0 : (outp.Count % 2 == 1 ? 0.8 : -0.8);
                u.hp = u.s.maxHp;
                battle.Fx("yanyouSummon", M("x", u.x, "y", u.y, "id", (double)u.id, "playerId", playerId));
                outp.Add(u);
            }
            return outp;
        }

        /// <summary>地图角色（预备干员-医疗 / Touch）：落在自己半场的关卡预设位置。</summary>
        public static Unit SpawnMapChar(Battle battle, object playerId, string tokenId,
            string alias = null, int? preBattleAggroSeq = null)
        {
            var list = KitShared.Get(KitShared.Get(battle.stage, "raw"), "mapChars") as List<object>
                       ?? KitShared.Get(battle.stage, "mapChars") as List<object>
                       ?? new List<object>();
            var ps = battle.GetPlayer(playerId);
            bool multi = battle.players.Count > 1;
            var cands = list.OfType<Dictionary<string, object>>().Where(m =>
            {
                if ((KitShared.Get(m, "key") as string) != tokenId) return false;
                if (!(KitShared.Get(m, "pos") is List<object> pos) || pos.Count < 2) return false;
                if (alias != null && (KitShared.Get(m, "alias") as string) != alias) return false;
                if (!multi && System.Text.RegularExpressions.Regex.IsMatch(
                        Convert.ToString(KitShared.Get(m, "alias") ?? "", System.Globalization.CultureInfo.InvariantCulture),
                        "multi_only")) return false;
                return battle.grid.InRect((int)KitShared.Num(pos[0]), (int)KitShared.Num(pos[1]));
            }).ToList();
            // 这位棋手自己在这块场地上的列范围（棋盘列 2–10 映射后的两列）
            int[] span = null;
            if (ps != null)
            {
                double a = battle.MapTile(ps, 9, 2)[1], b = battle.MapTile(ps, 9, 10)[1];
                span = new[] { (int)Math.Min(a, b), (int)Math.Max(a, b) };
            }
            bool HalfOk(Dictionary<string, object> m)
            {
                if (ps == null || battle.players.Count < 2) return true;
                var pos = KitShared.Get(m, "pos") as List<object>;
                int c = (int)KitShared.Num(pos[1]);
                if (span != null) return c >= span[0] && c <= span[1];
                return ps.half == "R" ? c >= 11 : c <= 10;
            }
            cands.Sort((a, b) =>
            {
                int cmp = (HalfOk(b) ? 1 : 0) - (HalfOk(a) ? 1 : 0);
                if (cmp != 0) return cmp;
                int ma = System.Text.RegularExpressions.Regex.IsMatch(
                    Convert.ToString(KitShared.Get(a, "alias") ?? "", System.Globalization.CultureInfo.InvariantCulture), "multi_only") ? 1 : 0;
                int mb = System.Text.RegularExpressions.Regex.IsMatch(
                    Convert.ToString(KitShared.Get(b, "alias") ?? "", System.Globalization.CultureInfo.InvariantCulture), "multi_only") ? 1 : 0;
                return ma - mb;
            });
            foreach (var m in cands)
            {
                var pos = KitShared.Get(m, "pos") as List<object>;
                int r = (int)KitShared.Num(pos[0]), c = (int)KitShared.Num(pos[1]);
                if (!TokenCore.TileFree(battle, r, c)) continue;
                var opts = M("dir", Dir.Norm(Convert.ToString(KitShared.Get(m, "dir") ?? "",
                    System.Globalization.CultureInfo.InvariantCulture)));
                if (preBattleAggroSeq != null) opts["preBattleAggroSeq"] = (double)preBattleAggroSeq.Value;
                var u = battle.SpawnToken(playerId, tokenId, r, c, opts);
                if (u != null) return u;
            }
            return null;
        }

        // ---- 内部：地图角色的位置 / 半场 / 空中格 ----

        static HashSet<int> MapCharKeys(Battle battle)
        {
            var list = KitShared.Get(KitShared.Get(battle.stage, "raw"), "mapChars") as List<object>
                       ?? KitShared.Get(battle.stage, "mapChars") as List<object>
                       ?? new List<object>();
            var outp = new HashSet<int>();
            foreach (var m in list.OfType<Dictionary<string, object>>())
                if (KitShared.Get(m, "pos") is List<object> pos && pos.Count >= 2)
                    outp.Add((int)KitShared.Num(pos[0]) * Constants.COLS + (int)KitShared.Num(pos[1]));
            return outp;
        }

        /// <summary>多人同场时这位棋手自己那半场的列范围（0.4 tokens.js airTile：R 半场从 11 起，L 半场到 10 止）。</summary>
        static int[] HalfColSpan(Battle battle, PlayerState ps)
        {
            var R = battle.rect;
            int c0 = R.c0, c1 = R.c1;
            if (ps != null && ps.half == "R") c0 = Math.Max(c0, 11);
            else if (ps != null) c1 = Math.Min(c1, 10);
            return new[] { c0, c1 };
        }

        /// <summary>飞行单位的一格：自己半场，虚空 / 不可部署格优先，离半场中心最近；绝不用地图角色的位置。</summary>
        static int[] AirTile(Battle battle, object playerId, HashSet<int> taken)
        {
            var R = battle.rect;
            var ps = battle.GetPlayer(playerId);
            int[] span = battle.players.Count > 1 && ps != null ? HalfColSpan(battle, ps) : new[] { R.c0, R.c1 };
            double cr = (R.r0 + R.r1) / 2.0, cc = (span[0] + span[1]) / 2.0;
            var held = MapCharKeys(battle);
            int[] best = null;
            double[] bs = null;
            for (int r = R.r0; r <= R.r1; r++)
                for (int c = span[0]; c <= span[1]; c++)
                {
                    int key = r * Constants.COLS + c;
                    if (taken.Contains(key) || held.Contains(key) || !TokenCore.TileFree(battle, r, c)) continue;
                    var t = battle.grid.Tile(r, c);
                    int cls = t.build == "NONE" && t.pass != "ALL" ? 0 : t.build == "NONE" ? 1 : 2;
                    double[] s = { cls, DetMath.Hypot(r - cr, c - cc), key };
                    bool less = bs == null;
                    if (!less)
                        for (int i = 0; i < 3; i++)
                        {
                            if (s[i] < bs[i] - 1e-9) { less = true; break; }
                            if (s[i] > bs[i] + 1e-9) break;
                        }
                    if (less) { best = new[] { r, c }; bs = s; }
                }
            return best;
        }
    }
}
