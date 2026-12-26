// Stronghold.Sim / Match/MatchPlayerPreview.cs
//
// 逐行移植自原工程 server/match/preview.js：
//   * `previewPlayer`（第 623 批）：一份脱离出去的棋盘 / 手牌 / 临时区副本 + 重算的盟约，用来在演练里跑候选布阵；
//     部署合法性的地图固定成调用方给的那一份（不驱逐、不弄脏视图）。
//   * `previewContext` / `dataView`（第 626 批）：隔离 dispatcher 的受限 meta 上下文——只放行读 API，其余函数
//     （含未来的写口）一律 no-op；gd 换成克隆代理，`data` 读这份代理的 `raw`；rng / teammates / player 由调用方接线。
//
// C# 的建模：JS 的 ctx 是动态对象，这里用「键 → 值」表；函数成员用 `Func<object[], object>`，普通成员按值深拷贝。
// gd 通过 `IPreviewDataSource` 暴露成员（`MatchGameDataPreviewSource` 把数据层的方法 / 取值接到这个名字面上），
// 代理自身负责隐藏 `_` 开头与 `constructor`、缓存每次 get 的克隆结果、并让写口返回 JS trap 的返回值。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        static readonly FieldInfo[] PREVIEW_COPY_FIELDS = typeof(MatchPlayerState)
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => f.Name != "board" && f.Name != "_tempDue"
                && f.Name != "_deployMap" && f.Name != "_deployField" && f.Name != "_deployArea"
                && f.Name != "_legalityStale")
            .ToArray();

        /// <summary>递归克隆（棋盘 / 手牌 / 临时区的棋子都只有 list / dict / 标量）。</summary>
        static object CloneValue(object v)
        {
            if (v is List<object> l) return l.Select(CloneValue).ToList();
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = CloneValue(kv.Value);
                return o;
            }
            return v;
        }

        /// <summary>
        /// `previewPlayer(ps, board = ps.board)`：棋盘换成给的那一份（深拷贝），手牌 / 临时区里已经在棋盘上的那份置空，
        /// 盟约按副本重算；部署地图固定成这位棋手当前场地的那一张。
        /// </summary>
        public MatchPlayerState PreviewPlayer(object boardSource = null)
        {
            boardSource = boardSource ?? board;
            var src = new List<KeyValuePair<string, Dictionary<string, object>>>();
            if (boardSource is JsMap<Dictionary<string, object>> jm) src.AddRange(jm.Entries);
            else if (boardSource is Dictionary<string, object> dm)
            {
                foreach (var kv in dm)
                    if (kv.Value is Dictionary<string, object> p) src.Add(new KeyValuePair<string, Dictionary<string, object>>(kv.Key, p));
            }
            else if (boardSource is IEnumerable<KeyValuePair<string, Dictionary<string, object>>> en)
                src.AddRange(en);

            var copy = new MatchPlayerState();
            foreach (var f in PREVIEW_COPY_FIELDS) f.SetValue(copy, f.GetValue(this));
            foreach (var kv in _tempDue) copy._tempDue[kv.Key] = kv.Value;

            var deployed = new HashSet<double>();
            foreach (var e in src)
            {
                var p = (Dictionary<string, object>)CloneValue(e.Value);
                copy.board.Set(e.Key, p);
                deployed.Add(KitShared.Num(KitShared.Get(p, "uid")));
            }
            copy.hand = hand.Select(p => p == null ? null
                : deployed.Contains(KitShared.Num(KitShared.Get(p, "uid")))
                    ? null : (Dictionary<string, object>)CloneValue(p)).ToList();
            copy.temp = temp.Select(p => p == null ? null
                : deployed.Contains(KitShared.Num(KitShared.Get(p, "uid")))
                    ? null : (Dictionary<string, object>)CloneValue(p)).ToList();
            copy.bonds = MatchBondsMeta.ComputeBonds(gd, copy);

            // battleInput 会检查部署合法性：规划时已经用过这张图，副本直接钉住它（不驱逐真棋子、不弄脏视图）
            string field = m.DeployFieldOf(this);
            copy._deployMap = m.DeployMapFor(this, field);
            copy._deployField = field;
            copy._legalityStale = false;
            return copy;
        }
    }

    /// <summary>`dataView(gd)` 的成员来源：普通值或 `Func<object[], object>`（JS 的方法）；没有这个成员返回 false。</summary>
    public interface IPreviewDataSource
    {
        bool TryGetMember(string key, out object value);
    }

    /// <summary>预览专用的数据代理 / 上下文（preview.js 的 `dataView` + `previewContext`）。</summary>
    public static class MatchPreview
    {
        /// <summary>唯一放行的读 API；其余函数（含未来的写口）都换成 no-op。</summary>
        public static readonly HashSet<string> READS = new HashSet<string>(StringComparer.Ordinal)
        {
            "funds", "lp", "alive", "bandId", "teamMedicGranted", "shopLevel", "bond", "bonds",
            "bondActive", "bondCount", "layers", "board", "hand", "temp", "piece", "pieceAt", "chessRecord",
            "pieceBonds", "garrisonsOf", "stats", "roundStats", "shopSlots", "counter", "pieceCounter",
            "effect", "rollChess", "rollItem", "rollPool",
        };

        sealed class RefComparer : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>一次预览自己的 RNG、dataView 缓存与脱离的棋手状态（绝不属于对局）。</summary>
        public sealed class State
        {
            /// <summary>gd（按引用）→ 它的克隆代理。</summary>
            public readonly Dictionary<object, DataView> data = new Dictionary<object, DataView>(new RefComparer());
            public Rng rng;
            /// <summary>`preview.players`：playerId → 预览用的棋手副本（缺省时退回真棋手）。</summary>
            public Dictionary<string, MatchPlayerState> players;
        }

        /// <summary>`dataView(gd)`：隐藏原型与 `_` 开头成员；每次 get 返回深拷贝并按 key 缓存。</summary>
        public sealed class DataView
        {
            readonly IPreviewDataSource _src;
            readonly Dictionary<string, object> _cache = new Dictionary<string, object>(StringComparer.Ordinal);

            internal DataView(IPreviewDataSource src) { _src = src; }

            /// <summary>JS proxy 的 get：隐藏的键 / `constructor` / 未知键都是 undefined（这里 null）。</summary>
            public object Get(string key)
            {
                if (key == null || key == "constructor" || (key.Length > 0 && key[0] == '_')) return null;
                if (_cache.TryGetValue(key, out var hit)) return hit;
                object value = null;
                if (_src.TryGetMember(key, out var raw))
                    value = raw is Func<object[], object> fn
                        ? (object)(Func<object[], object>)(args => CloneData(fn(args ?? Array.Empty<object>())))
                        : CloneData(raw);
                _cache[key] = value;
                return value;
            }

            /// <summary>`gd.raw` 的那份克隆。</summary>
            public object Raw => Get("raw");

            // JS proxy 的写口 trap：set 假装成功（不落地），其余一律拒绝。
            public bool Set(string key, object value) => true;
            public bool DefineProperty(string key, object value) => false;
            public bool DeleteProperty(string key) => false;
            public bool SetPrototypeOf(object proto) => false;
        }

        /// <summary>`structuredClone` 的纯数据子集（普通对象 / 数组 / 标量；函数与未知类型拒绝）。</summary>
        public static object CloneData(object v)
        {
            if (v == null || v is double || v is string || v is bool) return v;
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(d.Count, StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = CloneData(kv.Value);
                return o;
            }
            if (v is List<object> l)
            {
                var o = new List<object>(l.Count);
                foreach (var x in l) o.Add(CloneData(x));
                return o;
            }
            if (v is List<string> ls) return ls.Cast<object>().ToList();
            if (v is List<double> ld) return ld.Cast<object>().ToList();
            if (v is IList il)
            {
                var o = new List<object>(il.Count);
                foreach (var x in il) o.Add(CloneData(x));
                return o;
            }
            if (v is HashSet<string> hs) return new HashSet<string>(hs, StringComparer.Ordinal);
            throw new InvalidOperationException("structuredClone: value could not be cloned");
        }

        /// <summary>
        /// `previewContext(ctx, state, { teammates, player })`：ctx 里的 `data` / `gd` / `rng` / `teammates` / `player`
        /// 全部丢掉重接；函数只在 READS 里放行（且返回值按调用克隆），其余 no-op（返回 null = JS 的 undefined）。
        /// </summary>
        public static Dictionary<string, object> PreviewContext(Dictionary<string, object> ctx, State state,
            Func<object[], object> teammates, Func<object[], object> player)
        {
            state = state ?? new State();
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in ctx)
            {
                if (kv.Key == "data" || kv.Key == "gd" || kv.Key == "rng"
                    || kv.Key == "teammates" || kv.Key == "player") continue;
                if (kv.Value is Func<object[], object> fn)
                    outp[kv.Key] = READS.Contains(kv.Key)
                        ? (Func<object[], object>)(args => CloneData(fn(args ?? Array.Empty<object>())))
                        : (Func<object[], object>)(args => null);
                else outp[kv.Key] = CloneData(kv.Value);
            }

            ctx.TryGetValue("gd", out var gdObj);
            if (!state.data.TryGetValue(gdObj, out var view))
            {
                var src = gdObj as IPreviewDataSource
                    ?? (gdObj is MatchGameData mgd ? new MatchGameDataPreviewSource(mgd) : null);
                if (src == null) throw new InvalidOperationException("previewContext: gd is not a preview data source");
                view = new DataView(src);
                state.data[gdObj] = view;
            }
            outp["gd"] = view;
            outp["rng"] = state.rng;
            outp["teammates"] = teammates;
            outp["player"] = player;
            outp["data"] = view.Get("raw");
            return outp;
        }
    }

    /// <summary>把数据层接到 `dataView` 的成员名面上（JS gd 的公开读面；缺的键就是 undefined）。</summary>
    public sealed class MatchGameDataPreviewSource : IPreviewDataSource
    {
        readonly MatchGameData _gd;
        public MatchGameDataPreviewSource(MatchGameData gd) { _gd = gd; }

        static string S(object[] a, int i) => a != null && a.Length > i ? a[i] as string : null;
        static double N(object[] a, int i) => a != null && a.Length > i && a[i] is double d ? d : 0;

        public bool TryGetMember(string key, out object value)
        {
            switch (key)
            {
                // ---- 表查询 ---------------------------------------------------------------------------------
                case "raw": value = _gd.raw; return true;
                case "choices": value = _gd.Choices; return true;
                case "factions": value = _gd.Factions; return true;
                case "titles": value = _gd.Titles; return true;
                case "chess": value = (Func<object[], object>)(a => _gd.Chess(S(a, 0))); return true;
                case "item": value = (Func<object[], object>)(a => _gd.Item(S(a, 0))); return true;
                case "bond": value = (Func<object[], object>)(a => _gd.Bond(S(a, 0))); return true;
                case "band": value = (Func<object[], object>)(a => _gd.Band(S(a, 0))); return true;
                case "garrison": value = (Func<object[], object>)(a => _gd.Garrison(S(a, 0))); return true;
                case "effect": value = (Func<object[], object>)(a => _gd.Effect(S(a, 0))); return true;
                case "enemy": value = (Func<object[], object>)(a => _gd.Enemy(S(a, 0))); return true;
                case "wave": value = (Func<object[], object>)(a => _gd.Wave(S(a, 0))); return true;
                case "stage": value = (Func<object[], object>)(a => _gd.Stage(S(a, 0))); return true;
                case "boss": value = (Func<object[], object>)(a => _gd.Boss(S(a, 0))); return true;
                case "token": value = (Func<object[], object>)(a => _gd.Token(S(a, 0))); return true;

                // ---- 数据层取值 -----------------------------------------------------------------------------
                case "refreshPrice": value = _gd.RefreshPrice; return true;
                case "benchSize": value = (double)_gd.BenchSize; return true;
                case "tempSize": value = (double)_gd.TempSize; return true;
                case "deployCap": value = (double)_gd.DeployCap; return true;
                case "equipPerChess": value = (double)_gd.EquipPerChess; return true;
                case "maxArtsPerRound": value = (double)_gd.MaxArtsPerRound; return true;
                case "goldenCopies": value = (double)_gd.GoldenCopies; return true;
                case "itemMergeCount": value = (double)_gd.ItemMergeCount; return true;
                case "leftoverKeptBands": value = _gd.LeftoverKeptBands; return true;
                case "defaultBandId": value = _gd.DefaultBandId; return true;
                case "defaultStartLp": value = (double)_gd.DefaultStartLp; return true;
                case "isSolo": value = _gd.IsSolo; return true;
                case "difficulty": value = _gd.DifficultyName; return true;
                case "maxShopLevel": value = (double)_gd.MaxShopLevel; return true;
                case "lpCapPerRound": value = (double)_gd.LpCapPerRound; return true;
                case "combatTimeScale": value = _gd.CombatTimeScale; return true;

                // ---- 经济 / 阶级 ----------------------------------------------------------------------------
                case "income": value = (Func<object[], object>)(a => _gd.Income((int)N(a, 0))); return true;
                case "chessPrice": value = (Func<object[], object>)(a => _gd.ChessPrice(S(a, 0))); return true;
                case "sellPrice": value = (Func<object[], object>)(a => _gd.SellPrice(S(a, 0))); return true;
                case "itemPrice": value = (Func<object[], object>)(a => _gd.ItemPrice(S(a, 0))); return true;
                case "tierOf": value = (Func<object[], object>)(a => (double)_gd.TierOf(S(a, 0))); return true;
                case "isGolden": value = (Func<object[], object>)(a => _gd.IsGolden(S(a, 0))); return true;
                case "baseIdOf": value = (Func<object[], object>)(a => _gd.BaseIdOf(S(a, 0))); return true;
                case "goldenIdOf": value = (Func<object[], object>)(a => _gd.GoldenIdOf(S(a, 0))); return true;
                case "poolCopies": value = (Func<object[], object>)(a => (double)_gd.PoolCopies(S(a, 0))); return true;
                case "mergeCount": value = (Func<object[], object>)(a => (double)_gd.MergeCount(S(a, 0))); return true;
                case "shopSlots": value = (Func<object[], object>)(a => _gd.ShopSlots((int)N(a, 0))); return true;
                case "upgradePrices": value = (Func<object[], object>)(a => _gd.UpgradePrices()); return true;
                case "bandIds": value = (Func<object[], object>)(a => _gd.BandIds()); return true;
                case "bandAllowed": value = (Func<object[], object>)(a => _gd.BandAllowed(S(a, 0))); return true;
                case "startLp": value = (Func<object[], object>)(a => (double)_gd.StartLp(S(a, 0))); return true;
                case "timer": value = (Func<object[], object>)(a => _gd.Timer(S(a, 0))); return true;
                case "prepTime": value = (Func<object[], object>)(a => _gd.PrepTime((int)N(a, 0))); return true;
                case "enemyScale": value = (Func<object[], object>)(a => _gd.EnemyScale((int)N(a, 0))); return true;
                case "roundCfg": value = (Func<object[], object>)(a => _gd.RoundCfg((int)N(a, 0))); return true;
                case "spRounds": value = (Func<object[], object>)(a => _gd.SpRounds()); return true;

                // ---- 首领 ----------------------------------------------------------------------------------
                case "bossPoolHp": value = (Func<object[], object>)(a => _gd.BossPoolHp(S(a, 0), N(a, 1))); return true;
                case "bossPoolShare": value = (Func<object[], object>)(a => _gd.BossPoolShare(N(a, 0))); return true;

                default: value = null; return false;
            }
        }
    }
}
