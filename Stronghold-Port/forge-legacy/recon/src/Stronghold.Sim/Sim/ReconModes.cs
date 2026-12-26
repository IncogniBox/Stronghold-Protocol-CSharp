// Stronghold.Sim / ReconModes.cs
//
// 逐行移植自原工程 shared/reconModes.js（重构模拟：模式合成、曲线、别名、派生数据）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>试炼首领候选（RECON_TRIAL_BOSSES 的一条）。</summary>
    public sealed class ReconTrialChoice
    {
        public string id;
        public List<string> keys = new List<string>();
        public double? minPlayers;
    }

    public static class ReconModes
    {
        public const int RECON_LAST_ROUND = 20;
        public const int RECON_HIDDEN_ROUND = 21;
        public static readonly int[] RECON_TRIAL_ROUNDS = { 4, 8, 12, 16 };
        public static readonly int[] RECON_TRAINING_ROUNDS = { 4, 8, 12, 16, 20 };
        public const double RECON_TRAINEE_STAT_RATIO = 0.5;
        public const string RECON_BOND_ID = "bond_recon";
        public const string RECON_PREFIX = "recon_";
        public static readonly string[] RECON_ASSIST_IDS = { "recon_assist_bond", "recon_assist_equip", "recon_assist_data" };
        public static readonly string[] RECON_LOAD_IDS = { "recon_load_bond", "recon_load_equip", "recon_load_data" };
        public const string RECON_DIFFICULTY = "abyss";
        public const int RECON_MAX_SHOP_LEVEL = 7;

        /// <summary>逐回合曲线：count / hp / atk / time / prep / sp。</summary>
        public readonly struct Curve
        {
            public readonly double? count, hp, atk, time, prep;
            public readonly bool sp;
            public Curve(double? count, double hp, double atk, double time, double prep, bool sp)
            { this.count = count; this.hp = hp; this.atk = atk; this.time = time; this.prep = prep; this.sp = sp; }
        }

        public static readonly Dictionary<int, Curve> RECON_CURVE = new Dictionary<int, Curve>
        {
            [1] = new Curve(7, 1.2, 1.2, 60, 80, false),
            [2] = new Curve(8, 1.5, 1.3, 60, 80, false),
            [3] = new Curve(22, 1.9, 1.4, 75, 100, false),
            [4] = new Curve(25, 2.4, 1.5, 90, 100, false),
            [5] = new Curve(14, 2.9, 1.6, 90, 100, false),
            [6] = new Curve(35, 3.5, 1.7, 100, 120, false),
            [7] = new Curve(15, 4.2, 1.8, 100, 120, false),
            [8] = new Curve(48, 5.2, 1.9, 120, 150, false),
            [9] = new Curve(55, 5.8, 2, 120, 150, false),
            [10] = new Curve(18, 6.4, 2.1, 125, 160, false),
            [11] = new Curve(69, 7.1, 2.2, 125, 160, false),
            [12] = new Curve(80, 8.5, 2.4, 150, 180, false),
            [13] = new Curve(52, 9.1, 2.6, 150, 180, false),
            [14] = new Curve(94, 9.9, 2.8, 150, 180, false),
            [15] = new Curve(100, 10.8, 3, 150, 180, false),
            [16] = new Curve(110, 12.4, 3.4, 180, 200, false),
            [17] = new Curve(44, 13.6, 3.7, 180, 200, false),
            [18] = new Curve(130, 15, 4, 180, 200, false),
            [19] = new Curve(140, 16.8, 4.3, 180, 200, false),
            [20] = new Curve(null, 18.4, 4.6, 210, 240, false),
            [21] = new Curve(null, 20, 5, 240, 300, false),
        };

        static readonly int[] CURVE_SP_ROUNDS = new int[0];

        public static readonly int[] RECON_FACTION_FIXED_ROUNDS_DIMO = { 2, 5, 7, 10, 13, 17 };

        public static readonly Dictionary<int, List<ReconTrialChoice>> RECON_TRIAL_BOSSES = BuildTrialBosses();

        static List<ReconTrialChoice> L(params ReconTrialChoice[] xs) => new List<ReconTrialChoice>(xs);
        static ReconTrialChoice C(string id, params string[] keys)
            => new ReconTrialChoice { id = id, keys = new List<string>(keys) };
        static ReconTrialChoice Cm(string id, double minPlayers, params string[] keys)
            => new ReconTrialChoice { id = id, keys = new List<string>(keys), minPlayers = minPlayers };

        static Dictionary<int, List<ReconTrialChoice>> BuildTrialBosses() => new Dictionary<int, List<ReconTrialChoice>>
        {
            [4] = L(C("enemy_ws_recon_skulsr", "enemy_ws_recon_skulsr"),
                    C("enemy_ws_recon_lslime", "enemy_ws_recon_lslime"),
                    C("enemy_ws_recon_cqbw", "enemy_ws_recon_cqbw"),
                    C("enemy_ws_recon_mdrock", "enemy_ws_recon_mdrock"),
                    C("enemy_ws_recon_mousek", "enemy_ws_recon_mousek")),
            [8] = L(C("enemy_ws_recon_dekght_pair", "enemy_ws_recon_dekght", "enemy_ws_recon_dekght_2"),
                    C("enemy_ws_recon_xi", "enemy_ws_recon_xi"),
                    C("enemy_ws_recon_mephi_faust", "enemy_ws_recon_mephi", "enemy_ws_recon_faust"),
                    C("enemy_ws_recon_jakill", "enemy_ws_recon_jakill"),
                    C("enemy_ws_recon_frstar2", "enemy_ws_recon_frstar2")),
            [12] = L(C("enemy_ws_recon_talula", "enemy_ws_recon_talula"),
                     C("enemy_ws_recon_blkswb", "enemy_ws_recon_blkswb"),
                     C("enemy_ws_recon_patrt", "enemy_ws_recon_patrt"),
                     C("enemy_ws_recon_reid", "enemy_ws_recon_reid"),
                     C("enemy_ws_recon_mirbst", "enemy_ws_recon_mirbst")),
            [16] = L(C("enemy_ws_recon_mandra", "enemy_ws_recon_mandra"),
                     C("enemy_ws_recon_bldkgt", "enemy_ws_recon_bldkgt"),
                     C("enemy_ws_recon_morphis", "enemy_ws_recon_morphis"),
                     C("enemy_ws_recon_dirctr", "enemy_ws_recon_dirctr"),
                     C("enemy_ws_recon_dywqgs", "enemy_ws_recon_dywqgs")),
            [20] = L(C("enemy_ws_recon_bsnake", "enemy_ws_recon_bsnake"),
                     C("enemy_ws_recon_skzjkl", "enemy_ws_recon_skzjkl"),
                     C("enemy_ws_recon_syskad", "enemy_ws_recon_syskad"),
                     C("enemy_ws_recon_shchmr", "enemy_ws_recon_shchmr"),
                     C("enemy_ws_recon_dycyue", "enemy_ws_recon_dycyue")),
            [21] = L(C("enemy_ws_recon_csdoll", "enemy_ws_recon_csdoll"),
                     C("enemy_ws_recon_skzamy", "enemy_ws_recon_skzamy"),
                     Cm("enemy_ws_recon_ama_group", 6, "enemy_ws_recon_muama", "enemy_ws_recon_mutwin", "enemy_ws_recon_musnake"),
                     Cm("enemy_ws_recon_sui_group", 8, "enemy_ws_recon_suisho", "enemy_ws_recon_suizzh", "enemy_ws_recon_suiyzh", "enemy_ws_recon_suiwei"),
                     Cm("enemy_ws_recon_shp_group", 6, "enemy_ws_recon_shophm", "enemy_ws_recon_shorbb")),
        };

        static string JsKey(double d) => d == Math.Floor(d)
            ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>JS 的 String(v) 作为对象键：缺失（undefined）就是 "undefined"。</summary>
        static string KeyOf(object v)
        {
            if (v == null) return "undefined";
            if (v is double d) return JsKey(d);
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string ReconTemplateId(double r) => "recon_r" + ((int)r).ToString("00", System.Globalization.CultureInfo.InvariantCulture);

        static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>一个 mode_multi_abyss 的重构变体（新对象；基表不动）；其它难度 / 缺基表返回 null。</summary>
        public static Dictionary<string, object> ReconModeFor(string difficulty, Dictionary<string, object> modes)
        {
            if (difficulty != RECON_DIFFICULTY) return null;
            string baseId = "mode_multi_" + difficulty;
            var baseRec = IsObj(Get(modes, baseId)) ? (Dictionary<string, object>)Get(modes, baseId) : null;
            if (baseRec == null) return null;

            double baseLastRaw = Json.Num(Get(baseRec, "lastRound"), 0);
            double baseLast = baseLastRaw == Math.Floor(baseLastRaw) && baseLastRaw > 0 ? baseLastRaw : 14;
            var baseRounds = Get(baseRec, "rounds") as Dictionary<string, object>;

            var rounds = new Dictionary<string, object>(StringComparer.Ordinal);
            var enemyScale = new Dictionary<string, object>(StringComparer.Ordinal);
            var combatTimeLimit = new Dictionary<string, object>(StringComparer.Ordinal);

            for (int r = 1; r <= RECON_HIDDEN_ROUND; r++)
            {
                Dictionary<string, object> entry = null;
                Dictionary<string, object> src = null;
                if (r == RECON_HIDDEN_ROUND)
                {
                    src = Get(baseRounds, KeyOf(Get(baseRec, "hiddenRound"))) as Dictionary<string, object>;
                    entry = src != null ? new Dictionary<string, object>(src, StringComparer.Ordinal) : null;
                }
                else if (r == RECON_LAST_ROUND)
                {
                    src = Get(baseRounds, KeyOf(Get(baseRec, "bossRound"))) as Dictionary<string, object>;
                    entry = src != null ? new Dictionary<string, object>(src, StringComparer.Ordinal) : null;
                    if (entry != null) entry["isHidden"] = false;
                }
                else
                {
                    src = Get(baseRounds, JsKey(Math.Min(r, baseLast - 1))) as Dictionary<string, object>;
                    entry = src != null ? new Dictionary<string, object>(src, StringComparer.Ordinal) : null;
                }

                var cur = RECON_CURVE[r];
                if (entry != null)
                {
                    bool bossLike = r == RECON_LAST_ROUND || r == RECON_HIDDEN_ROUND;
                    if (!bossLike)
                    {
                        entry["template"] = ReconTemplateId(r);
                        entry["templateFallback"] = Get(src, "template") as string;
                    }
                    entry["combatTimeLimit"] = bossLike ? (object)null : cur.time;
                    entry["levelMaxPlayTime"] = cur.time;
                    entry["prepTime"] = cur.prep;
                    entry["prepTimeData"] = cur.prep;
                    entry["isSpPrepare"] = cur.sp;
                    rounds[JsKey(r)] = entry;
                }
                enemyScale[JsKey(r)] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["hp"] = cur.hp, ["atk"] = cur.atk, ["speed"] = 1.0 };
                combatTimeLimit[JsKey(r)] = entry != null ? (entry.TryGetValue("combatTimeLimit", out var ctl) ? ctl : null) : null;
            }

            var outp = new Dictionary<string, object>(baseRec, StringComparer.Ordinal);
            outp["maxShopLevel"] = (double)RECON_MAX_SHOP_LEVEL;

            var prices = new List<object>();
            if (Get(baseRec, "upgradePrices") is List<object> bp)
                for (int i = 0; i < bp.Count && i < RECON_MAX_SHOP_LEVEL - 1; i++) prices.Add(bp[i]);
            else
                foreach (var v in new[] { 5.0, 8, 11, 12, 13 }) prices.Add(v);
            prices.Add(14.0);
            outp["upgradePrices"] = prices;

            var shopSlots = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(baseRec, "shopSlots") is Dictionary<string, object> bs)
                foreach (var kv in bs) shopSlots[kv.Key] = kv.Value;
            shopSlots["7"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["chess"] = 6.0, ["item"] = 2.0 };
            outp["shopSlots"] = shopSlots;

            outp["modeId"] = "mode_recon_" + difficulty;
            outp["name"] = "recon_" + difficulty;
            outp["code"] = "RECON";
            outp["desc"] = "重构模拟（本地实验模式）：20 回合制 · 终极难度 · 预重构 · 重构协议。";
            outp["effectDescList"] = new List<object>();

            var activeBonds = new List<object>();
            if (Get(baseRec, "activeBondIds") is List<object> ab) foreach (var x in ab) activeBonds.Add(x);
            activeBonds.Add(RECON_BOND_ID);
            outp["activeBondIds"] = activeBonds;

            outp["lastRound"] = (double)RECON_LAST_ROUND;
            outp["bossRound"] = (double)RECON_LAST_ROUND;
            outp["hiddenRound"] = (double)RECON_HIDDEN_ROUND;
            outp["rounds"] = rounds;
            var sp = new List<object>();
            foreach (var x in CURVE_SP_ROUNDS) sp.Add((double)x);
            outp["spRounds"] = sp;
            outp["combatTimeLimit"] = combatTimeLimit;
            outp["enemyScale"] = enemyScale;

            var stages = new List<object>();
            if (Get(baseRec, "stages") is List<object> st) foreach (var x in st) stages.Add(x);
            outp["stages"] = stages;

            var bw = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(baseRec, "bossWeights") is Dictionary<string, object> bwd) foreach (var kv in bwd) bw[kv.Key] = kv.Value;
            outp["bossWeights"] = bw;
            var hbw = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(baseRec, "hiddenBossWeights") is Dictionary<string, object> hwd) foreach (var kv in hwd) hbw[kv.Key] = kv.Value;
            outp["hiddenBossWeights"] = hbw;

            outp["factionSetup"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rounds"] = (double)RECON_HIDDEN_ROUND,
                ["forceTypes"] = new List<object> { "DIMO" },
                ["typeCounts"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["DIMO"] = 6.0 },
                ["fixedRounds"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["DIMO"] = new List<object>(RECON_FACTION_FIXED_ROUNDS_DIMO.Select(x => (object)(double)x)),
                },
            };
            return outp;
        }

        /// <summary>读取侧合成：缺 mode_recon_abyss 时合成，其余键原样返回。</summary>
        public static object ModeWithRecon(string modeId, Dictionary<string, object> modes)
        {
            if (modeId == null || modes == null) return null;
            if (modes.TryGetValue(modeId, out var v) && IsObj(v)) return v;
            if (modeId != "mode_recon_abyss") return null;
            return ReconModeFor(RECON_DIFFICULTY, modes);
        }

        public static bool IsReconModeId(string modeId) => modeId != null && modeId.StartsWith("mode_recon_", StringComparison.Ordinal);

        /// <summary>重构盟约别名：把 recon_&lt;id&gt; 覆盖到官方 id 上。</summary>
        public static (Dictionary<string, object> bonds, Dictionary<string, string> alias) ReconBondAlias(Dictionary<string, object> bonds)
        {
            if (bonds == null) return (null, null);
            var overlay = new Dictionary<string, object>(StringComparer.Ordinal);
            var alias = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in bonds)
            {
                if (!kv.Key.StartsWith(RECON_PREFIX, StringComparison.Ordinal) || !IsObj(kv.Value)) continue;
                string baseId = kv.Key.Substring(RECON_PREFIX.Length);
                if (!bonds.ContainsKey(baseId)) continue;
                var rec = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal) { ["bondId"] = baseId };
                overlay[baseId] = rec;
                alias[baseId] = kv.Key;
            }
            if (overlay.Count == 0) return (null, null);
            var outp = new Dictionary<string, object>(bonds, StringComparer.Ordinal);
            foreach (var kv in overlay) outp[kv.Key] = kv.Value;
            return (outp, alias);
        }

        /// <summary>重构棋子别名：recon_&lt;id&gt; 只在重构对局生效（覆盖或新增）。</summary>
        public static (Dictionary<string, object> chess, Dictionary<string, string> alias) ReconChessAlias(Dictionary<string, object> chess)
        {
            if (chess == null) return (null, null);
            var overlay = new Dictionary<string, object>(StringComparer.Ordinal);
            var alias = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in chess)
            {
                if (!kv.Key.StartsWith(RECON_PREFIX, StringComparison.Ordinal) || !IsObj(kv.Value)) continue;
                string baseId = kv.Key.Substring(RECON_PREFIX.Length);
                if (baseId.Length == 0) continue;
                var next = new Dictionary<string, object>((Dictionary<string, object>)kv.Value, StringComparer.Ordinal) { ["chessId"] = baseId };
                foreach (var k in new[] { "baseId", "goldenId", "upgradeChessId" })
                    if (next.TryGetValue(k, out var sv) && sv is string ss)
                        next[k] = ss.StartsWith(RECON_PREFIX, StringComparison.Ordinal) ? ss.Substring(RECON_PREFIX.Length) : ss;
                overlay[baseId] = next;
                alias[baseId] = kv.Key;
            }
            if (overlay.Count == 0) return (null, null);
            var table = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in chess) if (!kv.Key.StartsWith(RECON_PREFIX, StringComparison.Ordinal)) table[kv.Key] = kv.Value;
            foreach (var kv in overlay) table[kv.Key] = kv.Value;
            return (table, alias);
        }

        /// <summary>一局重构模拟要读的整份数据（盟约别名 + 棋子别名各叠一层）。</summary>
        public static Dictionary<string, object> ReconBondData(Dictionary<string, object> data, string modeId)
        {
            if (!IsReconModeId(modeId) || data == null) return null;
            var aliased = ReconBondAlias(Get(data, "bonds") as Dictionary<string, object>);
            if (aliased.bonds == null) return null;
            var outp = new Dictionary<string, object>(data, StringComparer.Ordinal) { ["bonds"] = aliased.bonds };
            return outp;
        }

        /// <summary>一局重构模拟要读的整份数据（盟约 + 棋子别名，其余键原样）。</summary>
        public static Dictionary<string, object> ReconData(Dictionary<string, object> data, string modeId)
        {
            if (!IsReconModeId(modeId) || data == null) return null;
            var bonds = ReconBondAlias(Get(data, "bonds") as Dictionary<string, object>);
            var chess = ReconChessAlias(Get(data, "chess") as Dictionary<string, object>);
            if (bonds.bonds == null && chess.chess == null) return null;
            var outp = new Dictionary<string, object>(data, StringComparer.Ordinal);
            if (bonds.bonds != null) outp["bonds"] = bonds.bonds;
            if (chess.chess != null) outp["chess"] = chess.chess;
            return outp;
        }

        /// <summary>客户端加载 config 后补齐 mode_recon_abyss（已存在的键不动；就地修改 config）。</summary>
        public static Dictionary<string, object> EnsureReconModes(Dictionary<string, object> config)
        {
            if (config == null) return config;
            if (!(Get(config, "modes") is Dictionary<string, object> modes)) return config;
            string id = "mode_recon_" + RECON_DIFFICULTY;
            if (!modes.ContainsKey(id))
            {
                var entry = ReconModeFor(RECON_DIFFICULTY, modes);
                if (entry != null) modes[id] = entry;
            }
            return config;
        }
    }
}
