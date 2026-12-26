// Stronghold.Sim / Battle.Deploy.cs
//
// 逐行移植自原工程 server/sim/battle/deploy.js：部署（初始格 / 落点 / 休整格、联防 carry）、kill / retreat 与
// 移场结算、掉线单位 hook 的延后释放、再部署与自动再部署、漏怪。
//
// 同时把 Battle 接到 `ISkillBattle` 上（skills.js 的 Battle 面），并落下 `_setupUnit`（kit / profile / skill）：
// 下面直接调用 content 层的 SetupUnitKit / KitPackOf（均在 Content.cs）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>_deploy 的选项。</summary>
    public sealed class DeployOpts
    {
        public bool initial;
        public Dictionary<string, object> carry;
        public List<object> tile;
        public Dictionary<string, object> keepSp;
        public int? preBattleAggroSeq;
        /// <summary>0.4 `mobilePosition`：连续坐标召唤物（雷霞追猎者）的落点；x / y 两个元素。</summary>
        public double[] mobilePosition;
    }

    public sealed partial class Battle : ISkillBattle, IContentBattle
    {
        // ---- ISkillBattle（Battle.js 暴露给 skills.js 的那一组能力）----
        double ISkillBattle.time => time;
        object ISkillBattle.Safe(Func<object> fn, string label, Unit unit) => Safe(fn, label, unit);
        void ISkillBattle.RemoveBuff(Unit u, string key) => RemoveBuff(u, key);
        void ISkillBattle.RefreshRange(Unit u) => RefreshRange(u);
        void ISkillBattle.After(double delay, Action fn, Unit owner) => After(delay, (b, s) => fn(), owner);
        public bool HasAllyTargets => _allyTargets.Count > 0;
        public IEnumerable<Unit> Enemies => enemies;

        // =============================================================================================================
        // _deploy

        public bool Deploy(Unit u, DeployOpts opts = null)
        {
            opts = opts ?? new DeployOpts();
            if ((u.alive && u.deployed) || u._removing) return false;
            int R0 = opts.tile != null ? (int)BattleUtil.Fin(opts.tile[0], 0) : u.homeR;
            int C0 = opts.tile != null ? (int)BattleUtil.Fin(opts.tile[1], 0) : u.homeC;
            // 0.4：雷霞追猎者是连续实体（不占 _occ 格），必须带显式坐标落位
            bool mobile = u.kind == "token" && u.mem != null
                && u.mem.TryGetValue("lethaniaPursuit", out var lp) && lp is bool lpb && lpb;
            if (mobile && (opts.mobilePosition == null
                || !Fin(opts.mobilePosition[0]) || !Fin(opts.mobilePosition[1])))
            {
                Log("mobile token " + u + " needs an explicit position; not deployed");
                return false;
            }
            if (!grid.InRect(R0, C0))
            {
                Log(u + " at " + R0 + "," + C0 + " is outside the field rect; not deployed");
                if (opts.tile == null) u.removed = true;
                return false;
            }
            int k = R0 * Constants.COLS + C0;
            bool occupied = _occ.TryGetValue(k, out var occ) && occ != null && occ != u && occ.alive && occ.deployed;
            if (!mobile && occupied)
            {
                Log("tile " + R0 + "," + C0 + " occupied; " + u + " not deployed");
                return false;
            }
            if (!mobile && DownOn(R0, C0, u) != null)
            {
                Log("a knocked-out operator lies on " + R0 + "," + C0 + "; " + u + " not deployed");
                return false;
            }
            bool first = u.deploySeq == 0;
            u.alive = true;
            u.deployed = true;
            u.removed = false;
            u.hidden = false;
            u.body = null;
            u.countdown = null;
            u.downAtHome = false;
            u.x = mobile ? opts.mobilePosition[0] : C0;
            u.y = mobile ? opts.mobilePosition[1] : R0;
            u.tileR = R0;
            u.tileC = C0;
            u.blocking = new List<Unit>();
            u.deploySeq = ++_deploySeq;
            // 预置的地图角色在棋盘部署之后才实例化，但保留更早的索敌顺序
            u.aggroSeq = opts.preBattleAggroSeq ?? u.deploySeq;
            u.deployedAt = time;
            u.atkCd = 0;
            u.lastAttackAt = double.NegativeInfinity;
            u.elem["burn"] = u.elem["neural"] = u.elem["necrosis"] = u.elem["apoptosis"] = u.elem["erosion"] = 0;
            u.ground = grid.IsLow(R0, C0) && !_elevated.Contains(k);
            u.MarkDirty();
            u.hp = u.s.maxHp;
            // 联防 carry：干员恢复 HP/SP，召唤物只恢复 SP；实际恢复推迟到 Battle.start 结束
            var cs = opts.initial || (first && _startDeploying) ? (opts.carry ?? u.carry as Dictionary<string, object>) : null;
            bool restoreLater = kind == "unite" && _startDeploying;
            if (!restoreLater && cs != null && u.kind == "op"
                && cs.TryGetValue("hpPct", out var hpPct) && hpPct is double hpv && !double.IsNaN(hpv) && hpPctisFinite(hpv) && hpv > 0)
                u.hp = u.s.maxHp * Math.Min(1, hpv);
            if (!mobile) _occ[k] = u;
            RefreshRangeUnchecked(u); // 同时重建 baseRangeKeys（含永久 rangeExtend）
            if (u.skill == null) SetupUnit(u);
            var sk = u.skill;
            sk?.Reset(restoreLater || cs == null ? (double?)null
                : (cs.TryGetValue("sp", out var spv) && spv is double spd && !double.IsNaN(spd) && !double.IsInfinity(spd) ? spd : (double?)null));
            // 自动操作 3s 冷却：开战部署的单位进入冷却
            if (opts.initial && sk != null) sk.opReadyAt = time + BattleUtil.Fin(Get(flags, "startOpCooldown"), 0);
            // keepSp（突袭“保留技力”）：不是免技力技能、技能没在跑、spCost > 0
            if (opts.keepSp != null && sk != null && !sk.noSkill && sk.kind != "passive" && !sk.active && sk.spCost > 0)
            {
                sk.charges = Math.Max(0, Math.Min(sk.maxCharges,
                    Math.Floor(BattleUtil.Fin(Get(opts.keepSp, "charges"), 0))));
                sk.sp = Math.Max(0, Math.Min(sk.spCost, BattleUtil.Fin(Get(opts.keepSp, "sp"), 0)));
                if (sk.charges >= sk.maxCharges) sk.sp = sk.spCost;
            }
            if (first) Ev(new List<object> { "spawn", Snapshot.UnitInfo(u) });
            Ev(new List<object> { "deploy", (double)u.id });
            if (HasHook("deploy")) Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unit"] = u, ["initial"] = opts.initial,
            });
            if (!restoreLater && cs != null && cs.TryGetValue("sp", out var sp2) && sp2 is double sp2d
                && !double.IsNaN(sp2d) && !double.IsInfinity(sp2d) && u.alive && u.skill != null)
                u.skill.SetSpTotal(sp2d);
            return true;
        }

        static bool hpPctisFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        // =============================================================================================================
        // kill / retreat / removal

        public void Kill(Unit unit, Unit killer = null)
        {
            if (unit == null || !unit.alive) return;
            unit.hp = 0;
            if (HasHook("kill")) Emit("kill", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killer"] = killer, ["victim"] = unit,
            });
            if (!unit.alive) { if (unit.bossPool == null) unit.hp = 0; return; }
            if (unit.hp > 0 && unit.bossPool == null) // 被 kill 回调救活（夹到上限）
            {
                unit.hp = Math.Min(unit.hp, unit.s.maxHp);
                return;
            }
            unit.hp = 0;
            Remove(unit, "killed", killer);
        }

        public void Retreat(Unit unit, string reason = "retreat", bool permanent = false, bool dying = false)
        {
            if (unit == null || !unit.alive || unit.side != "ally") return;
            Remove(unit, reason, null, permanent, dying);
        }

        public void Remove(Unit unit, string reason, Unit killer = null, bool permanent = false, bool dying = false)
        {
            CutAttackStand(unit);
            unit.alive = false;
            unit.removeReason = reason;
            unit.deployed = false;
            unit.deathAt = time;
            // 移场结算进行中：技能的 onEnd 不许借此再部署
            unit._removing = true;
            if (unit.skill != null && unit.skill.active)
            {
                Safe(() => { unit.skill.End("death"); return null; }, "skill.end", unit);
                unit.skill.active = false;
            }
            unit._removing = false;
            if (unit.side == "ally")
            {
                ReleaseBlocked(unit);
                int k = unit.tileR * Constants.COLS + unit.tileC;
                if (_occ.TryGetValue(k, out var occ) && occ == unit) _occ.Remove(k);
                // 只留持久 buff
                var kept = new List<Buff>();
                foreach (var b in unit.buffs)
                {
                    if (b.persist) kept.Add(b);
                    else if (b.Visible || b.status != null)
                        Ev(new List<object> { "status", (double)unit.id, b.status ?? b.key, 0.0 });
                }
                unit.buffs = kept;
                unit.MarkDirty();
                if (unit.kind == "op" && !permanent)
                {
                    if (reason == "killed")
                    {
                        var pp = PP(unit.ownerId);
                        if (pp != null) pp.deaths++;
                    }
                    double mul = unit.persist.redeployMul * unit.s.redeployMul;
                    unit.respawnAt = time + Math.Max(0, unit.@base["respawnTime"] * mul);
                    if (IsDown(unit)) LayBody(unit); // 在 die / death 之前定下 body 格
                }
                else unit.removed = true;
                if (unit.kind == "device" && unit.obstacle) grid.SetObstacle(unit.tileR, unit.tileC, false, unit.obstacleKind);
            }
            else
            {
                unit.removed = true;
                Unblock(unit);
                _enemiesDirty = true;
                if (reason == "killed")
                {
                    var pp = PP(unit.ownerId);
                    if (unit.counted)
                    {
                        killed++;
                        if (pp != null) pp.killed++;
                    }
                    // HUD 胶囊的分子：只有这一关自己排的敌人（inTotal）
                    if (unit.inTotal)
                    {
                        killedInTotal++;
                        if (pp != null) pp.killedInTotal++;
                    }
                    if (killer != null) killer.stats.kills++;
                    if (unit.bounty != null && unit.bounty.TryGetValue("coins", out var bc) && bc is double bcd && bcd > 0)
                        AddCoins(BountyPayee(unit, killer), bcd);
                }
            }
            if (reason != "leak") Ev(new List<object> { "die", (double)unit.id, reason });
            if (HasHook("death")) Emit("death", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unit"] = unit, ["reason"] = reason, ["killer"] = killer, ["dying"] = dying,
            });
            if (unit.removed) _toRelease.Add(unit);
        }

        /// <summary>永久移场单位的 hook 与周期计时器在 step 末尾释放。</summary>
        public void ReleaseRemoved()
        {
            var set = new HashSet<Unit>();
            foreach (var u in _toRelease) if (u.removed && !u.alive) set.Add(u);
            _toRelease.Clear();
            if (set.Count == 0) return;
            foreach (var name in new List<string>(_hooks.Keys))
            {
                var list = _hooks[name];
                int w = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i];
                    if (h.owner != null && set.Contains(h.owner as Unit)) h.removed = true;
                    else list[w++] = h;
                }
                if (w < list.Count) list.RemoveRange(w, list.Count - w);
                if (w == 0) _hooks.Remove(name);
            }
            foreach (var sc in _sched)
                if (sc.interval > 0 && sc.owner != null && set.Contains(sc.owner as Unit)) sc.cancelled = true;
        }

        // =============================================================================================================
        // redeploy

        public bool Redeploy(Unit unit, bool free = true, List<object> tile = null, bool keepSp = false)
        {
            if (unit == null || unit.side != "ally" || unit.alive || unit.removed) return false;
            List<object> at = null;
            if (tile != null)
            {
                if (tile.Count < 2 || !(tile[0] is double tr) || !(tile[1] is double tc) || tr != Math.Floor(tr) || tc != Math.Floor(tc)
                    || !grid.InRect((int)tr, (int)tc)) return false;
                at = new List<object> { tr, tc };
            }
            else
            {
                var rest = RestTile(unit);
                if (rest[0] != unit.homeR || rest[1] != unit.homeC) at = new List<object> { (double)rest[0], (double)rest[1] };
            }
            int k = at != null ? (int)BattleUtil.Fin(at[0], 0) * Constants.COLS + (int)BattleUtil.Fin(at[1], 0)
                : unit.homeR * Constants.COLS + unit.homeC;
            if (_occ.TryGetValue(k, out var occ) && occ != null && occ.alive && occ != unit) return false;
            if (at != null && DownOn((int)BattleUtil.Fin(at[0], 0), (int)BattleUtil.Fin(at[1], 0), unit) != null) return false;
            var ps = GetPlayer(unit.ownerId);
            double cost = unit.@base["cost"] * unit.s.costMul;
            double paid = 0;
            if (!free)
            {
                if (ps == null || ps.dp + 1e-9 < cost) return false;
                paid = Math.Min(ps.dp, cost);
                ps.dp = Math.Max(0, ps.dp - cost); // 在 deploy 之前扣（回调看到的是新 DP）
            }
            var sk = unit.skill;
            Dictionary<string, object> keep = null;
            if (keepSp && sk != null && !sk.noSkill && sk.kind != "passive")
                keep = new Dictionary<string, object>(StringComparer.Ordinal) { ["sp"] = sk.sp, ["charges"] = sk.charges };
            if (Deploy(unit, new DeployOpts { initial = false, tile = at, keepSp = keep })) return true;
            if (paid > 0 && ps != null) ps.dp = Math.Min(BattleUtil.Fin(Get(flags, "dpMax"), 0), ps.dp + paid);
            return false;
        }

        /// <summary>自动再部署：计时到、落点空、DP 够。</summary>
        public void CheckRedeploys()
        {
            foreach (var u in allyUnits)
            {
                if (u.alive || u.removed || u.kind != "op") continue;
                if (time + 1e-9 < u.respawnAt) continue;
                var ps = GetPlayer(u.ownerId);
                double cost = u.@base["cost"] * u.s.costMul;
                if (ps == null || ps.dp + 1e-9 < cost) continue;
                var rest = RestTile(u);
                int r = rest[0], c = rest[1];
                if (_occ.TryGetValue(r * Constants.COLS + c, out var occ) && occ != null && occ.alive && occ != u) continue;
                if (DownOn(r, c, u) != null) continue;
                ps.dp = Math.Max(0, ps.dp - cost);
                Deploy(u, new DeployOpts
                {
                    initial = false,
                    tile = r == u.homeR && c == u.homeC ? null : new List<object> { (double)r, (double)c },
                });
            }
        }

        // =============================================================================================================
        // leak

        public void Leak(Unit e)
        {
            if (e == null || !e.alive || e.side != "enemy") return;
            RecordLeak(e, false);
            Remove(e, "leak");
            Ev(new List<object> { "leak", (double)e.id });
            if (HasHook("enemyLeak")) Emit("enemyLeak", new Dictionary<string, object>(StringComparer.Ordinal) { ["enemy"] = e });
        }

        public void RecordLeak(Unit e, bool timeout)
        {
            object owner = timeout ? e.ownerId
                : OwnerForTile(new List<object> { (double)JsRound(e.y), (double)JsRound(e.x) }) ?? e.ownerId;
            var pp = PP(owner) ?? PP(e.ownerId);
            if (pp != null)
            {
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = e.defId, ["mods"] = e.mods, ["lpr"] = e.lpr,
                    ["sourcePlayerId"] = e.sourcePlayerId ?? e.ownerId, ["tag"] = e.tag,
                    ["counted"] = e.counted || e.isBoss,
                };
                // JS 是 `boss: e.isBoss ? true : undefined`：不是首领时这个键整条消失。
                if (e.isBoss) entry["boss"] = true;
                entry["spawned"] = true;
                if (e.uniteRuntime) entry["uniteRuntime"] = true;
                pp.leaked.Add(entry);
                if (e.counted || e.isBoss) pp.perfect = false;
            }
            if (e.counted) leakedCount++;
            if (e.inTotal)
            {
                leakedInTotal++;
                if (pp != null) pp.leakedInTotal++;
            }
        }

        // =============================================================================================================
        // _setupUnit（content 层的两个入口分阶段接）

        /// <summary>解析单位的 kit / profile / skill（content/index.js 调；可以重复调）。</summary>
        public Dictionary<string, object> SetupUnit(Unit u, Dictionary<string, object> kit = null)
        {
            // content/index.js setupUnitKit：调用方没递 kit 时按 content 解析（内部第一步是 syncUnitLoadout）
            if (kit == null)
            {
                // content/index.js setupUnitKit(this, u, this.contentMode)：内容集损坏（contentFault）要抛出去
                try { kit = Content.SetupUnitKit(this, u, contentMode); }
                catch (Exception e)
                {
                    if (contentFault != null) throw;
                    HandlerError("setupUnitKit", u, e);
                    kit = null;
                }
            }
            u.kit = kit ?? new Dictionary<string, object>(StringComparer.Ordinal);
            // kit 的归属包先取
            string pack = Content.KitPackOf(u.kit as Dictionary<string, object>);
            var activeKit = u.kit as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var trait = Get(activeKit, "trait") as Dictionary<string, object>;
            u.profile = Professions.ToProfile(Professions.ResolveProfile(u.def, trait));
            if (Json.Truthy(Get(u.def, "untargetable")))
                AddBuff(u, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "trait:untargetable", ["flags"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["untargetable"] = true },
                    ["persist"] = true, ["allowDead"] = true,
                });
            // 召唤物自带的异常效果（tokens.json abnormal）：禁疗 / 孤立
            if (Get(u.def, "abnormal") is List<object> ab && ab.Count > 0)
            {
                var flags = new Dictionary<string, object>(StringComparer.Ordinal);
                if (ab.Contains("healFree")) flags["noHeal"] = true;
                if (ab.Contains("isolated")) { flags["isolated"] = true; flags["noHeal"] = true; }
                if (flags.Count > 0)
                    AddBuff(u, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = "trait:abnormal", ["flags"] = flags, ["persist"] = true, ["allowDead"] = true,
                    });
            }
            var edited = Get(Get(u.def, "skill") as Dictionary<string, object>, "editorActive") as Dictionary<string, object>;
            if (edited != null && u.kind == "op")
            {
                activeKit = new Dictionary<string, object>(activeKit, StringComparer.Ordinal);
                activeKit["skill"] = EditorSkill.Build(edited);
                u.kit = activeKit;
            }
            u.skill = new SkillRuntime(this, u, Get(u.def, "skill") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                Get(activeKit, "skill") as SkillSpec, Get(Get(u.def, "skill") as Dictionary<string, object>, "bb") as Dictionary<string, object>);
            if (edited != null && u.kind == "op" && Equals(Get(edited, "trigger"), "target"))
                u.skill.activateGuard = () => EditorSkill.HasTarget(this, u, edited);
            if (u.profile.install != null && !u._profInstalled)
            {
                u._profInstalled = true;
                Safe(() => { u.profile.install(this, u); return null; }, "profile.install", u);
            }
            if (Get(activeKit, "talents") is List<object> talents)
                foreach (var t in talents)
                    if (t is Dictionary<string, object> td && Get(td, "install") is Action<Battle, Unit> install)
                        Safe(() => { install(this, u); return null; }, "talent.install", u, pack);
            // `trait.install` 由 Professions.ResolveProfile 挂到 `u.profile.install`（上面 405 行）只跑一次；
            // 这里只跑 kit 的顶层 `install`（通用 kit / DSL 编译产物）。
            if (Get(activeKit, "install") is Action<Battle, Unit> kitInstall)
                Safe(() => { kitInstall(this, u); return null; }, "kit.install", u, pack);
            // 引擎自己拥有的特性行（content/traitMods.js）：必须在 kit.install 之后 —— kit 自己实现的那行不会重复计
            Safe(() => { TraitMods.InstallTraitAttackSpeed(this, u); return null; }, "traitMods.attackSpeed", u);
            // public/js/battle/operatorTraits.js 的装载补丁：原 _setupUnit 跑完后按数据里的 operatorTrait 装声明式特质
            OperatorTraits.InstallOnUnit(this, u);
            return u.kit as Dictionary<string, object>;
        }
    }
}
