// Stronghold.Sim / Battle.Economy.cs
//
// 逐行移植自原工程 server/sim/battle/economy.js：DP、IN_BATTLE 盟约层数、悬赏资金。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>加 / 减 DP（夹在 [0, flags.dpMax]），返回新的 DP。</summary>
        public double AddDp(object playerId, double n)
        {
            var ps = GetPlayer(playerId);
            if (ps == null || double.IsNaN(n) || double.IsInfinity(n)) return 0;
            ps.dp = Math.Max(0, Math.Min(Json.Num(Get(flags, "dpMax"), 0), ps.dp + n));
            return ps.dp;
        }

        /// <summary>记一次 IN_BATTLE 盟约层数增益；返回实际加了几层。</summary>
        public double AddLayers(object playerId, string bondId, double n, string reason = "", Dictionary<string, object> opts = null)
        {
            // public/js/battle/operatorTraits.js 的 addLayers 改写：特质路由键 + 来源匹配时改道成 `garrison`
            if (_traitRouter != null && _traitRouter.TryTake(bondId, reason, opts, out var realBond))
                return AddLayers(playerId, realBond, n, "garrison", opts);
            return AddLayersCore(playerId, bondId, n, reason, opts);
        }

        double AddLayersCore(object playerId, string bondId, double n, string reason, Dictionary<string, object> opts)
        {
            if (!Json.Truthy(Get(flags, "layerGainsEnabled")) || !(n > 0) || double.IsNaN(n) || double.IsInfinity(n)
                || playerId == null) return 0;
            var pp = PP(playerId);
            if (pp == null) return 0;
            var ps = GetPlayer(playerId);
            double live = 0;
            Dictionary<string, object> bondRec = null;
            if (ps != null && ps.bonds != null && ps.bonds.TryGetValue(bondId, out var bv) && bv != null)
            {
                bondRec = bv as Dictionary<string, object>;
                live = bondRec != null && bondRec.TryGetValue("layers", out var lv) && lv is double ld ? ld : 0;
            }
            else
            {
                live = pp.layerGains.TryGetValue(bondId, out var gv) && gv is double gd ? gd : 0;
            }
            if (!(Constants.LayerGainRoom(live, double.PositiveInfinity) > 0)) return 0;
            object source = opts != null && opts.TryGetValue("source", out var sv) ? sv : null;
            object tile = opts != null && opts.TryGetValue("tile", out var tv) && tv is List<object> ? tv : (object)SourceTile(source);
            var ctx = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = playerId, ["bondId"] = bondId, ["n"] = n, ["reason"] = reason,
                ["source"] = source, ["tile"] = tile,
            };
            if (HasHook("layerGain"))
            {
                Emit("layerGain", ctx);
                double cn = ctx.TryGetValue("n", out var nv) && nv is double nd ? nd : 0;
                if (!(cn > 0) || double.IsNaN(cn) || double.IsInfinity(cn)) return 0;
            }
            double want = ctx["n"] is double wd ? wd : 0;
            double add = Constants.LayerGainRoom(live, want);
            if (!(add > 0)) return 0;
            pp.layerGains[bondId] = (pp.layerGains.TryGetValue(bondId, out var cur) && cur is double cd ? cd : 0) + add;
            if (bondRec != null)
                bondRec["layers"] = (bondRec.TryGetValue("layers", out var bl) && bl is double bld ? bld : 0) + add;
            Ev(new List<object> { "layer", playerId, bondId, add });
            return add;
        }

        /// <summary>增益来源的格（[r, c]）：站着，或恰在这一瞬间离场（死亡）的地方。</summary>
        public List<object> SourceTile(object src)
        {
            if (!(src is Unit u) || double.IsNaN(u.x) || double.IsInfinity(u.x)) return null;
            bool here = u.alive && u.deployed && !u.hidden;
            if (!here && !(u.deathAt == time && !u.alive)) return null;
            return u.side == "ally"
                ? new List<object> { (double)u.tileR, (double)u.tileC }
                : new List<object> { (double)JsRound(u.y), (double)JsRound(u.x) };
        }

        /// <summary>悬赏付给谁（见 economy.js 注释）。</summary>
        public object BountyPayee(Unit unit, Unit killer = null)
        {
            if (killer != null && killer.side == "ally" && killer.ownerId != null && PP(killer.ownerId) != null)
                return killer.ownerId;
            object owner = unit.bounty != null && unit.bounty.TryGetValue("ownerPlayerId", out var op) && op != null
                ? op : unit.ownerId;
            if (owner != null && PP(owner) != null) return owner;
            return OwnerForTile(new List<object> { (double)JsRound(unit.y), (double)JsRound(unit.x) });
        }

        public double AddCoins(object playerId, double n)
        {
            var pp = PP(playerId);
            if (pp == null || !(n > 0) || double.IsNaN(n) || double.IsInfinity(n)) return 0;
            pp.coins += n;
            Ev(new List<object> { "bounty", playerId, n });
            return n;
        }
    }
}
