// Stronghold.Sim / Match/MatchReconPools.cs
//
// 逐行移植自原工程 server/match/match/reconPools.js —— 重构模拟的三条「按玩家收窄」规则：
//   1. 同场共享卡池：存活座位两两配对（与 normalGroups 同一条顺序）共用一个 SharedPool，开局定下不再重排；
//   2. 自主禁用盟约：全身盟约都在「全局禁用 ∪ 模式静态禁用 ∪ 自己禁的」里的棋子从这名玩家的卡池消失；
//   3. 盟约倾向：预重构里选的主 / 副 / 故事集盟约把自己的干员权重抬高（组内份额总和恒为 1）。
// 对局面按最小接口 `IMatchReconPoolsHost` 承接（内容表 / 座位顺序 / 本局禁用与助战 / 预重构选择 / 自选库存重建）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条座位记录（JS 里就是 `ps` 的一项）。</summary>
    public interface IMatchReconPlayer
    {
        string PlayerId { get; }
        int Seat { get; }
    }

    /// <summary>重构卡池需要的一局（JS 的 `m`）。</summary>
    public interface IMatchReconPoolsHost
    {
        IMatchGameData GData { get; }
        IEnumerable<IMatchReconPlayer> Order { get; }
        /// <summary>`m.disabledBonds`（本局抽签禁用的盟约）。</summary>
        List<string> DisabledBonds { get; }
        /// <summary>`m.staticInactiveBonds`（模式静态禁用的盟约）。</summary>
        List<string> StaticInactiveBonds { get; }
        List<string> BannedChess { get; }
        List<string> SupportSupply { get; }
        /// <summary>`m.reconChoices`：playerId → `{ ban, major, minor, story }`。</summary>
        Dictionary<string, object> ReconChoices { get; }
        /// <summary>`typeof ps.initDiyStock === 'function'`。</summary>
        bool HasInitDiyStock(IMatchReconPlayer ps);
        /// <summary>`ps.initDiyStock(off)`。</summary>
        void InitDiyStock(IMatchReconPlayer ps, HashSet<string> off);
    }

    public sealed class MatchReconPools
    {
        const string SIDE_STORY = "SIDE_STORY";

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>盟约倾向的三组与组内概率总和不变的提升（核心 10% / 附加 20% / 故事集 10%）。</summary>
        sealed class LeanGroup
        {
            public string Kind;
            public double Bonus;
            public Func<Dictionary<string, object>, bool> Of;
        }

        static readonly LeanGroup[] LEAN_GROUPS =
        {
            new LeanGroup { Kind = "core", Bonus = 0.1, Of = b => Get(b, "isCore") is bool c && c },
            new LeanGroup { Kind = "addon", Bonus = 0.2, Of = b => !(Get(b, "isCore") is bool c && c) && !Equals(Get(b, "bondType"), SIDE_STORY) },
            new LeanGroup { Kind = "story", Bonus = 0.1, Of = b => Equals(Get(b, "bondType"), SIDE_STORY) },
        };

        readonly IMatchReconPoolsHost h;

        /// <summary>`this.reconPools.byPlayer`（非重构 / 没建池时为 null）。</summary>
        public Dictionary<string, MatchPool.SharedPool> ByPlayer;
        /// <summary>`this.reconPools.byKey`。</summary>
        public Dictionary<string, MatchReconPoolView> ByKey;
        readonly Dictionary<string, (string ban, HashSet<string> set)> _selfBanCache =
            new Dictionary<string, (string, HashSet<string>)>(StringComparer.Ordinal);
        readonly Dictionary<string, (string sig, Dictionary<string, double> map)> _leanCache =
            new Dictionary<string, (string, Dictionary<string, double>)>(StringComparer.Ordinal);

        public MatchReconPools(IMatchReconPoolsHost host) { h = host; }

        /// <summary>建这一局的重构配对池（只在 `gd.isRecon` 时）。</summary>
        public void InitReconPools()
        {
            var gd = h.GData;
            if (gd == null || !gd.IsRecon) return;
            var byPlayer = new Dictionary<string, MatchPool.SharedPool>(StringComparer.Ordinal);
            var byKey = new Dictionary<string, MatchReconPoolView>(StringComparer.Ordinal);
            var seated = (h.Order ?? Enumerable.Empty<IMatchReconPlayer>()).OrderBy(p => p.Seat).ToList();
            for (int i = 0; i < seated.Count; i += 2)
            {
                var pair = seated.Skip(i).Take(2).ToList();
                var players = pair.Select(p => p.PlayerId).ToList();
                string key = string.Join("+", players);
                var pool = new MatchPool.SharedPool(gd, h.BannedChess, h.SupportSupply);
                byKey[key] = new MatchReconPoolView { pool = pool, players = players };
                foreach (var id in players) byPlayer[id] = pool;
            }
            ByPlayer = byPlayer;
            ByKey = byKey;
        }

        /// <summary>这名玩家这一局抽卡读的配对池；非重构 / 没建池 ⇒ null。</summary>
        public MatchPool.SharedPool ReconPoolFor(IMatchReconPlayer ps)
        {
            if (ps == null || ByPlayer == null) return null;
            return ByPlayer.TryGetValue(ps.PlayerId, out var pool) ? pool : null;
        }

        /// <summary>全部「被禁盟约」：全局抽签禁用 ∪ 模式静态禁用 ∪ 这名玩家自己禁的。</summary>
        HashSet<string> OffBondsOf(string ban)
        {
            var off = new HashSet<string>(StringComparer.Ordinal);
            foreach (var x in h.DisabledBonds ?? new List<string>()) off.Add(x);
            foreach (var x in h.StaticInactiveBonds ?? new List<string>()) off.Add(x);
            if (ban != null) off.Add(ban);
            return off;
        }

        /// <summary>与 pool.js drawDisabledBonds 末尾同一判据：全身盟约都在 `off` 里的可见棋子。</summary>
        HashSet<string> ChessAllOff(HashSet<string> off)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            var gd = h.GData;
            foreach (var id in gd.VisibleChess)
            {
                var c = gd.Chess(id);
                var bonds = Get(c, "bonds") as List<object>;
                if (bonds != null && bonds.Count > 0 && bonds.OfType<string>().All(off.Contains)) outp.Add(id);
            }
            return outp;
        }

        Dictionary<string, object> OwnChoices(IMatchReconPlayer ps)
        {
            var all = h.ReconChoices;
            if (all == null) return null;
            return all.TryGetValue(ps.PlayerId, out var own) ? own as Dictionary<string, object> : null;
        }

        /// <summary>自主禁用后从这名玩家卡池里消失的棋子；没交 / 非重构 ⇒ null。</summary>
        public HashSet<string> ReconSelfBannedChess(IMatchReconPlayer ps)
        {
            var gd = h.GData;
            if (gd == null || !gd.IsRecon || ps == null) return null;
            var own = OwnChoices(ps);
            string ban = own != null ? Get(own, "ban") as string : null;
            if (string.IsNullOrEmpty(ban)) return null;
            if (_selfBanCache.TryGetValue(ps.PlayerId, out var hit) && hit.ban == ban) return hit.set;
            var set = ChessAllOff(OffBondsOf(ban));
            _selfBanCache[ps.PlayerId] = (ban, set);
            return set;
        }

        /// <summary>「盟约倾向」的抽卡权重：棋子 id → 权重倍数；没倾向 / 非重构 ⇒ null。</summary>
        public Dictionary<string, double> ReconBondLeanWeights(IMatchReconPlayer ps)
        {
            var gd = h.GData;
            if (gd == null || !gd.IsRecon || ps == null) return null;
            var own = OwnChoices(ps);
            if (own == null) return null;
            var picks = new Dictionary<string, List<string>>(StringComparer.Ordinal)
            {
                ["core"] = (Get(own, "major") as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                ["addon"] = (Get(own, "minor") as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                ["story"] = (Get(own, "story") as string) is string st ? new List<string> { st } : new List<string>(),
            };
            string sig = string.Join(",", picks["core"]) + "|" + string.Join(",", picks["addon"]) + "|" + string.Join(",", picks["story"]);
            if (sig == "||") return null;
            if (_leanCache.TryGetValue(ps.PlayerId, out var hit) && hit.sig == sig) return hit.map;

            var mult = new Dictionary<string, double>(StringComparer.Ordinal);
            bool anyPick = false;
            foreach (var g in LEAN_GROUPS)
            {
                var ids = gd.BondIds.Where(id =>
                {
                    if (id == ReconModes.RECON_BOND_ID || gd.ModeInactiveBonds.Contains(id)) return false;
                    var b = gd.Bond(id);
                    return b != null && g.Of(b);
                }).ToList();
                int n = ids.Count;
                var chosen = new HashSet<string>(picks[g.Kind].Where(ids.Contains), StringComparer.Ordinal);
                // 组内先一律记 1（没选这条的组也有一条「原样」的倍率，好让多盟约干员的平均不是只看被选的组）
                foreach (var id in ids) mult[id] = 1;
                if (n == 0 || chosen.Count == 0) continue;
                anyPick = true;
                double s0 = 1.0 / n;
                double gain = g.Bonus / chosen.Count;
                double loss = n > chosen.Count ? Math.Max(0, s0 - g.Bonus / (n - chosen.Count)) : s0;
                foreach (var id in ids) mult[id] = (chosen.Contains(id) ? s0 + gain : loss) / s0;
            }
            if (!anyPick)
            {
                _leanCache[ps.PlayerId] = (sig, null);
                return null;
            }
            var map = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var id in gd.VisibleChess)
            {
                var c = gd.Chess(id);
                var bonds = Get(c, "bonds") as List<object>;
                double sum = 0;
                int count = 0;
                if (bonds != null)
                {
                    foreach (var b in bonds.OfType<string>())
                    {
                        if (mult.TryGetValue(b, out var mv)) { sum += mv; count++; }
                    }
                }
                if (count > 0) map[id] = sum / count;
            }
            _leanCache[ps.PlayerId] = (sig, map);
            return map;
        }

        /// <summary>预重构结束、第 1 回合之前：按「自主禁用」重建这名玩家的自选编队库存。</summary>
        public void ApplyReconSelfBans()
        {
            var gd = h.GData;
            if (gd == null || !gd.IsRecon) return;
            foreach (var ps in h.Order ?? Enumerable.Empty<IMatchReconPlayer>())
            {
                var own = OwnChoices(ps);
                string ban = own != null ? Get(own, "ban") as string : null;
                if (string.IsNullOrEmpty(ban) || !h.HasInitDiyStock(ps)) continue;
                h.InitDiyStock(ps, OffBondsOf(ban));
            }
        }
    }
}
