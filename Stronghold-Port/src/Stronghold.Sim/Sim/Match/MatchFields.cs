// Stronghold.Sim / Match/MatchFields.cs
//
// 逐行移植自原工程 server/match/fields.js 的**客户端结果校验面**（DESIGN §14 "Result validation"）：
//   * `specBounds(spec, gd)` —— 从 spec 推出的上界：每个敌人键的排班数、联防来源数、内容追加（分裂 / 召唤）的
//     后代上界、不计数键、每个玩家的单位 uid / 名字 / 可上场单位 / 起始层数与层允许；
//   * `uniteBillBounds(spawns, gd)` —— 联防的实时 ×N 钳制（只读 keySourceCounts）；
//   * `validateClientResult(spec, raw, gd)` —— 把客户端战报重建为白名单字段，任何不可信的值给出拒绝原因。
// 服务器实跑（FieldRunner / HeadlessJob / 调度）属于运行时管线，留给后续批次。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一个玩家在 spec 里可用的单位面。</summary>
    public sealed class FieldsPlayerBounds
    {
        public Dictionary<int, string> chess = new Dictionary<int, string>();
        public Dictionary<int, string> all = new Dictionary<int, string>();
        public Dictionary<int, string> names = new Dictionary<int, string>();
        public HashSet<string> defIds = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>阵容 / 策略 / 效果 / 装备能点名的盟约（gd 为 null 时是 null）。</summary>
        public HashSet<string> bonds;
        public Dictionary<string, double> startLayers = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> layerAllow = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>规程 指令：本场持续存在的宝箱标记（战果 commandChests 的校验基准）。</summary>
        public List<Dictionary<string, object>> commandMarks = new List<Dictionary<string, object>>();
    }

    public sealed class FieldsBounds
    {
        public Dictionary<string, int> keyCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> keySourceCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> derivedSourceCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        public HashSet<string> uncountedKeys = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> derived = new HashSet<string>(StringComparer.Ordinal);
        public int spawnCount;
        public double bountyCoins;
        public HashSet<string> sources = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, FieldsPlayerBounds> players = new Dictionary<string, FieldsPlayerBounds>(StringComparer.Ordinal);
        public int maxTotal;
        public double layerCap;
        public double maxTime;
    }

    public static class MatchFields
    {
        public const int MAX_TICKS_PER_INTERVAL = 8;
        public const double INTERVAL_MS = 1000.0 / 30.0;
        public const double GAME_SPEED = 2;
        public const double HARD_CAP_SECONDS = 3700;
        /// <summary>客户端场地的战果宽限（`fields.js RESULT_GRACE_MS`）：时限到了再等 15 秒才由服务端接管。</summary>
        public const double RESULT_GRACE_MS = 15000;
        /// <summary>场地授权人这么久没有进度就交棒（`BOSS_SILENCE_MS`）。</summary>
        public const double BOSS_SILENCE_MS = 12000;

        /// <summary>
        /// 快照的线帧：每个帧都是 `{ t: '<type>', …payload }`，所以快照的局内时间走 `gt`（游戏秒）。
        /// `b.snap` 帧带同一个 `gt`。
        /// </summary>
        public static Dictionary<string, object> SnapFrame(string fieldId, Dictionary<string, object> snap)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (snap != null)
                foreach (var kv in snap)
                    if (kv.Key != "t") outp[kv.Key] = kv.Value;
            object gt = Get(snap, "t");
            bool finite = gt is double d && !double.IsNaN(d) && !double.IsInfinity(d);
            outp["t"] = "b.snap";
            outp["fieldId"] = fieldId;
            outp["gt"] = finite ? (double)gt : 0.0;
            return outp;
        }

        static readonly Regex ENEMY_KEY_RE = new Regex("enemy_[A-Za-z0-9_]+", RegexOptions.CultureInvariant);
        static readonly Regex WORD_RE = new Regex("[A-Za-z][A-Za-z0-9_]*", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        static bool Truthy(object v) => Json.Truthy(v);
        static double NumOrZero(object v)
        {
            double n = Json.Num(v, double.NaN);
            return double.IsNaN(n) ? 0 : n;
        }
        static bool FiniteIn(object v, double lo, double hi)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= lo && d <= hi;

        /// <summary>`Math.max(1, Math.min(10_000, Math.floor(Number(count) || 1)))`。</summary>
        static int SpawnCount(object count)
        {
            double n = Json.Num(count, double.NaN);
            if (double.IsNaN(n) || n == 0) n = 1;
            return (int)Math.Max(1, Math.Min(10000, Math.Floor(n)));
        }

        /// <summary>追赶上限：2 倍速下 8，提速时按比例。</summary>
        public static double MaxTicksPerInterval(double speed)
            => Math.Max(MAX_TICKS_PER_INTERVAL, Math.Ceiling((double.IsNaN(speed) || speed == 0 ? GAME_SPEED : speed) * 4));

        /// <summary>战场完全跑不起来时的每位玩家空结果（绝不惩罚玩家）。</summary>
        public static Dictionary<string, object> EmptyPerPlayer()
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = 0.0, ["total"] = 0.0, ["resolved"] = 0.0, ["leaked"] = new List<object>(),
                ["perfect"] = true, ["layerGains"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["coins"] = 0.0, ["damageDealt"] = 0.0, ["bossDamage"] = 0.0, ["healingDone"] = 0.0,
                ["deaths"] = 0.0, ["unitsEnd"] = new List<object>(), ["unitStats"] = new List<object>(),
            };

        /// <summary>战场完全跑不起来时的替换结果（绝不惩罚玩家）。</summary>
        public static Dictionary<string, object> SyntheticResult(List<string> players, Dictionary<string, object> bossBy = null,
            double time = 0)
        {
            var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pid in players ?? new List<string>())
            {
                var e = EmptyPerPlayer();
                e["bossDamage"] = bossBy != null && bossBy.TryGetValue(pid, out var bv) ? Math.Max(0, NumOrZero(bv)) : 0;
                perPlayer[pid] = e;
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = time, ["reason"] = "forced", ["perPlayer"] = perPlayer,
                ["killed"] = 0.0, ["total"] = 0.0, ["errors"] = 0.0, ["synthetic"] = true,
            };
        }

        // ---- 派生键 / 后代 ------------------------------------------------------------------------------------------

        /// <summary>一个敌人记录里提到的、真的存在的其它敌人键（召唤 / 分裂 / 变身）。</summary>
        static List<string> DerivedKeys(IMatchGameData gd, string key, Dictionary<string, List<string>> memo)
        {
            if (gd == null) return new List<string>();
            if (memo.TryGetValue(key, out var cached)) return cached;
            var outp = new HashSet<string>(StringComparer.Ordinal);
            var rec = gd.Enemy(key);
            if (rec != null)
            {
                string text = JsJson.Stringify(rec);
                foreach (Match m in ENEMY_KEY_RE.Matches(text))
                {
                    var k = m.Value;
                    if (k != key && gd.Enemy(k) != null) outp.Add(k);
                }
            }
            var list = outp.OrderBy(x => x, StringComparer.Ordinal).ToList();
            memo[key] = list;
            return list;
        }

        /// <summary>一个 `parent` 最多留下几只 `child`（数据的天赋给了上限时；否则 null）。</summary>
        static int? OffspringPerParent(IMatchGameData gd, string parent, string child)
        {
            var rec = gd?.Enemy(parent);
            var t = Obj(rec, "talents");
            var bbStr = Obj(t, "bbStr");
            if (t == null || bbStr == null) return null;
            var bb = Obj(t, "bb");
            int? n = null;
            foreach (var kv in bbStr)
            {
                if (!Equals(kv.Value, child)) continue;
                if (!kv.Key.EndsWith(".enemy_key", StringComparison.Ordinal)) continue;
                var prefix = kv.Key.Substring(0, kv.Key.Length - ".enemy_key".Length);
                double cnt = NumOrZero(Json.Get(bb, prefix + ".cnt"));
                if (!double.IsNaN(cnt) && !double.IsInfinity(cnt) && cnt > 0)
                    n = (n ?? 0) + (int)Math.Max(1, Math.Ceiling(cnt));
                else if (prefix == "DeathRattle") n = (n ?? 0) + 1;
                else return null;
            }
            return n;
        }

        sealed class SummonIndex
        {
            public Dictionary<string, List<string>> byOwner = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            public List<string> ownerless = new List<string>();
        }

        static SummonIndex SummonIndexOf(IMatchGameData gd)
        {
            var idx = new SummonIndex();
            var tokens = Obj(gd?.Raw, "tokens");
            if (tokens == null) return idx;
            foreach (var kv in tokens)
            {
                var t = kv.Value as Dictionary<string, object>;
                var owners = (Arr(t, "owners") ?? new List<object>()).OfType<string>().ToList();
                if (owners.Count == 0) idx.ownerless.Add(kv.Key);
                foreach (var o in owners)
                {
                    if (!idx.byOwner.TryGetValue(o, out var list)) idx.byOwner[o] = list = new List<string>();
                    list.Add(kv.Key);
                }
            }
            return idx;
        }

        static List<string> SummonsOf(IMatchGameData gd, string chessId, SummonIndex idx)
        {
            if (gd == null || chessId == null) return new List<string>();
            var rec = gd.Chess(chessId);
            var outp = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in (Arr(rec, "tokens") ?? new List<object>()).OfType<string>()) outp.Add(t);
            foreach (var id in new object[] { chessId, Get(rec, "baseId"), Get(rec, "goldenId") })
            {
                if (id is string sid && idx.byOwner.TryGetValue(sid, out var list))
                    foreach (var t in list) outp.Add(t);
            }
            return outp.ToList();
        }

        static List<string> DiySummonsOf(IMatchGameData gd, string slotId, Dictionary<string, object> pick)
        {
            var tokens = Obj(Obj(gd?.Raw, "backups"), "tokens");
            var slot = gd != null && slotId != null ? gd.Chess(slotId) : null;
            if (tokens == null || slot == null || pick == null || !(Get(pick, "charId") is string)) return new List<string>();
            var owner = Diy.DiyTokenOwner((string)Get(pick, "charId"), Obj(slot, "status"));
            return tokens.Keys.Where(id =>
                Arr(tokens[id] as Dictionary<string, object>, "owners") is List<object> owners && owners.OfType<string>().Contains(owner))
                .ToList();
        }

        // ---- 层允许 -------------------------------------------------------------------------------------------------

        static string RecJson(object rec) => rec == null ? "" : JsJson.Stringify(rec);

        /// <summary>这名玩家的一场 IN_BATTLE 层收益可以点名的盟约。</summary>
        static HashSet<string> LayerBondsOf(Dictionary<string, object> p, IMatchGameData gd)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            var bonds = Obj(p, "bonds");
            if (bonds != null) foreach (var k in bonds.Keys) outp.Add(k);
            if (gd == null) return outp;
            var texts = new List<string> { RecJson(Get(p, "playerEffects")), RecJson(Get(p, "bonds")) };
            var bandId = Get(p, "bandId") as string;
            var band = bandId != null ? gd.Band(bandId) : null;
            if (band != null)
            {
                texts.Add(RecJson(band));
                if (Get(band, "effectId") is string effId) texts.Add(RecJson(gd.Effect(effId)));
            }
            foreach (var uRaw in Arr(p, "units") ?? new List<object>())
            {
                var u = uRaw as Dictionary<string, object>;
                if (u == null) continue;
                if (Equals(Get(u, "kind"), "token")) { texts.Add(RecJson(gd.Token(Get(u, "tokenId") as string))); continue; }
                texts.Add(RecJson(gd.Chess(Get(u, "chessId") as string)));
                foreach (var it in (Arr(u, "items") ?? new List<object>()).OfType<string>())
                    texts.Add(RecJson(gd.Item(it)));
            }
            foreach (var t in texts)
                foreach (Match m in WORD_RE.Matches(t))
                    if (!outp.Contains(m.Value) && gd.Bond(m.Value) != null) outp.Add(m.Value);
            return outp;
        }

        /// <summary>玩家的 IN_BATTLE 层特质在这一场里最多能为每条盟约加多少（Infinity = 无上限）。</summary>
        static Dictionary<string, double> LayerAllowanceOf(Dictionary<string, object> p, IMatchGameData gd)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            if (gd == null) return outp;
            var units = (Arr(p, "units") ?? new List<object>()).OfType<Dictionary<string, object>>()
                .Where(u => !Equals(Get(u, "kind"), "token") && Get(u, "chessId") is string)
                .ToList();
            var lineup = new HashSet<string>(StringComparer.Ordinal);
            var bonds = Obj(p, "bonds");
            if (bonds != null) foreach (var k in bonds.Keys) lineup.Add(k);
            foreach (var u in units)
                foreach (var b in (Arr(gd.Chess(Get(u, "chessId") as string), "bonds") ?? new List<object>()).OfType<string>())
                    lineup.Add(b);
            bool extra = false;
            void Credit(Dictionary<string, object> g, double times)
            {
                var bb = Obj(g, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                if (IsFinite(Get(bb, "extra_cnt"))) { extra = true; return; }
                if (!IsFinite(Get(bb, "bond_add_count")) && !IsFinite(Get(bb, "bond_add_count_multi"))) return;
                var s = Obj(g, "bbStr") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var bondList = Equals(Get(s, "bond_type"), "bond_by_id")
                    ? Convert.ToString(Get(s, "bond_id") ?? "").Split(',').Select(x => x.Trim())
                        .Where(x => gd.Bond(x) != null).ToList()
                    : lineup.ToList();
                double cap = NumOrZero(Get(bb, "max_add_count_per_battle")) > 0
                    ? NumOrZero(Get(bb, "max_add_count_per_battle")) : double.PositiveInfinity;
                foreach (var b in bondList)
                    outp[b] = (outp.TryGetValue(b, out var cur) ? cur : 0) + cap * times;
            }
            bool IsFinite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
            foreach (var u in units)
            {
                var ids = new List<string>((Arr(gd.Chess(Get(u, "chessId") as string), "garrisonIds") ?? new List<object>())
                    .OfType<string>());
                foreach (var gid in ids)
                {
                    var g = gd.Garrison(gid);
                    if (g == null || !Equals(Get(g, "eventType"), "IN_BATTLE")) continue;
                    if (!Equals(Get(g, "effectKey"), "ADD_BOND")) { Credit(g, 1); continue; }
                    var given = gd.Garrison(Get(Obj(g, "bbStr"), "give_garrison_id") as string);
                    if (given != null && Equals(Get(given, "eventType"), "IN_BATTLE")) Credit(given, units.Count);
                }
            }
            if (extra) foreach (var b in outp.Keys.ToList()) outp[b] = double.PositiveInfinity;
            return outp;
        }

        // ---- specBounds -----------------------------------------------------------------------------------------------

        public static FieldsBounds SpecBounds(Dictionary<string, object> spec, IMatchGameData gd)
        {
            var B = new FieldsBounds();
            var derivedMemo = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var spawns = (Arr(spec, "spawns") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();

            foreach (var s in spawns)
            {
                if (!(Get(s, "enemyKey") is string enemyKey)) continue;
                int n = SpawnCount(Get(s, "count"));
                B.spawnCount += n;
                B.keyCounts[enemyKey] = (B.keyCounts.TryGetValue(enemyKey, out var kc) ? kc : 0) + n;
                var src = Get(s, "sourcePlayerId") as string;
                string ks = enemyKey + "|" + (src ?? "");
                B.keySourceCounts[ks] = (B.keySourceCounts.TryGetValue(ks, out var ksc) ? ksc : 0) + n;
                if (Equals(Get(s, "countInTotal"), false) || Equals(Get(s, "tag"), "boss") || Equals(Get(s, "tag"), "part"))
                    B.uncountedKeys.Add(enemyKey);
                double coins = Math.Max(NumOrZero(Get(Obj(s, "bounty"), "coins")), NumOrZero(Get(Obj(s, "mods"), "bountyCoins")));
                if (coins > 0) B.bountyCoins += coins * n;
                if (src != null) B.sources.Add(src);
            }
            foreach (var k in B.keyCounts.Keys.ToList())
                foreach (var d in DerivedKeys(gd, k, derivedMemo)) B.derived.Add(d);
            B.maxTotal = B.spawnCount * 4 + 100;

            foreach (var s in spawns)
            {
                if (!(Get(s, "enemyKey") is string enemyKey) || !(Get(s, "sourcePlayerId") is string src)) continue;
                int n = SpawnCount(Get(s, "count"));
                foreach (var d in DerivedKeys(gd, enemyKey, derivedMemo))
                {
                    var per = OffspringPerParent(gd, enemyKey, d);
                    string ks = d + "|" + src;
                    int cur = B.derivedSourceCounts.TryGetValue(ks, out var c) ? c : 0;
                    B.derivedSourceCounts[ks] = Math.Min(B.maxTotal, cur + (per == null ? B.maxTotal : n * per.Value));
                }
            }
            foreach (var k in B.keyCounts.Keys.ToList())
            {
                var rec = gd?.Enemy(k);
                if (rec != null && Truthy(Get(rec, "notCountInTotal"))) B.uncountedKeys.Add(k);
            }

            var summonIdx = SummonIndexOf(gd);
            foreach (var p in (Arr(spec, "players") ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                if (!(Get(p, "playerId") is string pid)) continue;
                var pb = new FieldsPlayerBounds();
                if (gd != null) foreach (var t in summonIdx.ownerless) pb.defIds.Add(t);
                foreach (var u in (Arr(p, "units") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    if (!IsInt(Get(u, "uid")) || (double)Get(u, "uid") <= 0) continue;
                    int uid = (int)(double)Get(u, "uid");
                    var defId = (Equals(Get(u, "kind"), "token") ? Get(u, "tokenId") : Get(u, "chessId")) as string;
                    pb.all[uid] = defId;
                    if (gd != null)
                    {
                        var baseRec = gd.Chess(defId) ?? gd.Token(defId);
                        var rec = Equals(Get(u, "standIn"), true) ? gd.StandIn(defId)
                            : Truthy(Get(u, "diy")) && Truthy(Get(baseRec, "isDiy"))
                                ? Diy.DiyRecordOf(baseRec, Obj(u, "diy"),
                                    new DiyData
                                    {
                                        chess = Obj(gd.Raw, "chess"),
                                        backups = Obj(gd.Raw, "backups"),
                                    })
                                : baseRec;
                        if (Get(rec, "name") is string nm) pb.names[uid] = nm;
                    }
                    if (defId != null) pb.defIds.Add(defId);
                    if (!Equals(Get(u, "kind"), "token"))
                    {
                        pb.chess[uid] = defId;
                        if (gd != null) foreach (var t in SummonsOf(gd, defId, summonIdx)) pb.defIds.Add(t);
                        if (gd != null && Truthy(Get(u, "diy")))
                            foreach (var t in DiySummonsOf(gd, defId, Obj(u, "diy"))) pb.defIds.Add(t);
                    }
                }
                // 规程 指令：持续的宝箱标记（带 enemyId）是战果 commandChests 的唯一合法 id 集；
                // 它的 coin 进入本场的资金上限。
                foreach (var raw in (Arr(p, "commandMarks") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    if (!Truthy(Get(raw, "persistent")) || Get(raw, "enemyId") == null) continue;
                    pb.commandMarks.Add(raw);
                    double coin = Math.Max(0, NumOrZero(Get(raw, "coin")));
                    if (coin > 0) B.bountyCoins += coin;
                }
                // 预备干员也是本场可能出现的单位
                foreach (var raw in (Arr(p, "commandReserves") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    var defId = Get(raw, "chessId") as string;
                    if (defId == null) continue;
                    pb.defIds.Add(defId);
                    if (gd != null)
                    {
                        foreach (var t in SummonsOf(gd, defId, summonIdx)) pb.defIds.Add(t);
                        foreach (var t in DiySummonsOf(gd, defId, Obj(raw, "diy"))) pb.defIds.Add(t);
                    }
                }
                var pBonds = Obj(p, "bonds");
                if (pBonds != null)
                    foreach (var kv in pBonds)
                    {
                        double v = NumOrZero(Get(kv.Value as Dictionary<string, object>, "layers"));
                        if (!double.IsNaN(v) && !double.IsInfinity(v) && v > 0) pb.startLayers[kv.Key] = v;
                    }
                pb.bonds = gd != null ? LayerBondsOf(p, gd) : null;
                pb.layerAllow = gd != null ? LayerAllowanceOf(p, gd) : new Dictionary<string, double>(StringComparer.Ordinal);
                B.players[pid] = pb;
            }

            double round = NumOrZero(Get(spec, "round"));
            B.layerCap = 60 + 4 * round;
            double timeLimit = NumOrZero(Get(spec, "timeLimit"));
            B.maxTime = timeLimit > 0 ? timeLimit + 5 : HARD_CAP_SECONDS;
            return B;
        }

        /// <summary>联防：每位漏怪者的实时 ×N 钳制（只读 keySourceCounts）。</summary>
        public static Dictionary<string, int> UniteBillBounds(List<object> spawns, IMatchGameData gd)
        {
            var B = SpecBounds(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["spawns"] = spawns ?? new List<object>(),
            }, gd);
            var outp = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in B.keySourceCounts)
            {
                var pid = kv.Key.Substring(kv.Key.LastIndexOf('|') + 1);
                if (pid.Length > 0) outp[pid] = (outp.TryGetValue(pid, out var n) ? n : 0) + kv.Value;
            }
            return outp;
        }

        // ---- validateClientResult -------------------------------------------------------------------------------------

        static bool JsStrictEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            if (a is string sa && b is string sb) return sa == sb;
            if (a is bool ba && b is bool bb) return ba == bb;
            return ReferenceEquals(a, b);
        }

        static bool SameMods(object a, object b)
        {
            var ka = a is Dictionary<string, object> ad
                ? ad.Where(kv => kv.Value != null).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList()
                : new List<string>();
            var kb = b is Dictionary<string, object> bd
                ? bd.Where(kv => kv.Value != null).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList()
                : new List<string>();
            if (ka.Count != kb.Count) return false;
            for (int i = 0; i < ka.Count; i++)
                if (ka[i] != kb[i] || !JsStrictEquals(Get(a as Dictionary<string, object>, ka[i]), Get(b as Dictionary<string, object>, kb[i])))
                    return false;
            return true;
        }

        static Dictionary<string, object> CloneShallow(Dictionary<string, object> d)
            => d == null ? null : new Dictionary<string, object>(d, StringComparer.Ordinal);

        static Dictionary<string, object> ModsOf(Dictionary<string, object> s)
            => s != null && Truthy(Get(s, "mods")) ? CloneShallow(Obj(s, "mods")) : null;

        /// <summary>把客户端战报重建为白名单字段；不可信时返回 `{ ok:false, reason }`。</summary>
        public static Dictionary<string, object> ValidateClientResult(Dictionary<string, object> spec,
            Dictionary<string, object> raw, IMatchGameData gd)
        {
            Dictionary<string, object> Bad(string reason)
                => new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["reason"] = reason };
            try
            {
                if (spec == null || raw == null || !(Get(raw, "perPlayer") is Dictionary<string, object>)) return Bad("shape");
                if (OperatorTraits.RequiresTraitLayerAuthority(spec, gd)) return Bad("trait layers require server authority");
                var B = SpecBounds(spec, gd);
                bool bossLike = Equals(Get(spec, "kind"), "boss") || Equals(Get(spec, "kind"), "hidden");
                var reason = Get(raw, "reason") as string;
                if (reason != "cleared" && reason != "timeout" && reason != "forced") return Bad("reason");
                if (!FiniteIn(Get(raw, "time"), 0, B.maxTime)) return Bad("time");
                var rawPer = Obj(raw, "perPlayer");
                var pids = rawPer.Keys.ToList();
                if (pids.Count != B.players.Count || pids.Any(pid => !B.players.ContainsKey(pid))) return Bad("players");

                var spawnMods = new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);
                foreach (var s in (Arr(spec, "spawns") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    if (!(Get(s, "enemyKey") is string ek)) continue;
                    if (!spawnMods.TryGetValue(ek, out var list)) spawnMods[ek] = list = new List<Dictionary<string, object>>();
                    list.Add(s);
                }
                var leakCount = new Dictionary<string, int>(StringComparer.Ordinal);
                var sourceLeft = new Dictionary<string, int>(B.keySourceCounts, StringComparer.Ordinal);
                var derivedLeft = new Dictionary<string, int>(B.derivedSourceCounts, StringComparer.Ordinal);
                bool TakeFrom(Dictionary<string, int> left, string key, string src)
                {
                    string ks = key + "|" + (src ?? "");
                    int n = left.TryGetValue(ks, out var v) ? v : 0;
                    if (n <= 0) return false;
                    left[ks] = n - 1;
                    return true;
                }
                bool TakeSource(string key, string src) => TakeFrom(sourceLeft, key, src);
                bool TakeDerived(string key, string src) => B.derived.Contains(key) && TakeFrom(derivedLeft, key, src);

                double coinsSum = 0;
                var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pid in pids)
                {
                    var p = rawPer[pid] as Dictionary<string, object>;
                    if (p == null) return Bad("player");
                    var own = B.players[pid];
                    if (Get(p, "creditedKills") != null
                        && (!IsInt(Get(p, "creditedKills")) || (double)Get(p, "creditedKills") < 0
                            || (double)Get(p, "creditedKills") > 1e9)) return Bad("kill credit");
                    if (!IsInt(Get(p, "killed")) || !IsInt(Get(p, "total"))
                        || (double)Get(p, "killed") < 0 || (double)Get(p, "killed") > B.maxTotal
                        || (double)Get(p, "total") > B.maxTotal) return Bad("counts");
                    var leaked = new List<object>();
                    foreach (var lRaw in Arr(p, "leaked") ?? new List<object>())
                    {
                        var l = lRaw as Dictionary<string, object>;
                        if (l == null || !(Get(l, "enemyKey") is string key)) return Bad("leak");
                        if (gd != null && gd.Enemy(key) == null && !B.keyCounts.ContainsKey(key)) return Bad("leak key");
                        bool counted = !Equals(Get(l, "counted"), false);
                        if (!bossLike)
                        {
                            if (!B.keyCounts.ContainsKey(key) && !B.derived.Contains(key)) return Bad("leak key");
                            int n = (leakCount.TryGetValue(key, out var lc) ? lc : 0) + 1;
                            leakCount[key] = n;
                            int bound = (B.keyCounts.TryGetValue(key, out var kc) ? kc : 0) + (B.derived.Contains(key) ? B.maxTotal : 0);
                            if (n > bound) return Bad("leak multiset");
                            if (!counted && !B.uncountedKeys.Contains(key) && !B.derived.Contains(key)) return Bad("uncounted leak");
                        }
                        var cands = spawnMods.TryGetValue(key, out var cl) ? cl : new List<Dictionary<string, object>>();
                        var match = cands.FirstOrDefault(s => SameMods(Get(s, "mods"), Get(l, "mods")));
                        var srcSpawn = match ?? (cands.Count > 0 ? cands[0] : null);
                        var parent = match == null
                            ? (Arr(spec, "spawns") ?? new List<object>()).OfType<Dictionary<string, object>>()
                                .FirstOrDefault(s => Get(s, "enemyKey") is string && SameMods(Get(s, "mods"), Get(l, "mods")))
                            : null;
                        var mods = match != null ? ModsOf(match) : parent != null ? ModsOf(parent) : ModsOf(srcSpawn);
                        string sourcePlayerId = Get(l, "sourcePlayerId") as string;
                        bool keepRuntime = false;
                        if (Equals(Get(spec, "kind"), "unite"))
                        {
                            if (sourcePlayerId == null || !B.sources.Contains(sourcePlayerId))
                                sourcePlayerId = Get(srcSpawn, "sourcePlayerId") as string;
                            if (Equals(Get(l, "uniteRuntime"), true))
                            {
                                if (!TakeDerived(key, sourcePlayerId)) return Bad("unite runtime");
                                keepRuntime = true;
                            }
                            else if (!TakeSource(key, sourcePlayerId) && !TakeDerived(key, sourcePlayerId))
                                return Bad("leak source");
                        }
                        else if (sourcePlayerId != pid
                            && (sourcePlayerId == null || !B.players.ContainsKey(sourcePlayerId)))
                            sourcePlayerId = pid;
                        double lpr = FiniteIn(Get(l, "lpr"), 0, 1000) ? (double)Get(l, "lpr") : 1;
                        var e = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["enemyKey"] = key,
                            ["mods"] = mods,
                            ["lpr"] = lpr,
                            ["sourcePlayerId"] = sourcePlayerId,
                            ["tag"] = srcSpawn != null
                                ? Get(srcSpawn, "tag") ?? null
                                : (Get(l, "tag") is string t ? t : null),
                            ["counted"] = counted,
                            ["spawned"] = true,
                        };
                        if (keepRuntime) e["uniteRuntime"] = true;
                        if (Truthy(Get(l, "boss"))) e["boss"] = true;
                        leaked.Add(e);
                    }
                    int countedLeaks = leaked.Count(x => !Equals(Get(x as Dictionary<string, object>, "counted"), false));
                    if (!bossLike && countedLeaks > (double)Get(p, "total") + B.maxTotal) return Bad("leaks > total");
                    if (!(Get(p, "perfect") is bool perf) || perf != (countedLeaks == 0)) return Bad("perfect");
                    var layerGains = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in Obj(p, "layerGains") ?? new Dictionary<string, object>(StringComparer.Ordinal))
                    {
                        string bondId = kv.Key;
                        double n = Json.Num(kv.Value);
                        double start = own.startLayers.TryGetValue(bondId, out var sl) ? sl : 0;
                        double allow = own.layerAllow.TryGetValue(bondId, out var la) ? la : 0;
                        double bound = Math.Min(B.layerCap + allow,
                            Constants.LayerGainRoom(start, double.PositiveInfinity));
                        if (!FiniteIn(n, 0, bound)) return Bad("layer bound");
                        if (n > 0 && Obj(spec, "flags") is Dictionary<string, object> flags
                            && Equals(Get(flags, "layerGainsEnabled"), false)) return Bad("layers disabled");
                        if (gd != null && gd.Bond(bondId) == null) return Bad("bond");
                        if (n > 0 && own.bonds != null && !own.bonds.Contains(bondId)) return Bad("layer bond");
                        if (n > 0) layerGains[bondId] = n;
                    }
                    double coins = NumOrZero(Get(p, "coins"));
                    if (!FiniteIn(coins, 0, B.bountyCoins + 1e-6)) return Bad("coins");
                    coinsSum += coins;
                    var unitsEnd = new List<object>();
                    var seen = new HashSet<int>();
                    foreach (var u in (Arr(p, "unitsEnd") ?? new List<object>()).OfType<Dictionary<string, object>>())
                    {
                        if (!IsInt(Get(u, "uid"))) continue;
                        int uid = (int)(double)Get(u, "uid");
                        if (!own.all.ContainsKey(uid) || seen.Contains(uid)) continue;
                        seen.Add(uid);
                        double hpPct = Json.Num(Get(u, "hpPct"), double.NaN);
                        double sp = Json.Num(Get(u, "sp"), double.NaN);
                        if (!FiniteIn(hpPct, 0, 1) || !FiniteIn(sp, 0, 1e5)) return Bad("unit state");
                        unitsEnd.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = (double)uid,
                            ["defId"] = own.all[uid],
                            ["hpPct"] = hpPct,
                            ["sp"] = sp,
                            ["skillActive"] = Truthy(Get(u, "skillActive")),
                            ["alive"] = Truthy(Get(u, "alive")) && hpPct > 0,
                        });
                    }
                    var unitStats = new List<object>();
                    foreach (var u in (Arr(p, "unitStats") ?? new List<object>()).OfType<Dictionary<string, object>>())
                    {
                        bool onBoard = IsInt(Get(u, "uid")) && own.all.ContainsKey((int)(double)Get(u, "uid"));
                        string defId = onBoard ? own.all[(int)(double)Get(u, "uid")] : Get(u, "defId") as string;
                        if (defId == null) continue;
                        if (!onBoard && gd != null && !own.defIds.Contains(defId)) continue;
                        var rec = gd != null ? (gd.Chess(defId) ?? gd.Token(defId)) : null;
                        if (gd != null && rec == null) continue;
                        string name = (onBoard && own.names.TryGetValue((int)(double)Get(u, "uid"), out var nm)) ? nm
                            : (Get(rec, "name") is string rn ? rn : defId);
                        unitStats.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = IsInt(Get(u, "uid")) ? (object)(double)Get(u, "uid") : null,
                            ["defId"] = defId,
                            ["name"] = name,
                            ["kind"] = Equals(Get(u, "kind"), "token") ? "token" : "op",
                            ["dmg"] = Math.Max(0, NumOrZero(Get(u, "dmg"))),
                            ["kills"] = Math.Max(0, Math.Truncate(NumOrZero(Get(u, "kills")))),
                            ["heal"] = Math.Max(0, NumOrZero(Get(u, "heal"))),
                            ["taken"] = Math.Max(0, NumOrZero(Get(u, "taken"))),
                            ["attacks"] = Math.Max(0, Math.Truncate(NumOrZero(Get(u, "attacks")))),
                        });
                    }
                    double Stat(object v) => FiniteIn(v, 0, 1e13) ? (double)v : 0;
                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["killed"] = Get(p, "killed"),
                        ["total"] = Get(p, "total"),
                        ["leaked"] = leaked,
                        ["perfect"] = countedLeaks == 0,
                        ["layerGains"] = layerGains,
                        ["coins"] = coins,
                        ["damageDealt"] = Stat(Get(p, "damageDealt")),
                        ["bossDamage"] = Stat(Get(p, "bossDamage")),
                        ["healingDone"] = Stat(Get(p, "healingDone")),
                        ["deaths"] = Math.Truncate(Stat(Get(p, "deaths"))),
                        ["unitsEnd"] = unitsEnd,
                        ["unitStats"] = unitStats,
                        ["creditedKills"] = IsInt(Get(p, "creditedKills"))
                            ? Get(p, "creditedKills")
                            : unitStats.Sum(x => NumOrZero(Get(x as Dictionary<string, object>, "kills"))),
                    };
                    // 规程 临时层数：不是永久额度，也不要求是玩家开局就有的盟约；盟约必须存在，
                    // 场地禁用层数收益（联防 / boss）时拒绝正数。
                    var tempLayerGains = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in Obj(p, "tempLayerGains") ?? new Dictionary<string, object>(StringComparer.Ordinal))
                    {
                        double n = Math.Floor(NumOrZero(kv.Value));
                        if (double.IsNaN(n) || double.IsInfinity(n) || n < 0 || n > 1e4) return Bad("temp layers");
                        if (n > 0 && Obj(spec, "flags") is Dictionary<string, object> tflags
                            && Equals(Get(tflags, "layerGainsEnabled"), false)) return Bad("layers disabled");
                        if (gd != null && gd.Bond(kv.Key) == null) return Bad("temp bond");
                        if (n > 0) tempLayerGains[kv.Key] = n;
                    }
                    // 规程 指令：宝箱战果必须一一对应本场的持久宝箱标记
                    if (own.commandMarks.Count > 0 || Get(p, "commandChests") != null)
                    {
                        if (!(Get(p, "commandChests") is List<object> chests) || chests.Count != own.commandMarks.Count
                            || !(chests.All(c => c is Dictionary<string, object>))
                            || chests.Select(c => Get(c as Dictionary<string, object>, "id")).Distinct().Count() != chests.Count
                            || chests.Any(c => !(Get(c as Dictionary<string, object>, "alive") is bool)
                                || !own.commandMarks.Any(m => Equals(Get(m, "id"), Get(c as Dictionary<string, object>, "id")))))
                            return Bad("command chests");
                        entry["commandChests"] = chests.Select(c => (object)KitShared.M(
                            "id", Get(c as Dictionary<string, object>, "id"),
                            "alive", Get(c as Dictionary<string, object>, "alive"))).ToList();
                    }
                    if (tempLayerGains.Count > 0) entry["tempLayerGains"] = tempLayerGains;
                    if (IsInt(Get(p, "resolved")) && (double)Get(p, "resolved") >= 0)
                        entry["resolved"] = Math.Min((double)Get(p, "total"), (double)Get(p, "resolved"));
                    perPlayer[pid] = entry;
                }
                if (coinsSum > B.bountyCoins + 1e-6) return Bad("coins");
                var result = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = Get(raw, "time"),
                    ["reason"] = Get(raw, "reason"),
                    ["perPlayer"] = perPlayer,
                    ["killed"] = 0.0,
                    ["total"] = 0.0,
                    ["errors"] = Math.Max(0, Math.Truncate(NumOrZero(Get(raw, "errors")))),
                };
                double ownResolved = 0;
                bool ownKnown = pids.Count > 0;
                foreach (var pid in pids)
                {
                    var e = perPlayer[pid] as Dictionary<string, object>;
                    result["killed"] = (double)result["killed"] + NumOrZero(Get(e, "killed"));
                    result["total"] = (double)result["total"] + NumOrZero(Get(e, "total"));
                    if (IsInt(Get(e, "resolved")) && (double)Get(e, "resolved") >= 0) ownResolved += (double)Get(e, "resolved");
                    else ownKnown = false;
                }
                if (IsInt(Get(raw, "resolved")) && (double)Get(raw, "resolved") >= 0)
                    result["resolved"] = Math.Min((double)result["total"], (double)Get(raw, "resolved"));
                else if (ownKnown) result["resolved"] = Math.Min((double)result["total"], ownResolved);
                if (Equals(Get(spec, "kind"), "unite") && Arr(raw, "unspawned") is List<object>)
                {
                    var unspawned = new List<object>();
                    foreach (var u in (Arr(raw, "unspawned")).OfType<Dictionary<string, object>>())
                    {
                        if (!(Get(u, "enemyKey") is string ek) || !B.keyCounts.ContainsKey(ek)) return Bad("unspawned");
                        var src = Get(u, "sourcePlayerId") is string sp && B.sources.Contains(sp) ? sp : null;
                        if (!TakeSource(ek, src)) return Bad("unspawned source");
                        unspawned.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["enemyKey"] = ek,
                            ["sourcePlayerId"] = src,
                            ["tag"] = Get(u, "tag") as string,
                            ["time"] = NumOrZero(Get(u, "time")),
                        });
                    }
                    if (unspawned.Count > B.spawnCount) return Bad("unspawned");
                    if (unspawned.Count > 0) result["unspawned"] = unspawned;
                }
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["result"] = result };
            }
            catch (Exception e)
            {
                return Bad("exception: " + e.Message);
            }
        }
    }
}
