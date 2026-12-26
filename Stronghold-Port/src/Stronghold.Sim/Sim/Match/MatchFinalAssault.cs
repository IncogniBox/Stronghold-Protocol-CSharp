// Stronghold.Sim / Match/MatchFinalAssault.cs
//
// 逐行移植自原工程 server/match/finalAssault.js：最终攻势 / 隐秘核心的纯助手 —— 首领场地的落位映射、配对、
// 共享首领血池（含多阶段寿命）、隐秘核心资格，以及「中途接管战场」的 CreditPool。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchFinalAssault
    {
        /// <summary>BOSS_HIT 播报阈值（造成 20% / 50% / 80% 伤害）。</summary>
        public static readonly double[] BOSS_HIT_STEPS = { 0.2, 0.5, 0.8 };

        public sealed class BossPlacement
        {
            public int row;
            public int col;
            public string dir;
        }

        /// <summary>
        /// 棋盘落位（棋盘行 / 列 / 朝向）→ 首领场地上的位置：行 9–12 → 首领带；右半场按镜像轴翻，
        /// RIGHT ↔ LEFT（0.4 finalAssault.js bossFieldPlacement）。
        /// </summary>
        public static BossPlacement BossFieldPlacement(string side, int row, int col, string dir = "RIGHT")
        {
            var d = (string)Facing.NormDir(dir);
            int r = row >= 7 ? row + Constants.BOSS_ROW_OFFSET : row;
            return side == "R"
                ? new BossPlacement { row = r, col = Constants.COLS - 1 - col, dir = (string)Dir.Mirror(d) }
                : new BossPlacement { row = r, col = col, dir = d };
        }

        /// <summary>
        /// 带种子的初始配对；`previous` 让已配的对穿过整备 / 战斗 / 隐秘核心。掉线后：完整的对子保持，落单者重新两两配。
        /// </summary>
        public static List<List<MatchPlayerState>> PairPlayers(List<MatchPlayerState> alive, Rng rng,
            List<List<string>> previous = null)
        {
            var sorted = (alive ?? new List<MatchPlayerState>()).OrderBy(p => p.seat).ToList();
            var groups = new List<List<MatchPlayerState>>();
            List<MatchPlayerState> singles;
            if (previous != null)
            {
                var remaining = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
                foreach (var p in sorted) remaining[p.playerId] = p;
                singles = new List<MatchPlayerState>();
                foreach (var ids in previous)
                {
                    var group = new List<MatchPlayerState>();
                    foreach (var id in ids ?? new List<string>())
                    {
                        if (remaining.TryGetValue(id, out var p))
                        {
                            group.Add(p);
                            remaining.Remove(id);
                        }
                    }
                    if (group.Count == 2) groups.Add(group);
                    else singles.AddRange(group);
                }
                singles.AddRange(remaining.Values);
            }
            else
            {
                singles = sorted.Count > 1 ? rng.Shuffle(sorted) : sorted;
            }
            for (int i = 0; i < singles.Count; i += 2)
                groups.Add(singles.Skip(i).Take(2).ToList());
            return groups;
        }

        /// <summary>
        /// `gamedata.js bossPoolShareOf`：单人取 `solo`；多人 `aliveFull` × 存活人数的份额，
        /// `perPlayer` 默认 true。
        /// </summary>
        public static double BossPoolShareOf(Dictionary<string, object> modeScale,
            Dictionary<string, object> cfgScale, bool isSolo, double aliveCount)
        {
            var ms = modeScale ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var cs = cfgScale ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double Pick(string k, double dfl)
            {
                var mv = Json.Get(ms, k);
                if (mv is double md && !double.IsNaN(md) && !double.IsInfinity(md) && md > 0) return md;
                var cv = Json.Get(cs, k);
                if (cv is double cd && !double.IsNaN(cd) && !double.IsInfinity(cd) && cd > 0) return cd;
                return dfl;
            }
            bool Flag(string k, bool dfl)
            {
                if (Json.Get(ms, k) is bool mb) return mb;
                if (Json.Get(cs, k) is bool cb) return cb;
                return dfl;
            }
            if (isSolo) return Pick("solo", 1);
            double full = Math.Max(1, Math.Floor(Pick("aliveFull", 4)));
            double alive = !double.IsNaN(aliveCount) && !double.IsInfinity(aliveCount) && aliveCount >= 1
                ? Math.Min(full, Math.Floor(aliveCount)) : full;
            if (Flag("perPlayer", true)) return Pick("coop", 1) * alive;
            return Pick("coop", 1) * (Flag("aliveScaling", false) ? alive / full : 1);
        }

        /// <summary>首领共享血池：`bloodPoint[difficulty] × 开战时存活人数的份额 × 调参倍率`。</summary>
        public static double BossPoolHp(IMatchGameData gd, string bossId, double aliveCount)
        {
            var boss = gd?.Boss(bossId);
            var diff = gd?.DifficultyName;
            var blood = Json.Get(boss, "bloodPoint") as Dictionary<string, object>;
            object baseV = null;
            var dv = Json.Get(blood, diff);
            if (dv is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd)) baseV = dd;
            if (baseV == null && blood != null)
                baseV = blood.Values.FirstOrDefault(v => v is double x && !double.IsNaN(x) && !double.IsInfinity(x));
            if (baseV == null) baseV = 500000.0;
            double tune = gd.BossHpMul(bossId);
            double share = gd.BossPoolShare(aliveCount);
            return Math.Max(1, Math.Floor(Json.Num(baseV) * share * tune + 0.5));
        }

        /// <summary>
        /// 每块首领场地共同伤害的那一条血池。`damage(playerId, amount)` 由服务端战场与客户端战报共同调用；
        /// 会留下不足 BOSS_POOL_MIN_HP 的那一下直接取走剩余（池只会是 0 或 ≥ 1）。
        /// </summary>
        public sealed class SharedBossPool : IMatchBossPool
        {
            public double maxHp;
            public double hp;
            /// <summary>接口读面（`ChannelBossPool` 也实现同一条）。</summary>
            public double Hp => hp;
            public double MaxHp => maxHp;
            public Dictionary<string, double> ByPlayer => byPlayer;
            public readonly Dictionary<string, double> byPlayer = new Dictionary<string, double>(StringComparer.Ordinal);
            /// <summary>`pool.ops`：逐干员首领伤害份额（leaderRank）。</summary>
            public Dictionary<string, LeaderPoolRow> Ops => ops;
            public readonly Dictionary<string, LeaderPoolRow> ops = new Dictionary<string, LeaderPoolRow>(StringComparer.Ordinal);
            public Action<string, double> onHit;
            /// <summary>多阶段首领：这条池要被打空的次数（默认 1 = 官方口径）。</summary>
            public int lives = 1;
            public int livesLeft = 1;
            public int phase;
            public bool phaseReady;

            public SharedBossPool(double hpIn, Action<string, double> onHitIn = null)
            {
                maxHp = Math.Max(1, hpIn);
                hp = maxHp;
                onHit = onHitIn;
            }

            /// <summary>声明寿命数（取最大值；`n = 1` 即官方口径）。</summary>
            public int SetLives(double n)
            {
                double v = Math.Floor(n);
                if (double.IsNaN(v) || double.IsInfinity(v) || v < 1) return lives;
                if (v > lives)
                {
                    lives = (int)v;
                    livesLeft = (int)Math.Max(1, v - phase);
                }
                return lives;
            }

            /// <summary>原子推进一个阶段；条件不满足返回 null。</summary>
            public int? TakePhase(double ratio = 1)
            {
                if (livesLeft <= 1 || !phaseReady || hp > 1 + 1e-9) return null;
                phaseReady = false;
                livesLeft -= 1;
                phase += 1;
                double r = !double.IsNaN(ratio) && !double.IsInfinity(ratio) ? Math.Max(0, Math.Min(1, ratio)) : 1;
                hp = Math.Max(1, Math.Min(maxHp, maxHp * r));
                return phase;
            }

            public double Damage(string playerId, double amount)
            {
                double a = amount;
                if (double.IsNaN(a) || double.IsInfinity(a) || a <= 0 || hp <= 0) return 0;
                double dealt;
                if (livesLeft > 1)
                {
                    dealt = Math.Min(a, Math.Max(0, hp - 1));
                    hp -= dealt;
                    if (hp <= 1 + 1e-9) phaseReady = true;
                }
                else
                {
                    dealt = hp - a < Constants.BOSS_POOL_MIN_HP ? hp : a;
                    hp -= dealt;
                }
                if (playerId != null)
                    byPlayer[playerId] = (byPlayer.TryGetValue(playerId, out var cur) ? cur : 0) + dealt;
                if (onHit != null)
                {
                    try { onHit(playerId, dealt); } catch { /* 由调用方上报 */ }
                }
                return dealt;
            }
        }

        /// <summary>
        /// 隐秘核心资格：难度在白名单、模式有隐藏回合、存活者激活层数之和 &gt; 阈值（单人 350 / 多人 1200）、
        /// 队伍 LP &gt; minTeamLpExclusive（1）。
        /// </summary>
        public static bool HiddenEligible(IMatchGameData gd, double layerSum, double teamLp)
        {
            var hc = Json.Get(gd?.Config, "hiddenCore") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double NumOr(object v, double dfl)
                => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : dfl;
            double single = NumOr(Json.Get(hc, "single"), 350);
            double multi = NumOr(Json.Get(hc, "multi"), 1200);
            double minLp = NumOr(Json.Get(hc, "minTeamLpExclusive"), 1);
            var difficulties = Json.Get(hc, "difficulties") as List<object>
                ?? new List<object> { "NORMAL", "HARD", "ABYSS" };
            if (gd?.HiddenRound == null) return false;
            if (!difficulties.Any(d => (d as string) == gd.DifficultyName)) return false;
            double threshold = gd.IsSolo ? single : multi;
            return layerSum > threshold && teamLp > minLp;
        }

        /// <summary>
        /// 中途接管一块首领场地：客户端已经报过的伤害（`acked`，累计）已在共享池里，这条包装只把重演超出它的部分
        /// 记到真池上。
        /// </summary>
        public sealed class CreditPool
        {
            public readonly IMatchBossPool pool;
            public readonly double acked;
            public readonly Dictionary<string, double> ackedBy;
            public double cum;
            public Action<string, double> onCredit;

            public CreditPool(IMatchBossPool poolIn, double ackedIn = 0,
                Dictionary<string, double> ackedByIn = null, Action<string, double> onCreditIn = null)
            {
                pool = poolIn;
                acked = Math.Max(0, ackedIn);
                ackedBy = ackedByIn != null
                    ? new Dictionary<string, double>(ackedByIn, StringComparer.Ordinal)
                    : new Dictionary<string, double>(StringComparer.Ordinal);
                onCredit = onCreditIn;
            }

            public double Hp => pool.Hp;
            public double MaxHp => pool.MaxHp;

            public double Damage(string playerId, double amount)
            {
                double a = amount;
                if (double.IsNaN(a) || double.IsInfinity(a) || a <= 0) return 0;
                double before = cum;
                cum += a;
                double credit = Math.Max(0, cum - Math.Max(before, acked));
                if (credit <= 0) return 0;
                double dealt = pool.Damage(playerId, credit);
                if (dealt > 0 && onCredit != null)
                {
                    try { onCredit(playerId, dealt); } catch { /* 由调用方上报 */ }
                }
                return dealt;
            }
        }
    }
}
