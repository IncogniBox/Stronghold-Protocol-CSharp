// Stronghold.Sim / LeaderHits.cs
//
// 逐行移植自上游 0.4 `server/sim/battle/leaderHits.js`：首领/隐秘场里**真正从当前首领血量池扣掉**的伤害，
// 按干员累计（召唤物的伤害记给召唤它的干员）。不进 BattleResult，不参与金样/结果哈希。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        static readonly Regex LEADER_ID_RE = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.Compiled);
        const double LEADER_UID_MAX = 2147483648.0;

        public sealed class LeaderHitRow
        {
            public string pid, chess;
            public double uid, tier, dmg;
        }

        Dictionary<string, LeaderHitRow> _leaderHits;

        static bool LeaderOkId(object v)
            => v is string s && s.Length >= 1 && s.Length <= 64 && LEADER_ID_RE.IsMatch(s);

        /// <summary>`rankedOp(credit)`：这次命中记在谁头上（无来源 / 装置 / 没有干员的召唤物不排名）。</summary>
        static LeaderHitRow RankedOp(Unit credit)
        {
            var u = credit;
            for (int i = 0; i < 4 && u != null && u.kind == "token" && u.ownerUnit != null; i++) u = u.ownerUnit;
            if (u == null || u.kind != "op") return null;
            object uidRaw = u.uid;
            if (!(uidRaw is double uid) || double.IsNaN(uid) || double.IsInfinity(uid) || uid != Math.Floor(uid)
                || uid < 1 || uid > LEADER_UID_MAX) return null;
            if (!LeaderOkId(u.ownerId) || !LeaderOkId(u.defId)) return null;
            double tier = u.def != null && u.def.TryGetValue("tier", out var tv) && tv is double td
                && !double.IsNaN(td) && !double.IsInfinity(td) && td == Math.Floor(td) ? td : 0;
            if (tier < 0) tier = 0;
            if (tier > 10) tier = 10;
            return new LeaderHitRow { pid = (string)u.ownerId, uid = uid, chess = u.defId, tier = tier, dmg = 0 };
        }

        /// <summary>`noteLeaderDamage(credit, dealt)`：dealt 是血量池实际掉的血（重算场只记超出已确认的部分）。</summary>
        public void NoteLeaderDamage(Unit credit, double dealt)
        {
            if (!(dealt > 0) || double.IsNaN(dealt) || double.IsInfinity(dealt)) return;
            if (kind != "boss" && kind != "hidden") return;
            var op = RankedOp(credit);
            if (op == null) return;
            _leaderHits ??= new Dictionary<string, LeaderHitRow>(StringComparer.Ordinal);
            string key = op.pid + "\0" + op.uid.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!_leaderHits.TryGetValue(key, out var row))
            {
                row = op;
                _leaderHits[key] = row;
            }
            else
            {
                row.chess = op.chess;
                row.tier = op.tier;
            }
            row.dmg += dealt;
        }

        /// <summary>`leaderHits()`：一份拷贝；没有记录时是空表。</summary>
        public List<LeaderHitRow> LeaderHits()
        {
            var outp = new List<LeaderHitRow>();
            if (_leaderHits == null) return outp;
            foreach (var row in _leaderHits.Values)
                outp.Add(new LeaderHitRow { pid = row.pid, uid = row.uid, chess = row.chess, tier = row.tier, dmg = row.dmg });
            return outp;
        }
    }
}
