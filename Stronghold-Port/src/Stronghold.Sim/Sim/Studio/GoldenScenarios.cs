// Stronghold.Sim / Studio/GoldenScenarios.cs
//
// 逐行移植自原工程 tools/golden.mjs 的**场景生成**部分（第 677 批）：工坊试玩的
// `golden:<family>:<id>` 只用到 `scenariosOf(family)`——每族场景的 `{ id, kind, modeId, round, stageId,
// seed, players, spawns, routes, flags, … }` 由官方数据纯函数生成；runBattle / digest 那半边不属于试玩路径，
// 不在这里。
//   * roster  —— 每个可见棋子 × 每种技能/模组配置，按变体轮、强度带、id 排序，每场最多 12 个不同棋子；
//   * bonds   —— 每条盟约在激活阈值（layers 1）与最高阶（layers 999）各一场；
//   * standins—— 每个带补位的 NORMAL 棋子按补位替身出场；
//   * fields  —— 首领 / 隐藏首领场地与联防（待移植）；
//   * diy     —— 自选编队（待移植）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class GoldenScenarios
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v) => Json.Num(v, 0);
        static string Str(object v) => v as string;

        static Dictionary<string, object> D(params object[] kv) => KitShared.M(kv);
        static List<object> L(params object[] xs) => xs.ToList();

        static readonly string[] RosterModes =
            { "mode_multi_normal", "mode_multi_hard", "mode_single_normal", "mode_multi_abyss", "mode_multi_funny", "mode_single_hard" };
        static readonly double[] LayerSteps = { 0, 2, 10, 40, 120 };
        static readonly Dictionary<int, int> BandRound = new Dictionary<int, int>
            { [1] = 2, [2] = 4, [3] = 6, [4] = 8, [5] = 10, [6] = 12, [7] = 13 };
        static readonly string[] BondModes = { "mode_multi_normal", "mode_multi_hard", "mode_single_normal", "mode_single_hard" };
        static readonly HashSet<string> BattleCardKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "global_special_choice_all_activated", "env_gbuff_new_with_verify", "env_gbuff_new", "char_respawntime_mul",
            "enemy_attribute_mul", "enemy_attribute_add", "global_special_choice_prep_finish_same_row_at_least",
            "global_special_choice_prep_finish_bench_at_least", "global_special_choice_prep_finish_bench_at_most",
        };
        const string Acloon = "enemy_9012_acloon";

        // ---------------------------------------------------------------------------------------------------------
        // 数据视图（tools/golden.mjs 顶层的 CHESS / VISIBLE / STAGES / … 常量）

        sealed class Corpus
        {
            public Dictionary<string, object> data;
            public Dictionary<string, object> chess, stages, bands, enemies, bosses, effects, items, tokens, bonds;
            public List<Dictionary<string, object>> all = new List<Dictionary<string, object>>();
            public List<Dictionary<string, object>> visible = new List<Dictionary<string, object>>();
            public List<string> stageIds = new List<string>(), bandIds = new List<string>(), equips = new List<string>(),
                bossIds = new List<string>(), extraEnemies = new List<string>(), battleCards = new List<string>();
            public List<Dictionary<string, object>> mapCards = new List<Dictionary<string, object>>();
            public readonly Dictionary<string, MatchGameData> gds = new Dictionary<string, MatchGameData>(StringComparer.Ordinal);

            public Corpus(Dictionary<string, object> raw)
            {
                data = raw;
                chess = Obj(Get(raw, "chess")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                stages = Obj(Get(raw, "stages")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                bands = Obj(Get(raw, "bands")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                enemies = Obj(Get(raw, "enemies")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                bosses = Obj(Get(raw, "bosses")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                effects = Obj(Get(raw, "effects")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                items = Obj(Get(raw, "items")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                tokens = Obj(Get(raw, "tokens")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                bonds = Obj(Get(raw, "bonds")) ?? new Dictionary<string, object>(StringComparer.Ordinal);

                all = chess.Values.OfType<Dictionary<string, object>>()
                    .OrderBy(c => Str(Get(c, "chessId")) ?? "", StringComparer.Ordinal).ToList();
                visible = all.Where(c => Truthy(Get(c, "visible"))).ToList();
                stageIds = stages.Keys.Where(id => !Equals(Get(Obj(stages[id]), "kind"), "unite"))
                    .OrderBy(id => id, StringComparer.Ordinal).ToList();
                bandIds = bands.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList();
                equips = items.Values.OfType<Dictionary<string, object>>()
                    .Where(i => Equals(Get(i, "itemType"), "EQUIP"))
                    .Select(i => Str(Get(i, "id"))).Where(id => id != null)
                    .OrderBy(id => id, StringComparer.Ordinal).ToList();
                bossIds = bosses.Keys
                    .OrderBy(id => DigitsOf(id)).ThenBy(id => id, StringComparer.Ordinal).ToList();
                var leaders = new HashSet<string>(StringComparer.Ordinal);
                foreach (var bo in bosses.Values.OfType<Dictionary<string, object>>())
                {
                    if (Get(bo, "enemyKey") is string ek) leaders.Add(ek);
                    foreach (var p in Arr(Get(bo, "parts")) ?? new List<object>())
                    {
                        if (p is string ps) leaders.Add(ps);
                        else
                        {
                            var key = Obj(p) != null ? Get(Obj(p), "enemyKey") ?? Get(Obj(p), "key") : null;
                            if (key is string ks) leaders.Add(ks);
                        }
                    }
                }
                extraEnemies = enemies.Keys.Where(k => !leaders.Contains(k) && k != Acloon)
                    .OrderBy(k => k, StringComparer.Ordinal).ToList();
                battleCards = effects.Values.OfType<Dictionary<string, object>>()
                    .Where(e => Equals(Get(e, "effectType"), "BUFF_GAIN")
                        && (Arr(Get(e, "buffs")) ?? new List<object>()).OfType<Dictionary<string, object>>()
                            .Any(b => BattleCardKeys.Contains(Str(Get(b, "key"))))
                        && !(Arr(Get(e, "buffs")) ?? new List<object>()).OfType<Dictionary<string, object>>()
                            .Any(b => Str(Get(b, "key")) == "auto_chess_change_map"))
                    .Select(e => Str(Get(e, "effectId"))).Where(id => id != null)
                    .OrderBy(id => id, StringComparer.Ordinal).ToList();
                foreach (var e in effects.Values.OfType<Dictionary<string, object>>())
                {
                    if (!Equals(Get(e, "effectType"), "BUFF_GAIN")) continue;
                    var buffs = (Arr(Get(e, "buffs")) ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
                    var buff = buffs.FirstOrDefault(b => Str(Get(b, "key")) == "auto_chess_change_map");
                    if (buff == null) continue;
                    var ov = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in Obj(Get(buff, "bb")) ?? new Dictionary<string, object>(StringComparer.Ordinal))
                        ov[kv.Key] = Truthy(kv.Value);
                    mapCards.Add(D("id", Get(e, "effectId"), "overrides", ov));
                }
                mapCards = mapCards.OrderBy(c => Str(Get(c, "id")) ?? "", StringComparer.Ordinal).ToList();
            }

            static long DigitsOf(string id)
            {
                string digits = new string((id ?? "").Where(char.IsDigit).ToArray());
                return long.TryParse(digits, out var n) ? n : 0;
            }

            public MatchGameData Gd(string modeId)
            {
                if (!gds.TryGetValue(modeId, out var gd))
                    gds[modeId] = gd = new MatchGameData(data, modeId);
                return gd;
            }

            public List<Dictionary<string, object>> MapCardsFor(string stageId)
            {
                var aliases = new HashSet<string>(StringComparer.Ordinal);
                var st = stages.TryGetValue(stageId, out var sv) ? Obj(sv) : null;
                foreach (var dRaw in Arr(Get(st, "devices")) ?? new List<object>())
                    if (Obj(dRaw) != null && Get(Obj(dRaw), "alias") is string a) aliases.Add(a);
                return mapCards.Where(c =>
                {
                    var ov = Obj(Get(c, "overrides"));
                    return ov != null && ov.Count > 0 && ov.Keys.All(aliases.Contains);
                }).ToList();
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // 纯工具（golden.mjs 259–435 行）

        sealed class Cursor
        {
            readonly List<object> _list;
            int _i;
            public Cursor(IEnumerable<object> list) { _list = list.ToList(); }
            public object Next()
            {
                if (_list.Count == 0) return null;
                var x = _list[_i % _list.Count];
                _i++;
                return x;
            }
        }

        static List<Dictionary<string, object>> VariantsOf(Dictionary<string, object> rec)
        {
            var skills = Arr(Get(rec, "skills"));
            var S = new List<object>();
            if (skills != null && skills.Count > 0)
                foreach (var s in skills) if (Get(Obj(s), "index") is double d) S.Add(d);
            if (S.Count == 0) S.Add(null);
            object defSkill = Get(Obj(Get(rec, "skill")), "index") is double dsi && IsInt(dsi) ? dsi : S[0];
            S = new List<object> { defSkill }.Concat(S.Where(i => !JsEq(i, defSkill))).ToList();

            var M = new List<object> { null };
            var modules = Arr(Get(rec, "modules"));
            if (modules != null && modules.Count > 0)
            {
                string def = modules.OfType<Dictionary<string, object>>()
                    .FirstOrDefault(m => Truthy(Get(m, "isDefault"))) is Dictionary<string, object> dm
                    && Get(dm, "uniEquipId") is string did ? did : "none";
                M = new List<object> { def };
                M.AddRange(modules.OfType<Dictionary<string, object>>()
                    .Select(m => Get(m, "uniEquipId")).Where(id => !Equals(id, def)));
                if (!M.Contains("none")) M.Add("none");
            }
            int n = Math.Max(S.Count, M.Count);
            var outp = new List<Dictionary<string, object>>();
            for (int v = 0; v < n; v++)
                outp.Add(D("chessId", Get(rec, "chessId"), "skillIndex", S[v % S.Count],
                    "moduleId", M[v % M.Count], "v", (double)v));
            return outp;
        }

        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v == Math.Floor(v);

        static bool JsEq(object a, object b)
            => a == null && b == null || a != null && b != null && (a is double da && b is double db ? da == db : a.Equals(b));

        static int JsRound(double v) => (int)Math.Floor(v + 0.5);

        /// <summary>`pathTraffic(stageId, field, colOffset)`：敌人地面路径经过的棋盘格 → 条数。</summary>
        static Dictionary<string, int> PathTraffic(Corpus c, string stageId, string field, int colOffset)
        {
            var outp = new Dictionary<string, int>(StringComparer.Ordinal);
            var st = c.stages.TryGetValue(stageId, out var sv) ? Obj(sv) : null;
            var paths = Obj(Get(st, "groundPaths"));
            if (paths == null) return outp;
            foreach (var kv in paths)
            {
                var seg = (kv.Key ?? "").Split("->");
                if (seg.Length < 2) continue;
                var tcPair = seg[1].Split(',');
                if (tcPair.Length < 2) continue;
                double tr = Json.Num(tcPair[0], double.NaN), tc = Json.Num(tcPair[1], double.NaN);
                if (double.IsNaN(tr) || double.IsNaN(tc)) continue;
                Func<double, double, int[]> toBoard = null;
                if (field == "normal" && tr >= 9) toBoard = (r, col) => new[] { (int)r, (int)(col - colOffset) };
                else if (field == "bossL" && tr < 7 && tc <= 10) toBoard = (r, col) => new[] { (int)(r + 7), (int)col };
                else if (field == "bossR" && tr < 7 && tc > 10) toBoard = (r, col) => new[] { (int)(r + 7), (int)(20 - col) };
                if (toBoard == null) continue;
                foreach (var tileRaw in Arr(kv.Value) ?? new List<object>())
                {
                    var t = Arr(tileRaw);
                    if (t == null || t.Count < 2) continue;
                    var rc = toBoard(Num(t[0]), Num(t[1]));
                    int r = rc[0], col2 = rc[1];
                    if (r < 9 || r > 12 || col2 < 2 || col2 > 10) continue;
                    string k = MatchBoard.TileKey(r, col2);
                    outp[k] = outp.TryGetValue(k, out var n) ? n + 1 : 1;
                }
            }
            return outp;
        }

        sealed class LayoutResult
        {
            public List<object> units = new List<object>();
            public List<Dictionary<string, object>> rest = new List<Dictionary<string, object>>();
            public int nextUid;
        }

        /// <summary>`layout(gd, stageId, wanted, { field, colOffset, max, dirs, uid0 })`。</summary>
        static LayoutResult Layout(Corpus c, MatchGameData gd, string stageId, List<Dictionary<string, object>> wanted,
            string field = "normal", int colOffset = 0, int max = 12, bool dirs = true, int uid0 = 1)
        {
            var map = MatchBoard.BuildDeployMap(c.stages.TryGetValue(stageId, out var sv) ? Obj(sv) : null,
                new DeployMapOpts { field = field });
            var traffic = PathTraffic(c, stageId, field, colOffset);
            var pathList = traffic.Keys.Select(k => k.Split(',').Select(x => int.Parse(x)).ToArray()).ToList();
            double Dist(int r, int col) => pathList.Count > 0
                ? pathList.Min(p => Math.Max(Math.Abs(p[0] - r), Math.Abs(p[1] - col))) : 9;
            var used = new HashSet<string>(StringComparer.Ordinal);
            var units = new List<object>();
            var rest = new List<Dictionary<string, object>>();

            List<int[]> Tiles(string cls)
            {
                var outp = new List<int[]>();
                for (int r = 12; r >= 9; r--)
                    for (int col = 2; col <= 10; col++)
                        if (!used.Contains(MatchBoard.TileKey(r, col)) && MatchBoard.CanPlace(map, cls, r, col))
                            outp.Add(new[] { r, col });
                if (cls == "melee")
                    return outp.OrderByDescending(t => traffic.TryGetValue(MatchBoard.TileKey(t[0], t[1]), out var n) ? n : 0).ToList();
                double Rank(int r, int col) { var d = Dist(r, col); return d == 0 ? 1.5 : d; }
                return outp.OrderBy(t => Rank(t[0], t[1])).ToList();
            }

            Dictionary<string, object> RecOf(Dictionary<string, object> w)
            {
                string id = Str(Get(w, "chessId"));
                if (Truthy(Get(w, "standIn")) && gd.StandIn(id) is Dictionary<string, object> si) return si;
                return c.chess.TryGetValue(id ?? "", out var rec) ? Obj(rec) : null;
            }
            bool IsMelee(Dictionary<string, object> w) => MatchBoard.PositionClass(RecOf(w)) == "melee";
            double BlockCnt(Dictionary<string, object> w)
                => Num(Get(Obj(Get(RecOf(w), "stats")), "blockCnt"));

            var order = wanted
                .OrderByDescending(w => IsMelee(w) ? 1 : 0)
                .ThenByDescending(w => IsMelee(w) ? BlockCnt(w) : 0)
                .ToList();
            int uid = uid0;
            foreach (var w in order)
            {
                var rec = RecOf(w);
                var free = units.Count < max ? Tiles(MatchBoard.PositionClass(rec)) : new List<int[]>();
                if (free.Count == 0) { rest.Add(w); continue; }
                int r = free[0][0], col = free[0][1];
                used.Add(MatchBoard.TileKey(r, col));
                string dir = dirs && units.Count % 7 == 6
                    ? new[] { "UP", "LEFT", "DOWN" }[(units.Count / 7) % 3] : "RIGHT";
                var u = D("uid", (double)uid++, "kind", "chess", "chessId", Get(w, "chessId"),
                    "row", (double)r, "col", (double)col, "dir", dir,
                    "items", Get(w, "items") ?? new List<object>());
                if (Get(w, "skillIndex") != null) u["skillIndex"] = Get(w, "skillIndex");
                if (Get(w, "moduleId") != null) u["moduleId"] = Get(w, "moduleId");
                if (Truthy(Get(w, "standIn"))) u["standIn"] = true;
                else
                {
                    // DEFAULT_CULTIVATION（shared/potential.js）：默认玩家的潜能 / 练度
                    u["potential"] = (double)Potential.POTENTIAL_DEFAULT;
                    u["cultivate"] = (double)Potential.CULTIVATE_DEFAULT;
                }
                if (Get(w, "carryState") != null) u["carryState"] = Get(w, "carryState");
                units.Add(u);
            }
            // 已放置干员的可放置召唤物（补位替身不召唤）
            var tokens = new List<object>();
            foreach (var uRaw in units)
            {
                var u = Obj(uRaw);
                if (Truthy(Get(u, "standIn"))) continue;
                string chessId = Str(Get(u, "chessId"));
                var loadout = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(u, "skillIndex") != null) loadout["skillIndex"] = Get(u, "skillIndex");
                if (Get(u, "moduleId") != null) loadout["moduleId"] = Get(u, "moduleId");
                foreach (var t in gd.PlaceableTokens(chessId, loadout))
                {
                    string tokenId = Str(Get(t, "tokenId"));
                    int count = (int)Num(Get(t, "count"));
                    var trec = c.tokens.TryGetValue(tokenId ?? "", out var trv) ? Obj(trv) : null;
                    HashSet<string> allowed = null;
                    if (trec != null && Truthy(Get(trec, "ownerRange")))
                    {
                        var rec = c.chess.TryGetValue(chessId ?? "", out var rv) ? Obj(rv) : null;
                        var lo = LoadoutRecord.Resolve(rec, loadout);
                        var grid = LoadoutRecord.AttackRangeGrid(LoadoutRecord.Apply(rec, lo));
                        var cells = (grid ?? new List<Cell>()).Select(x => (object)new List<object> { (double)x.r, (double)x.c }).ToList();
                        allowed = MatchBoard.OwnerRangeKeys(cells, (int)Num(Get(u, "row")), (int)Num(Get(u, "col")),
                            Str(Get(u, "dir")));
                    }
                    for (int k = 0; k < Math.Min(count, 2); k++)
                    {
                        var free = Tiles(MatchBoard.PositionClass(trec))
                            .Where(rc => allowed == null || allowed.Contains(MatchBoard.TileKey(rc[0], rc[1]))).ToList();
                        if (free.Count == 0) break;
                        int r = free[0][0], col = free[0][1];
                        used.Add(MatchBoard.TileKey(r, col));
                        tokens.Add(D("uid", (double)uid++, "kind", "token", "tokenId", tokenId,
                            "ownerUid", Get(u, "uid"), "row", (double)r, "col", (double)col, "dir", Get(u, "dir")));
                    }
                }
            }
            return new LayoutResult { units = units.Concat(tokens).ToList(), rest = rest, nextUid = uid };
        }

        /// <summary>`bondsOf(gd, units, layers)`：棋盘上的盟约快照。</summary>
        static Dictionary<string, object> BondsOf(MatchGameData gd, List<object> units, Func<string, double> layers)
        {
            var ps = new MatchPlayerState();
            ps.hand = new List<Dictionary<string, object>>();
            ps.bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var uRaw in units)
            {
                var u = Obj(uRaw);
                if (u == null || !Equals(Get(u, "kind"), "chess")) continue;
                var items = (Arr(Get(u, "items")) ?? new List<object>())
                    .Select(id => (object)D("id", id)).ToList();
                ps.board.Set(MatchBoard.TileKey(Num(Get(u, "row")), Num(Get(u, "col"))),
                    D("kind", "chess", "id", Get(u, "chessId"), "items", items));
            }
            foreach (var id in gd.BondIds) ps.layers[id] = layers(id);
            return MatchBondsMeta.BondSnapshot(MatchBondsMeta.ComputeBonds(gd, ps));
        }

        static MatchWaves.WaveBuild NormalWave(MatchGameData gd, int round, double seed)
        {
            var setup = MatchWaves.SetupMatchWaves(gd, Rng.Create(Rng.DeriveSeed(seed, "setup")));
            return MatchWaves.BuildNormalWave(gd, Rng.Create(Rng.DeriveSeed(seed, "waves")), setup, round);
        }

        static Dictionary<string, object> PlayerInput(string pid, int seat, List<object> units,
            string side = "L", int colOffset = 0, Dictionary<string, object> bonds = null, string bandId = null,
            List<object> effects = null, Dictionary<string, object> deviceOverrides = null)
            => D("playerId", pid, "seat", (double)seat, "side", side, "colOffset", (double)colOffset,
                "units", units,
                "bonds", bonds ?? new Dictionary<string, object>(StringComparer.Ordinal),
                "bandId", bandId,
                "playerEffects", effects ?? new List<object>(),
                "deviceOverrides", deviceOverrides ?? new Dictionary<string, object>(StringComparer.Ordinal));

        static Dictionary<string, object> CardRef(string effectId, int n)
            => D("id", "choice:" + effectId + "#" + n, "key", "choice:" + effectId, "source", "choice",
                "params", D("prepOk", true), "data", D("effectId", effectId), "counter", null);

        static List<object> ExtraSpawns(MatchGameData gd, List<object> routes, IEnumerable<string> keys, int round,
            string pid, double t0 = 8, double step = 5)
        {
            var scale = gd.EnemyScale(round);
            var baseMods = MatchWaves.RoundMods(scale);
            var outp = new List<object>();
            int i = 0;
            foreach (var key in keys)
            {
                bool fly = MatchWaves.IsFlyKey(gd, key);
                int routeIndex = MatchWaves.RouteByMotion(routes, fly);
                if (routeIndex < 0) routeIndex = 0;
                var mods = new Dictionary<string, object>(baseMods, StringComparer.Ordinal) { ["slot"] = fly ? "NF" : "N" };
                var s = D("time", t0 + i * step, "enemyKey", key, "routeIndex", (double)routeIndex,
                    "count", 1.0, "interval", 0.0, "mods", mods, "ownerPlayerId", pid);
                if (i % 2 == 0)
                {
                    s["tag"] = "bounty";
                    s["bounty"] = D("coins", 2.0, "ownerPlayerId", pid);
                    mods["bountyCoins"] = 2.0;
                }
                outp.Add(s);
                i++;
            }
            return outp;
        }

        static Dictionary<string, object> Flags(MatchGameData gd, bool layerGains)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = layerGains };
            foreach (var kv in gd.Dp) outp[kv.Key] = kv.Value;
            return outp;
        }

        static Dictionary<string, object> RectDict(Rect r)
            => D("r0", (double)r.r0, "r1", (double)r.r1, "c0", (double)r.c0, "c1", (double)r.c1);

        static List<object> SpawnsTimes3(List<object> spawns, double timeLimit, string pid)
        {
            var outp = new List<object>();
            for (int k = 0; k < 3; k++)
                foreach (var sRaw in spawns)
                {
                    var s = new Dictionary<string, object>(Obj(sRaw), StringComparer.Ordinal);
                    s["time"] = Num(Get(Obj(sRaw), "time")) + k * JsRound(timeLimit / 4);
                    s["ownerPlayerId"] = pid;
                    outp.Add(s);
                }
            return outp;
        }

        static List<string> PlaceName(List<object> units)
            => units.Select(u => Str(Get(Obj(u), "chessId") ?? Get(Obj(u), "tokenId"))).ToList();

        static string JoinNames(List<object> units) => string.Join(" ", PlaceName(units));

        // ---------------------------------------------------------------------------------------------------------
        // 族

        public static List<Dictionary<string, object>> ScenariosOf(string family, Dictionary<string, object> data)
        {
            lock (Gate)
            {
                if (!ReferenceEquals(_dataRef, data)) { _dataRef = data; _cache.Clear(); }
                if (_cache.TryGetValue(family, out var cached)) return cached;
                var c = new Corpus(data);
                List<Dictionary<string, object>> list;
                switch (family)
                {
                    case "roster": list = Roster(c); break;
                    case "bonds": list = Bonds(c); break;
                    case "standins": list = StandIns(c); break;
                    case "fields": list = Fields(c); break;
                    case "diy": list = DiyScenarios(c); break;
                    default: list = new List<Dictionary<string, object>>(); break;
                }
                foreach (var sc in list) sc["fast"] = IsFast(family, sc);
                _cache[family] = list;
                return list;
            }
        }

        static readonly object Gate = new object();
        static Dictionary<string, object> _dataRef;
        static readonly Dictionary<string, List<Dictionary<string, object>>> _cache =
            new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);

        /// <summary>`isFast(sc)`（GOLDEN_FULL=1 之外的默认子集；试玩不用，但基线里有一格）。</summary>
        static bool IsFast(string family, Dictionary<string, object> sc)
        {
            switch (family)
            {
                case "standins": return Num(Get(sc, "pass")) == 0;
                case "bonds": return (Str(Get(sc, "id")) ?? "").EndsWith("-high", StringComparison.Ordinal);
                case "fields": return FastFields.Contains(Str(Get(sc, "id")) ?? "");
                default: return Num(Get(sc, "pass")) == 0;
            }
        }

        static List<Dictionary<string, object>> Roster(Corpus c)
        {
            // 每个可见棋子的每种配置，按变体轮 → 强度带 → id（稳定排序）
            var queue = new List<Dictionary<string, object>>();
            foreach (var rec in c.visible)
            {
                double band = Num(Get(rec, "tier")) + (Truthy(Get(rec, "isGolden")) ? 1 : 0);
                foreach (var v in VariantsOf(rec))
                {
                    var e = new Dictionary<string, object>(v, StringComparer.Ordinal) { ["band"] = band };
                    queue.Add(e);
                }
            }
            queue = queue.OrderBy(w => Num(Get(w, "v")))
                .ThenBy(w => Num(Get(w, "band")))
                .ThenBy(w => Str(Get(w, "chessId")) ?? "", StringComparer.Ordinal).ToList();
            var items = new Cursor(c.equips.Cast<object>());
            var bands = new Cursor(c.bandIds.Cast<object>());
            var cards = new Cursor(c.battleCards.Cast<object>());
            var scenarios = new List<Dictionary<string, object>>();
            int n = 0;
            while (queue.Count > 0)
            {
                int i = n++;
                string stageId = c.stageIds[i % c.stageIds.Count];
                string modeId = RosterModes[i % RosterModes.Length];
                var gd = c.Gd(modeId);
                var first = queue[0];
                var picked = new List<Dictionary<string, object>>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var w in queue)
                {
                    if (picked.Count >= 12) break;
                    string cid = Str(Get(w, "chessId"));
                    if (ids.Contains(cid) || Math.Abs(Num(Get(w, "band")) - Num(Get(first, "band"))) > 1) continue;
                    picked.Add(w);
                    ids.Add(cid);
                }
                var chunk = picked.Select((w, j) =>
                {
                    var e = new Dictionary<string, object>(w, StringComparer.Ordinal);
                    e["items"] = j % 3 == 2 ? L(items.Next(), items.Next()) : L(items.Next());
                    return e;
                }).ToList();
                var laid = Layout(c, gd, stageId, chunk, max: 12);
                if (laid.units.Count == 0) throw new Exception("roster: nothing fits on " + stageId);
                var placed = new HashSet<string>(laid.units
                    .Select(u => Obj(u)).Where(u => Equals(Get(u, "kind"), "chess"))
                    .Select(u => Str(Get(u, "chessId"))), StringComparer.Ordinal);
                for (int q = queue.Count - 1; q >= 0; q--)
                    if (picked.Contains(queue[q]) && placed.Contains(Str(Get(queue[q], "chessId")))) queue.RemoveAt(q);
                double band = picked.Where(w => placed.Contains(Str(Get(w, "chessId"))))
                    .Max(w => Num(Get(w, "band")));
                int round = BandRound[(int)band];
                double seed = Rng.DeriveSeed(20261005, "roster:" + i);
                var wave = NormalWave(gd, round, seed);
                const string pid = "p1";
                int visit = i / c.stageIds.Count;
                var maps = c.MapCardsFor(stageId);
                var deviceOverrides = maps.Count > 0 && visit % 2 == 1
                    ? Obj(Get(maps[((visit - 1) / 2) % maps.Count], "overrides"))
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                var effects = L(CardRef(Str(cards.Next()), 1), CardRef(Str(cards.Next()), 2));
                var nodes = laid.units;
                scenarios.Add(D(
                    "id", "roster-" + (i + 1).ToString("D3"),
                    "family", "roster", "kind", "normal", "modeId", modeId, "round", (double)round,
                    "stageId", stageId, "seed", seed, "pass", Num(Get(first, "v")),
                    "rect", RectDict(Geo.NORMAL_RECT), "timeLimit", wave.timeLimit,
                    "routes", wave.routes, "waveId", wave.templateId, "enemyOverrides", wave.overrides,
                    "flags", Flags(gd, true),
                    "players", L(PlayerInput(pid, 0, nodes,
                        bonds: BondsOf(gd, nodes, id => LayerSteps[i % LayerSteps.Length]),
                        bandId: Str(bands.Next()), effects: effects, deviceOverrides: deviceOverrides)),
                    "spawns", SpawnsTimes3(wave.spawns, wave.timeLimit, pid),
                    "about", "pass " + Num(Get(first, "v")) + " band " + band + ": " + JoinNames(nodes)));
            }
            // 每个非首领敌人进一场 pass-0 与另一场 later 的额外出怪
            var pass0 = scenarios.Where(s => Num(Get(s, "pass")) == 0).ToList();
            var later = scenarios.Where(s => Num(Get(s, "pass")) > 0).ToList();
            for (int j = 0; j < c.extraEnemies.Count; j++)
            {
                string key = c.extraEnemies[j];
                if (pass0.Count > 0) AddExtra(pass0[j % pass0.Count], key);
                if (later.Count > 0) AddExtra(later[(j * 7) % later.Count], key);
            }
            foreach (var sc in scenarios)
            {
                if (!(Get(sc, "_extra") is List<object> extra)) continue;
                var gd = c.Gd(Str(Get(sc, "modeId")));
                var spawns = (Arr(Get(sc, "spawns")) ?? new List<object>()).ToList();
                spawns.AddRange(ExtraSpawns(gd, Arr(Get(sc, "routes")) ?? new List<object>(),
                    extra.Cast<string>(), (int)Num(Get(sc, "round")), "p1"));
                sc["spawns"] = spawns;
                sc.Remove("_extra");
            }
            return scenarios;
        }

        static void AddExtra(Dictionary<string, object> sc, string key)
        {
            if (!(Get(sc, "_extra") is List<object> list)) sc["_extra"] = list = new List<object>();
            list.Add(key);
        }

        static List<Dictionary<string, object>> Bonds(Corpus c)
        {
            var scenarios = new List<Dictionary<string, object>>();
            var bondIds = c.bonds.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            var items = new Cursor(c.equips.Where(id => id.EndsWith("_b", StringComparison.Ordinal)).Cast<object>());
            var fillLow = new Cursor(c.visible
                .Where(x => !Truthy(Get(x, "isGolden")) && Num(Get(x, "tier")) >= 3 && Num(Get(x, "tier")) <= 4)
                .Select(x => (object)Str(Get(x, "chessId"))));
            var fillHigh = new Cursor(c.visible
                .Where(x => Truthy(Get(x, "isGolden")) && Num(Get(x, "tier")) >= 4 && Num(Get(x, "tier")) <= 5)
                .Select(x => (object)Str(Get(x, "chessId"))));
            int n = 0;
            foreach (var bondId in bondIds)
            {
                var bond = Obj(c.bonds[bondId]);
                var thRaw = Arr(Get(bond, "thresholds"));
                var th = thRaw != null && thRaw.Count > 0
                    ? thRaw.Select(v => Num(v)).ToList()
                    : new List<double> { Num(Get(bond, "activeCount")) > 0 ? Num(Get(bond, "activeCount")) : 1 };
                bool golden = Equals(Get(bond, "countMode"), "BOARD_ALL_CHESS")
                    || Equals(Get(bond, "thresholdTemplate"), "count_threshold_upward_golden");
                bool downward = Equals(Get(bond, "thresholdTemplate"), "count_threshold_downward");
                var pool = golden
                    ? c.visible.Where(x => Truthy(Get(x, "isGolden")))
                    : c.all.Where(x => (Arr(Get(x, "bonds")) ?? new List<object>()).Contains(bondId));
                var bases = new List<string>();
                foreach (var rec in pool.OrderByDescending(x => Truthy(Get(x, "visible")) ? 1 : 0)
                    .ThenBy(x => Str(Get(x, "chessId")) ?? "", StringComparer.Ordinal))
                {
                    string b = Str(Get(rec, "baseId"));
                    if (b != null && !bases.Contains(b)) bases.Add(b);
                }
                foreach (var level in new[] { "low", "high" })
                {
                    int i = n++;
                    string modeId = null;
                    for (int k = 0; k < BondModes.Length; k++)
                        if (k >= i % BondModes.Length && !c.Gd(BondModes[k]).ModeInactiveBonds.Contains(bondId))
                        { modeId = BondModes[k]; break; }
                    if (modeId == null)
                        modeId = BondModes.FirstOrDefault(m => !c.Gd(m).ModeInactiveBonds.Contains(bondId));
                    if (modeId == null) continue;
                    var gd = c.Gd(modeId);
                    string stageId = c.stageIds[(i * 3) % c.stageIds.Count];
                    int round = level == "low" ? 5 : 10;
                    double seed = Rng.DeriveSeed(20261005, "bond:" + bondId + ":" + level);
                    double want = level == "low" || downward ? th[0] : Math.Min(th[th.Count - 1], 10);
                    var picks = new List<string>();
                    foreach (var baseId in bases.Take((int)want))
                    {
                        var ids = c.all.Where(x => Str(Get(x, "baseId")) == baseId)
                            .Select(x => Str(Get(x, "chessId")))
                            .OrderBy(x => x, StringComparer.Ordinal).ToList();
                        if (ids.Count == 0) continue;
                        picks.Add((level == "high" || golden) && ids.Count > 1 ? ids[ids.Count - 1] : ids[0]);
                    }
                    if (bondId == "deputShip" && level == "high")
                        foreach (var baseId in bases.Take(2))
                            foreach (var rec in c.all.Where(x => Str(Get(x, "baseId")) == baseId))
                            {
                                string cid = Str(Get(rec, "chessId"));
                                if (!picks.Contains(cid)) picks.Add(cid);
                            }
                    if (bondId == "maniShip")
                        picks.AddRange(c.visible
                            .Where(x => !Truthy(Get(x, "isGolden")) && (Arr(Get(x, "bonds")) ?? new List<object>()).Contains("yanShip"))
                            .Take(2).Select(x => Str(Get(x, "chessId"))));
                    var fill = level == "low" || golden ? fillLow : fillHigh;
                    for (int guard = 0; picks.Count < 8 && guard < 200; guard++)
                    {
                        string id = (string)fill.Next();
                        var rec = c.chess.TryGetValue(id ?? "", out var rv) ? Obj(rv) : null;
                        if (rec == null) continue;
                        string baseId = Str(Get(rec, "baseId"));
                        if (picks.Any(p => c.chess.TryGetValue(p, out var pv) && Str(Get(Obj(pv), "baseId")) == baseId)
                            || (Arr(Get(rec, "bonds")) ?? new List<object>()).Contains(bondId)
                            || (golden && Truthy(Get(rec, "isGolden")))) continue;
                        picks.Add(id);
                    }
                    var wanted = picks.Select((id, j) => D("chessId", id,
                        "items", level == "high" && j < 4 ? L(items.Next()) : new List<object>())).ToList();
                    var laid = Layout(c, gd, stageId, wanted, max: 12, dirs: false);
                    var wave = NormalWave(gd, round, seed);
                    var bonds = BondsOf(gd, laid.units, id => id == bondId ? (level == "low" ? 1 : 999) : 0);
                    const string pid = "p1";
                    var spawns = wave.spawns.Select(sRaw =>
                    {
                        var s = new Dictionary<string, object>(Obj(sRaw), StringComparer.Ordinal);
                        s["ownerPlayerId"] = pid;
                        return (object)s;
                    }).ToList();
                    var mine = Obj(Get(bonds, bondId));
                    scenarios.Add(D(
                        "id", "bond-" + bondId + "-" + level, "family", "bonds", "kind", "normal",
                        "modeId", modeId, "round", (double)round, "stageId", stageId, "seed", seed,
                        "rect", RectDict(Geo.NORMAL_RECT), "timeLimit", wave.timeLimit,
                        "routes", wave.routes, "waveId", wave.templateId, "enemyOverrides", wave.overrides,
                        "flags", Flags(gd, true),
                        "players", L(PlayerInput(pid, 0, laid.units, bonds: bonds)),
                        "spawns", spawns,
                        "about", Str(Get(bond, "name")) + " " + level + ": tier "
                            + (mine != null ? Num(Get(mine, "tier")) : 0) + " layers "
                            + (mine != null ? Num(Get(mine, "layers")) : 0) + "; " + JoinNames(laid.units)));
                }
            }
            return scenarios;
        }

        static List<Dictionary<string, object>> StandIns(Corpus c)
        {
            var standInChess = c.all.Where(x => Equals(Get(x, "chessType"), "NORMAL") && !Truthy(Get(x, "isDiy"))
                && Get(Obj(Get(x, "backup")), "charId") is string bc && bc != Str(Get(x, "charId"))).ToList();
            var queue = standInChess.Select(rec => D("chessId", Get(rec, "chessId"), "standIn", true,
                "elite", Truthy(Get(rec, "isGolden")) ? 1.0 : 0.0,
                "band", Num(Get(rec, "tier")) + (Truthy(Get(rec, "isGolden")) ? 1 : 0))).ToList();
            queue = queue.OrderBy(w => Num(Get(w, "elite")))
                .ThenBy(w => Num(Get(w, "band")))
                .ThenBy(w => Str(Get(w, "chessId")) ?? "", StringComparer.Ordinal).ToList();
            var multiGd = c.Gd("mode_multi_normal");
            var ground = new Cursor(c.extraEnemies
                .Where(k => !Truthy(Get(Obj(c.enemies.TryGetValue(k, out var ev) ? ev : null), "tokenOnly"))
                    && !MatchWaves.IsFlyKey(multiGd, k)).Cast<object>());
            var items = new Cursor(c.equips.Cast<object>());
            var bands = new Cursor(c.bandIds.AsEnumerable().Reverse().Cast<object>());
            var scenarios = new List<Dictionary<string, object>>();
            int n = 0;
            while (queue.Count > 0)
            {
                int i = n++;
                string stageId = c.stageIds[(i * 3 + 1) % c.stageIds.Count];
                string modeId = RosterModes[(i + 2) % RosterModes.Length];
                var gd = c.Gd(modeId);
                var first = queue[0];
                var picked = new List<Dictionary<string, object>>();
                foreach (var w in queue)
                {
                    if (picked.Count >= 12) break;
                    if (picked.Any(x => Str(Get(x, "chessId")) == Str(Get(w, "chessId")))
                        || Math.Abs(Num(Get(w, "band")) - Num(Get(first, "band"))) > 1
                        || Num(Get(w, "elite")) != Num(Get(first, "elite"))) continue;
                    picked.Add(w);
                }
                var chunk = picked.Select(w =>
                {
                    var e = new Dictionary<string, object>(w, StringComparer.Ordinal);
                    e["items"] = L(items.Next());
                    return e;
                }).ToList();
                var laid = Layout(c, gd, stageId, chunk, max: 12);
                if (laid.units.Count == 0) throw new Exception("standins: nothing fits on " + stageId);
                var placed = new HashSet<string>(laid.units.Select(u => Str(Get(Obj(u), "chessId"))), StringComparer.Ordinal);
                for (int q = queue.Count - 1; q >= 0; q--)
                    if (picked.Contains(queue[q]) && placed.Contains(Str(Get(queue[q], "chessId")))) queue.RemoveAt(q);
                if (placed.Count == 0) throw new Exception("standins: no progress");
                double band = picked.Where(w => placed.Contains(Str(Get(w, "chessId"))))
                    .Max(w => Num(Get(w, "band")));
                int round = BandRound[(int)band];
                double seed = Rng.DeriveSeed(20261005, "standins:" + i);
                var wave = NormalWave(gd, round, seed);
                const string pid = "p1";
                var spawns = SpawnsTimes3(wave.spawns, wave.timeLimit, pid);
                var eight = Enumerable.Range(0, 8).Select(_ => (string)ground.Next()).ToList();
                spawns.AddRange(ExtraSpawns(gd, wave.routes, eight, round, pid, 6, 6));
                scenarios.Add(D(
                    "id", "standin-" + (i + 1).ToString("D2"),
                    "family", "standins", "kind", "normal", "modeId", modeId, "round", (double)round,
                    "stageId", stageId, "seed", seed, "pass", Num(Get(first, "elite")),
                    "rect", RectDict(Geo.NORMAL_RECT), "timeLimit", wave.timeLimit,
                    "routes", wave.routes, "waveId", wave.templateId, "enemyOverrides", wave.overrides,
                    "flags", Flags(gd, true),
                    "players", L(PlayerInput(pid, 0, laid.units,
                        bonds: BondsOf(gd, laid.units, id => LayerSteps[i % LayerSteps.Length]),
                        bandId: Str(bands.Next()))),
                    "spawns", spawns,
                    "about", (Num(Get(first, "elite")) != 0 ? "elite" : "normal") + " band " + band + " as stand-ins: "
                        + string.Join(" ", laid.units.Select(u =>
                            Str(Get(Obj(u), "chessId")) + "→" + (Str(Get(gd.StandIn(Str(Get(Obj(u), "chessId"))), "charId")) ?? "?")))));
            }
            return scenarios;
        }

        // ---------------------------------------------------------------------------------------------------------
        // family: fields（最终攻防 / 隐藏核心的首领场地与联防）

        static readonly HashSet<string> FastFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "boss-boss_1-pair", "boss-boss_4-solo", "boss-boss_7-pair", "hidden-boss_9-pair", "unite-1", "unite-2",
        };

        /// <summary>`KITTED_CHARS`：预备干员（GENERIC_KIT_CHARS）+ 补位套件 + 自选 operator kits。</summary>
        static readonly HashSet<string> KittedChars = BuildKittedChars();

        static HashSet<string> BuildKittedChars()
        {
            var set = new HashSet<string>(StringComparer.Ordinal)
            {
                "char_600_cpione", "char_601_cguard", "char_602_cdfend", "char_603_csnipe",
                "char_604_ccast", "char_605_cmedic", "char_606_csuppo", "char_607_cspec",
                "char_608_acpion", "char_609_acguad", "char_610_acfend", "char_611_acnipe",
                "char_612_accast", "char_613_acmedc", "char_614_acsupo", "char_615_acspec", "char_617_sharp2",
            };
            foreach (var id in Kits.OperatorKitIds) set.Add(id);
            return set;
        }

        static List<Dictionary<string, object>> Fields(Corpus c)
        {
            var scenarios = new List<Dictionary<string, object>>();
            var elites = c.visible.Where(x => Truthy(Get(x, "isGolden")) && Num(Get(x, "tier")) >= 4)
                .OrderByDescending(x => Num(Get(x, "tier")))
                .ThenBy(x => Str(Get(x, "chessId")) ?? "", StringComparer.Ordinal).ToList();
            var teams = new Cursor(elites.Select(x => (object)Str(Get(x, "chessId"))));
            var items = new Cursor(c.equips.Where(id => id.EndsWith("_b", StringComparison.Ordinal)).Cast<object>());
            var bands = new Cursor(c.bandIds.AsEnumerable().Reverse().Cast<object>());

            LayoutResult Team(MatchGameData gd, string stageId, string field, int uid0, int n = 10, int colOffset = 0)
            {
                var wanted = new List<Dictionary<string, object>>();
                for (int k = 0; k < n; k++)
                    wanted.Add(D("chessId", teams.Next(),
                        "items", k < 6 ? L(items.Next(), items.Next()) : new List<object>()));
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var uniq = wanted.Where(w => seen.Add(Str(Get(w, "chessId")))).ToList();
                return Layout(c, gd, stageId, uniq, field, colOffset, n, true, uid0);
            }

            int seq = 0;
            foreach (var bossId in c.bossIds)
            {
                var bossRec = c.bosses.TryGetValue(bossId, out var bv) ? Obj(bv) : null;
                bool hidden = Truthy(Get(bossRec, "hidden"));
                foreach (var solo in new[] { false, true })
                {
                    int i = seq++;
                    string modeId = solo
                        ? (i % 4 < 2 ? "mode_single_hard" : "mode_single_abyss")
                        : (i % 4 < 2 ? "mode_multi_hard" : "mode_multi_abyss");
                    var gd = c.Gd(modeId);
                    int round = hidden ? (gd.HiddenRound ?? gd.BossRound) : gd.BossRound;
                    string stageId = c.stageIds[(i * 5) % c.stageIds.Count];
                    double seed = Rng.DeriveSeed(20261005, "boss:" + bossId + ":" + (solo ? "s" : "p"));
                    var setup = MatchWaves.SetupMatchWaves(gd, Rng.Create(Rng.DeriveSeed(seed, "setup")));
                    var wave = MatchWaves.BuildBossWave(gd, Rng.Create(Rng.DeriveSeed(seed, "waves")),
                        setup, round, bossId, solo);
                    var pids = solo ? new[] { "p1" } : new[] { "p1", "p2" };
                    int uid = 1;
                    var players = new List<object>();
                    for (int j = 0; j < pids.Length; j++)
                    {
                        var t = Team(gd, stageId, j == 0 ? "bossL" : "bossR", uid);
                        uid = t.nextUid;
                        var input = PlayerInput(pids[j], j, t.units,
                            side: j == 0 ? "L" : "R", colOffset: j == 0 ? 0 : 8,
                            bonds: BondsOf(gd, t.units, _ => 20 * (j + 1)), bandId: Str(bands.Next()));
                        input["lpForBoss"] = 60.0;
                        players.Add(input);
                    }
                    double pool = gd.BossPoolHp(bossId, pids.Length);
                    var flags = Flags(gd, false);
                    flags["enemyScale"] = gd.EnemyScale(round);
                    var spawns = wave.spawns.Select(s => (object)new Dictionary<string, object>(Obj(s), StringComparer.Ordinal)).ToList();
                    scenarios.Add(D(
                        "id", (hidden ? "hidden-" : "boss-") + bossId + "-" + (solo ? "solo" : "pair"),
                        "family", "fields", "kind", hidden ? "hidden" : "boss", "modeId", modeId, "round", (double)round,
                        "stageId", stageId, "seed", seed,
                        "rect", RectDict(Geo.BOSS_RECT), "timeLimit", double.PositiveInfinity,
                        "routes", wave.routes, "waveId", wave.templateId, "enemyOverrides", wave.overrides,
                        "flags", flags, "bossId", bossId,
                        "boss", D("poolHp", pool, "poolMax", pool), "fieldId", "b1", "cap", 200.0,
                        "players", players, "spawns", spawns,
                        "about", Str(Get(bossRec, "name")) + " " + (solo ? "solo" : "pair") + " pool "
                            + pool.ToString("G17", System.Globalization.CultureInfo.InvariantCulture) + ": "
                            + string.Join(" | ", players.Select(p => JoinNames(Arr(Get(Obj(p), "units")) ?? new List<object>())))));
                }
            }
            // 联防：1 / 2 名帮手；漏怪来自本回合真实波次（含只召唤的敌种与悬赏）
            foreach (var helpers in new[] { 1, 2 })
            {
                int i = seq++;
                string modeId = helpers == 1 ? "mode_multi_normal" : "mode_multi_hard";
                var gd = c.Gd(modeId);
                int round = helpers == 1 ? 7 : 11;
                string stageId = c.stageIds[(i * 5) % c.stageIds.Count];
                double seed = Rng.DeriveSeed(20261005, "unite:" + helpers);
                var src = NormalWave(gd, round, seed);
                var leakers = helpers == 1 ? new[] { "p2", "p3" } : new[] { "p3", "p4" };
                var keys = src.spawns.Select(s => Str(Get(Obj(s), "enemyKey"))).Where(k => k != null)
                    .Distinct(StringComparer.Ordinal).ToList();
                var tokenOnly = c.enemies.Where(kv => Truthy(Get(Obj(kv.Value), "tokenOnly")))
                    .Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
                var leaked = new List<Dictionary<string, object>>();
                for (int j = 0; j < keys.Count; j++)
                {
                    var srcSpawn = src.spawns.Select(s => Obj(s)).FirstOrDefault(s => Str(Get(s, "enemyKey")) == keys[j]);
                    leaked.Add(D("enemyKey", keys[j],
                        "mods", CopyMods(Get(srcSpawn, "mods")), "sourcePlayerId", leakers[j % 2]));
                }
                for (int j = 0; j < 6; j++)
                    leaked.Add(D("enemyKey", keys[j % keys.Count],
                        "mods", CopyMods(Get(Obj(src.spawns[0]), "mods")), "sourcePlayerId", leakers[j % 2]));
                leaked.Add(D("enemyKey", tokenOnly.Count >= helpers ? tokenOnly[helpers - 1] : null,
                    "mods", null, "sourcePlayerId", leakers[0], "isToken", true));
                var bountyMods = CopyMods(Get(Obj(src.spawns[0]), "mods"));
                bountyMods["bountyCoins"] = 3.0;
                leaked.Add(D("enemyKey", keys[0], "mods", bountyMods, "sourcePlayerId", leakers[1],
                    "bounty", D("coins", 3.0, "ownerPlayerId", leakers[1]), "tag", "bounty"));
                var wave = MatchWaves.BuildUniteWave(gd, leaked, helpers, src.timeLimit);
                int uid = 1;
                var players = new List<object>();
                for (int h = 0; h < helpers; h++)
                {
                    int colOffset = helpers > 1 && h == 0 ? 8 : 0;
                    var t = Team(gd, stageId, "normal", uid, 8, colOffset);
                    uid = t.nextUid;
                    for (int k = 0; k < t.units.Count; k++)
                    {
                        var u = Obj(t.units[k]);
                        u["carryState"] = Equals(Get(u, "kind"), "token")
                            ? (object)D("sp", 3.0)
                            : k == 2 ? (object)D("down", true)
                            : D("hpPct", new double[] { 1, 0.55, 1, 0.3, 0.8 }[k % 5], "sp", (double)((k * 7) % 20));
                    }
                    players.Add(PlayerInput("p" + (h + 1), h, t.units, colOffset: colOffset,
                        bonds: BondsOf(gd, t.units, _ => 5 + 30 * h), bandId: Str(bands.Next())));
                }
                scenarios.Add(D(
                    "id", "unite-" + helpers, "family", "fields", "kind", "unite", "modeId", modeId,
                    "round", (double)round, "stageId", stageId, "seed", seed,
                    "rect", RectDict(Geo.UNITE_RECT), "timeLimit", src.timeLimit,
                    "routes", Get(wave, "routes"), "waveId", Get(wave, "templateId"), "enemyOverrides", src.overrides,
                    "flags", Flags(gd, false), "fieldId", "u", "players", players, "spawns", Get(wave, "spawns"),
                    "about", "联防 " + helpers + " helper(s), " + leaked.Count + " leaked: "
                        + string.Join(" | ", players.Select(p => JoinNames(Arr(Get(Obj(p), "units")) ?? new List<object>())))));
            }
            return scenarios;
        }

        static Dictionary<string, object> CopyMods(object v)
            => v is Dictionary<string, object> d ? new Dictionary<string, object>(d, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);

        // ---------------------------------------------------------------------------------------------------------
        // family: diy（自选编队：一个自选槽 + 它的 diy 选择）

        static List<Dictionary<string, object>> DiyScenarios(Corpus c)
        {
            var configs = DiyConfigs(c, out var diyData);
            var scenarios = new List<Dictionary<string, object>>();
            if (configs == null) return scenarios;
            var firstOf = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0, n = 0; i < configs.Count; i += 12, n++)
            {
                var chunk = configs.Skip(i).Take(12).ToList();
                string stageId = c.stageIds[n % c.stageIds.Count];
                string modeId = RosterModes[n % RosterModes.Length];
                var gd = c.Gd(modeId);
                var turn = new Dictionary<double, int>();
                var wanted = new List<Dictionary<string, object>>();
                foreach (var cfg in chunk)
                {
                    double tier = Num(Get(cfg, "tier"));
                    bool elite = Truthy(Get(cfg, "elite"));
                    var slots = Diy.DiySlotIds(diyData)
                        .Where(id => Diy.DiySlot(id, diyData) is DiySlotInfo si && si.tier == tier).ToList();
                    int at = turn.TryGetValue(tier, out var tv) ? tv + 1 : 0;
                    turn[tier] = at;
                    string baseId = slots.Count > 0 ? slots[at % slots.Count] : null;
                    var slot = baseId != null ? Diy.DiySlot(baseId, diyData) : null;
                    string chessId = elite ? slot?.goldenId : baseId;
                    var pick = Obj(Get(cfg, "pick"));
                    var rec = chessId != null && c.chess.TryGetValue(chessId, out var rv2)
                        ? Diy.DiyRecordOf(Obj(rv2), pick, diyData) : null;
                    if (rec == null)
                        throw new Exception("diy: " + Str(Get(pick, "charId")) + " is no legal pick of " + chessId);
                    wanted.Add(D("chessId", chessId, "diy", pick, "rec", rec,
                        "band", tier + (elite ? 1 : 0)));
                }
                var units = DiyLayout(c, stageId, wanted);
                if (units.Count != wanted.Count)
                    throw new Exception("diy: " + (wanted.Count - units.Count) + " pieces do not fit on " + stageId);
                int round = BandRound[(int)wanted.Max(w => Num(Get(w, "band")))];
                double seed = Rng.DeriveSeed(20261005, "diy:" + n);
                var wave = NormalWave(gd, round, seed);
                const string pid = "p1";
                var groups = chunk.Select(g => Str(Get(g, "group"))).Where(g => g != null)
                    .Distinct(StringComparer.Ordinal).ToList();
                double pass = groups.Any(g => !firstOf.Contains(g)) ? 0 : 1;
                foreach (var g in groups) firstOf.Add(g);
                scenarios.Add(D(
                    "id", "diy-" + (n + 1).ToString("D3"), "family", "diy", "kind", "normal",
                    "modeId", modeId, "round", (double)round, "stageId", stageId, "seed", seed, "pass", pass,
                    "rect", RectDict(Geo.NORMAL_RECT), "timeLimit", wave.timeLimit,
                    "routes", wave.routes, "waveId", wave.templateId, "enemyOverrides", wave.overrides,
                    "flags", Flags(gd, true),
                    "players", L(PlayerInput(pid, 0, units)),
                    "spawns", SpawnsTimes3(wave.spawns, wave.timeLimit, pid),
                    "about", string.Join(" ", units.Select(u => DiyAbout(Obj(u))))));
            }
            return scenarios;
        }

        static string DiyAbout(Dictionary<string, object> u)
        {
            string chess = Str(Get(u, "chessId")) ?? "";
            if (chess.StartsWith("chess_char_", StringComparison.Ordinal)) chess = chess.Substring("chess_char_".Length);
            var diy = Obj(Get(u, "diy")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string charId = Str(Get(diy, "charId")) ?? "";
            int cut = charId.IndexOf("_", "char_".Length, StringComparison.Ordinal);
            if (charId.StartsWith("char_", StringComparison.Ordinal) && cut > 0) charId = charId.Substring(cut + 1);
            string text = chess + "=" + charId;
            if (Get(diy, "skillIndex") is double si && IsInt(si)) text += "/S" + (si + 1);
            string equip = Str(Get(diy, "uniEquipId"));
            if (equip != null) text += "/" + (equip.StartsWith("uniequip_", StringComparison.Ordinal) ? equip.Substring("uniequip_".Length) : equip);
            return text;
        }

        static List<Dictionary<string, object>> DiyConfigs(Corpus c, out IDiyData diyData)
        {
            var backups = Obj(Get(c.data, "backups"));
            var diy = Obj(Get(backups, "diy"));
            diyData = new DiyData { chess = c.chess, backups = backups };
            if (diy == null) return null;
            var outp = new List<Dictionary<string, object>>();
            var owned = new HashSet<string>((Arr(Get(diy, "ownedPool")) ?? new List<object>()).OfType<string>(),
                StringComparer.Ordinal);
            foreach (var charId in Kits.OperatorKitIds)
            {
                if (!owned.Contains(charId)) continue;
                foreach (var tier in Diy.DIY_TIERS)
                {
                    foreach (var elite in new[] { false, true })
                    {
                        var slotRec = DiySlotRec(c, diyData, tier, elite);
                        var form = StandIn.UnitForm(backups, charId, Obj(Get(slotRec, "status")));
                        if (form == null) continue;
                        var mods = new List<object> { null };
                        if (elite)
                            mods.AddRange((Arr(Get(form, "modules")) ?? new List<object>())
                                .OfType<Dictionary<string, object>>().Select(m => Get(m, "uniEquipId")));
                        foreach (var uni in mods)
                            foreach (var s in (Arr(Get(form, "skills")) ?? new List<object>()).OfType<Dictionary<string, object>>())
                                outp.Add(D("tier", tier, "elite", elite,
                                    "pick", D("charId", charId, "skillIndex", Get(s, "index"), "uniEquipId", uni),
                                    "group", "operator"));
                    }
                }
            }
            var protos = Obj(Get(diy, "prototypes"));
            foreach (var tier in Diy.DIY_TIERS)
            {
                var list = Arr(Get(protos, tier.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                foreach (var raw in list ?? new List<object>())
                {
                    string charId = Str(raw);
                    if (charId == null || !KittedChars.Contains(charId)) continue;
                    foreach (var elite in new[] { false, true })
                        outp.Add(D("tier", tier, "elite", elite, "pick", D("charId", charId), "group", "prototype"));
                }
            }
            return outp;
        }

        static Dictionary<string, object> DiySlotRec(Corpus c, IDiyData data, double tier, bool elite)
        {
            foreach (var id in Diy.DiySlotIds(data))
            {
                var slot = Diy.DiySlot(id, data);
                if (slot == null || slot.tier != tier) continue;
                return elite ? slot.golden : slot.normal;
            }
            return null;
        }

        /// <summary>`diyLayout(stageId, wanted)`：与 layout 同一套摆位，但类别读自合成记录、不召唤、只放自选棋子。</summary>
        static List<object> DiyLayout(Corpus c, string stageId, List<Dictionary<string, object>> wanted)
        {
            var map = MatchBoard.BuildDeployMap(c.stages.TryGetValue(stageId, out var sv) ? Obj(sv) : null,
                new DeployMapOpts { field = "normal" });
            var traffic = PathTraffic(c, stageId, "normal", 0);
            var pathList = traffic.Keys.Select(k => k.Split(',').Select(x => int.Parse(x)).ToArray()).ToList();
            double Dist(int r, int col) => pathList.Count > 0
                ? pathList.Min(p => Math.Max(Math.Abs(p[0] - r), Math.Abs(p[1] - col))) : 9;
            var used = new HashSet<string>(StringComparer.Ordinal);
            List<int[]> Tiles(string cls)
            {
                var outp = new List<int[]>();
                for (int r = 12; r >= 9; r--)
                    for (int col = 2; col <= 10; col++)
                        if (!used.Contains(MatchBoard.TileKey(r, col)) && MatchBoard.CanPlace(map, cls, r, col))
                            outp.Add(new[] { r, col });
                if (cls == "melee")
                    return outp.OrderByDescending(t => traffic.TryGetValue(MatchBoard.TileKey(t[0], t[1]), out var n) ? n : 0).ToList();
                double Rank(int r, int col) { var d = Dist(r, col); return d == 0 ? 1.5 : d; }
                return outp.OrderBy(t => Rank(t[0], t[1])).ToList();
            }
            string Cls(Dictionary<string, object> w) => MatchBoard.PositionClass(Obj(Get(w, "rec")));
            var order = wanted
                .OrderByDescending(w => Cls(w) == "melee" ? 1 : 0)
                .ThenByDescending(w => Cls(w) == "melee" ? Num(Get(Obj(Get(Obj(Get(w, "rec")), "stats")), "blockCnt")) : 0)
                .ToList();
            var units = new List<object>();
            int uid = 1;
            foreach (var w in order)
            {
                var free = Tiles(Cls(w));
                if (free.Count == 0) continue;
                int r = free[0][0], col = free[0][1];
                used.Add(MatchBoard.TileKey(r, col));
                string dir = units.Count % 7 == 6 ? new[] { "UP", "LEFT", "DOWN" }[(units.Count / 7) % 3] : "RIGHT";
                var u = D("uid", (double)uid++, "kind", "chess", "chessId", Get(w, "chessId"),
                    "diy", new Dictionary<string, object>(Obj(Get(w, "diy")), StringComparer.Ordinal),
                    "row", (double)r, "col", (double)col, "dir", dir, "items", new List<object>());
                var rec = Obj(Get(w, "rec"));
                if (!Truthy(Get(rec, "diyProto")))
                {
                    u["potential"] = (double)Potential.POTENTIAL_DEFAULT;
                    u["cultivate"] = (double)Potential.CULTIVATE_DEFAULT;
                }
                units.Add(u);
            }
            return units;
        }
    }
}
