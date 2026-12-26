// Stronghold.Sim / Kits/SkillSummons.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的**技能召唤物手牌**三段：
// pieceSource（owner loadout 的 `sources`）/ dockSkillSummons（停靠：mem.docked / readyAt / 死亡后重试）/
// deployDocked（就绪且有库存时上场）/ releaseSkillSummon（技能给一份库存，最多 cap）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class SkillSummons
    {
        /// <summary>tokens.js 的 DOCK_RETRY。</summary>
        public const double DOCK_RETRY = 0.5;

        static object G(object o, string k) => KitShared.Get(o, k);

        /// <summary>
        /// 主人的 loadout 怎么造出这一枚手动可部署的召唤物（owner-loadout `sources`）："skill"（只有技能会给）、
        /// "none"（主人的技能 / 模组不给它 —— 赫默 S1 的无人机；match 不会发这张牌），否则 null（天赋召唤物，或不是手牌）。
        /// </summary>
        public static string PieceSource(Battle battle, Unit u)
        {
            if (u == null || u.kind != "token" || u.uid == null || u.ownerUnit == null || u.ownerUnit.kind != "op") return null;
            if (!Json.Truthy(KitShared.Get(KitShared.Get(u.def, "raw"), "placeable"))) return null;
            // tokens.js tokenSources：没有属于这个主人的变体 ⇒ []（不是手牌）
            if (TokenCore.OwnVariant(battle.data?.RawToken(u.defId), u.ownerUnit) == null) return null;
            var def = battle.TokenDef(u.defId, u.ownerUnit, null);
            var src = KitShared.Get(def, "sources") as List<object> ?? new List<object>();
            if (src.Contains("talent")) return null;
            if (src.Contains("skill")) return "skill";
            return src.Count > 0 ? "none" : null;
        }

        /// <summary>
        /// 把技能召唤物的棋子停靠（战斗开始前）：离场等待（deferDeploy，除非 SKILL_SUMMON_START_DEPLOY）；
        /// 它每次离场都仍占着自己那一格（不移除、hook 保留、isReservedTile），再部署时间（respawnTime）后再次就绪。
        /// 主人 loadout 不给它的棋子永不部署。
        /// </summary>
        public static void DockSkillSummons(Battle battle)
        {
            foreach (var u in new List<Unit>(battle.allyUnits))
            {
                string how = PieceSource(battle, u);
                if (how == "none") { u.deferDeploy = true; continue; }
                if (how != "skill") continue;
                u.mem["docked"] = true;
                u.mem["readyAt"] = double.NegativeInfinity;
                if (!TokenCore.SKILL_SUMMON_START_DEPLOY) u.deferDeploy = true;
                battle.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (!ReferenceEquals(KitShared.Get(c, "unit"), u) || battle.finished) return;
                    u.removed = false;
                    u.mem["readyAt"] = battle.time + Math.Max(0, u.@base.TryGetValue("respawnTime", out var rs) ? rs : 0);
                    DeployDocked(battle, u);
                }, -10, u);
                // 主人回到场上且手里有一个：PRTS 再部署的条件立刻满足
                battle.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (ReferenceEquals(KitShared.Get(c, "unit"), u.ownerUnit) && !battle.finished) DeployDocked(battle, u);
                }, 0, u);
            }
        }

        static double MemNum(Unit u, string key, double d = 0)
            => u.mem.TryGetValue(key, out var v) ? KitShared.Num(v, d) : d;

        /// <summary>一只停靠中的召唤物就位（已就绪 / 有空位时立刻上场）。</summary>
        public static bool DeployDocked(Battle battle, Unit u)
        {
            var owner = u.ownerUnit;
            var stock = owner != null && owner.mem.TryGetValue("summonStock", out var sv)
                ? sv as Dictionary<string, double> : null;
            if (stock == null || !stock.TryGetValue(u.defId, out var n) || !(n > 0)) return false;
            if (u.alive || u.removed || battle.finished || !owner.alive) return false;
            double wait = MemNum(u, "readyAt") - battle.time;
            if (wait > 1e-9 || !battle.Redeploy(u, true))
            {
                bool retry = u.mem.TryGetValue("dockRetry", out var rv) && Json.Truthy(rv);
                if (!retry)
                {
                    u.mem["dockRetry"] = true;
                    battle.After(Math.Max(wait, DOCK_RETRY), (b, __) =>
                    {
                        u.mem["dockRetry"] = false;
                        DeployDocked(b, u);
                    }, u);
                }
                return false;
            }
            stock[u.defId] = n - 1;
            battle.Fx("summon", KitShared.M("x", u.x, "y", u.y, "id", (double)u.id, "token", u.defId));
            return true;
        }

        /// <summary>技能给主人一份 tokenId 的库存（最多 cap），停靠中的那只立刻上场。</summary>
        public static Unit ReleaseSkillSummon(Battle battle, Unit owner, string tokenId, double cap = 1)
        {
            if (owner == null) return null;
            var pieces = new List<Unit>();
            foreach (var t in battle.allyUnits)
            {
                if (t.kind != "token" || t.defId != tokenId || !ReferenceEquals(t.ownerUnit, owner)) continue;
                if (t.mem.TryGetValue("docked", out var dv) && Json.Truthy(dv)) pieces.Add(t);
            }
            if (pieces.Count == 0) return null;
            if (!(owner.mem.TryGetValue("summonStock", out var sv) && sv is Dictionary<string, double>))
            {
                var d = new Dictionary<string, double>(StringComparer.Ordinal);
                owner.mem["summonStock"] = d;
                sv = d;
            }
            var stock = (Dictionary<string, double>)sv;
            double next = stock.TryGetValue(tokenId, out var cur) ? cur + 1 : 1;
            stock[tokenId] = Math.Min(Math.Max(1, Math.Floor(KitShared.Num(cap, 1))), next);
            foreach (var p in pieces) if (DeployDocked(battle, p)) return p;
            return null;
        }
    }
}
